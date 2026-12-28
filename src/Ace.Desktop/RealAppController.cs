using Ace.Adapters.Integrations;
using Ace.Adapters.Persistence;
using Ace.Adapters.System;
using Ace.Desktop.Controllers;
using Ace.Desktop.Infra;
using Ace.Domain;
using Ace.Ports;
using Ace.Presentation;
using Ace.Services;

namespace Ace.Desktop;

/// <summary>Fachada coordenadora real (Composition Root) compondo subcontroladores e ciclo em segundo plano.</summary>
public sealed partial class RealAppController : IAppControllerPort, IDisposable
{
    private readonly EnvJsonConfigStore _configStore;
    private readonly AceFileLogger _fileLogger;
    private readonly SqliteRepository _repo;
    private readonly SeasonCacheStore _seasonCache;
    private readonly SynopsisCacheStore _synopsisCache;
    private readonly ISynopsisTranslatorPort _synopsisTranslator;
    private readonly GithubReleaseAdapter _github = new();
    private readonly DetectorFerramentas _detector;
    private readonly AceAdapterFactory _factory;
    private readonly QBittorrentProcessManager _qbProcessMgr;
    private readonly SemaphoreSlim _cicloLock = new(1, 1);
    private readonly AgendadorCiclos _agendador;
    private readonly CoordenadorCicloPipelineService _coordenador;
    private readonly GerenciadorQBittorrentService _qbService;
    private readonly CatalogoController _catalogoCtrl;
    private readonly EpisodiosController _episodiosCtrl;
    private readonly ConfiguracaoController _configCtrl;
    private readonly ArmazenamentoController _armazenamentoCtrl;
    private readonly AtualizacaoFerramentasController _atualizacaoCtrl;
    private readonly INotificationPort? _notification;
    private readonly HashSet<string> _episodiosNotificados = new(StringComparer.Ordinal);
    private readonly Lock _notificadosLock = new();
    private readonly List<string> _logs = [];
    private readonly Lock _logsLock = new();
    private ICoverCachePort _coverCache;
    private IMetadataPort _anilist;
    private IIndexerPort _nyaa;
    private DiagnosticoConexaoDownloader? _qbDiagCache;
    private bool _qbOnlineCache;
    private volatile bool _inicializacaoInicialConcluida;
    private bool _disposed;

    public event Action<string>? LogEmitido;
    public event Action<(int Buscados, int Processados)>? CicloConcluido;
    public event Action? EstadoAtualizado;

    public bool InicializacaoInicialConcluida => _inicializacaoInicialConcluida;

