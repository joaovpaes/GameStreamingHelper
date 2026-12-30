using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Application.Tests.Updates;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Sunshine;

/// <summary>E13g: the picture Moonlight shows for Playnite and for the rescue mode (docs/adr/0027, decision of E13g).</summary>
public sealed class SunshineCoverTests
{
    private const string Folder = @"C:\Data\bin";
    private const string Mine = """ "image-path": "D:\\Fotos\\minha.png",""";

    private static readonly SunshineParts[] _playnite = [SunshineParts.PlayniteBrand, SunshineParts.PlayniteGreen, SunshineParts.PlayniteScreen];
    private static readonly SunshineParts[] _rescue = [SunshineParts.RescueBrand, SunshineParts.RescueGreen, SunshineParts.RescueScreen];

    [Fact]
    public void Um_aplicativo_novo_ja_nasce_com_a_capa_escolhida_ou_com_a_primeira()
    {
        PictureOf(Plan("[]", SunshineParts.App)).ShouldBe(@"C:\Data\bin\covers\playnitebrand.png");
        PictureOf(Plan("[]", SunshineParts.Rescue)).ShouldBe(@"C:\Data\bin\covers\rescuebrand.png");
        foreach (var (part, cover) in _playnite.Select(cover => (SunshineParts.App, cover)).Concat(_rescue.Select(cover => (SunshineParts.Rescue, cover))))
        {
            var plan = Plan("[]", part | cover);

            PictureOf(plan).ShouldBe($@"C:\Data\bin\covers\{cover.ToString().ToLowerInvariant()}.png");
            plan.Changes.ShouldNotContain(change => change.Kind == SunshineChangeKind.Cover, "it comes with the application");
            Undo(plan).ShouldBe(InFile("[]"));
        }
    }

    [Theory]
    [InlineData("", null)]
    [InlineData(""" "image-path": "",""", "")]
    [InlineData(Mine, @"D:\Fotos\minha.png")]
    public void O_que_ja_existe_troca_de_capa_e_desfazer_devolve_a_de_antes(string picture, string? before)
    {
        string list = "[{\"name\": \"Desktop\"}, {" + picture + "\"name\": \"Sala\", \"cmd\": \"Playnite.FullscreenApp.exe\"}]";

        var plan = Plan(list, SunshineParts.PlayniteGreen | SunshineParts.RescueGreen);

        var change = plan.Changes.ShouldHaveSingleItem();
        change.ShouldBe(new SunshineChange(SunshineChangeKind.Cover, "Sala", before, @"C:\Data\bin\covers\playnitegreen.png"));
        SunshineSetup.PartOf(change).ShouldBe(SunshineParts.PlayniteGreen);
        PictureOf(plan).ShouldBe(change.After);
        SunshineSetup.Plan(string.Empty, plan.Apps, Folder, SunshineParts.PlayniteGreen)!.Changes.ShouldBeEmpty();
        Undo(plan).ShouldBe(InFile(list));
    }

    [Fact]
    public void Sem_escolha_a_capa_da_pessoa_fica() =>
        Plan("[{" + Mine + "\"name\": \"Playnite\", \"cmd\": \"Playnite.FullscreenApp.exe\"}]", SunshineParts.All)
            .Changes.ShouldNotContain(change => change.Kind == SunshineChangeKind.Cover);

    [Fact]
    public void Cada_aplicativo_so_recebe_a_capa_dele()
    {
        string both = Plan("[]", SunshineParts.App | SunshineParts.Rescue).Apps!;

        var plan = SunshineSetup.Plan(string.Empty, both, Folder, SunshineParts.RescueScreen)!;

        plan.Changes.ShouldHaveSingleItem().Name.ShouldBe(SunshineSetup.RescueApp);
        plan.Apps!.ShouldContain("playnitebrand.png");
        SunshineSetup.Undo(string.Empty, plan.Apps, plan.Changes, _ => false)!.Apps.ShouldBe(both);
    }

