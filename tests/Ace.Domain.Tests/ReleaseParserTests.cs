using Ace.Domain;

namespace Ace.Domain.Tests;

public sealed class ReleaseParserTests
{
    [Fact]
    public void ParseRelease_IgnoraNumerosTecnicosComoDdp20EH264()
    {
        var raw = "[SubsPlease] Dungeon Meshi - 07 (1080p) [DDP 2.0 H.264 10bit 2024] [ABCD1234].mkv";
        var cand = ReleaseParser.ParseRelease(raw);

        Assert.NotNull(cand);
        Assert.False(cand!.IsBatch);
        Assert.Equal(7.0, cand.EpisodeNumber);
        Assert.Equal("SubsPlease", cand.Group);
        Assert.Equal("1080p", cand.Resolution);
        Assert.Equal("x264", cand.Codec);
    }

    [Theory]
    [InlineData("[Erai-raws] Sousou no Frieren - 01-28 (1080p) [Batch]", 1.0, 28.0)]
    [InlineData("[SubsPlease] Jujutsu Kaisen S02E01-E23 (1080p) [HEVC]", 1.0, 23.0)]
    public void ParseRelease_DetectaBatchENaoCasaComoEpisodioUnico(string raw, double iniEsperado, double fimEsperado)
    {
        Assert.Null(ReleaseParser.ExtrairNumeroEpisodio(raw));

        var cand = ReleaseParser.ParseRelease(raw);
        Assert.NotNull(cand);
        Assert.True(cand!.IsBatch);
        Assert.Equal(iniEsperado, cand.EpisodeStart);
        Assert.Equal(fimEsperado, cand.EpisodeEnd);
    }

    [Fact]
    public void CorrespondeAoAnime_ValidaTemporadaEstritamenteEMultiTemporada()
    {
        Assert.False(ReleaseParser.CorrespondeAoAnime(
            "Oshi no Ko",
            "Oshi no Ko",
            rawTitle: "[SubsPlease] Oshi no Ko S02E03 (1080p)"));

        Assert.True(ReleaseParser.CorrespondeAoAnime(
            "Oshi no Ko",
            "Oshi no Ko 2nd Season",
            rawTitle: "[SubsPlease] Oshi no Ko S02E03 (1080p)"));

        Assert.True(ReleaseParser.CorrespondeAoAnime(
            "Re Zero",
            "Re Zero II",
            rawTitle: "[Judas] Re Zero S01-S02 Complete"));
    }

    [Fact]
    public void CalcularPontuacaoPerfil_PriorizaPtBrEMultiSubSobreEngSubEEngDub()
    {
        var profile = new SearchProfile(preferredGroups: ["SubsPlease"], resolution: "1080p");

        var ptBr = ReleaseParser.ParseRelease("[SubsPlease] Anime X - 01 (1080p) [PT-BR]")!;
        var multi = ReleaseParser.ParseRelease("[SubsPlease] Anime X - 01 (1080p) [Multi-Sub]")!;
        var engSub = ReleaseParser.ParseRelease("[SubsPlease] Anime X - 01 (1080p) [English Sub]")!;
        var engDub = ReleaseParser.ParseRelease("[SubsPlease] Anime X - 01 (1080p) [English Dub]")!;

        var sPt = ReleaseParser.CalcularPontuacaoPerfil(ptBr, profile);
        var sMulti = ReleaseParser.CalcularPontuacaoPerfil(multi, profile);
        var sEngSub = ReleaseParser.CalcularPontuacaoPerfil(engSub, profile);
        var sEngDub = ReleaseParser.CalcularPontuacaoPerfil(engDub, profile);

        Assert.True(sPt > sMulti);
        Assert.True(sMulti > sEngSub);
        Assert.True(sEngSub > sEngDub);
    }

    [Theory]
    [InlineData("[SoulBR] Anime X - 01 [Dublado] PT-BR 1080p")]
    [InlineData("[AniDub] Anime X - 01 PT-BR Dub 720p")]
    [InlineData("[LegendasBR] Anime X - 01 (Dublado) 1080p")]
    [InlineData("[JudasBR] Anime X - 01 1080p")]
    public void ParseRelease_DetectaDubladoPt(string raw)
    {
        var cand = ReleaseParser.ParseRelease(raw)!;
        Assert.True(cand.IsDubladoPt);
        Assert.True(cand.HasPtSub);
        Assert.False(cand.IsEnglishDubOnly);
    }

    [Fact]
    public void CalcularPontuacaoPerfil_PreferirDubladoElevaDubladoAcimaDeFansub()
    {
        var profile = new SearchProfile(preferredGroups: ["SubsPlease"], resolution: "1080p", preferirDublado: true);
        var dublado = ReleaseParser.ParseRelease("[SoulBR] Anime X - 01 [Dublado] PT-BR 1080p")!;
        var fansub = ReleaseParser.ParseRelease("[SubsPlease] Anime X - 01 (1080p) [PT-BR]")!;
        Assert.True(ReleaseParser.CalcularPontuacaoPerfil(dublado, profile)
            > ReleaseParser.CalcularPontuacaoPerfil(fansub, profile));
    }

