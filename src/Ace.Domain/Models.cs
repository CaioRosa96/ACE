using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ace.Domain;

/// <summary>Identidade imutável de uma obra de mídia.</summary>
public sealed record MediaIdentity
{
    public string MediaId { get; init; }
    public string CanonicalTitle { get; init; }
    public MediaType MediaType { get; init; }
    public IReadOnlyDictionary<string, string> ExternalIds { get; init; }
    public IReadOnlyList<string> Aliases { get; init; }

    public MediaIdentity(
        string mediaId,
        string canonicalTitle,
        MediaType mediaType = MediaType.AnimeTv,
        IReadOnlyDictionary<string, string>? externalIds = null,
        IReadOnlyList<string>? aliases = null)
    {
        MediaId = mediaId;
        CanonicalTitle = canonicalTitle;
        MediaType = mediaType;
        ExternalIds = StructuralEquality.CongelarDicionario(externalIds, StringComparer.Ordinal);
        Aliases = StructuralEquality.CongelarLista(aliases);
    }

    public bool Equals(MediaIdentity? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }
        if (other is null)
        {
            return false;
        }
        return string.Equals(MediaId, other.MediaId, StringComparison.Ordinal)
            && string.Equals(CanonicalTitle, other.CanonicalTitle, StringComparison.Ordinal)
            && MediaType == other.MediaType
            && StructuralEquality.DicionariosIguais(ExternalIds, other.ExternalIds)
            && StructuralEquality.ListasIguais(Aliases, other.Aliases);
    }

    public override int GetHashCode() => HashCode.Combine(
        MediaId,
        CanonicalTitle,
        MediaType,
        StructuralEquality.HashDicionario(ExternalIds, StringComparer.Ordinal),
        StructuralEquality.HashLista(Aliases));
}

internal sealed class SearchProfileWireDto
{
    [JsonPropertyName("preferred_groups")]
    public List<string>? PreferredGroups { get; set; }

    [JsonPropertyName("resolution")]
    public string? Resolution { get; set; }

    [JsonPropertyName("codec")]
    public string? Codec { get; set; }

    [JsonPropertyName("target_subtitle_lang")]
    public string? TargetSubtitleLang { get; set; }

    [JsonPropertyName("recap_policy")]
    public string? RecapPolicy { get; set; }

    [JsonPropertyName("enable_whisper")]
    public bool EnableWhisper { get; set; }

    [JsonPropertyName("custom_aliases")]
    public List<string>? CustomAliases { get; set; }

    [JsonPropertyName("start_from_episode")]
    public int StartFromEpisode { get; set; } = 1;

    [JsonPropertyName("modo_download")]
    public string? ModoDownload { get; set; }

    [JsonPropertyName("on_demand_janela")]
    public int OnDemandJanela { get; set; } = 3;

    [JsonPropertyName("faixa_inicio")]
    public int FaixaInicio { get; set; } = 1;

    [JsonPropertyName("faixa_fim")]
    public int? FaixaFim { get; set; }

    [JsonPropertyName("preferir_batch")]
    public bool? PreferirBatch { get; set; }

    [JsonPropertyName("preferir_dublado")]
    public bool PreferirDublado { get; set; }
}

/// <summary>Perfil imutável de busca e filtragem de releases para uma obra acompanhada.</summary>
public sealed record SearchProfile
{
    public IReadOnlyList<string> PreferredGroups { get; init; }
    public string Resolution { get; init; }
    public string Codec { get; init; }
    public string TargetSubtitleLang { get; init; }
    public RecapPolicy RecapPolicy { get; init; }
    public bool EnableWhisper { get; init; }
    public IReadOnlyList<string> CustomAliases { get; init; }
    public int StartFromEpisode { get; init; }
    public ModoDownload ModoDownload { get; init; }
    public int OnDemandJanela { get; init; }
    public int FaixaInicio { get; init; }
    public int? FaixaFim { get; init; }
    public bool? PreferirBatch { get; init; }
    public bool PreferirDublado { get; init; }

