using System.Collections;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Ace.Domain;
using Ace.Ports;

namespace Ace.Adapters.Persistence;

/// <summary>Armazenamento desacoplado de .env e preferencias.json com fallback tolerante para chaves OMNIME_*.</summary>
public sealed class EnvJsonConfigStore : IConfigStorePort
{
    private static readonly int[] AtrasosRetryIoMs = [25, 75];
    private static readonly HashSet<string> TemasValidos = new(StringComparer.Ordinal)
    {
        "slate",
        "clean",
        "high_contrast",
        "dos",
        "escuro",
        "claro",
        "alto_contraste",
        "ms_dos",
    };

    private static readonly HashSet<string> ChavesPermitidasPreferencias = new(StringComparer.OrdinalIgnoreCase)
    {
        "ACE_LIBRARY_DIR",
        "ACE_TEMP_DOWNLOADS_DIR",
        "TRADUTOR_EXE_PATH",
        "TRADUTOR_PYTHON_PATH",
        "MPCHC_EXE_PATH",
        "QBITTORRENT_URL",
        "QBITTORRENT_USERNAME",
        "QBITTORRENT_CATEGORY",
        "QBITTORRENT_MODO",
        "QBITTORRENT_EXE_PATH",
        "QBITTORRENT_PROFILE_DIR",
        "QBITTORRENT_ENCERRAR_AO_SAIR",
        "ACE_AUTO_DELETE_WATCHED",
        "ACE_DEV_MODE",
        "ACE_TRANSLATE_SYNOPSES",
        "ACE_ONBOARDING_DISPENSADO",
        "ACE_VERIFICAR_ATUALIZACOES",
        "ACE_ATUALIZACAO_IGNORADA",
        "ACE_SHORTCUTS_JSON",
        "ACE_WATCHLIST_RECOLHIDOS",
        "ACE_TEMA",
        "tema",
        "OMNIME_LIBRARY_DIR",
        "OMNIME_TEMP_DOWNLOADS_DIR",
        "OMNIME_AUTO_DELETE_WATCHED",
        "OMNIME_DEV_MODE",
        "OMNIME_TRANSLATE_SYNOPSES",
        "OMNIME_ONBOARDING_DISPENSADO",
        "OMNIME_VERIFICAR_ATUALIZACOES",
        "OMNIME_ATUALIZACAO_IGNORADA",
        "OMNIME_SHORTCUTS_JSON",
        "OMNIME_WATCHLIST_RECOLHIDOS",
        "OMNIME_TEMA",
    };

    private static readonly HashSet<string> ChavesSensiveisProibidas = new(StringComparer.OrdinalIgnoreCase)
    {
        "QBITTORRENT_PASSWORD",
        "ANIMESCHEDULE_API_KEY",
    };

    private static readonly JsonSerializerOptions JsonPrettyOptions = new()
    {
        WriteIndented = true,
    };

    private readonly string _dirExecucao;
    private readonly string _dirProjeto;
    private readonly IReadOnlyDictionary<string, string>? _processEnvOverride;
    private readonly Dictionary<string, string> _overrides = new(StringComparer.Ordinal);
    private readonly Lock _sync = new();

    public EnvJsonConfigStore(
        string? diretorioExecucao = null,
        string? diretorioProjeto = null,
        IReadOnlyDictionary<string, string>? processEnvOverride = null)
    {
        var baseDir = diretorioExecucao ?? AcePaths.ObterDiretorioExecucao();
        _dirExecucao = baseDir;
        _dirProjeto = diretorioProjeto ?? baseDir;
        _processEnvOverride = processEnvOverride;
    }

    public string ObterDiretorioProjeto() => _dirProjeto;

    public string ObterDiretorioExecucao() => _dirExecucao;

    public void Resetar()
    {
        lock (_sync)
        {
            _overrides.Clear();
        }
    }

    public static Dictionary<string, string> LerArquivoEnv(string diretorioBase)
    {
        var dados = new Dictionary<string, string>(StringComparer.Ordinal);
        var caminhoEnv = Path.Combine(diretorioBase, ".env");
        if (!File.Exists(caminhoEnv))
        {
            return dados;
        }

        try
        {
            foreach (var linha in File.ReadLines(caminhoEnv))
            {
                var limpa = linha.Trim();
                if (string.IsNullOrEmpty(limpa) || limpa.StartsWith('#') || !limpa.Contains('='))
                {
                    continue;
                }
                var idx = linha.IndexOf('=');
                if (idx <= 0)
                {
                    continue;
                }
                var chave = linha[..idx].Trim();
                if (!EhChaveEnvSintaticamenteValida(chave) || dados.ContainsKey(chave))
                {
                    continue;
                }
                dados[chave] = ParseValorEnv(linha[(idx + 1)..]);
            }
        }
        catch
        {
            // Leitura tolerante a falhas de I/O em .env opcional.
        }
        return dados;
    }