    [Fact]
    public void AtendePerfil_IgnoraRecapQuandoRecapPolicyIgnorar()
    {
        var profileIgnorar = new SearchProfile(recapPolicy: RecapPolicy.Ignorar);
        var profileBaixar = new SearchProfile(recapPolicy: RecapPolicy.BaixarSeparado);
        var recap = ReleaseParser.ParseRelease("[SubsPlease] Anime X - 04.5 (1080p)")!;

        Assert.True(recap.IsRecap);
        Assert.False(ReleaseParser.AtendePerfil(recap, profileIgnorar, estrito: false));
        Assert.True(ReleaseParser.AtendePerfil(recap, profileBaixar, estrito: false));
    }

    [Theory]
    [InlineData("[SubsPlease] Kaiju No. 8 - 09 (1080p) [ABCD1234].mkv", 9.0, "Kaiju No. 8")]
    [InlineData("[SubsPlease] Steins;Gate 0 - 01 (1080p).mkv", 1.0, "Steins;Gate 0")]
    [InlineData("[Erai-raws] 86 - 05 [1080p].mkv", 5.0, "86")]
    [InlineData("[SubsPlease] Mob Psycho 100 - 12 (1080p).mkv", 12.0, "Mob Psycho 100")]
    [InlineData("[SubsPlease] Tokyo 24-ku - 25 (1080p).mkv", 25.0, "Tokyo 24-ku")]
    public void ParseRelease_TitulosTerminadosEmNumeroNaoSaoFalsoBatchEPreservamTitulo(
        string raw,
        double epEsperado,
        string tituloEsperado)
    {
        var epExtraido = ReleaseParser.ExtrairNumeroEpisodio(raw);
        Assert.Equal(epEsperado, epExtraido);

        var cand = ReleaseParser.ParseRelease(raw);
        Assert.NotNull(cand);
        Assert.False(cand!.IsBatch);
        Assert.Equal(epEsperado, cand.EpisodeNumber);
        Assert.Equal(ReleaseParser.NormalizarTexto(tituloEsperado), ReleaseParser.NormalizarTexto(cand.ParsedTitle));
    }

    [Theory]
    [InlineData("[SubsPlease] Sousou no Frieren (01-28) (1080p) [Batch]", 1.0, 28.0)]
    [InlineData("[Judas] Kaiju No. 8 - S01 (01-12) [1080p]", 1.0, 12.0)]
    [InlineData("[Erai-raws] Anime - 01 ~ 12 [1080p]", 1.0, 12.0)]
    [InlineData("[Erai-raws] Anime E01-E12 [1080p]", 1.0, 12.0)]
    [InlineData("[Erai-raws] Anime Episodes 01-12 [1080p]", 1.0, 12.0)]
    public void ParseRelease_PreservaDeteccaoDeBatchesLegitimos(string raw, double iniEsperado, double fimEsperado)
    {
        Assert.Null(ReleaseParser.ExtrairNumeroEpisodio(raw));

        var cand = ReleaseParser.ParseRelease(raw);
        Assert.NotNull(cand);
        Assert.True(cand!.IsBatch);
        Assert.Equal(iniEsperado, cand.EpisodeStart);
        Assert.Equal(fimEsperado, cand.EpisodeEnd);
    }

    [Theory]
    [InlineData("One Piece", "86", "[SubsPlease] One Piece - 86 (1080p).mkv")]
    [InlineData("Steins;Gate", "Gate", "[SubsPlease] Steins;Gate - 01 (1080p).mkv")]
    [InlineData("Naruto Shippuden", "Naruto", "[SubsPlease] Naruto Shippuden - 01 (1080p).mkv")]
    [InlineData("Boruto - Naruto Next Generations", "Naruto", "[SubsPlease] Boruto - Naruto Next Generations - 01 (1080p).mkv")]
    [InlineData("Attack on Titan The Final Season", "Attack on Titan", "[SubsPlease] Attack on Titan The Final Season - 01 (1080p).mkv")]
    [InlineData("Spy x Family Part 2", "Spy x Family", "[SubsPlease] Spy x Family Part 2 - 01 (1080p).mkv")]
    [InlineData("Spy x Family Cour 2", "Spy x Family", "[SubsPlease] Spy x Family Cour 2 - 01 (1080p).mkv")]
    [InlineData("Spy x Family 2nd Cour", "Spy x Family", "[SubsPlease] Spy x Family 2nd Cour - 01 (1080p).mkv")]
    public void CorrespondeAoAnime_RejeitaSubstringLivreEColisaoDeParteOuFinalSeason(
        string candTitle,
        string canonicalTitle,
        string rawTitle)
    {
        Assert.False(ReleaseParser.CorrespondeAoAnime(candTitle, canonicalTitle, rawTitle: rawTitle));
    }

