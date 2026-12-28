using Ace.Domain;
using Ace.Ports;

namespace Ace.Services;

/// <summary>Coordena transições de estado entre janela RSS, downloader e pós-processador de legendas.</summary>
public sealed partial class PipelineEpisodiosService
{
    private readonly IRepositoryPort _repo;
    private readonly IFileSystemPort _fs;
    private readonly ProcessadorLegendasService _processadorLegendas;
    private readonly RetradutorLegendasService _retradutor;
    private readonly AuditoriaBibliotecaService _auditoria;
    private readonly Func<CancellationToken, Task<bool>>? _assegurarDownloaderOnlineAsync;
    private readonly IDownloaderDiretoPort? _downloaderDireto;
    private IIndexerPort _indexer;
    private IDownloaderPort _downloader;
    private IPostProcessorPort _postProcessor;
    private string _libraryDir;
    private string? _tempDownloadsDir;

    public PipelineEpisodiosService(
        IRepositoryPort repo,
        IIndexerPort indexer,
        IDownloaderPort downloader,
        IPostProcessorPort postProcessor,
        IFileSystemPort fileSystem,
        string libraryDir,
        int maxBuscaRetries = 10,
        string? tempDownloadsDir = null,
        Func<CancellationToken, Task<bool>>? assegurarDownloaderOnlineAsync = null,
        IDownloaderDiretoPort? downloaderDireto = null)
    {
        if (string.IsNullOrWhiteSpace(libraryDir))
        {
            throw new ArgumentException("libraryDir é obrigatório para PipelineEpisodiosService.", nameof(libraryDir));
        }

        _repo = repo;
        _indexer = indexer;
        _downloader = downloader;
        _postProcessor = postProcessor;
        _fs = fileSystem;
        _libraryDir = libraryDir.Trim();
        _tempDownloadsDir = tempDownloadsDir;
        _assegurarDownloaderOnlineAsync = assegurarDownloaderOnlineAsync;
        _downloaderDireto = downloaderDireto;

        _processadorLegendas = new ProcessadorLegendasService(
            _repo, _postProcessor, _fs, _libraryDir, PoliticaBackoffBusca.MaximoTentativasTraducao);
        _retradutor = new RetradutorLegendasService(
            _repo,
            _downloader,
            _fs,
            _libraryDir,
            (ep, raw, skip, pres, ct) => _processadorLegendas.ExecutarAsync(ep, raw, skip, pres, ct),
            (ep, msg) => _processadorLegendas.MarcarErroFatal(ep, msg),
            _tempDownloadsDir);
        _auditoria = new AuditoriaBibliotecaService(_repo, _downloader, _fs, _libraryDir);
    }

    public void DefinirLibraryDir(string novoDir)
    {
        if (string.IsNullOrWhiteSpace(novoDir))
        {
            throw new ArgumentException("libraryDir não pode ser vazio.", nameof(novoDir));
        }
        _libraryDir = novoDir.Trim();
        _processadorLegendas.DefinirLibraryDir(_libraryDir);
        _retradutor.DefinirLibraryDir(_libraryDir);
        _auditoria.DefinirLibraryDir(_libraryDir);
    }

    public void DefinirTempDownloadsDir(string? novoDir)
    {
        _tempDownloadsDir = novoDir;
        _retradutor.DefinirTempDownloadsDir(novoDir);
    }

    public void DefinirDownloader(IDownloaderPort downloader)
    {
        _downloader = downloader;
        _retradutor.DefinirDownloader(downloader);
        _auditoria.DefinirDownloader(downloader);
    }

    public void DefinirPostProcessor(IPostProcessorPort postProcessor)
    {
        _postProcessor = postProcessor;
        _processadorLegendas.DefinirPostProcessor(postProcessor);
    }

    public void DefinirIndexer(IIndexerPort indexer) => _indexer = indexer;