    public SearchProfile(
        IReadOnlyList<string>? preferredGroups = null,
        string resolution = "1080p",
        string codec = "Qualquer",
        string targetSubtitleLang = "pt-br",
        RecapPolicy recapPolicy = RecapPolicy.Ignorar,
        bool enableWhisper = false,
        IReadOnlyList<string>? customAliases = null,
        int startFromEpisode = 1,
        ModoDownload modoDownload = ModoDownload.Padrao,
        int onDemandJanela = 3,
        int faixaInicio = 1,
        int? faixaFim = null,
        bool? preferirBatch = null,
        bool preferirDublado = false)
    {
        PreferredGroups = preferredGroups is null
            ? StructuralEquality.CongelarLista(["SubsPlease", "Erai-raws"])
            : StructuralEquality.CongelarLista(preferredGroups);
        Resolution = string.IsNullOrWhiteSpace(resolution) ? "1080p" : resolution;
        Codec = string.IsNullOrWhiteSpace(codec) ? "Qualquer" : codec;
        TargetSubtitleLang = string.IsNullOrWhiteSpace(targetSubtitleLang) ? "pt-br" : targetSubtitleLang;
        RecapPolicy = recapPolicy;
        EnableWhisper = enableWhisper;
        CustomAliases = StructuralEquality.CongelarLista(customAliases);
        StartFromEpisode = Math.Max(1, startFromEpisode);
        ModoDownload = modoDownload;
        OnDemandJanela = Math.Max(1, onDemandJanela);
        FaixaInicio = Math.Max(1, faixaInicio);
        FaixaFim = faixaFim.HasValue ? Math.Max(FaixaInicio, faixaFim.Value) : null;
        PreferirBatch = preferirBatch;
        PreferirDublado = preferirDublado;
    }

    public bool Equals(SearchProfile? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }
        if (other is null)
        {
            return false;
        }
        return StructuralEquality.ListasIguais(PreferredGroups, other.PreferredGroups)
            && string.Equals(Resolution, other.Resolution, StringComparison.Ordinal)
            && string.Equals(Codec, other.Codec, StringComparison.Ordinal)
            && string.Equals(TargetSubtitleLang, other.TargetSubtitleLang, StringComparison.Ordinal)
            && RecapPolicy == other.RecapPolicy
            && EnableWhisper == other.EnableWhisper
            && StructuralEquality.ListasIguais(CustomAliases, other.CustomAliases)
            && StartFromEpisode == other.StartFromEpisode
            && ModoDownload == other.ModoDownload
            && OnDemandJanela == other.OnDemandJanela
            && FaixaInicio == other.FaixaInicio
            && FaixaFim == other.FaixaFim
            && PreferirBatch == other.PreferirBatch;
    }

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(StructuralEquality.HashLista(PreferredGroups));
        hc.Add(Resolution, StringComparer.Ordinal);
        hc.Add(Codec, StringComparer.Ordinal);
        hc.Add(TargetSubtitleLang, StringComparer.Ordinal);
        hc.Add(RecapPolicy);
        hc.Add(EnableWhisper);
        hc.Add(StructuralEquality.HashLista(CustomAliases));
        hc.Add(StartFromEpisode);
        hc.Add(ModoDownload);
        hc.Add(OnDemandJanela);
        hc.Add(FaixaInicio);
        hc.Add(FaixaFim);
        hc.Add(PreferirBatch);
        return hc.ToHashCode();
    }

    /// <summary>Resolve a preferência efetiva por batch aplicando default coerente por modo quando null.</summary>
    public static bool ResolverPreferirBatch(ModoDownload modoDownload, bool? preferirBatch)
    {
        if (preferirBatch.HasValue)
        {
            return preferirBatch.Value;
        }
        return modoDownload is ModoDownload.Padrao or ModoDownload.Faixa;
    }

    /// <summary>Serializa o perfil no formato JSON compatível com profile_json do SQLite Python.</summary>
    public string ToJson()
    {
        var dto = new SearchProfileWireDto
        {
            PreferredGroups = [.. PreferredGroups],
            Resolution = Resolution,
            Codec = Codec,
            TargetSubtitleLang = TargetSubtitleLang,
            RecapPolicy = RecapPolicy.ToWire(),
            EnableWhisper = EnableWhisper,
            CustomAliases = [.. CustomAliases],
            StartFromEpisode = StartFromEpisode,
            ModoDownload = ModoDownload.ToWire(),
            OnDemandJanela = OnDemandJanela,
            FaixaInicio = FaixaInicio,
            FaixaFim = FaixaFim,
            PreferirBatch = PreferirBatch,
            PreferirDublado = PreferirDublado,
        };
        return JsonSerializer.Serialize(dto);
    }

    /// <summary>Reconstrói SearchProfile a partir de JSON gravado no SQLite.</summary>
    public static SearchProfile FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new SearchProfile();
        }
        var dto = JsonSerializer.Deserialize<SearchProfileWireDto>(json);
        if (dto is null)
        {
            return new SearchProfile();
        }
        return new SearchProfile(
            preferredGroups: dto.PreferredGroups is { Count: > 0 } ? dto.PreferredGroups : ["SubsPlease", "Erai-raws"],
            resolution: dto.Resolution ?? "1080p",
            codec: dto.Codec ?? "Qualquer",
            targetSubtitleLang: dto.TargetSubtitleLang ?? "pt-br",
            recapPolicy: EnumWireExtensions.ParseRecapPolicy(dto.RecapPolicy),
            enableWhisper: dto.EnableWhisper,
            customAliases: dto.CustomAliases ?? [],
            startFromEpisode: dto.StartFromEpisode <= 0 ? 1 : dto.StartFromEpisode,
            modoDownload: EnumWireExtensions.ParseModoDownload(dto.ModoDownload),
            onDemandJanela: dto.OnDemandJanela <= 0 ? 3 : dto.OnDemandJanela,
            faixaInicio: dto.FaixaInicio <= 0 ? 1 : dto.FaixaInicio,
            faixaFim: dto.FaixaFim,
            preferirBatch: dto.PreferirBatch,
            preferirDublado: dto.PreferirDublado);
    }
}