    [Fact]
    public void CorrespondeAoAnime_SuportaPartCourFinalSeasonETitulosBilingues()
    {
        // Obra com alias Part 2 casa release Part 2 / Cour 2 e rejeita S1 pura.
        Assert.True(ReleaseParser.CorrespondeAoAnime(
            "Spy x Family Part 2",
            "Spy x Family",
            aliases: ["Spy x Family Part 2"],
            rawTitle: "[SubsPlease] Spy x Family Part 2 - 01 (1080p).mkv"));

        Assert.True(ReleaseParser.CorrespondeAoAnime(
            "Spy x Family 2nd Cour",
            "Spy x Family Part 2",
            rawTitle: "[SubsPlease] Spy x Family 2nd Cour - 01 (1080p).mkv"));

        Assert.False(ReleaseParser.CorrespondeAoAnime(
            "Spy x Family",
            "Spy x Family",
            aliases: ["Spy x Family Part 2"],
            rawTitle: "[SubsPlease] Spy x Family - 01 (1080p).mkv"));

        // Obra Final Season casa release Final Season e rejeita S1 pura.
        Assert.True(ReleaseParser.CorrespondeAoAnime(
            "Attack on Titan The Final Season",
            "Shingeki no Kyojin: The Final Season",
            aliases: ["Attack on Titan: The Final Season"],
            rawTitle: "[SubsPlease] Attack on Titan The Final Season - 01 (1080p).mkv"));

        Assert.False(ReleaseParser.CorrespondeAoAnime(
            "Attack on Titan",
            "Attack on Titan: The Final Season",
            rawTitle: "[SubsPlease] Attack on Titan - 01 (1080p).mkv"));

        // Título bilíngue separado por | ou /.
        Assert.True(ReleaseParser.CorrespondeAoAnime(
            "Kimetsu no Yaiba",
            "Demon Slayer",
            rawTitle: "[Judas] Kimetsu no Yaiba | Demon Slayer - 05 (1080p).mkv"));

        Assert.True(ReleaseParser.CorrespondeAoAnime(
            "86",
            "86",
            rawTitle: "[Erai-raws] 86 - 05 [1080p].mkv"));
    }

    [Fact]
    public void AtendePerfil_RejeitaGrupoAusenteEmModoEstritoERejeitaEnglishDubOnly()
    {
        var profile = new SearchProfile(preferredGroups: ["SubsPlease", "Erai-raws"], resolution: "1080p");

        var semGrupo = ReleaseParser.ParseRelease("Dungeon Meshi - 03 (1080p).mkv")!;
        Assert.Null(semGrupo.Group);
        Assert.False(ReleaseParser.AtendePerfil(semGrupo, profile, estrito: true));
        Assert.True(ReleaseParser.AtendePerfil(semGrupo, profile, estrito: false));

        var engDub = ReleaseParser.ParseRelease("[SubsPlease] Dungeon Meshi - 03 (1080p) [English Dub].mkv")!;
        Assert.True(engDub.IsEnglishDubOnly);
        Assert.False(ReleaseParser.AtendePerfil(engDub, profile, estrito: false));
        Assert.False(ReleaseParser.AtendePerfil(engDub, profile, estrito: true));
        Assert.True(ReleaseParser.CalcularPontuacaoPerfil(engDub, profile) <= 0);
    }

    [Fact]
    public void ParseRelease_PreservaEvangelion20SemMutilarNumeroDeVersaoDoTitulo()
    {
        var raw = "[SubsPlease] Evangelion 2.0 - 01 (1080p) [FLAC 2.0].mkv";
        var cand = ReleaseParser.ParseRelease(raw);

        Assert.NotNull(cand);
        Assert.False(cand!.IsBatch);
        Assert.Equal(1.0, cand.EpisodeNumber);
        Assert.Contains("2.0", cand.ParsedTitle, StringComparison.Ordinal);
        Assert.True(ReleaseParser.CorrespondeAoAnime(cand.ParsedTitle, "Evangelion 2.0", rawTitle: raw));
    }

    [Fact]
    public void CorrespondeAoAnime_RejeitaTemporadaRomanaCruzadaEResisteAEntradaPatologicaRegex()
    {
        Assert.False(ReleaseParser.CorrespondeAoAnime(
            "Mob Psycho 100 II",
            "Mob Psycho 100",
            rawTitle: "[SubsPlease] Mob Psycho 100 II - 05 (1080p).mkv"));

        Assert.True(ReleaseParser.CorrespondeAoAnime(
            "Mob Psycho 100 II",
            "Mob Psycho 100 II",
            rawTitle: "[SubsPlease] Mob Psycho 100 II - 05 (1080p).mkv"));

        // Entrada patológica com colchetes não fechados não deve causar backtracking catastrófico
        var patologico = "[SubsPlease] " + new string('[', 2000) + " Anime - 01 (1080p).mkv";
        var sw = System.Diagnostics.Stopwatch.StartNew();
        _ = ReleaseParser.ParseRelease(patologico);
        sw.Stop();
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(1));
    }
}