    // The page of Sunshine writes the application again, in its own order.
    [Theory]
    [InlineData("""{"name": "P", "cmd": "Playnite.FullscreenApp.exe", "image-path": "@"}""", """{"name": "P", "cmd": "Playnite.FullscreenApp.exe"}""")]
    [InlineData("""{"name": "P", "image-path" : "@" , "cmd": "x"}""", """{"name": "P", "cmd": "x"}""")]
    [InlineData("""{"name": "P", "image\u002dpath": "@"}""", """{"name": "P", "image\u002dpath": ""}""")]
    [InlineData("""{"name": "P", "image-path": "outra.png"}""", """{"name": "P", "image-path": "outra.png"}""")]
    public void Desfazer_acha_a_capa_onde_ela_estiver(string now, string expected)
    {
        var change = new SunshineChange(SunshineChangeKind.Cover, "P", null, @"C:\Data\bin\covers\playnitegreen.png");
        string apps = InFile("[" + now.Replace("@", @"C:\\Data\\bin\\covers\\playnitegreen.png", StringComparison.Ordinal) + "]");

        SunshineSetup.Undo(string.Empty, apps, [change], _ => false)!.Apps.ShouldBe(InFile("[" + expected + "]"));
    }

    [Fact]
    public void Sem_a_lista_ou_a_pasta_nenhuma_capa_muda()
    {
        SunshineSetup.Plan(string.Empty, null, Folder, SunshineParts.PlayniteGreen)!.Changes.ShouldBeEmpty();
        SunshineSetup.Plan(string.Empty, InFile("[{\"name\": \"P\", \"cmd\": \"Playnite.FullscreenApp.exe\"}]"), @"C:\Users\a$b\bin", SunshineParts.PlayniteGreen)!
            .Changes.ShouldBeEmpty();
        SunshineSetup.Plan(string.Empty, "{", Folder, SunshineParts.PlayniteGreen).ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("desktop.png")]
    [InlineData(@"D:\Fotos\playnitegreen.png")]
    [InlineData(@"C:\Data\bin\covers\outra.png")]
    public void Outra_imagem_nao_passa_por_uma_das_capas(string? path) => SunshineCovers.At(path).ShouldBe(SunshineParts.None);

    [Fact]
    public void As_capas_sao_postas_uma_vez_so_e_uma_falha_nao_atrapalha()
    {
        var covers = new Covers { Breaks = new UnauthorizedAccessException() };
        var log = new UpdateLog();
        var service = new SunshineSetupService(new FakeSunshine(Folder), Folder, () => true, () => false, log, covers: covers);

        service.Look();
        service.Foresee(withSunshine: true, withViGEmBus: true, withPlaynite: true);

        covers.Times.ShouldBe(1);
        service.State.ShouldNotBeNull();
        log.Events.ShouldBe([DiagnosticEvents.SunshineSetupFailed]);
    }

    private static SunshinePlan Plan(string list, SunshineParts parts) => SunshineSetup.Plan(string.Empty, InFile(list), Folder, parts)!;

    private static string? Undo(SunshinePlan plan) => SunshineSetup.Undo(string.Empty, plan.Apps, plan.Changes, _ => false)!.Apps;

    private static string InFile(string list) => "{\"apps\": " + list + "}";

    /// <summary>Of the last application, as Sunshine reads it.</summary>
    private static string? PictureOf(SunshinePlan plan)
    {
        using var list = System.Text.Json.JsonDocument.Parse(plan.Apps!);
        return list.RootElement.GetProperty("apps").EnumerateArray().Last().GetProperty("image-path").GetString();
    }

    private sealed class Covers : ISunshineCovers
    {
        public int Times { get; private set; }

        public Exception? Breaks { get; init; }

        public void Put()
        {
            Times++;
            if (Breaks is { } problem)
            {
                throw problem;
            }
        }
    }
}