/// <summary>Informações extraídas de um release candidato de torrent no indexador.</summary>
public sealed record ReleaseCandidate(
    string RawTitle,
    string ParsedTitle,
    double EpisodeNumber,
    bool IsRecap,
    string? Group,
    string? Resolution,
    string? Codec,
    string MagnetUrl,
    string TorrentHash,
    string PubDateUtc,
    long SizeBytes = 0,
    bool IsBatch = false,
    double? EpisodeStart = null,
    double? EpisodeEnd = null,
    int? SeasonNumber = null,
    bool HasMultiSub = false,
    bool HasPtSub = false,
    bool IsEnglishDubOnly = false,
    FonteRelease Fonte = FonteRelease.Nyaa,
    bool IsDubladoPt = false);

/// <summary>Entidade imutável de acompanhamento do ciclo de vida de um episódio.</summary>
public sealed record TrackedEpisode(
    string EpisodeId,
    int AnilistId,
    double EpisodeNumber,
    string AiringAtUtc,
    EpisodeStatus Status = EpisodeStatus.AguardandoExibicao,
    string? TorrentHash = null,
    string? RawFilePath = null,
    string? ProcessedFilePath = null,
    int RetryCount = 0,
    long PlaybackPositionMs = 0,
    long DurationMs = 0,
    bool IsWatched = false,
    string? LastWatchedAtUtc = null,
    string? ErrorMessage = null,
    string FonteLegenda = "PENDENTE",
    bool EmSubstituicao = false,
    string? SubstituicaoTorrentHash = null,
    string? LastAttemptAtUtc = null)
{
    public static string GerarId(int anilistId, double episodeNumber) =>
        Formatadores.GerarEpisodeId(anilistId, episodeNumber);

    public double PlaybackRatio =>
        Formatadores.CalcularPlaybackRatio(PlaybackPositionMs, DurationMs);

    public TrackedEpisode ComStatus(
        EpisodeStatus novoStatus,
        string? torrentHash = null,
        string? rawFilePath = null,
        string? processedFilePath = null,
        string? errorMessage = null,
        string? fonteLegenda = null,
        bool? emSubstituicao = null) => this with
        {
            Status = novoStatus,
            TorrentHash = string.IsNullOrEmpty(torrentHash) ? TorrentHash : torrentHash,
            RawFilePath = string.IsNullOrEmpty(rawFilePath) ? RawFilePath : rawFilePath,
            ProcessedFilePath = string.IsNullOrEmpty(processedFilePath) ? ProcessedFilePath : processedFilePath,
            ErrorMessage = errorMessage,
            FonteLegenda = fonteLegenda ?? FonteLegenda,
            EmSubstituicao = emSubstituicao ?? EmSubstituicao,
        };

    public TrackedEpisode ComSubstituicaoPt(bool ativa, string? hashSubstituicao = null) => this with
    {
        EmSubstituicao = ativa,
        SubstituicaoTorrentHash = ativa ? hashSubstituicao : null,
    };

    public TrackedEpisode ComMetadadosDownload(string? torrentHash, string? rawFilePath) => this with
    {
        TorrentHash = torrentHash,
        RawFilePath = rawFilePath,
    };

    public TrackedEpisode ComReproducao(
        long positionMs,
        long durationMs,
        bool? isWatched = null,
        string? lastWatchedAtUtc = null)
    {
        var watchedCalculado = isWatched ?? Formatadores.AtingiuLimiarAssistido(positionMs, durationMs);
        var watchedEfetivo = IsWatched || watchedCalculado;
        return this with
        {
            Status = watchedEfetivo ? EpisodeStatus.Assistido : EpisodeStatus.EmAndamento,
            PlaybackPositionMs = positionMs,
            DurationMs = durationMs,
            IsWatched = watchedEfetivo,
            LastWatchedAtUtc = string.IsNullOrEmpty(lastWatchedAtUtc) ? LastWatchedAtUtc : lastWatchedAtUtc,
        };
    }
}