    public TrackedEpisode ResetarErroEpisodio(TrackedEpisode ep, DateTimeOffset? agoraUtc = null)
    {
        var refUtc = (agoraUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var processedRestaurado = ep.ProcessedFilePath;
        if (ep.Status == EpisodeStatus.TraduzindoLegenda)
        {
            var obra = _repo.ObterObra(ep.AnilistId);
            var restaurado = RetradutorLegendasService.RestaurarBackupLegendaErradaSeExistir(
                ep, obra?.CanonicalTitle, _libraryDir, _fs);
            if (!string.IsNullOrWhiteSpace(restaurado))
            {
                processedRestaurado = restaurado;
            }
        }

        var novoStatus = ep.Status is EpisodeStatus.AguardandoExibicao
            or EpisodeStatus.NaJanelaDeBusca
            or EpisodeStatus.AtrasadoOuErro
            or EpisodeStatus.TraduzindoLegenda
            ? (Formatadores.EpisodioLiberadoParaBusca(ep.AiringAtUtc, refUtc)
                ? EpisodeStatus.NaJanelaDeBusca
                : EpisodeStatus.AguardandoExibicao)
            : ep.Status;

        var resetado = ep with
        {
            Status = novoStatus,
            ProcessedFilePath = processedRestaurado,
            RetryCount = 0,
            LastAttemptAtUtc = null,
            ErrorMessage = null,
        };
        _repo.SalvarEpisodio(resetado);
        return resetado;
    }

    public List<TrackedEpisode> PromoverEpisodiosExibidos(DateTimeOffset? agoraUtc = null)
    {
        var refUtc = (agoraUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var promovidos = new List<TrackedEpisode>();
        var aguardando = _repo.ListarEpisodios(status: EpisodeStatus.AguardandoExibicao)
            .OrderBy(e => e.AnilistId)
            .ThenBy(e => e.EpisodeNumber)
            .ToList();

        var estadoOnDemand = new Dictionary<int, (bool EhOd, int Ativos, int Janela)>();
        foreach (var ep in aguardando)
        {
            if (!Formatadores.EpisodioLiberadoParaBusca(ep.AiringAtUtc, refUtc))
            {
                continue;
            }

            var aid = ep.AnilistId;
            if (!estadoOnDemand.TryGetValue(aid, out var stOd))
            {
                var obra = _repo.ObterObra(aid);
                var profile = obra?.Profile;
                if (profile is not null && GerenciadorOnDemandService.EhModoOnDemand(profile))
                {
                    var ativos = GerenciadorOnDemandService.ContarAtivos(_repo.ListarEpisodios(aid));
                    var janela = Math.Max(1, profile.OnDemandJanela);
                    stOd = (true, ativos, janela);
                }
                else
                {
                    stOd = (false, 0, 0);
                }
                estadoOnDemand[aid] = stOd;
            }

            if (stOd.EhOd)
            {
                if (stOd.Ativos >= stOd.Janela)
                {
                    continue;
                }
                estadoOnDemand[aid] = (true, stOd.Ativos + 1, stOd.Janela);
            }

            var atualizado = ep.ComStatus(EpisodeStatus.NaJanelaDeBusca, errorMessage: null);
            _repo.SalvarEpisodio(atualizado);
            promovidos.Add(atualizado);
        }
        return promovidos;
    }

    public Task<TrackedEpisode> ForcarTraducaoEpisodioAsync(TrackedEpisode ep, CancellationToken ct = default) =>
        _retradutor.ForcarTraducaoEpisodioAsync(ep, ct);

    private TrackedEpisode RebaixarParaAguardando(TrackedEpisode ep)
    {
        if (ep.Status != EpisodeStatus.AguardandoExibicao
            || ep.RetryCount != 0
            || ep.ErrorMessage is not null
            || ep.LastAttemptAtUtc is not null)
        {
            var rebaixado = ep with
            {
                Status = EpisodeStatus.AguardandoExibicao,
                RetryCount = 0,
                LastAttemptAtUtc = null,
                ErrorMessage = null,
            };
            _repo.SalvarEpisodio(rebaixado);
            return rebaixado;
        }
        return ep;
    }

    private TrackedEpisode MarcarAguardandoDownloader(TrackedEpisode ep)
    {
        const string msg = "Aguardando qBittorrent ficar online para iniciar o download.";
        if (ep.Status != EpisodeStatus.NaJanelaDeBusca || ep.ErrorMessage != msg)
        {
            var atualizado = ep with
            {
                Status = EpisodeStatus.NaJanelaDeBusca,
                ErrorMessage = msg,
            };
            _repo.SalvarEpisodio(atualizado);
            return atualizado;
        }
        return ep;
    }

    private async Task<bool> DownloaderDisponivelAsync(CancellationToken ct)
    {
        try
        {
            if (await _downloader.EstaOnlineAsync(ct).ConfigureAwait(false))
            {
                return true;
            }
        }
        catch
        {
            // Tenta callback de auto-start abaixo caso configurado.
        }

        if (_assegurarDownloaderOnlineAsync is not null)
        {
            try
            {
                return await _assegurarDownloaderOnlineAsync(ct).ConfigureAwait(false);
            }
            catch
            {
                return false;
            }
        }
        return false;
    }
}
