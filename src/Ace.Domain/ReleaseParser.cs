using System.Globalization;
using System.Text.RegularExpressions;

namespace Ace.Domain;

/// <summary>Parser determinístico de nomenclatura de releases de animes (Nyaa / Fansubs).</summary>
public static partial class ReleaseParser
{
    private const int RegexTimeoutMs = 1000;

    [GeneratedRegex(@"\b(2160p|1080p|720p|480p)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeoutMs)]
    private static partial Regex ReResolucaoRegex();

    [GeneratedRegex(@"\b(x264|x265|h\.?264|h\.?265|hevc|avc)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeoutMs)]
    private static partial Regex ReCodecRegex();

    [GeneratedRegex(
        @"\bS\d+\s*E(\d+(?:\.\d+)?)(?:v\d+)?\b(?!\s*(?:[-~]|to)\s*(?:S\d+\s*)?E?\d)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReTemporadaEpRegex();

    [GeneratedRegex(
        @"\s+[-–—]\s+0*(\d+(?:\.\d+)?)(?:v\d+)?(?=[\s\(\[\._\-]|\.(?:mkv|mp4|avi|m4v)$|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReEpisodioSeparadorRegex();

    [GeneratedRegex(
        @"\b(?:ep(?:isode)?\.?\s+|e(?=0*\d))0*(\d+(?:\.\d+)?)(?:v\d+)?(?=[\s\(\[\._\-]|\.(?:mkv|mp4|avi|m4v)$|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReEpisodioPrefixoRegex();

    [GeneratedRegex(
        @"(?:[-_\s]+|^)(\d+(?:\.\d+)?)(?:v\d+)?(?=[\s\(\[_]|\.(?:mkv|mp4|avi|m4v)$|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReEpisodioSimplesRegex();

    [GeneratedRegex(@"\b(recap|special|sp)\b|\.5\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeoutMs)]
    private static partial Regex ReRecapRegex();

    [GeneratedRegex(
        @"(?:\bS0?\d{1,2}\b(?!\s*E\d)|\bSeasons?\s*0?\d{1,2}(?:\s*[-~]\s*0?\d{1,2})?\b|\b\d{1,2}(?:st|nd|rd|th)\s+Season\b)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        RegexTimeoutMs)]
    private static partial Regex ReTemporadaIsoladaRegex();

    [GeneratedRegex(@"[^\w\s]|_", RegexOptions.CultureInvariant, RegexTimeoutMs)]
    private static partial Regex RePontuacaoRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, RegexTimeoutMs)]
    private static partial Regex ReEspacosRegex();

    [GeneratedRegex(@"[\s._-]+", RegexOptions.CultureInvariant, RegexTimeoutMs)]
    private static partial Regex ReCodecSepRegex();

    /// <summary>Remove pontuação e espaços múltiplos para comparação resiliente.</summary>
    public static string NormalizarTexto(string? texto)
    {
        var limpo = RePontuacaoRegex().Replace((texto ?? string.Empty).ToLowerInvariant(), " ");
        return ReEspacosRegex().Replace(limpo, " ").Trim();
    }

    public static string? ExtrairGrupo(string rawTitle) =>
        ReleaseSanitizacao.ExtrairGrupoInicial(rawTitle);

    public static string? ExtrairResolucao(string rawTitle)
    {
        var match = ReResolucaoRegex().Match(rawTitle ?? string.Empty);
        return match.Success ? match.Groups[1].Value.ToLowerInvariant() : null;
    }

    /// <summary>Normaliza H.264/AVC para x264 e H.265/HEVC para x265.</summary>
    public static string? NormalizarCodec(string? codec)
    {
        if (string.IsNullOrWhiteSpace(codec))
        {
            return null;
        }
        var limpo = ReCodecSepRegex().Replace(codec.Trim().ToLowerInvariant(), string.Empty);
        if (string.IsNullOrEmpty(limpo) || limpo == "qualquer")
        {
            return null;
        }
        return limpo switch
        {
            "x264" or "h264" or "avc" => "x264",
            "x265" or "h265" or "hevc" => "x265",
            _ => codec.Trim().ToLowerInvariant(),
        };
    }

    public static string? ExtrairCodec(string rawTitle)
    {
        var match = ReCodecRegex().Match(rawTitle ?? string.Empty);
        return match.Success ? NormalizarCodec(match.Groups[1].Value) : null;
    }

    private static double? ExtrairEpisodioBruto(string rawTitle)
    {
        var cabecalho = ReleaseSanitizacao.ObterCabecalhoAntesPipe(rawTitle);
        var matchSe = ReTemporadaEpRegex().Match(cabecalho);
        if (matchSe.Success && double.TryParse(matchSe.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var epSe))
        {
            return epSe;
        }

        var semGrupo = ReleaseSanitizacao.RemoverGrupoInicial(cabecalho);
        var semTags = ReleaseSanitizacao.RemoverTagsColchetesEParenteses(semGrupo);
        var semTemp = ReTemporadaIsoladaRegex().Replace(semTags, " ");
        var limpo = ReleaseSanitizacao.RemoverTokensTecnicos(semTemp);

        var matchesSep = ReEpisodioSeparadorRegex().Matches(limpo);
        if (matchesSep.Count > 0)
        {
            var primeiroSep = matchesSep[0];
            if (double.TryParse(primeiroSep.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var epSep))
            {
                return epSep;
            }
        }

        var matchPref = ReEpisodioPrefixoRegex().Match(limpo);
        if (matchPref.Success && double.TryParse(matchPref.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var epPref))
        {
            return epPref;
        }

        double? ultimo = null;
        foreach (Match match in ReEpisodioSimplesRegex().Matches(limpo))
        {
            if (double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var epVal))
            {
                ultimo = epVal;
            }
        }
        return ultimo;
    }

    /// <summary>Extrai o número do episódio individual; retorna null se o título for um Batch ou sem episódio.</summary>
    public static double? ExtrairNumeroEpisodio(string rawTitle)
    {
        var epCand = ExtrairEpisodioBruto(rawTitle);
        var (ehBatch, _, _, _) = ReleaseSanitizacao.ExtrairMetadadosBatch(rawTitle, possuiEpisodioUnico: epCand.HasValue);
        return ehBatch ? null : epCand;
    }

    /// <summary>Remove tags de grupo, resolução, hash, batch e episódio, deixando o nome do anime.</summary>
    public static string ExtrairTituloLimpo(string rawTitle)
    {
        var semGrupo = ReleaseSanitizacao.RemoverGrupoInicial(rawTitle);
        return ReleaseSanitizacao.LimparTituloBatchOuEpisodio(semGrupo);
    }

    public static bool IsRecap(string rawTitle, double? episodeNumber = null)
    {
        if (episodeNumber.HasValue && Math.Abs((episodeNumber.Value % 1.0) - 0.5) < 1e-9)
        {
            return true;
        }
        return ReRecapRegex().IsMatch(ReleaseSanitizacao.ObterCabecalhoAntesPipe(rawTitle));
    }

    /// <summary>Realiza o parse completo de uma string de release do Nyaa (episódio único ou Batch).</summary>
    public static ReleaseCandidate? ParseRelease(
        string rawTitle,
        string magnetUrl = "",
        string torrentHash = "",
        string pubDateUtc = "",
        long sizeBytes = 0,
        FonteRelease fonte = FonteRelease.Nyaa)
    {
        var epBruto = ExtrairEpisodioBruto(rawTitle);
        var (ehBatch, epIni, epFim, seasonNum) = ReleaseSanitizacao.ExtrairMetadadosBatch(
            rawTitle,
            possuiEpisodioUnico: epBruto.HasValue);

        if (!ehBatch && !epBruto.HasValue)
        {
            return null;
        }

        var epNum = ehBatch ? 0.0 : epBruto.GetValueOrDefault();
        var parsedTitle = ExtrairTituloLimpo(rawTitle);
        var group = ExtrairGrupo(rawTitle);
        var resolution = ExtrairResolucao(rawTitle);
        var codec = ExtrairCodec(rawTitle);
        var recap = !ehBatch && IsRecap(rawTitle, epNum);
        var (temPt, temMulti, _, _, engDubOnly) = ReleaseSanitizacao.ExtrairFlagsIdioma(rawTitle);
        var dubladoPt = ReleaseSanitizacao.EhDubladoPt(rawTitle);
        if (dubladoPt)
        {
            engDubOnly = false;
        }

        return new ReleaseCandidate(
            RawTitle: rawTitle,
            ParsedTitle: parsedTitle,
            EpisodeNumber: epNum,
            IsRecap: recap,
            Group: group,
            Resolution: resolution,
            Codec: codec,
            MagnetUrl: magnetUrl,
            TorrentHash: torrentHash,
            PubDateUtc: pubDateUtc,
            SizeBytes: sizeBytes,
            IsBatch: ehBatch,
            EpisodeStart: epIni,
            EpisodeEnd: epFim,
            SeasonNumber: seasonNum,
            HasMultiSub: temMulti,
            HasPtSub: temPt || dubladoPt,
            IsEnglishDubOnly: engDubOnly,
            Fonte: fonte,
            IsDubladoPt: dubladoPt);
    }

    /// <summary>Verifica equivalência completa de título e compatibilidade estrita de temporada, Part/Cour e Final Season.</summary>
    public static bool CorrespondeAoAnime(
        string candidateTitle,
        string canonicalTitle,
        IReadOnlyList<string>? aliases = null,
        string rawTitle = "")
    {
        var fonte = string.IsNullOrWhiteSpace(rawTitle) ? candidateTitle : rawTitle;
        var segmentosRel = ReleaseSanitizacao.ExtrairSegmentosTituloRelease(fonte, removerMarcadoresTemporada: false);
        if (segmentosRel.Count == 0 && !string.IsNullOrWhiteSpace(candidateTitle))
        {
            segmentosRel = [candidateTitle.Trim()];
        }
        if (segmentosRel.Count == 0)
        {
            return false;
        }

        var tempsRel = ExtrairTemporadasDoReleaseESegmentos(fonte, segmentosRel);
        var parteRel = segmentosRel.Select(ReleaseSanitizacao.ExtrairParteDeTexto).FirstOrDefault(p => p.HasValue);
        var finalRel = segmentosRel.Any(ReleaseSanitizacao.PossuiFinalSeason);

        var tempObra = ReleaseSanitizacao.ExtrairTemporadaObra(canonicalTitle, aliases);
        var parteObra = ReleaseSanitizacao.ExtrairParteObra(canonicalTitle, aliases);
        var finalObra = ReleaseSanitizacao.ObraEhFinalSeason(canonicalTitle, aliases);

        if (!MarcadoresTemporadaEParteCompativeis(tempsRel, parteRel, finalRel, tempObra, parteObra, finalObra))
        {
            return false;
        }

        var candidatosNormalizados = ConstruirConjuntoTitulosRelease(segmentosRel);
        var alvosNormalizados = ConstruirConjuntoTitulosObra(
            canonicalTitle, aliases, tempsRel, parteRel, finalRel);

        return alvosNormalizados.Overlaps(candidatosNormalizados);
    }

    /// <summary>Verifica se o candidato satisfaz os critérios técnicos (ou obrigatórios se estrito=false).</summary>
    public static bool AtendePerfil(ReleaseCandidate candidate, SearchProfile profile, bool estrito = true)
    {
        if (candidate.IsRecap && profile.RecapPolicy == RecapPolicy.Ignorar)
        {
            return false;
        }

        var (_, _, _, _, engDubRaw) = ReleaseSanitizacao.ExtrairFlagsIdioma(candidate.RawTitle);
        if (candidate.IsEnglishDubOnly || engDubRaw)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(profile.Resolution)
            && !string.Equals(profile.Resolution, "Qualquer", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(candidate.Resolution)
            && !string.Equals(candidate.Resolution, profile.Resolution, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!estrito)
        {
            return true;
        }

        if (profile.PreferredGroups.Count > 0 && candidate.Fonte is FonteRelease.Nyaa)
        {
            var gruposAlvo = profile.PreferredGroups
                .Where(g => !string.IsNullOrWhiteSpace(g))
                .Select(g => g.Trim().ToLowerInvariant())
                .ToHashSet(StringComparer.Ordinal);

            if (gruposAlvo.Count > 0
                && (string.IsNullOrWhiteSpace(candidate.Group)
                    || !gruposAlvo.Contains(candidate.Group.Trim().ToLowerInvariant())))
            {
                return false;
            }
        }

        var alvoCodec = NormalizarCodec(profile.Codec);
        var candCodec = NormalizarCodec(candidate.Codec);
        if (!string.IsNullOrEmpty(alvoCodec) && !string.IsNullOrEmpty(candCodec) && candCodec != alvoCodec)
        {
            return false;
        }

        return true;
    }

    /// <summary>Pontua candidato priorizando PT-BR/Multi-Sub e rejeitando dublagem inglesa isolada.</summary>
    public static int CalcularPontuacaoPerfil(ReleaseCandidate candidate, SearchProfile profile)
    {
        if (!AtendePerfil(candidate, profile, estrito: false))
        {
            return -1;
        }

        var score = 10;
        if (!string.IsNullOrWhiteSpace(profile.Resolution)
            && !string.Equals(profile.Resolution, "Qualquer", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrEmpty(candidate.Resolution)
            && string.Equals(candidate.Resolution, profile.Resolution, StringComparison.OrdinalIgnoreCase))
        {
            score += 20;
        }

        if (profile.PreferredGroups.Count > 0 && !string.IsNullOrEmpty(candidate.Group))
        {
            var gruposAlvo = profile.PreferredGroups
                .Where(g => !string.IsNullOrWhiteSpace(g))
                .Select(g => g.Trim().ToLowerInvariant())
                .ToList();
            var grpLow = candidate.Group.Trim().ToLowerInvariant();
            var idx = gruposAlvo.IndexOf(grpLow);
            if (idx >= 0)
            {
                score += Math.Max(50, 100 - idx * 10);
            }
        }

        score += PontuarCodec(candidate, profile);
        score += PontuarIdioma(candidate, profile);
        if (profile.PreferirDublado)
        {
            score += candidate.IsDubladoPt ? 60 : -40;
        }
        return Math.Max(1, score);
    }

    private static IReadOnlyList<int> ExtrairTemporadasDoReleaseESegmentos(
        string fonte,
        IReadOnlyList<string> segmentosRel)
    {
        var temps = ReleaseSanitizacao.ExtrairTemporadasRelease(fonte);
        if (temps.Count > 0)
        {
            return temps;
        }

        var encontradas = new List<int>();
        foreach (var seg in segmentosRel)
        {
            var (numTemp, _) = ReleaseSanitizacao.ExtrairTemporadaDeTituloObra(seg);
            if (numTemp.HasValue && !encontradas.Contains(numTemp.Value))
            {
                encontradas.Add(numTemp.Value);
            }
        }
        return encontradas;
    }

    private static bool MarcadoresTemporadaEParteCompativeis(
        IReadOnlyList<int> tempsRel,
        int? parteRel,
        bool finalRel,
        int? tempObra,
        int? parteObra,
        bool finalObra)
    {
        if (tempsRel.Count > 0)
        {
            var tempEsperada = tempObra ?? 1;
            if (!tempsRel.Contains(tempEsperada))
            {
                return false;
            }
        }

        if (finalRel && !finalObra)
        {
            return false;
        }

        if (finalObra && !finalRel && !(tempObra is >= 2 && tempsRel.Contains(tempObra.Value)))
        {
            return false;
        }

        if (parteRel.HasValue)
        {
            var parteEsperada = parteObra ?? 1;
            if (parteRel.Value != parteEsperada)
            {
                return false;
            }
        }
        else if (parteObra is >= 2)
        {
            return false;
        }

        return true;
    }

    private static HashSet<string> ConstruirConjuntoTitulosRelease(IReadOnlyList<string> segmentosRel)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var seg in segmentosRel)
        {
            var norm = NormalizarTexto(seg);
            if (!string.IsNullOrEmpty(norm))
            {
                set.Add(norm);
            }
            var baseSemMarcadores = NormalizarTexto(ReleaseSanitizacao.RemoverMarcadoresTemporadaEParte(seg));
            if (!string.IsNullOrEmpty(baseSemMarcadores))
            {
                set.Add(baseSemMarcadores);
            }
        }
        return set;
    }

    private static HashSet<string> ConstruirConjuntoTitulosObra(
        string canonicalTitle,
        IReadOnlyList<string>? aliases,
        IReadOnlyList<int> tempsRel,
        int? parteRel,
        bool finalRel)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        var alvos = aliases is null ? [canonicalTitle] : new[] { canonicalTitle }.Concat(aliases);

        foreach (var alvoBruto in alvos)
        {
            if (string.IsNullOrWhiteSpace(alvoBruto))
            {
                continue;
            }

            var alvoNorm = NormalizarTexto(alvoBruto);
            if (!string.IsNullOrEmpty(alvoNorm))
            {
                set.Add(alvoNorm);
            }

            var semAnoParenteses = NormalizarTexto(ReleaseSanitizacao.RemoverTagsColchetesEParenteses(alvoBruto));
            if (!string.IsNullOrEmpty(semAnoParenteses))
            {
                set.Add(semAnoParenteses);
            }

            var (numTemp, _) = ReleaseSanitizacao.ExtrairTemporadaDeTituloObra(alvoBruto);
            var numParte = ReleaseSanitizacao.ExtrairParteDeTexto(alvoBruto);
            var ehFinal = ReleaseSanitizacao.PossuiFinalSeason(alvoBruto);

            var podeUsarBase = (numTemp.HasValue && tempsRel.Contains(numTemp.Value))
                || (numParte.HasValue && parteRel == numParte.Value)
                || (ehFinal && finalRel);

            if (podeUsarBase)
            {
                var baseAlvo = NormalizarTexto(ReleaseSanitizacao.RemoverMarcadoresTemporadaEParte(alvoBruto));
                if (!string.IsNullOrEmpty(baseAlvo))
                {
                    set.Add(baseAlvo);
                }
            }
        }
        return set;
    }

    private static int PontuarCodec(ReleaseCandidate candidate, SearchProfile profile)
    {
        var alvoCodec = NormalizarCodec(profile.Codec);
        if (string.IsNullOrEmpty(alvoCodec))
        {
            return 0;
        }
        var candCodec = NormalizarCodec(candidate.Codec);
        if (candCodec == alvoCodec)
        {
            return 30;
        }
        return candCodec is null ? 10 : 0;
    }

    private static int PontuarIdioma(ReleaseCandidate candidate, SearchProfile profile)
    {
        var (temPt, temMulti, temDual, engSubOnly, engDubOnly) = ReleaseSanitizacao.ExtrairFlagsIdioma(candidate.RawTitle);
        temPt = temPt || candidate.HasPtSub;
        temMulti = temMulti || candidate.HasMultiSub;
        engDubOnly = engDubOnly || candidate.IsEnglishDubOnly;
        var alvoPt = (profile.TargetSubtitleLang ?? string.Empty).Trim().StartsWith("pt", StringComparison.OrdinalIgnoreCase);

        var bonus = 0;
        if (candidate.IsDubladoPt && alvoPt)
        {
            bonus += 45;
        }
        else if (temPt && alvoPt)
        {
            bonus += 35;
        }
        else if (temMulti)
        {
            bonus += 25;
        }
        else if (temDual && !engDubOnly)
        {
            bonus += 3;
        }

        if (engSubOnly && alvoPt)
        {
            bonus -= 10;
        }
        if (engDubOnly)
        {
            bonus -= 30;
        }
        return bonus;
    }
}