/// <summary>Requisição enviada à porta do pós-processador (TradutorLegendas26 CLI).</summary>
public sealed record PostProcessRequest(
    string InputMkvPath,
    string OutputDir,
    string CanonicalAnimeTitle,
    int? AnilistId = null,
    string TargetLang = "pt-br",
    bool EnableWhisper = false,
    bool SkipIfTargetExists = true,
    bool Overwrite = true);

/// <summary>Resultado retornado pelo pós-processador.</summary>
public sealed record PostProcessResult(
    bool Success,
    int ExitCode,
    bool SkippedAlreadyExists,
    bool ShouldRetry,
    string? OutputVideoPath,
    string? ErrorMessage = null);

/// <summary>Estado instantâneo de uma sessão de reprodução no player.</summary>
public sealed record PlayerSessionStatus(
    bool IsRunning,
    string? Filepath,
    long PositionMs,
    long DurationMs,
    int State);

/// <summary>Entidade de domínio com o resultado da verificação de espaço e migração da biblioteca.</summary>
public sealed record ResultadoMigracaoBiblioteca(
    bool Success,
    bool HasEnoughSpace,
    string OldLibraryDir,
    string NewLibraryDir,
    int MovedFilesCount,
    long RequiredBytes,
    long AvailableBytes,
    string TempDownloadsDir,
    string Message,
    IReadOnlyList<string>? Errors = null)
{
    public IReadOnlyList<string> ErrorsList { get; } = StructuralEquality.CongelarLista(Errors);

    public bool Equals(ResultadoMigracaoBiblioteca? other)
    {
        if (ReferenceEquals(this, other)) { return true; }
        if (other is null) { return false; }
        return Success == other.Success
            && HasEnoughSpace == other.HasEnoughSpace
            && string.Equals(OldLibraryDir, other.OldLibraryDir, StringComparison.Ordinal)
            && string.Equals(NewLibraryDir, other.NewLibraryDir, StringComparison.Ordinal)
            && MovedFilesCount == other.MovedFilesCount
            && RequiredBytes == other.RequiredBytes
            && AvailableBytes == other.AvailableBytes
            && string.Equals(TempDownloadsDir, other.TempDownloadsDir, StringComparison.Ordinal)
            && string.Equals(Message, other.Message, StringComparison.Ordinal)
            && StructuralEquality.ListasIguais(ErrorsList, other.ErrorsList);
    }

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(Success);
        hc.Add(HasEnoughSpace);
        hc.Add(OldLibraryDir);
        hc.Add(NewLibraryDir);
        hc.Add(MovedFilesCount);
        hc.Add(RequiredBytes);
        hc.Add(AvailableBytes);
        hc.Add(TempDownloadsDir);
        hc.Add(Message);
        hc.Add(StructuralEquality.HashLista(ErrorsList));
        return hc.ToHashCode();
    }
}