    private Dictionary<string, string> MontarMapaEfetivo()
    {
        Dictionary<string, string> envDisco;
        Dictionary<string, string> prefsDisco;
        Dictionary<string, string> overridesCopia;

        lock (_sync)
        {
            envDisco = LerArquivoEnv(_dirProjeto);
            prefsDisco = CarregarPreferenciasComoMapa(_dirProjeto);
            overridesCopia = new Dictionary<string, string>(_overrides, StringComparer.Ordinal);
        }

        var mapa = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var kv in envDisco)
        {
            mapa[kv.Key] = kv.Value;
        }

        foreach (var kv in prefsDisco)
        {
            mapa[kv.Key] = kv.Value;
        }

        if (_processEnvOverride is not null)
        {
            foreach (var kv in _processEnvOverride)
            {
                mapa[kv.Key] = kv.Value;
            }
        }
        else
        {
            foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
            {
                if (entry.Key is string key && entry.Value is string val)
                {
                    mapa[key] = val;
                }
            }
        }

        foreach (var kv in overridesCopia)
        {
            mapa[kv.Key] = kv.Value;
        }

        // Fallback legado tolerante: mapeia chaves OMNIME_* para ACE_* quando ACE_* estiver ausente.
        foreach (var kv in mapa.ToArray())
        {
            if (kv.Key.StartsWith("OMNIME_", StringComparison.Ordinal) && !string.IsNullOrEmpty(kv.Value))
            {
                var chaveAce = $"ACE_{kv.Key["OMNIME_".Length..]}";
                if (!mapa.TryGetValue(chaveAce, out var atual) || string.IsNullOrEmpty(atual))
                {
                    mapa[chaveAce] = kv.Value;
                }
            }
        }

