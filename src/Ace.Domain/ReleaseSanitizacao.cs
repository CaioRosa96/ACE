using System.Globalization;
using System.Text.RegularExpressions;

namespace Ace.Domain;

/// <summary>Padrões e funções puras de sanitização técnica, batches, temporadas e idiomas de releases.</summary>
public static partial class ReleaseSanitizacao
{
    private const int RegexTimeoutMs = 1000;

    private static readonly Dictionary<string, int> MapaRomanos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ii"] = 2,
        ["iii"] = 3,
        ["iv"] = 4,
        ["v"] = 5,
        ["vi"] = 6,
        ["vii"] = 7,
        ["viii"] = 8,
        ["ix"] = 9,
    };

    private static readonly Dictionary<string, int> MapaRomanosParte = new(StringComparer.OrdinalIgnoreCase)
    {
        ["i"] = 1,
        ["ii"] = 2,
        ["iii"] = 3,
        ["iv"] = 4,
        ["v"] = 5,
    };

    public static Regex RePtSub => RePtSubRegex();
    public static Regex ReMultiSub => ReMultiSubRegex();
    public static Regex ReDualAudio => ReDualAudioRegex();
    public static Regex ReEnglishDub => ReEnglishDubRegex();
    public static Regex ReEnglishSub => ReEnglishSubRegex();

    [GeneratedRegex(@"^\[([a-zA-Z0-9_\-\.\s]+)\]", RegexOptions.CultureInvariant, RegexTimeoutMs)]
    private static partial Regex ReGrupoInicialRegex();

    [GeneratedRegex(@"\[[0-9A-Fa-f]{8}\]", RegexOptions.CultureInvariant, RegexTimeoutMs)]
    private static partial Regex ReCrcColchetesRegex();

    [GeneratedRegex(
        @"\b(?:ddp|dd\+?|eac3|e-ac-3|ac3|aac|flac|opus|lpcm|pcm|dts(?:-hd)?|truehd|mp3)[-\s._]*\d+(?:\.\d+)?(?:\s*ch)?\b|\b(?:2\.0|2\.1|5\.1|7\.1)[-\s._]+(?:ddp|dd\+?|eac3|e-ac-3|ac3|aac|flac|opus|lpcm|pcm|dts(?:-hd)?|truehd|mp3)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReAudioCanaisRegex();

    [GeneratedRegex(
        @"\b\d+(?:\.\d+)?\s*ch(?:annels?)?\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReCanaisSoltosRegex();

    [GeneratedRegex(
        @"\b(?:2\.0|2\.1|5\.1|7\.1)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReCanaisEmTagRegex();

    [GeneratedRegex(
        @"\b(?:h\.?264|h\.?265|x264|x265|hevc|avc|av1|vp9|mpeg-?[24]|vc-?1)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReVideoCodecsRegex();

    [GeneratedRegex(
        @"\b(?:8|10|12)[-\s]*bits?\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReBitsCorRegex();

    [GeneratedRegex(
        @"\b(?:\d{3,4}x\d{3,4}|2160p|1440p|1080[pi]|720p|576p|480p|360p|4k|\d+(?:\.\d+)?\s*fps)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReResolucoesFpsRegex();

    [GeneratedRegex(
        @"(?:\(\s*(?:19[6-9]\d|20[0-3]\d)\s*\)|\[\s*(?:19[6-9]\d|20[0-3]\d)\s*\]|\b(?:19[6-9]\d|20[0-3]\d)\b)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReAnosRegex();

    [GeneratedRegex(
        @"\b(?:S0?(\d{1,2})\s*(?:[-~]|to)\s*S?0?(\d{1,2})(?!\d)|Seasons?\s*0?(\d{1,2})\s*(?:[-~]|to)\s*0?(\d{1,2}))\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReMultiTemporadaRegex();

    [GeneratedRegex(
        @"\bS0?(\d{1,2})\s*E0*(\d+(?:\.\d+)?)\s*(?:[-~]|to)\s*(?:S0?\d{1,2}\s*)?E?0*(\d+(?:\.\d+)?)(?:v\d+)?\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReBatchSeRangeRegex();

    [GeneratedRegex(
        @"\s+[-–—]\s+(?:ep(?:isode)?s?\.?\s*|e(?=0*\d))?0*(\d{1,4}(?:\.\d+)?)\s*(?:[-~]|to)\s*(?:e(?=0*\d))?0*(\d{1,4}(?:\.\d+)?)(?:v\d+)?(?=\s|$|[\)\]\._\-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReBatchEpRangeSeparadorRegex();

    [GeneratedRegex(
        @"\(\s*(?:ep(?:isode)?s?\.?\s*|e(?=0*\d))?0*(\d{1,4}(?:\.\d+)?)\s*(?:[-~]|to)\s*(?:e(?=0*\d))?0*(\d{1,4}(?:\.\d+)?)(?:v\d+)?\s*\)|\[\s*(?:ep(?:isode)?s?\.?\s*|e(?=0*\d))?0*(\d{1,4}(?:\.\d+)?)\s*(?:[-~]|to)\s*(?:e(?=0*\d))?0*(\d{1,4}(?:\.\d+)?)(?:v\d+)?\s*\]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReBatchEpRangeDelimitadoRegex();

    [GeneratedRegex(
        @"\b(?:ep(?:isode)?s?\.?\s+|e(?=0*\d))0*(\d{1,4}(?:\.\d+)?)\s*(?:[-~]|to)\s*(?:e(?=0*\d))?0*(\d{1,4}(?:\.\d+)?)(?:v\d+)?(?=\s|$|[\)\]\._\-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReBatchEpRangePrefixoRegex();

    [GeneratedRegex(
        @"(?:^|[\s_])0*(\d{1,4}(?:\.\d+)?)[-~]0*(\d{1,4}(?:\.\d+)?)(?:v\d+)?(?=\s|$|[\)\]\._])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReBatchRangeColadoRegex();

    [GeneratedRegex(
        @"(?:\[\s*batch\s*\]|\(\s*batch\s*\)|\b(?:batch|complete|completa|full\s+season|temporada\s+completa)\b)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReBatchPalavraRegex();

    public static Regex ReDubladoPt => ReDubladoPtRegex();

    [GeneratedRegex(
        @"(?:\b(?:dublado|dub)\b.*\b(?:pt[-_\s]?br|portugu[eê]s)\b|\b(?:pt[-_\s]?br|portugu[eê]s)\b.*\b(?:dublado|dub)\b|\[\s*(?:dublado|dub)\s*(?:pt[-_\s]?br)?\s*\]|\(\s*(?:dublado|dub)\s*(?:pt[-_\s]?br)?\s*\))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReDubladoPtRegex();

    /// <summary>Grupos de fansub PT-BR que publicam dublados (ordem de importância na Nyaa).</summary>
    public static readonly IReadOnlyList<string> GruposDublagemPt =
        ["SoulBR", "LegendasBR", "AniDub", "JudasBR", "AnimePlanetBR"];

    /// <summary>Detecta dublagem PT-BR: marca [Dublado]/PT-BR Dub ou grupo de dublagem conhecido.</summary>
    public static bool EhDubladoPt(string rawTitle)
    {
        if (string.IsNullOrWhiteSpace(rawTitle))
        {
            return false;
        }
        if (ReDubladoPt.IsMatch(rawTitle))
        {
            return true;
        }
        var grupo = ExtrairGrupoInicial(rawTitle);
        return grupo is not null && GruposDublagemPt.Contains(grupo, StringComparer.OrdinalIgnoreCase);
    }

    [GeneratedRegex(
        @"(?:\bS0?(\d{1,2})(?:E\d|\b)|\bSeason\s*0?(\d{1,2})\b|\b(\d{1,2})(?:st|nd|rd|th)\s+Season\b|\bTemporada\s*0?(\d{1,2})\b)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReTemporadaExplicitaRegex();

    [GeneratedRegex(
        @"(?:\bS0?(\d{1,2})\b(?!\s*E\d)|\bSeason\s*0?(\d{1,2})\b|\b(\d{1,2})(?:st|nd|rd|th)\s+Season\b|\bTemporada\s*0?(\d{1,2})\b)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReTemporadaSemEpRegex();

    [GeneratedRegex(
        @"\b(?:(?:Part|Cour)\s*0?(\d{1,2})|(?:Part|Cour)\s*(II|III|IV|V|I)|(\d{1,2})(?:st|nd|rd|th)\s+(?:Part|Cour))\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReParteExplicitaRegex();

    [GeneratedRegex(
        @"\b(?:The\s+)?Final\s+Season\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReFinalSeasonRegex();

    [GeneratedRegex(
        @"\b(ii|iii|iv|v|vi|vii|viii|ix)(?=\s*(?:$|:|-|\(|\[))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReSufixoRomanoRegex();

    [GeneratedRegex(
        @"(?:\b(?:pt[-_\s]?br|por[-_\s]?br|portugu[eê]s|legendado|leg[-_\s]?pt|sub[-_\s]?pt)\b|\[pt(?:[-_]br)?\]|\(pt(?:[-_]br)?\))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex RePtSubRegex();

    [GeneratedRegex(
        @"\b(?:multi[-\s_]*subs?|msubs?|multiple\s+subtitles?)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReMultiSubRegex();

    [GeneratedRegex(
        @"\b(?:dual[-\s_]*audio|multi[-\s_]*audio|dual)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReDualAudioRegex();

    [GeneratedRegex(
        @"(?:\b(?:english\s+dub|eng\s+dub|en\s+dub|dubbed)\b|\[\s*(?:english\s+)?dub\s*\]|\(\s*(?:english\s+)?dub\s*\))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReEnglishDubRegex();

    [GeneratedRegex(
        @"(?:\b(?:english[-\s_]*subs?|eng[-\s_]*subs?|en[-\s_]*subs?)\b|\[\s*eng(?:lish)?\s*subs?\s*\])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReEnglishSubRegex();

    [GeneratedRegex(
        @"\b(?:web-?dl|webrip|bluray|bdrip|crunchyroll|cr|bilibili|b-global|amzn|nf|hidive|dual[-\s_]*audio|multi[-\s_]*subs?|english[-\s_]*subs?|english\s+dub|complete|completa|batch)\b.*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReCaudaTagsRegex();

    [GeneratedRegex(@"\[[^\[\]]*\]|\([^\(\)]*\)", RegexOptions.CultureInvariant, RegexTimeoutMs)]
    private static partial Regex ReColchetesOuParentesesRegex();

    [GeneratedRegex(@"\bS\d+\s*E\d+(?:\.\d+)?(?:v\d+)?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeoutMs)]
    private static partial Regex ReSeasonEpTagRegex();

    [GeneratedRegex(
        @"\s+[-–—]\s+(?:ep(?:isode)?\.?\s*|e(?=0*\d))?0*\d+(?:\.\d+)?(?:v\d+)?(?=\s|$|[\(\[\._\-]|\.(?:mkv|mp4|avi|m4v)$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReSeparadorEpisodioRegex();

    [GeneratedRegex(
        @"\b(?:ep(?:isode)?\.?\s+|e(?=0*\d))0*\d+(?:\.\d+)?(?:v\d+)?(?=\s|$|[\(\[\._\-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex RePrefixoEpisodioSimplesRegex();

    [GeneratedRegex(
        @"(?:[\s_]+)\d+(?:\.\d+)?(?:v\d+)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReNumeroEpisodioFinalRegex();

    [GeneratedRegex(@"\.(?:mkv|mp4|avi|m4v)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeoutMs)]
    private static partial Regex ReExtensaoVideoRegex();

    [GeneratedRegex(@"\s*\|\s*|\s+/\s+", RegexOptions.CultureInvariant, RegexTimeoutMs)]
    private static partial Regex ReSeparadorAliasBilingueRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, RegexTimeoutMs)]
    private static partial Regex ReEspacosMultiplosRegex();

    public static string? ExtrairGrupoInicial(string rawTitle)
    {
        var match = ReGrupoInicialRegex().Match((rawTitle ?? string.Empty).Trim());
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    public static string RemoverGrupoInicial(string texto) =>
        ReGrupoInicialRegex().Replace(texto ?? string.Empty, string.Empty).Trim();

    /// <summary>Remove todas as tags entre colchetes e parênteses sem backtracking quadrático.</summary>
    public static string RemoverTagsColchetesEParenteses(string? texto) =>
        ReColchetesOuParentesesRegex().Replace(texto ?? string.Empty, " ");

    /// <summary>Retorna a porção principal do título antes do separador de alias '|'.</summary>
    public static string ObterCabecalhoAntesPipe(string? rawTitle)
    {
        if (string.IsNullOrEmpty(rawTitle))
        {
            return string.Empty;
        }
        var idx = rawTitle.IndexOf('|');
        return (idx >= 0 ? rawTitle[..idx] : rawTitle).Trim();
    }

    /// <summary>Remove codecs, canais de áudio, resoluções, bits e anos preservando versões no título (ex.: Evangelion 2.0).</summary>
    public static string RemoverTokensTecnicos(string texto)
    {
        var limpo = ReCrcColchetesRegex().Replace(texto ?? string.Empty, " ");
        limpo = ReAudioCanaisRegex().Replace(limpo, " ");
        limpo = ReCanaisSoltosRegex().Replace(limpo, " ");
        limpo = ReColchetesOuParentesesRegex().Replace(
            limpo,
            m => ReCanaisEmTagRegex().Replace(m.Value, " "));
        limpo = ReVideoCodecsRegex().Replace(limpo, " ");
        limpo = ReBitsCorRegex().Replace(limpo, " ");
        limpo = ReResolucoesFpsRegex().Replace(limpo, " ");
        limpo = ReAnosRegex().Replace(limpo, " ");
        return ReEspacosMultiplosRegex().Replace(limpo, " ").Trim();
    }

    /// <summary>Extrai todas as temporadas explicitamente declaradas no release (ex.: S02 -> [2], S01-S02 -> [1, 2]).</summary>
    public static IReadOnlyList<int> ExtrairTemporadasRelease(string? rawTitle)
    {
        var cabecalho = ObterCabecalhoAntesPipe(rawTitle);
        var mMulti = ReMultiTemporadaRegex().Match(cabecalho);
        if (mMulti.Success)
        {
            var iniStr = mMulti.Groups[1].Success ? mMulti.Groups[1].Value : mMulti.Groups[3].Value;
            var fimStr = mMulti.Groups[2].Success ? mMulti.Groups[2].Value : mMulti.Groups[4].Value;
            var ini = int.Parse(iniStr, CultureInfo.InvariantCulture);
            var fim = int.Parse(fimStr, CultureInfo.InvariantCulture);
            if (ini >= 1 && ini <= fim && fim <= 30)
            {
                return Enumerable.Range(ini, fim - ini + 1).ToArray();
            }
        }

        var encontradas = new List<int>();
        foreach (Match m in ReTemporadaExplicitaRegex().Matches(cabecalho))
        {
            var val = ObterPrimeiroGrupoInt(m);
            if (val.HasValue && !encontradas.Contains(val.Value))
            {
                encontradas.Add(val.Value);
            }
        }
        return encontradas;
    }

    /// <summary>Extrai o número de parte ou cour (ex.: Part 2, Cour 2, 2nd Cour -> 2).</summary>
    public static int? ExtrairParteDeTexto(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return null;
        }
        var m = ReParteExplicitaRegex().Match(texto);
        if (!m.Success)
        {
            return null;
        }
        if (m.Groups[1].Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var num1))
        {
            return num1;
        }
        if (m.Groups[2].Success && MapaRomanosParte.TryGetValue(m.Groups[2].Value, out var numRom))
        {
            return numRom;
        }
        if (m.Groups[3].Success && int.TryParse(m.Groups[3].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var num3))
        {
            return num3;
        }
        return null;
    }

    /// <summary>Indica se o texto menciona explicitamente Final Season.</summary>
    public static bool PossuiFinalSeason(string? texto) =>
        !string.IsNullOrWhiteSpace(texto) && ReFinalSeasonRegex().IsMatch(texto);

    /// <summary>Extrai o número da temporada e o título-base de um nome/alias de obra (suporta Season X e II..IX).</summary>
    public static (int? NumeroTemporada, string TituloBase) ExtrairTemporadaDeTituloObra(string? titulo)
    {
        var texto = (titulo ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(texto))
        {
            return (null, string.Empty);
        }

        var mExp = ReTemporadaExplicitaRegex().Match(texto);
        if (mExp.Success)
        {
            var num = ObterPrimeiroGrupoInt(mExp);
            var baseStr = ReTemporadaExplicitaRegex().Replace(texto, " ").Trim(' ', '-', '_', ':');
            return (num, ReEspacosMultiplosRegex().Replace(baseStr, " ").Trim());
        }

        var mRom = ReSufixoRomanoRegex().Match(texto);
        if (mRom.Success && MapaRomanos.TryGetValue(mRom.Groups[1].Value, out var numRom))
        {
            var baseStr = texto[..mRom.Index].Trim(' ', '-', '_', ':');
            if (!string.IsNullOrEmpty(baseStr))
            {
                return (numRom, baseStr);
            }
        }

        return (null, texto);
    }

    /// <summary>Remove marcadores explícitos de temporada, Part/Cour, Final Season e sufixo romano II..IX.</summary>
    public static string RemoverMarcadoresTemporadaEParte(string? titulo)
    {
        var texto = (titulo ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(texto))
        {
            return string.Empty;
        }

        var limpo = ReMultiTemporadaRegex().Replace(texto, " ");
        limpo = ReTemporadaExplicitaRegex().Replace(limpo, " ");
        limpo = ReParteExplicitaRegex().Replace(limpo, " ");
        limpo = ReFinalSeasonRegex().Replace(limpo, " ");
        limpo = ReEspacosMultiplosRegex().Replace(limpo, " ").Trim(' ', '-', '_', ':');

        var mRom = ReSufixoRomanoRegex().Match(limpo);
        if (mRom.Success && MapaRomanos.ContainsKey(mRom.Groups[1].Value))
        {
            var antesRom = limpo[..mRom.Index].Trim(' ', '-', '_', ':');
            if (!string.IsNullOrEmpty(antesRom))
            {
                limpo = antesRom;
            }
        }
        return ReEspacosMultiplosRegex().Replace(limpo, " ").Trim(' ', '-', '_', ':');
    }

    /// <summary>Determina o número da temporada da obra acompanhada a partir do título canônico e aliases.</summary>
    public static int? ExtrairTemporadaObra(string canonicalTitle, IReadOnlyList<string>? aliases = null)
    {
        IEnumerable<string> candidatos = aliases is null ? [canonicalTitle] : new[] { canonicalTitle }.Concat(aliases);
        foreach (var bruto in candidatos)
        {
            var (num, _) = ExtrairTemporadaDeTituloObra(bruto);
            if (num.HasValue)
            {
                return num.Value;
            }
        }
        return null;
    }

    /// <summary>Determina a parte/cour da obra a partir do título canônico e aliases.</summary>
    public static int? ExtrairParteObra(string canonicalTitle, IReadOnlyList<string>? aliases = null)
    {
        IEnumerable<string> candidatos = aliases is null ? [canonicalTitle] : new[] { canonicalTitle }.Concat(aliases);
        foreach (var bruto in candidatos)
        {
            var parte = ExtrairParteDeTexto(bruto);
            if (parte.HasValue)
            {
                return parte.Value;
            }
        }
        return null;
    }

    /// <summary>Indica se o título canônico ou qualquer alias identifica a obra como Final Season.</summary>
    public static bool ObraEhFinalSeason(string canonicalTitle, IReadOnlyList<string>? aliases = null)
    {
        IEnumerable<string> candidatos = aliases is null ? [canonicalTitle] : new[] { canonicalTitle }.Concat(aliases);
        return candidatos.Any(PossuiFinalSeason);
    }

    public static (bool HasPtSub, bool HasMultiSub, bool HasDualAudio, bool IsEnglishSubOnly, bool IsEnglishDubOnly)
        ExtrairFlagsIdioma(string rawTitle)
    {
        var texto = rawTitle ?? string.Empty;
        var temPt = RePtSubRegex().IsMatch(texto);
        var temMulti = ReMultiSubRegex().IsMatch(texto);
        var temDual = ReDualAudioRegex().IsMatch(texto);
        var temEngSub = ReEnglishSubRegex().IsMatch(texto);
        var temEngDub = ReEnglishDubRegex().IsMatch(texto);

        var engSubOnly = temEngSub && !temMulti && !temPt;
        var engDubOnly = temEngDub && !temDual && !temMulti && !temPt;
        return (temPt, temMulti, temDual, engSubOnly, engDubOnly);
    }

    /// <summary>Detecta se o release é um batch e extrai (IsBatch, EpStart, EpEnd, SeasonNumber).</summary>
    public static (bool IsBatch, double? EpStart, double? EpEnd, int? SeasonNumber) ExtrairMetadadosBatch(
        string rawTitle,
        bool possuiEpisodioUnico)
    {
        var cabecalho = ObterCabecalhoAntesPipe(rawTitle);
        var semGrupo = RemoverGrupoInicial(cabecalho);

        var mMulti = ReMultiTemporadaRegex().Match(semGrupo);
        if (mMulti.Success)
        {
            var iniS = int.Parse(mMulti.Groups[1].Success ? mMulti.Groups[1].Value : mMulti.Groups[3].Value, CultureInfo.InvariantCulture);
            var fimS = int.Parse(mMulti.Groups[2].Success ? mMulti.Groups[2].Value : mMulti.Groups[4].Value, CultureInfo.InvariantCulture);
            if (fimS > iniS)
            {
                return (true, null, null, null);
            }
        }

        var mSeRange = ReBatchSeRangeRegex().Match(semGrupo);
        if (mSeRange.Success)
        {
            var sNum = int.Parse(mSeRange.Groups[1].Value, CultureInfo.InvariantCulture);
            var epIni = double.Parse(mSeRange.Groups[2].Value, CultureInfo.InvariantCulture);
            var epFim = double.Parse(mSeRange.Groups[3].Value, CultureInfo.InvariantCulture);
            if (epFim > epIni)
            {
                return (true, epIni, epFim, sNum);
            }
        }

        var temps = ExtrairTemporadasRelease(rawTitle);
        int? seasonUnica = temps.Count == 1 ? temps[0] : null;

        var semTecnicos = RemoverTokensTecnicos(ReTemporadaSemEpRegex().Replace(semGrupo, " "));

        if (TentarExtrairIntervaloValido(ReBatchEpRangeDelimitadoRegex(), semTecnicos, out var delIni, out var delFim))
        {
            return (true, delIni, delFim, seasonUnica);
        }

        if (TentarExtrairIntervaloValido(ReBatchEpRangePrefixoRegex(), semTecnicos, out var prefIni, out var prefFim))
        {
            return (true, prefIni, prefFim, seasonUnica);
        }

        if (TentarExtrairIntervaloValido(ReBatchEpRangeSeparadorRegex(), semTecnicos, out var sepIni, out var sepFim))
        {
            return (true, sepIni, sepFim, seasonUnica);
        }

        if (ReBatchPalavraRegex().IsMatch(cabecalho))
        {
            if (TentarExtrairIntervaloValido(ReBatchRangeColadoRegex(), semTecnicos, out var colIni, out var colFim))
            {
                return (true, colIni, colFim, seasonUnica);
            }
            return (true, null, null, seasonUnica);
        }

        if (!possuiEpisodioUnico && ReTemporadaSemEpRegex().IsMatch(semGrupo))
        {
            return (true, null, null, seasonUnica);
        }

        return (false, null, null, seasonUnica);
    }

    /// <summary>Extrai o prefixo do título antes do separador de episódio ou marcador de batch, preservando números do título.</summary>
    public static string ExtrairPrefixoAntesEpisodioOuBatch(string semGrupo, out bool cortouExplicitamente)
    {
        var texto = ReExtensaoVideoRegex().Replace(semGrupo ?? string.Empty, string.Empty);
        var corte = texto.Length;

        void ConsiderarCorte(Match m)
        {
            if (m.Success && m.Index < corte)
            {
                corte = m.Index;
            }
        }

        ConsiderarCorte(ReMultiTemporadaRegex().Match(texto));
        ConsiderarCorte(ReBatchSeRangeRegex().Match(texto));
        ConsiderarCorte(ReSeasonEpTagRegex().Match(texto));
        ConsiderarCorte(ReBatchEpRangeSeparadorRegex().Match(texto));
        ConsiderarCorte(ReBatchEpRangeDelimitadoRegex().Match(texto));
        ConsiderarCorte(ReBatchEpRangePrefixoRegex().Match(texto));

        if (ReBatchPalavraRegex().IsMatch(texto))
        {
            ConsiderarCorte(ReBatchRangeColadoRegex().Match(texto));
        }

        var mSepEp = ReSeparadorEpisodioRegex().Match(texto);
        if (mSepEp.Success && mSepEp.Index < corte)
        {
            corte = mSepEp.Index;
        }

        var mPrefEp = RePrefixoEpisodioSimplesRegex().Match(texto);
        if (mPrefEp.Success && mPrefEp.Index < corte)
        {
            corte = mPrefEp.Index;
        }

        cortouExplicitamente = corte < texto.Length;
        return texto[..corte].Trim();
    }

    /// <summary>Extrai segmentos candidatos de título do release, dividindo títulos bilíngues por '|' ou ' / '.</summary>
    public static IReadOnlyList<string> ExtrairSegmentosTituloRelease(string rawTitle, bool removerMarcadoresTemporada = false)
    {
        var semGrupo = RemoverGrupoInicial(rawTitle);
        var ehBatch = ReBatchPalavraRegex().IsMatch(semGrupo)
            || ReBatchSeRangeRegex().IsMatch(semGrupo)
            || ReBatchEpRangeDelimitadoRegex().IsMatch(semGrupo)
            || ReBatchEpRangeSeparadorRegex().IsMatch(semGrupo)
            || ReBatchEpRangePrefixoRegex().IsMatch(semGrupo)
            || ReMultiTemporadaRegex().IsMatch(semGrupo);

        var partes = ReSeparadorAliasBilingueRegex().Split(semGrupo);
        var resultados = new List<string>(partes.Length);
        foreach (var parte in partes)
        {
            var limpo = LimparSegmentoTitulo(parte, ehBatch, removerMarcadoresTemporada);
            if (!string.IsNullOrEmpty(limpo) && !resultados.Contains(limpo, StringComparer.OrdinalIgnoreCase))
            {
                resultados.Add(limpo);
            }
        }
        return resultados;
    }

    /// <summary>Limpa tags técnicas, intervalos de batch e sufixos deixando apenas o nome base do anime.</summary>
    public static string LimparTituloBatchOuEpisodio(string semGrupo)
    {
        var cabecalho = ObterCabecalhoAntesPipe(semGrupo);
        var ehBatch = ReBatchPalavraRegex().IsMatch(cabecalho)
            || ReBatchSeRangeRegex().IsMatch(cabecalho)
            || ReBatchEpRangeDelimitadoRegex().IsMatch(cabecalho)
            || ReBatchEpRangeSeparadorRegex().IsMatch(cabecalho)
            || ReBatchEpRangePrefixoRegex().IsMatch(cabecalho)
            || ReMultiTemporadaRegex().IsMatch(cabecalho);
        return LimparSegmentoTitulo(cabecalho, ehBatch, removerMarcadoresTemporada: true);
    }

    private static string LimparSegmentoTitulo(string segmento, bool ehBatch, bool removerMarcadoresTemporada)
    {
        var baseStr = ExtrairPrefixoAntesEpisodioOuBatch(segmento, out var cortouExplicitamente);
        baseStr = ReColchetesOuParentesesRegex().Replace(baseStr, " ");
        if (removerMarcadoresTemporada)
        {
            baseStr = ReMultiTemporadaRegex().Replace(baseStr, " ");
            baseStr = ReTemporadaSemEpRegex().Replace(baseStr, " ");
        }
        baseStr = RemoverTokensTecnicos(baseStr);
        baseStr = ReCaudaTagsRegex().Replace(baseStr, " ");
        if (!cortouExplicitamente && !ehBatch)
        {
            baseStr = ReNumeroEpisodioFinalRegex().Replace(baseStr, string.Empty);
        }
        baseStr = baseStr.Replace('_', ' ').Trim(' ', '-', '_', '.', '–', '—');
        return ReEspacosMultiplosRegex().Replace(baseStr, " ").Trim();
    }

    private static bool TentarExtrairIntervaloValido(Regex regex, string texto, out double epIni, out double epFim)
    {
        foreach (Match m in regex.Matches(texto))
        {
            if (ExtrairParNumerico(m, out var ini, out var fim)
                && ini >= 0
                && ini < fim
                && fim <= 2000
                && (fim - ini) <= 500
                && !(ini >= 1960 && fim <= 2039))
            {
                epIni = ini;
                epFim = fim;
                return true;
            }
        }
        epIni = 0;
        epFim = 0;
        return false;
    }

    private static bool ExtrairParNumerico(Match match, out double ini, out double fim)
    {
        double? primeiro = null;
        for (var i = 1; i < match.Groups.Count; i++)
        {
            if (!match.Groups[i].Success)
            {
                continue;
            }
            if (!double.TryParse(match.Groups[i].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var val))
            {
                continue;
            }
            if (!primeiro.HasValue)
            {
                primeiro = val;
            }
            else
            {
                ini = primeiro.Value;
                fim = val;
                return true;
            }
        }
        ini = 0;
        fim = 0;
        return false;
    }

    private static int? ObterPrimeiroGrupoInt(Match match)
    {
        for (var i = 1; i < match.Groups.Count; i++)
        {
            if (match.Groups[i].Success && int.TryParse(match.Groups[i].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var val))
            {
                return val;
            }
        }
        return null;
    }
}