/// <summary>Snapshot deduplicado do uso de disco entre Biblioteca e downloads temporários.</summary>
public sealed record DiagnosticoArmazenamentoDisco(
    long BytesBiblioteca = 0,
    long BytesDownloads = 0,
    long BytesLivresVolume = 0,
    int QtdSobras = 0,
    long BytesSobras = 0,
    int QtdTorrentsOrfaos = 0,
    long BytesHardlinksCompartilhados = 0,
    string PastaBiblioteca = "",
    string PastaTempDownloads = "",
    int QuantidadeSobrasTempAssistidos = 0,
    long BytesSobrasTempAssistidos = 0,
    int QuantidadeOrfaosTemp = 0,
    long BytesOrfaosTemp = 0,
    int QuantidadeOrfaosBiblioteca = 0,
    long BytesOrfaosBiblioteca = 0,
    bool PossuiTempLegado = false);

/// <summary>Resultado consolidado da limpeza segura de sobras em downloads temporários e torrents órfãos.</summary>
public sealed record ResultadoLimpezaSobrasDisco(
    int ArquivosRemovidos = 0,
    int TorrentsRemovidos = 0,
    long BytesLiberados = 0,
    int PastasVaziasRemovidas = 0,
    IReadOnlyList<string>? Erros = null,
    int EpisodiosAtualizados = 0,
    int Bloqueados = 0,
    string Mensagem = "",
    int ArquivosBibliotecaRemovidos = 0,
    long BytesBibliotecaLiberados = 0)
{
    public IReadOnlyList<string> ErrosList { get; } = StructuralEquality.CongelarLista(Erros);

    public bool Equals(ResultadoLimpezaSobrasDisco? other)
    {
        if (ReferenceEquals(this, other)) { return true; }
        if (other is null) { return false; }
        return ArquivosRemovidos == other.ArquivosRemovidos
            && TorrentsRemovidos == other.TorrentsRemovidos
            && BytesLiberados == other.BytesLiberados
            && PastasVaziasRemovidas == other.PastasVaziasRemovidas
            && StructuralEquality.ListasIguais(ErrosList, other.ErrosList)
            && EpisodiosAtualizados == other.EpisodiosAtualizados
            && Bloqueados == other.Bloqueados
            && string.Equals(Mensagem, other.Mensagem, StringComparison.Ordinal)
            && ArquivosBibliotecaRemovidos == other.ArquivosBibliotecaRemovidos
            && BytesBibliotecaLiberados == other.BytesBibliotecaLiberados;
    }

    public override int GetHashCode()
    {
        var hc = new HashCode();
        hc.Add(ArquivosRemovidos);
        hc.Add(TorrentsRemovidos);
        hc.Add(BytesLiberados);
        hc.Add(PastasVaziasRemovidas);
        hc.Add(StructuralEquality.HashLista(ErrosList));
        hc.Add(EpisodiosAtualizados);
        hc.Add(Bloqueados);
        hc.Add(Mensagem);
        hc.Add(ArquivosBibliotecaRemovidos);
        hc.Add(BytesBibliotecaLiberados);
        return hc.ToHashCode();
    }
}