        return mapa;
    }

    public string ObterDbPath() => AcePaths.ObterDbPathPadrao(_dirProjeto, MontarMapaEfetivo());

    public string ObterCapasDir()
    {
        var pasta = AcePaths.ObterCapasDirPadrao(_dirProjeto);
        Directory.CreateDirectory(pasta);
        return pasta;
    }

    public string ObterLogDir() => AcePaths.ObterLogDirPadrao(_dirProjeto, MontarMapaEfetivo());

    public ConfiguracaoSistema Carregar()
    {
        var mapa = MontarMapaEfetivo();
        var qbProfileDir = AcePaths.ObterQBittorrentProfileDirPadrao(_dirProjeto, mapa);
        var qbModo = ResolverQbModo(mapa, qbProfileDir);
        var urlPadrao = qbModo == ModoQBittorrent.Gerenciado ? "http://127.0.0.1:18080" : "http://127.0.0.1:8080";
        var userPadrao = qbModo == ModoQBittorrent.Gerenciado ? "ace" : "admin";

        return new ConfiguracaoSistema
        {
            LibraryDir = AcePaths.ObterLibraryDirPadrao(_dirProjeto, mapa),
            DbPath = AcePaths.ObterDbPathPadrao(_dirProjeto, mapa),
            LogDir = AcePaths.ObterLogDirPadrao(_dirProjeto, mapa),
            CapasDir = ObterCapasDir(),
            TradutorExePath = ObterValor(mapa, "TRADUTOR_EXE_PATH"),
            TradutorPythonPath = NullSeVazio(ObterValor(mapa, "TRADUTOR_PYTHON_PATH")),
            MpchcExePath = ObterValor(mapa, "MPCHC_EXE_PATH"),
            QbUrl = NullSeVazio(ObterValor(mapa, "QBITTORRENT_URL")) ?? urlPadrao,
            QbUsername = NullSeVazio(ObterValor(mapa, "QBITTORRENT_USERNAME")) ?? userPadrao,
            QbPassword = ObterValorPreservandoEspacos(mapa, "QBITTORRENT_PASSWORD"),
            QbCategory = NullSeVazio(ObterValor(mapa, "QBITTORRENT_CATEGORY")) ?? "ace",
            AnilistApiUrl = NullSeVazio(ObterValor(mapa, "ANILIST_API_URL")) ?? "https://graphql.anilist.co",
            NyaaRssUrl = NullSeVazio(ObterValor(mapa, "NYAA_RSS_URL")) ?? "https://nyaa.si/?page=rss&c=1_2&f=0",
            AnimeFireUrl = NullSeVazio(ObterValor(mapa, "ANIMEFIRE_URL")) ?? "https://api.animefire.one",
            AnimescheduleApiKey = NullSeVazio(ObterValor(mapa, "ANIMESCHEDULE_API_KEY")),
            AutoDeleteWatchedVideo = ParseBool(ObterValor(mapa, "ACE_AUTO_DELETE_WATCHED", "false")),
            DevMode = ParseBool(ObterValor(mapa, "ACE_DEV_MODE", "false")),
            TempDownloadsDir = ObterValor(mapa, "ACE_TEMP_DOWNLOADS_DIR"),
            AutoTranslateSynopses = ParseBool(ObterValor(mapa, "ACE_TRANSLATE_SYNOPSES", "true")),
            Shortcuts = DesserializarAtalhos(ObterValor(mapa, "ACE_SHORTCUTS_JSON")),
            QbModo = qbModo,
            QbExePath = ObterValor(mapa, "QBITTORRENT_EXE_PATH"),
            QbProfileDir = qbProfileDir,
            QbEncerrarAoSair = ParseBool(ObterValor(mapa, "QBITTORRENT_ENCERRAR_AO_SAIR", "true")),
            OnboardingDispensado = ParseBool(ObterValor(mapa, "ACE_ONBOARDING_DISPENSADO", "false")),
            VerificarAtualizacoesAuto = ParseBool(ObterValor(mapa, "ACE_VERIFICAR_ATUALIZACOES", "true")),
            VersaoAtualizacaoIgnorada = ObterValor(mapa, "ACE_ATUALIZACAO_IGNORADA"),
            Tema = NullSeVazio(ObterValor(mapa, "ACE_TEMA")) ?? NullSeVazio(ObterValor(mapa, "tema")) ?? "slate",
        };
    }

    public void Salvar(string caminhoEnv, ConfiguracaoSistema config)
    {
        var atualizacoes = SerializarAtualizacoes(config);
        foreach (var kv in config.Shortcuts)
        {
            ValidarSemQuebraDeLinha($"Shortcuts[{kv.Key}]", kv.Key);
            ValidarSemQuebraDeLinha($"Shortcuts[{kv.Key}]", kv.Value);
        }
        var atalhosJson = JsonSerializer.Serialize(config.Shortcuts);

        var caminhoAbs = Path.GetFullPath(caminhoEnv);
        var pastaPai = Path.GetDirectoryName(caminhoAbs);

        lock (_sync)
        {
            var textoEnvExistente = LerTextoExistenteComRetry(caminhoAbs);
            var linhasExistentes = textoEnvExistente is null
                ? []
                : textoEnvExistente.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            if (linhasExistentes.Length > 0 && string.IsNullOrEmpty(linhasExistentes[^1]))
            {
                linhasExistentes = linhasExistentes[..^1];
            }

            var chavesGravadas = new HashSet<string>(StringComparer.Ordinal);
            var novasLinhas = new List<string>();

            foreach (var linha in linhasExistentes)
            {
                var bruta = linha.Trim();
                if (!string.IsNullOrEmpty(bruta) && !bruta.StartsWith('#') && linha.Contains('='))
                {
                    var chave = linha[..linha.IndexOf('=')].Trim();
                    if (atualizacoes.TryGetValue(chave, out var novoVal))
                    {
                        ValidarChaveEnv(chave);
                        novasLinhas.Add($"{chave}={FormatarValorEnv(chave, novoVal)}");
                        chavesGravadas.Add(chave);
                        continue;
                    }
                }
                novasLinhas.Add(linha);
            }

            foreach (var kv in atualizacoes)
            {
                if (!chavesGravadas.Contains(kv.Key))
                {
                    ValidarChaveEnv(kv.Key);
                    novasLinhas.Add($"{kv.Key}={FormatarValorEnv(kv.Key, kv.Value)}");
                }
            }

            EscreverAtomicoComRetry(caminhoAbs, string.Join('\n', novasLinhas) + '\n');

            var prefs = new Dictionary<string, string>(atualizacoes, StringComparer.Ordinal)
            {
                ["ACE_SHORTCUTS_JSON"] = atalhosJson,
            };
            SalvarPreferenciasMesclando(AcePaths.ObterCaminhoPreferencias(pastaPai ?? _dirProjeto), prefs);

            foreach (var kv in atualizacoes)
            {
                _overrides[kv.Key] = kv.Value;
            }
            _overrides["ACE_SHORTCUTS_JSON"] = atalhosJson;
        }
    }

    public IReadOnlySet<int> ObterAnimesRecolhidos()
    {
        var mapa = MontarMapaEfetivo();
        var bruto = ObterValor(mapa, "ACE_WATCHLIST_RECOLHIDOS");
        if (string.IsNullOrWhiteSpace(bruto))
        {
            return new HashSet<int>();
        }
        try
        {
            var lista = JsonSerializer.Deserialize<List<int>>(bruto);
            return lista is null ? new HashSet<int>() : [.. lista];
        }
        catch
        {
            return new HashSet<int>();
        }
    }

    public void SalvarAnimesRecolhidos(IEnumerable<int> ids)
    {
        var ordenados = ids.Distinct().Order().ToArray();
        var payload = JsonSerializer.Serialize(ordenados);
        lock (_sync)
        {
            SalvarPreferenciasMesclando(
                AcePaths.ObterCaminhoPreferencias(_dirProjeto),
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["ACE_WATCHLIST_RECOLHIDOS"] = payload,
                });
            _overrides["ACE_WATCHLIST_RECOLHIDOS"] = payload;
        }
    }

    public void SalvarTema(string tema)
    {
        if (!TemasValidos.Contains(tema))
        {
            return;
        }
        lock (_sync)
        {
            SalvarPreferenciasMesclando(
                AcePaths.ObterCaminhoPreferencias(_dirProjeto),
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["ACE_TEMA"] = tema,
                });
            _overrides["ACE_TEMA"] = tema;
        }
    }

    private static Dictionary<string, string> CarregarPreferenciasComoMapa(string diretorio)
    {
        var resultado = new Dictionary<string, string>(StringComparer.Ordinal);
        var caminho = AcePaths.ObterCaminhoPreferencias(diretorio);
        if (!File.Exists(caminho))
        {
            return resultado;
        }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(caminho));
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return resultado;
            }
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (ChavesSensiveisProibidas.Contains(prop.Name))
                {
                    continue;
                }
                resultado[prop.Name] = prop.Value.ValueKind switch
                {
                    JsonValueKind.String => prop.Value.GetString() ?? string.Empty,
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    JsonValueKind.Null => string.Empty,
                    _ => prop.Value.GetRawText(),
                };
            }
        }
        catch
        {
            // Ignora JSON inválido para manter inicialização resiliente.
        }
        return resultado;
    }

    private static void SalvarPreferenciasMesclando(string caminho, IReadOnlyDictionary<string, string> atualizacoes)
    {
        var caminhoAbs = Path.GetFullPath(caminho);
        var textoExistente = LerTextoExistenteComRetry(caminhoAbs);

        JsonObject raiz;
        if (textoExistente is null)
        {
            raiz = [];
        }
        else
        {
            try
            {
                var node = JsonNode.Parse(textoExistente);
                if (node is not JsonObject obj)
                {
                    throw new JsonException("A raiz de preferencias.json não é um objeto JSON.");
                }
                raiz = obj;
            }
            catch (JsonException)
            {
                File.Copy(caminhoAbs, $"{caminhoAbs}.corrompido.bak", overwrite: true);
                raiz = [];
            }
        }

        foreach (var kv in atualizacoes)
        {
            if (EhChavePermitidaPreferencias(kv.Key))
            {
                raiz[kv.Key] = kv.Value;
            }
        }
        foreach (var proibida in ChavesSensiveisProibidas)
        {
            raiz.Remove(proibida);
        }

        EscreverAtomicoComRetry(caminhoAbs, raiz.ToJsonString(JsonPrettyOptions));
    }

    private static string? LerTextoExistenteComRetry(string caminhoAbs)
    {
        for (var tentativa = 0; ; tentativa++)
        {
            try
            {
                return File.Exists(caminhoAbs) ? File.ReadAllText(caminhoAbs) : null;
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
            catch (IOException) when (tentativa < AtrasosRetryIoMs.Length)
            {
                Thread.Sleep(AtrasosRetryIoMs[tentativa]);
            }
        }
    }

    private static void EscreverAtomicoComRetry(string caminhoAbs, string conteudo)
    {
        var pasta = Path.GetDirectoryName(caminhoAbs);
        if (!string.IsNullOrEmpty(pasta))
        {
            Directory.CreateDirectory(pasta);
        }

        var tmp = $"{caminhoAbs}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(tmp, conteudo);
            for (var tentativa = 0; ; tentativa++)
            {
                try
                {
                    File.Move(tmp, caminhoAbs, overwrite: true);
                    return;
                }
                catch (IOException) when (tentativa < AtrasosRetryIoMs.Length)
                {
                    Thread.Sleep(AtrasosRetryIoMs[tentativa]);
                }
            }
        }
        finally
        {
            if (File.Exists(tmp))
            {
                try
                {
                    File.Delete(tmp);
                }
                catch
                {
                    // Ignora falha secundária ao remover arquivo temporário.
                }
            }
        }
    }

    private static Dictionary<string, string> SerializarAtualizacoes(ConfiguracaoSistema config) => new(StringComparer.Ordinal)
    {
        ["ACE_LIBRARY_DIR"] = ValidarENormalizarCampo("ACE_LIBRARY_DIR", config.LibraryDir),
        ["ACE_TEMP_DOWNLOADS_DIR"] = ValidarENormalizarCampo("ACE_TEMP_DOWNLOADS_DIR", config.TempDownloadsDir),
        ["TRADUTOR_EXE_PATH"] = ValidarENormalizarCampo("TRADUTOR_EXE_PATH", config.TradutorExePath),
        ["TRADUTOR_PYTHON_PATH"] = ValidarENormalizarCampo("TRADUTOR_PYTHON_PATH", config.TradutorPythonPath),
        ["MPCHC_EXE_PATH"] = ValidarENormalizarCampo("MPCHC_EXE_PATH", config.MpchcExePath),
        ["QBITTORRENT_URL"] = ValidarENormalizarCampo("QBITTORRENT_URL", config.QbUrl),
        ["QBITTORRENT_USERNAME"] = ValidarENormalizarCampo("QBITTORRENT_USERNAME", config.QbUsername),
        ["QBITTORRENT_PASSWORD"] = ValidarENormalizarCampo("QBITTORRENT_PASSWORD", config.QbPassword, trim: false),
        ["QBITTORRENT_CATEGORY"] = ValidarENormalizarCampo("QBITTORRENT_CATEGORY", config.QbCategory),
        ["QBITTORRENT_MODO"] = config.QbModo.ToWire(),
        ["ANIMESCHEDULE_API_KEY"] = ValidarENormalizarCampo("ANIMESCHEDULE_API_KEY", config.AnimescheduleApiKey),
        ["QBITTORRENT_EXE_PATH"] = ValidarENormalizarCampo("QBITTORRENT_EXE_PATH", config.QbExePath),
        ["QBITTORRENT_PROFILE_DIR"] = ValidarENormalizarCampo("QBITTORRENT_PROFILE_DIR", config.QbProfileDir),
        ["QBITTORRENT_ENCERRAR_AO_SAIR"] = config.QbEncerrarAoSair ? "true" : "false",
        ["ACE_AUTO_DELETE_WATCHED"] = config.AutoDeleteWatchedVideo ? "true" : "false",
        ["ACE_DEV_MODE"] = config.DevMode ? "true" : "false",
        ["ACE_TRANSLATE_SYNOPSES"] = config.AutoTranslateSynopses ? "true" : "false",
        ["ACE_ONBOARDING_DISPENSADO"] = config.OnboardingDispensado ? "true" : "false",
        ["ACE_VERIFICAR_ATUALIZACOES"] = config.VerificarAtualizacoesAuto ? "true" : "false",
        ["ACE_ATUALIZACAO_IGNORADA"] = ValidarENormalizarCampo("ACE_ATUALIZACAO_IGNORADA", config.VersaoAtualizacaoIgnorada),
        ["ACE_TEMA"] = ValidarENormalizarCampo("ACE_TEMA", config.Tema),
    };

    private static string ValidarENormalizarCampo(string chave, string? valor, bool trim = true)
    {
        ValidarChaveEnv(chave);
        var texto = valor ?? string.Empty;
        ValidarSemQuebraDeLinha(chave, texto);
        return trim ? texto.Trim() : texto;
    }

    private static bool EhChaveEnvSintaticamenteValida(string chave)
    {
        if (string.IsNullOrWhiteSpace(chave) || chave.Contains('\r') || chave.Contains('\n') || chave.Contains('='))
        {
            return false;
        }
        for (var i = 0; i < chave.Length; i++)
        {
            var ch = chave[i];
            var ok = i == 0 ? (char.IsAsciiLetter(ch) || ch == '_') : (char.IsAsciiLetterOrDigit(ch) || ch == '_');
            if (!ok)
            {
                return false;
            }
        }
        return true;
    }

    private static void ValidarChaveEnv(string chave)
    {
        if (!EhChaveEnvSintaticamenteValida(chave))
        {
            throw new ArgumentException($"Nome de chave .env inválido: '{chave}'.", nameof(chave));
        }
    }

    private static void ValidarSemQuebraDeLinha(string chave, string? valor)
    {
        if (valor is not null && (valor.Contains('\r') || valor.Contains('\n')))
        {
            throw new ArgumentException(
                $"O valor da chave '{chave}' não pode conter quebras de linha (CR/LF).",
                nameof(valor));
        }
    }

    private static ModoQBittorrent ResolverQbModo(IReadOnlyDictionary<string, string> mapa, string profileDir)
    {
        var modoExplicito = ObterValor(mapa, "QBITTORRENT_MODO").ToLowerInvariant();
        if (modoExplicito is "gerenciado" or "avancado")
        {
            return EnumWireExtensions.ParseModoQBittorrent(modoExplicito);
        }

        var temCfgManual = !string.IsNullOrWhiteSpace(ObterValor(mapa, "QBITTORRENT_URL"))
            || !string.IsNullOrWhiteSpace(ObterValor(mapa, "QBITTORRENT_PASSWORD"));
        var iniPath = Path.Combine(profileDir, "qBittorrent", "config", "qBittorrent.ini");
        if (temCfgManual && !File.Exists(iniPath))
        {
            return ModoQBittorrent.Avancado;
        }
        return ModoQBittorrent.Gerenciado;
    }

    private static IReadOnlyDictionary<string, string> DesserializarAtalhos(string bruto)
    {
        if (string.IsNullOrWhiteSpace(bruto))
        {
            return new Dictionary<string, string>();
        }
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(bruto)
                ?? new Dictionary<string, string>();
        }
        catch
        {
            return new Dictionary<string, string>();
        }
    }

    private static bool EhChavePermitidaPreferencias(string chave) =>
        !ChavesSensiveisProibidas.Contains(chave) && ChavesPermitidasPreferencias.Contains(chave);

    private static string FormatarValorEnv(string chave, string valor)
    {
        ValidarChaveEnv(chave);
        ValidarSemQuebraDeLinha(chave, valor);
        if (string.IsNullOrEmpty(valor))
        {
            return string.Empty;
        }
        var precisaAspas = char.IsWhiteSpace(valor[0])
            || char.IsWhiteSpace(valor[^1])
            || valor.Contains('#')
            || valor.Contains('"')
            || valor.Contains('\\')
            || valor.Contains('\'');
        if (!precisaAspas)
        {
            return valor;
        }
        var escapado = valor
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);
        return $"\"{escapado}\"";
    }

    private static string ParseValorEnv(string brutoAposIgual)
    {
        var trimmed = brutoAposIgual.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '"')
        {
            var sb = new StringBuilder(trimmed.Length);
            for (var i = 1; i < trimmed.Length; i++)
            {
                var ch = trimmed[i];
                if (ch == '\\' && i + 1 < trimmed.Length)
                {
                    var next = trimmed[i + 1];
                    if (next is '"' or '\\')
                    {
                        sb.Append(next);
                        i++;
                        continue;
                    }
                }
                if (ch == '"')
                {
                    return sb.ToString();
                }
                sb.Append(ch);
            }
            return sb.ToString();
        }

        if (trimmed.Length >= 2 && trimmed[0] == '\'' && trimmed[^1] == '\'')
        {
            return trimmed[1..^1];
        }

        return trimmed;
    }

    private static string ObterValor(IReadOnlyDictionary<string, string> mapa, string chave, string padrao = "") =>
        mapa.TryGetValue(chave, out var valor) ? valor.Trim() : padrao;

    private static string ObterValorPreservandoEspacos(IReadOnlyDictionary<string, string> mapa, string chave, string padrao = "") =>
        mapa.TryGetValue(chave, out var valor) ? valor : padrao;

    private static string? NullSeVazio(string valor) => string.IsNullOrWhiteSpace(valor) ? null : valor;

    private static bool ParseBool(string valor) =>
        valor.Trim().ToLowerInvariant() is "1" or "true" or "sim" or "yes";
}
