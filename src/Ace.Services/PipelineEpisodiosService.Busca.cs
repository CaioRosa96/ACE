using Ace.Domain;

namespace Ace.Services;

/// <summary>Operações de busca RSS, deduplicação de aliases em lote e enfileiramento de episódios/batches.</summary>
public sealed partial class PipelineEpisodiosService
{
    public async Task<TrackedEpisode> BuscarEEnfileirarEpisodioAsync(
        TrackedEpisode ep,
        IReadOnlyList<ReleaseCandidate>? lancamentosCache = null,
        DateTimeOffset? agoraUtc = null,
        bool forcarFuturo = false,
        Dictionary<string, IReadOnlyList<ReleaseCandidate>>? cacheBuscaCiclo = null,
        CancellationToken ct = default,
        bool ignorarEsperaBackoff = false)
    {
        return await BuscarEEnfileirarEpisodioInternoAsync(
            ep, lancamentosCache, agoraUtc, forcarFuturo, cacheBuscaCiclo,
            aliasesPreCarregados: null, ct, ignorarEsperaBackoff).ConfigureAwait(false);
    }

    public async Task<List<TrackedEpisode>> ProcessarJanelaDeBuscaAsync(
        DateTimeOffset? agoraUtc = null,
        CancellationToken ct = default)
    {
        var refUtc = (agoraUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var pendentes = _repo.ListarEpisodios(status: EpisodeStatus.NaJanelaDeBusca);
        if (pendentes.Count == 0)
        {
            return [];
        }

        var liberados = new List<TrackedEpisode>();
        var rebaixados = new List<TrackedEpisode>();
        foreach (var ep in pendentes)
        {
            if (Formatadores.EpisodioLiberadoParaBusca(ep.AiringAtUtc, refUtc))
            {
                liberados.Add(ep);
            }
            else
            {
                rebaixados.Add(RebaixarParaAguardando(ep));
            }
        }

        var elegiveis = liberados
            .Where(ep => PoliticaBackoffBusca.PodeTentarBuscaAutomatica(ep, refUtc))
            .ToList();

        if (elegiveis.Count == 0)
        {
            return rebaixados;
        }

        if (!await DownloaderDisponivelAsync(ct).ConfigureAwait(false))
        {
            return [.. rebaixados, .. elegiveis.Select(MarcarAguardandoDownloader)];
        }

        var cacheRss = await _indexer.ObterUltimosLancamentosAsync(75, ct).ConfigureAwait(false);
        var cacheCiclo = new Dictionary<string, IReadOnlyList<ReleaseCandidate>>(StringComparer.OrdinalIgnoreCase);
        var aliasesPorObra = _repo.ListarAliasesAgrupados();
        var buscarTermoAsync = CriarBuscadorCacheado(cacheCiclo);

        var porObra = elegiveis
            .OrderBy(e => e.AnilistId)
            .ThenBy(e => e.EpisodeNumber)
            .GroupBy(e => e.AnilistId);

        var processadosBusca = new List<TrackedEpisode>();
        foreach (var grupo in porObra)
        {
            var aliasesObra = aliasesPorObra.TryGetValue(grupo.Key, out var lista) ? lista : [];
            processadosBusca.AddRange(await ProcessarBuscaObraAsync(
                grupo.Key, grupo.ToList(), cacheRss, cacheCiclo, aliasesObra, buscarTermoAsync, refUtc, ct)
                .ConfigureAwait(false));
        }

        return [.. rebaixados, .. processadosBusca];
    }

    private async Task<TrackedEpisode> BuscarEEnfileirarEpisodioInternoAsync(
        TrackedEpisode ep,
        IReadOnlyList<ReleaseCandidate>? lancamentosCache,
        DateTimeOffset? agoraUtc,
        bool forcarFuturo,
        Dictionary<string, IReadOnlyList<ReleaseCandidate>>? cacheBuscaCiclo,
        IReadOnlyList<string>? aliasesPreCarregados,
        CancellationToken ct,
        bool ignorarEsperaBackoff)
    {
        var refUtc = (agoraUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var liberado = Formatadores.EpisodioLiberadoParaBusca(ep.AiringAtUtc, refUtc);
        if (!forcarFuturo && !liberado)
        {
            return RebaixarParaAguardando(ep);
        }

        if (!ignorarEsperaBackoff && !forcarFuturo && !PoliticaBackoffBusca.PodeTentarBuscaAutomatica(ep, refUtc))
        {
            return ep;
        }

        var obra = _repo.ObterObra(ep.AnilistId);
        if (obra is null)
        {
            return ep;
        }

        var batchExistente = await CoordenadorBatchesService.EncontrarBatchExistenteObraAsync(
            _repo, _downloader, ep.AnilistId, ep.EpisodeNumber, ct).ConfigureAwait(false);
        if (!string.IsNullOrEmpty(batchExistente))
        {
            var epReuso = ep with
            {
                Status = EpisodeStatus.Baixando,
                TorrentHash = batchExistente,
                RetryCount = 0,
                LastAttemptAtUtc = null,
                ErrorMessage = null,
            };
            var salvoReuso = PersistenciaEpisodioHelper.SalvarPosIoPreservandoEstado(_repo, epReuso);
            if (salvoReuso is null)
            {
                return ep;
            }
            await CoordenadorBatchesService.SincronizarPrioridadesSeletivasAsync(
                _repo, _downloader, ep.AnilistId, batchExistente, ct).ConfigureAwait(false);
            return salvoReuso;
        }

        var canonical = obra.CanonicalTitle;
        var profile = obra.Profile;
        var aliasesRepo = aliasesPreCarregados ?? _repo.ObterAliases(ep.AnilistId);
        var aliases = SeletorReleasesService.CombinarAliases(obra, aliasesRepo, profile);
        var seasonNum = ReleaseSanitizacao.ExtrairTemporadaObra(canonical, aliases);
        var buscarTermoAsync = CriarBuscadorCacheado(cacheBuscaCiclo);

        var acumulados = new List<ReleaseCandidate>(lancamentosCache ?? []);
        if (profile.PreferirDublado)
        {
            var dublados = await _indexer.BuscarDubladoAsync(canonical, 50, ct, ep.EpisodeNumber).ConfigureAwait(false);
            acumulados = SeletorReleasesService.AcumularCandidatosUnicos(acumulados, dublados);
        }
        var (candidato, _) = SeletorReleasesService.RanquearMelhorRelease(
            acumulados, canonical, aliases, ep.EpisodeNumber, profile);

        if (!SeletorReleasesService.EhReleaseIdeal(candidato, profile))
        {
            var termosGerais = SeletorReleasesService.GerarTermosBusca(canonical, aliases);
            var termosEp = SeletorReleasesService.GerarTermosBuscaEpisodio(canonical, aliases, ep.EpisodeNumber, seasonNum);
            foreach (var termo in termosGerais.Concat(termosEp))
            {
                var encontrados = await buscarTermoAsync(termo, ct).ConfigureAwait(false);
                acumulados = SeletorReleasesService.AcumularCandidatosUnicos(acumulados, encontrados);
                (candidato, _) = SeletorReleasesService.RanquearMelhorRelease(
                    acumulados, canonical, aliases, ep.EpisodeNumber, profile);
                if (SeletorReleasesService.EhReleaseIdeal(candidato, profile))
                {
                    break;
                }
            }
        }

        if (candidato is null || string.IsNullOrEmpty(candidato.MagnetUrl))
        {
            return _processadorLegendas.RegistrarFalhaBusca(
                ep, "Nenhum release compatível encontrado até o momento.", refUtc);
        }

        if (candidato.Fonte is FonteRelease.AnimeFire && _downloaderDireto is not null
            && candidato.MagnetUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            var pastaDireta = CaminhosPipeline.ObterPastaTempDownloads(_libraryDir, canonical, _tempDownloadsDir);
            _fs.GarantirDiretorio(pastaDireta);
            var destino = Path.Combine(pastaDireta, $"{CaminhosPipeline.SanitizarNomePasta(canonical)} - {ep.EpisodeNumber:0.##}.m3u8");
            if (await _downloaderDireto.BaixarAsync(candidato.MagnetUrl, destino, ct).ConfigureAwait(false))
            {
                var pronto = ep with
                {
                    Status = EpisodeStatus.ProntoParaAssistir,
                    TorrentHash = null,
                    RawFilePath = destino,
                    RetryCount = 0,
                    LastAttemptAtUtc = null,
                    ErrorMessage = null,
                };
                return PersistenciaEpisodioHelper.SalvarPosIoPreservandoEstado(_repo, pronto) ?? pronto;
            }
            return _processadorLegendas.RegistrarFalhaBusca(
                ep, "Falha ao baixar playlist HLS dublado do AnimeFire.", refUtc);
        }

        if (!await DownloaderDisponivelAsync(ct).ConfigureAwait(false))
        {
            return MarcarAguardandoDownloader(ep);
        }

        var caminhoTemp = CaminhosPipeline.ObterPastaTempDownloads(_libraryDir, canonical, _tempDownloadsDir);
        _fs.GarantirDiretorio(caminhoTemp);
        var infoHash = await _downloader.AdicionarTorrentAsync(candidato.MagnetUrl, caminhoTemp, null, ct)
            .ConfigureAwait(false);
        if (string.IsNullOrEmpty(infoHash))
        {
            if (!await DownloaderDisponivelAsync(ct).ConfigureAwait(false))
            {
                return MarcarAguardandoDownloader(ep);
            }
            return _processadorLegendas.RegistrarFalhaBusca(
                ep, "Falha ao enviar torrent para o qBittorrent.", refUtc);
        }

        var epBaixando = ep with
        {
            Status = EpisodeStatus.Baixando,
            TorrentHash = infoHash,
            RetryCount = 0,
            LastAttemptAtUtc = null,
            ErrorMessage = null,
        };
        return PersistenciaEpisodioHelper.SalvarPosIoPreservandoEstado(_repo, epBaixando) ?? epBaixando;
    }

    private Func<string, CancellationToken, Task<IReadOnlyList<ReleaseCandidate>>> CriarBuscadorCacheado(
        Dictionary<string, IReadOnlyList<ReleaseCandidate>>? cacheCiclo)
    {
        var memoria = cacheCiclo ?? new Dictionary<string, IReadOnlyList<ReleaseCandidate>>(StringComparer.OrdinalIgnoreCase);
        return async (termo, ct) =>
        {
            var chave = termo.Trim().ToLowerInvariant();
            if (!memoria.TryGetValue(chave, out var resultados))
            {
                resultados = await _indexer.BuscarPorTermoAsync(termo, 50, ct).ConfigureAwait(false);
                memoria[chave] = resultados;
            }
            return resultados;
        };
    }

    private async Task<List<TrackedEpisode>> ProcessarBuscaObraAsync(
        int aid,
        List<TrackedEpisode> epsObra,
        IReadOnlyList<ReleaseCandidate> cacheRss,
        Dictionary<string, IReadOnlyList<ReleaseCandidate>> cacheCiclo,
        IReadOnlyList<string> aliasesObra,
        Func<string, CancellationToken, Task<IReadOnlyList<ReleaseCandidate>>> buscarTermoAsync,
        DateTimeOffset refUtc,
        CancellationToken ct)
    {
        var obra = _repo.ObterObra(aid);
        var processados = new List<TrackedEpisode>();
        var epsSemReuso = new List<TrackedEpisode>();

        foreach (var ep in epsObra)
        {
            var batchAtivo = await CoordenadorBatchesService.EncontrarBatchExistenteObraAsync(
                _repo, _downloader, aid, ep.EpisodeNumber, ct).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(batchAtivo))
            {
                var epVinc = ep with
                {
                    Status = EpisodeStatus.Baixando,
                    TorrentHash = batchAtivo,
                    RetryCount = 0,
                    LastAttemptAtUtc = null,
                    ErrorMessage = null,
                };
                _repo.SalvarEpisodio(epVinc);
                await CoordenadorBatchesService.SincronizarPrioridadesSeletivasAsync(
                    _repo, _downloader, aid, batchAtivo, ct).ConfigureAwait(false);
                processados.Add(epVinc);
            }
            else
            {
                epsSemReuso.Add(ep);
            }
        }

        List<TrackedEpisode> epsRestantes;
        if (obra is not null && epsSemReuso.Count > 0)
        {
            var (vinculadosBatch, restantes) = await CoordenadorBatchesService.TentarEnfileirarBatchParaObraAsync(
                _repo,
                _downloader,
                _fs,
                _libraryDir,
                obra,
                epsSemReuso,
                cacheRss,
                buscarTermoAsync,
                _tempDownloadsDir,
                ct,
                aliasesObra).ConfigureAwait(false);
            processados.AddRange(vinculadosBatch);
            epsRestantes = restantes;
        }
        else
        {
            epsRestantes = epsSemReuso;
        }

        foreach (var ep in epsRestantes)
        {
            processados.Add(await BuscarEEnfileirarEpisodioInternoAsync(
                ep, cacheRss, refUtc, forcarFuturo: false, cacheCiclo, aliasesObra, ct, ignorarEsperaBackoff: false)
                .ConfigureAwait(false));
        }
        return processados;
    }
}