    public RealAppController(
        INotificationPort? notification = null,
        Action? solicitarEncerramentoApp = null,
        EnvJsonConfigStore? configStore = null)
    {
        _notification = notification;
        if (_notification is TrayNotificationAdapter tray) { tray.ConfigurarLog(RegistrarLog); }
        _configStore = configStore ?? new EnvJsonConfigStore();
        var cfg = _configStore.Carregar();
        _fileLogger = new AceFileLogger(cfg.LogDir, cfg.DevMode ? "DEBUG" : "INFO");
        _fileLogger.InstalarHooksExcecao();
        var projetoDir = _configStore.ObterDiretorioProjeto();
        _detector = new DetectorFerramentas(projetoDir);
        _factory = new AceAdapterFactory(_detector, projetoDir, RegistrarLog);
        _qbProcessMgr = new QBittorrentProcessManager(_detector);

        Directory.CreateDirectory(cfg.LibraryDir);
        if (!string.IsNullOrWhiteSpace(cfg.TempDownloadsDir)) { Directory.CreateDirectory(cfg.TempDownloadsDir); }

        _repo = new SqliteRepository(cfg.DbPath);
        _coverCache = _factory.CriarCoverCache(cfg);
        _seasonCache = new SeasonCacheStore(capasDir: cfg.CapasDir);
        _synopsisCache = new SynopsisCacheStore(cfg.CapasDir);
        _synopsisTranslator = _factory.CriarSynopsisTranslator(cfg);
        _anilist = _factory.CriarMetadata(cfg, _coverCache);
        _nyaa = _factory.CriarIndexer(cfg);
        var dlInicial = _factory.CriarDownloader(cfg);
        var ppInicial = _factory.CriarPostProcessor(cfg);
        var plInicial = _factory.CriarPlayer(cfg);
        var fs = new WindowsNtfsFileSystemAdapter();

        _qbService = new GerenciadorQBittorrentService(
            _qbProcessMgr, _configStore, RegistrarLog,
            recarregarDownloader: novaCfg => _configCtrl!.AplicarDownloaderRecarregado(novaCfg),
            obterDownloaderAtual: () => _configCtrl!.DownloaderAtivo);

        var pipeline = new PipelineEpisodiosService(
            _repo, _nyaa, dlInicial, ppInicial, fs, cfg.LibraryDir,
            tempDownloadsDir: cfg.TempDownloadsDir,
            assegurarDownloaderOnlineAsync: ct => _qbService.AssegurarDownloaderParaPipelineAsync(_configCtrl!.DownloaderAtivo, _configCtrl.ConfigAtual, ct),
            downloaderDireto: _factory.CriarDownloaderDireto());
        var playerMgr = new GerenciadorPlayerService(_repo, plInicial, fs, cfg.LibraryDir, ProcessarEvento, () => _configCtrl!.ConfigAtual.AutoDeleteWatchedVideo, dlInicial, cfg.TempDownloadsDir);
        var substituicaoPt = new SubstituicaoPtService(_repo, _nyaa, dlInicial, fs, cfg.LibraryDir, cfg.TempDownloadsDir, cicloLock: _cicloLock);
        var reconciliador = new ReconciliadorBatchLocalService(_repo, dlInicial, ppInicial, fs, cfg.LibraryDir, cfg.TempDownloadsDir, _cicloLock);
        _coordenador = new CoordenadorCicloPipelineService(_repo, pipeline, playerMgr, ProcessarEvento, cicloLock: _cicloLock, substituicaoPt: substituicaoPt);
        var catalogoSrv = new CatalogoWatchlistService(_repo, _anilist, fs, _seasonCache, dlInicial, cfg.LibraryDir, cfg.TempDownloadsDir, _cicloLock);
        var otimizador = new OtimizadorBibliotecaService(_repo, fs, cfg.LibraryDir, cfg.TempDownloadsDir);
        var storageStats = new StorageStatsService(_repo, dlInicial, fs, cfg.LibraryDir, cfg.TempDownloadsDir);
        var limpeza = new LimpezaOrfaosService(_repo, fs, cfg.LibraryDir, dlInicial, cfg.TempDownloadsDir);
        var migrador = new MigradorBibliotecaService(fs, _repo, dlInicial, cfg.TempDownloadsDir);
        var coordenadorBib = new CoordenadorBibliotecaService(otimizador, migrador, limpeza, storageStats, _cicloLock);
        var selecaoManual = new SelecaoManualReleaseService(_repo, _nyaa, dlInicial, fs, cfg.LibraryDir, cfg.TempDownloadsDir, _cicloLock);
        var tradutorSinopses = new TradutorSinopsesService(_synopsisTranslator, _synopsisCache);

        _agendador = new AgendadorCiclos(
            async ct =>
            {
                await AtualizarSaudeQbAsync(ct).ConfigureAwait(false);
                await _coordenador.ExecutarCicloSchedulerAsync(null, ct).ConfigureAwait(false);
            },
            ex => RegistrarLog($"[ERRO] Falha no ciclo automático: {ex.Message}"));

        var installer = new SidecarToolInstaller(_detector, _github, new WingetCliAdapter());
        var updater = new AceUpdaterAdapter(_detector, _github, installer, configProvider: () => _configCtrl!.ConfigAtual);
        var launcher = new WindowsSystemLauncher();

        _catalogoCtrl = new CatalogoController(_repo, _anilist, _configStore, catalogoSrv, tradutorSinopses, storageStats, RegistrarLog, NotificarAtualizacao, () => _configCtrl!.ConfigAtual.DevMode, reconciliador, () => _configCtrl!.DownloaderAtivo);
        _episodiosCtrl = new EpisodiosController(_coordenador, playerMgr, () => _configCtrl!.ConfigAtual.DevMode, AtualizarSaudeQbAsync, RegistrarLog, NotificarAtualizacao, selecaoManual, substituicaoPt, _repo, id => _armazenamentoCtrl!.AbrirPastaBiblioteca(id), v => _configCtrl!.AtualizarAutoDeleteWatched(v));
        _configCtrl = new ConfiguracaoController(
            _configStore, _factory, _repo, _agendador, _detector, pipeline, playerMgr, catalogoSrv, otimizador, dlInicial, ppInicial, plInicial, () => _qbOnlineCache, ObterLogsRecentes, RegistrarLog, NotificarAtualizacao, storageStats, tradutorSinopses, limpeza, _qbService, launcher, selecaoManual,
            (cfgAnt, novaCfg, novoDl, novoPp) => RecarregarExtrasIntegracoes(cfgAnt, novaCfg, novoDl, novoPp, reconciliador, substituicaoPt, catalogoSrv, pipeline, selecaoManual),
            migrador, () => _qbDiagCache, () => _fileLogger.NivelAtual, n => _fileLogger.DefinirNivel(n));
        _configCtrl.VincularDiagnosticoDev(new DiagnosticoDevController(_repo, _configStore, fs, catalogoSrv, tradutorSinopses, launcher, ObterStatusSistema, () => _configCtrl.ConfigAtual, RegistrarLog, NotificarAtualizacao, () => _fileLogger.NivelAtual, () => _ = _catalogoCtrl.SincronizarTemporadaAsync()));
        _armazenamentoCtrl = new ArmazenamentoController(_repo, otimizador, storageStats, playerMgr, launcher, () => _configCtrl.ConfigAtual.LibraryDir, RegistrarLog, NotificarAtualizacao, coordenadorBib, () => _configCtrl.ConfigAtual, novaCfg => _configCtrl.SalvarConfiguracao(novaCfg));
        _atualizacaoCtrl = new AtualizacaoFerramentasController(updater, installer, _detector, RegistrarLog, _ => _configCtrl.IniciarQbGerenciadoAsync(_), solicitarEncerramentoApp, () => _configCtrl.ConfigAtual, novaCfg => _configCtrl.SalvarConfiguracao(novaCfg), NotificarAtualizacao);

        RegistrarLog("[INFO] Controlador ACE inicializado.");
    }

