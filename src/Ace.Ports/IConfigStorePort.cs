using System.Text;
using Ace.Domain;

namespace Ace.Ports;

/// <summary>Value object imutável contendo as configurações ativas do sistema.</summary>
public sealed record ConfiguracaoSistema
{
    public string LibraryDir { get; init; } = string.Empty;
    public string DbPath { get; init; } = string.Empty;
    public string LogDir { get; init; } = string.Empty;
    public string CapasDir { get; init; } = string.Empty;
    public string TradutorExePath { get; init; } = string.Empty;
    public string? TradutorPythonPath { get; init; }
    public string MpchcExePath { get; init; } = string.Empty;
    public string QbUrl { get; init; } = "http://127.0.0.1:18080";
    public string QbUsername { get; init; } = "ace";
    public string QbPassword { get; init; } = string.Empty;
    public string QbCategory { get; init; } = "ace";
    public string AnilistApiUrl { get; init; } = "https://graphql.anilist.co";
    public string NyaaRssUrl { get; init; } = "https://nyaa.si/?page=rss&c=1_2&f=0";
    public string AnimeFireUrl { get; init; } = "https://api.animefire.one";
    public string? AnimescheduleApiKey { get; init; }
    public bool AutoDeleteWatchedVideo { get; init; }
    public bool DevMode { get; init; }
    public string TempDownloadsDir { get; init; } = string.Empty;
    public bool AutoTranslateSynopses { get; init; } = true;
    public IReadOnlyDictionary<string, string> Shortcuts { get; init; } =
        StructuralEquality.CongelarDicionario<string, string>(null, StringComparer.Ordinal);
    public ModoQBittorrent QbModo { get; init; } = ModoQBittorrent.Gerenciado;
    public string QbExePath { get; init; } = string.Empty;
    public string QbProfileDir { get; init; } = string.Empty;
    public bool QbEncerrarAoSair { get; init; } = true;
    public bool OnboardingDispensado { get; init; }
    public bool VerificarAtualizacoesAuto { get; init; } = true;
    public string VersaoAtualizacaoIgnorada { get; init; } = string.Empty;
    public string Tema { get; init; } = "slate";

    public bool Equals(ConfiguracaoSistema? other)
    {
        if (ReferenceEquals(this, other)) { return true; }
        if (other is null) { return false; }
        return string.Equals(LibraryDir, other.LibraryDir, StringComparison.Ordinal)
            && string.Equals(DbPath, other.DbPath, StringComparison.Ordinal)
            && string.Equals(LogDir, other.LogDir, StringComparison.Ordinal)
            && string.Equals(CapasDir, other.CapasDir, StringComparison.Ordinal)
            && string.Equals(TradutorExePath, other.TradutorExePath, StringComparison.Ordinal)
            && string.Equals(TradutorPythonPath, other.TradutorPythonPath, StringComparison.Ordinal)
            && string.Equals(MpchcExePath, other.MpchcExePath, StringComparison.Ordinal)
            && string.Equals(QbUrl, other.QbUrl, StringComparison.Ordinal)
            && string.Equals(QbUsername, other.QbUsername, StringComparison.Ordinal)
            && string.Equals(QbPassword, other.QbPassword, StringComparison.Ordinal)
            && string.Equals(QbCategory, other.QbCategory, StringComparison.Ordinal)
            && string.Equals(AnilistApiUrl, other.AnilistApiUrl, StringComparison.Ordinal)
            && string.Equals(NyaaRssUrl, other.NyaaRssUrl, StringComparison.Ordinal)
            && string.Equals(AnimescheduleApiKey, other.AnimescheduleApiKey, StringComparison.Ordinal)
            && AutoDeleteWatchedVideo == other.AutoDeleteWatchedVideo
            && DevMode == other.DevMode
            && string.Equals(TempDownloadsDir, other.TempDownloadsDir, StringComparison.Ordinal)
            && AutoTranslateSynopses == other.AutoTranslateSynopses
            && StructuralEquality.DicionariosIguais(Shortcuts, other.Shortcuts)
            && QbModo == other.QbModo
            && string.Equals(QbExePath, other.QbExePath, StringComparison.Ordinal)
            && string.Equals(QbProfileDir, other.QbProfileDir, StringComparison.Ordinal)
            && QbEncerrarAoSair == other.QbEncerrarAoSair
            && OnboardingDispensado == other.OnboardingDispensado
            && VerificarAtualizacoesAuto == other.VerificarAtualizacoesAuto
            && string.Equals(VersaoAtualizacaoIgnorada, other.VersaoAtualizacaoIgnorada, StringComparison.Ordinal)
            && string.Equals(Tema, other.Tema, StringComparison.Ordinal);
    }

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(LibraryDir);
        hc.Add(DbPath);
        hc.Add(LogDir);
        hc.Add(CapasDir);
        hc.Add(TradutorExePath);
        hc.Add(TradutorPythonPath);
        hc.Add(MpchcExePath);
        hc.Add(QbUrl);
        hc.Add(QbUsername);
        hc.Add(QbPassword);
        hc.Add(QbCategory);
        hc.Add(AnilistApiUrl);
        hc.Add(NyaaRssUrl);
        hc.Add(AnimescheduleApiKey);
        hc.Add(AutoDeleteWatchedVideo);
        hc.Add(DevMode);
        hc.Add(TempDownloadsDir);
        hc.Add(AutoTranslateSynopses);
        hc.Add(StructuralEquality.HashDicionario(Shortcuts, StringComparer.Ordinal));
        hc.Add(QbModo);
        hc.Add(QbExePath);
        hc.Add(QbProfileDir);
        hc.Add(QbEncerrarAoSair);
        hc.Add(OnboardingDispensado);
        hc.Add(VerificarAtualizacoesAuto);
        hc.Add(VersaoAtualizacaoIgnorada);
        hc.Add(Tema);
        return hc.ToHashCode();
    }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"LibraryDir = {LibraryDir}, ");
        builder.Append($"DbPath = {DbPath}, ");
        builder.Append($"QbUrl = {QbUrl}, ");
        builder.Append($"QbUsername = {QbUsername}, ");
        builder.Append($"QbPassword = {(string.IsNullOrEmpty(QbPassword) ? string.Empty : "***")}, ");
        builder.Append($"QbCategory = {QbCategory}, ");
        builder.Append($"AnimescheduleApiKey = {(string.IsNullOrEmpty(AnimescheduleApiKey) ? string.Empty : "***")}, ");
        builder.Append($"QbModo = {QbModo}, ");
        builder.Append($"DevMode = {DevMode}, ");
        builder.Append($"Tema = {Tema}");
        return true;
    }
}

/// <summary>Subcontrato ISP para leitura e persistência de preferências visuais e estado de UI.</summary>
public interface IUiPreferencesPort
{
    IReadOnlySet<int> ObterAnimesRecolhidos();
    void SalvarAnimesRecolhidos(IEnumerable<int> ids);
    void SalvarTema(string tema);
}

/// <summary>Contrato para leitura e persistência de configurações sem mutar variáveis do processo.</summary>
public interface IConfigStorePort : IUiPreferencesPort
{
    ConfiguracaoSistema Carregar();
    void Salvar(string caminhoEnv, ConfiguracaoSistema config);
    void Resetar();
    string ObterDiretorioProjeto();
    string ObterDiretorioExecucao();
    string ObterDbPath();
    string ObterCapasDir();
    string ObterLogDir();
}
