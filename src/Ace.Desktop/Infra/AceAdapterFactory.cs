using Ace.Adapters.Integrations;
using Ace.Adapters.Persistence;
using Ace.Adapters.System;
using Ace.Ports;

namespace Ace.Desktop.Infra;

/// <summary>Fábrica e recarregador a quente de adaptadores concretos a partir de ConfiguracaoSistema.</summary>
public sealed class AceAdapterFactory : IAdapterFactoryPort
{
    public static readonly TimeSpan AtrasoPadraoDescarte = TimeSpan.FromSeconds(10);

    private readonly DetectorFerramentas _detector;
    private readonly string _diretorioProjeto;
    private readonly Action<string>? _log;

    public AceAdapterFactory(DetectorFerramentas detector, string diretorioProjeto, Action<string>? log = null)
    {
        _detector = detector ?? throw new ArgumentNullException(nameof(detector));
        _log = log;
        _diretorioProjeto = string.IsNullOrWhiteSpace(diretorioProjeto)
            ? AppContext.BaseDirectory
            : Path.GetFullPath(diretorioProjeto);
    }

    public ICoverCachePort CriarCoverCache(ConfiguracaoSistema cfg)
        => new LocalCoverCacheAdapter(cfg.CapasDir);

    public IMetadataPort CriarMetadata(ConfiguracaoSistema cfg, ICoverCachePort coverCache)
        => new AniListGraphQlAdapter(coverCache, cfg.AnilistApiUrl);

    public IIndexerPort CriarIndexer(ConfiguracaoSistema cfg)
        => new IndexerDubladoComposto(
            new NyaaRssAdapter(cfg.NyaaRssUrl),
            new AnimeFireAdapter(cfg.AnimeFireUrl),
            _log);

    public IDownloaderDiretoPort CriarDownloaderDireto() => new DownloadDiretoAdapter();

    public IDownloaderPort CriarDownloader(ConfiguracaoSistema cfg)
        => new QBittorrentWebUiAdapter(cfg.QbUrl, cfg.QbUsername, cfg.QbPassword, cfg.QbCategory);

    public IPostProcessorPort CriarPostProcessor(ConfiguracaoSistema cfg)
    {
        var tdlDet = _detector.DetectarTradutor();
        var mkvDet = _detector.DetectarMkvToolNix();
        var tradConfigOk = !string.IsNullOrWhiteSpace(cfg.TradutorExePath) && File.Exists(cfg.TradutorExePath);
        var tradExe = tradConfigOk ? cfg.TradutorExePath : tdlDet.Caminho;
        var pyConfigOk = !string.IsNullOrWhiteSpace(cfg.TradutorPythonPath) && File.Exists(cfg.TradutorPythonPath);
        var pyPath = pyConfigOk ? cfg.TradutorPythonPath : tdlDet.PythonPath;
        var mkvExe = mkvDet.Encontrado ? mkvDet.Caminho : null;
        return new TdlCliSidecarAdapter(tradExe, pyPath, _diretorioProjeto, mkvExe);
    }

    public IPlayerPort CriarPlayer(ConfiguracaoSistema cfg)
    {
        var mpcDet = _detector.DetectarMpchc();
        var mpcConfigOk = !string.IsNullOrWhiteSpace(cfg.MpchcExePath) && File.Exists(cfg.MpchcExePath);
        var mpcExe = mpcConfigOk ? cfg.MpchcExePath : mpcDet.Caminho;
        return new MpcHcWindowsAdapter(mpcExe);
    }

    public ISynopsisTranslatorPort CriarSynopsisTranslator(ConfiguracaoSistema cfg)
        => new GoogleTranslateAdapter();

    public (IDownloaderPort? Downloader, IPostProcessorPort? PostProcessor, IPlayerPort? Player)
        RecarregarSeConcreto(
            ConfiguracaoSistema cfg,
            IDownloaderPort downloader,
            IPostProcessorPort postProcessor,
            IPlayerPort player)
    {
        var novoDl = downloader is QBittorrentWebUiAdapter ? CriarDownloader(cfg) : null;
        var novoPp = postProcessor is TdlCliSidecarAdapter ? CriarPostProcessor(cfg) : null;
        var novoPlayer = player is MpcHcWindowsAdapter ? CriarPlayer(cfg) : null;
        return (novoDl, novoPp, novoPlayer);
    }

    public (ICoverCachePort? CoverCache, IMetadataPort? Metadata, IIndexerPort? Indexer)
        RecarregarIntegracoesSeAlteradas(
            ConfiguracaoSistema anterior,
            ConfiguracaoSistema nova,
            ICoverCachePort coverAtual,
            IMetadataPort metadataAtual,
            IIndexerPort indexerAtual)
    {
        var mudouCapas = !string.Equals(anterior.CapasDir, nova.CapasDir, StringComparison.OrdinalIgnoreCase);
        var mudouAnilist = !string.Equals(anterior.AnilistApiUrl, nova.AnilistApiUrl, StringComparison.OrdinalIgnoreCase);
        var mudouNyaa = !string.Equals(anterior.NyaaRssUrl, nova.NyaaRssUrl, StringComparison.OrdinalIgnoreCase);

        var novoCover = mudouCapas && coverAtual is LocalCoverCacheAdapter
            ? CriarCoverCache(nova)
            : null;
        var novoMeta = (mudouAnilist || novoCover is not null) && metadataAtual is AniListGraphQlAdapter
            ? CriarMetadata(nova, novoCover ?? coverAtual)
            : null;
        var novoIdx = mudouNyaa && indexerAtual is NyaaRssAdapter
            ? CriarIndexer(nova)
            : null;
        return (novoCover, novoMeta, novoIdx);
    }

    public static void AgendarDescarteSeguro(TimeSpan? atraso = null, params object?[] adaptadoresAntigos)
    {
        var descartaveis = adaptadoresAntigos.OfType<IDisposable>().Distinct().ToArray();
        if (descartaveis.Length == 0)
        {
            return;
        }

        var espera = atraso ?? AtrasoPadraoDescarte;
        _ = Task.Run(async () =>
        {
            try { await Task.Delay(espera).ConfigureAwait(false); }
            catch { }

            foreach (var item in descartaveis)
            {
                try { item.Dispose(); }
                catch { }
            }
        });
    }
}