    public void Iniciar()
    {
        var ferramentas = _atualizacaoCtrl.DetectarFerramentas();
        if (ferramentas.TotalProntas >= 4 || _configCtrl.ConfigAtual.OnboardingDispensado)
        {
            _agendador.Iniciar(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(5));
        }
        else
        {
            RegistrarLog($"[INFO] Agendador aguardando conclusão do assistente inicial ({ferramentas.TotalProntas}/4).");
        }
        _ = Task.Run(async () =>
        {
            try
            {
                if (_configCtrl.ConfigAtual.QbModo == ModoQBittorrent.Gerenciado)
                {
                    await _qbService.GarantirGerenciadoNoBootAsync(_configCtrl.DownloaderAtivo, _configCtrl.ConfigAtual).ConfigureAwait(false);
                }
                await AtualizarSaudeQbAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                RegistrarLog($"[ERRO] Falha na inicialização em segundo plano: {ex.Message}");
            }
            finally
            {
                _inicializacaoInicialConcluida = true;
                NotificarAtualizacao();
            }
        });
    }

    public void Dispose()
    {
        if (_disposed) { return; }
        _disposed = true;
        _qbService.EncerrarSeGerenciado(_configCtrl.ConfigAtual, _configCtrl.DownloaderAtivo as IDownloaderDiagnosticsPort);
        _qbProcessMgr.Dispose();
        _catalogoCtrl.Dispose();
        _episodiosCtrl.Dispose();
        _agendador.Dispose();
        _coordenador.Dispose();
        _cicloLock.Dispose();
        _github.Dispose();
        (_anilist as IDisposable)?.Dispose();
        (_nyaa as IDisposable)?.Dispose();
        (_synopsisTranslator as IDisposable)?.Dispose();
        (_configCtrl.DownloaderAtivo as IDisposable)?.Dispose();
        (_configCtrl.PlayerAtivo as IDisposable)?.Dispose();
        _repo.Dispose();
        _fileLogger.Dispose();
    }
}
