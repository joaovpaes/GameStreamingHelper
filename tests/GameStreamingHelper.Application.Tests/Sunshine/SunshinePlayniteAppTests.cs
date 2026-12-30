using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Sunshine;

/// <summary>E22b: the application of Sunshine that opens Playnite, made by the app or put through the gate (ADR 0027, decision of E22).</summary>
public sealed class SunshinePlayniteAppTests
{
    private const string Folder = @"C:\Users\José\AppData\Local\GameStreamingHelper\bin";
    private const string Trigger = "\"" + Folder + @"\GameStreamingHelper.Trigger.exe""";
    private const string Gate = "\"" + Folder + @"\GameStreamingHelper.LaunchWait.exe""";
    private const string Playnite = @"""C:\Users\José\AppData\Local\Playnite\Playnite.FullscreenApp.exe""";
    private const string Desktop = """{"name": "Desktop", "image-path": "desktop.png"}""";

    /// <summary>What is written for the new one, as text of a JSON file.</summary>
    private const string New =
        """{"name": "Playnite", "cmd": "\"C:\\Users\\José\\AppData\\Local\\GameStreamingHelper\\bin\\GameStreamingHelper.LaunchWait.exe\" --playnite", """
        + """ "image-path": "C:\\Users\\José\\AppData\\Local\\GameStreamingHelper\\bin\\covers\\playnitebrand.png", """
        + """ "prep-cmd": [{"do": "\"C:\\Users\\José\\AppData\\Local\\GameStreamingHelper\\bin\\GameStreamingHelper.Trigger.exe\" start", "elevated": false, """
        + """ "undo": "\"C:\\Users\\José\\AppData\\Local\\GameStreamingHelper\\bin\\GameStreamingHelper.Trigger.exe\" end"}]}""";

    private static readonly SunshineChange[] _created =
    [
        new(SunshineChangeKind.Application, "Playnite", null, Gate + " --playnite"),
        new(SunshineChangeKind.Preparation, "Playnite", null, Trigger + " start", null, Trigger + " end", IsOfNewApp: true),
    ];

    [Theory]
    [InlineData("[" + Desktop + "]", "[" + Desktop + ", " + New + "]")]
    [InlineData("[]", "[" + New + "]")]
    [InlineData("[ ]", "[" + New + "]")]
    public void Sem_nenhum_que_abra_o_Playnite_o_app_cria_um_com_os_comandos_e_desfazer_o_tira(string before, string after)
    {
        string apps = InFile(before);

        var plan = Plan(apps);

        plan.Changes.ShouldBe(_created);
        plan.Changes.ShouldAllBe(change => SunshineSetup.PartOf(change) == SunshineParts.App);
        plan.Apps!.Replace("  ", " ", StringComparison.Ordinal).ShouldBe(InFile(after).Replace("  ", " ", StringComparison.Ordinal));
        SunshineSetup.Plan(string.Empty, plan.Apps, Folder, SunshineParts.App | SunshineParts.Commands)!.Changes.ShouldBeEmpty("nothing is missing in it");

        var undone = SunshineSetup.Undo(string.Empty, plan.Apps, plan.Changes, _ => false)!;
        undone.Changes.Count.ShouldBe(2);
        undone.Apps.ShouldBe(before == "[ ]" ? InFile("[]") : apps);
    }

    [Theory]
    [InlineData("""{"name": "Sala", "cmd": "\"C:\\Playnite\\Playnite.DesktopApp.exe\" --startfullscreen"}""")]
    [InlineData("""{"name": "Sala", "detached": ["Playnite.FullscreenApp.exe"]}""")]
    [InlineData("""{"name": "Sala", "cmd": "C:\\A\\GameStreamingHelper.LaunchWait.exe --playnite"}""")]
    // The person chose another application for the Trigger.
    [InlineData("""{"name": "Steam", "cmd": "steam.exe", "prep-cmd": [{"do": "C:\\A\\GameStreamingHelper.Trigger.exe start", "undo": ""}]}""")]
    // Two with the same name could not be told apart in Moonlight.
    [InlineData("""{"name": "playnite", "cmd": "C:\\Playnite\\Playnite.DesktopApp.exe"}""")]
    public void Quem_ja_tem_um_nao_ganha_outro(string app) => Plan(InFile("[" + app + "]")).Changes.ShouldBeEmpty();

    [Fact]
    public void Com_o_Trigger_em_todos_os_aplicativos_nenhum_e_criado() =>
        SunshineSetup.Plan("""global_prep_cmd = [{"do":"C:\\A\\GameStreamingHelper.Trigger.exe start","undo":""}]""", InFile("[" + Desktop + "]"), Folder, SunshineParts.App)!
            .Changes.ShouldBeEmpty();

    [Fact]
    public void Sem_a_lista_do_Sunshine_ou_sem_poder_abrir_a_pasta_nada_e_criado()
    {
        SunshineSetup.Plan(string.Empty, null, Folder, SunshineParts.App)!.Changes.ShouldBeEmpty();
        SunshineSetup.Plan(string.Empty, InFile("[]"), @"C:\Users\a$b\bin", SunshineParts.App)!.Changes.ShouldBeEmpty();
        SunshineSetup.Plan(string.Empty, "{", Folder, SunshineParts.App).ShouldBeNull();
        SunshineSetup.Plan(string.Empty, InFile("[]"), Folder, SunshineParts.All & ~(SunshineParts.App | SunshineParts.Rescue))!.Apps.ShouldBe(InFile("[]"));
    }

    [Theory]
    [InlineData("[]", false)]
    [InlineData("""[{"name": "Playnite", "cmd": "x"}]""", true)]
    [InlineData("""[{"name": "PLAYNITE"}]""", true)]
    [InlineData("""[{"name": "Playnite 2"}, {"cmd": "Playnite"}]""", false)]
    public void Diz_quando_o_nome_ja_e_de_outro(string apps, bool expected) => SunshineSetup.HasPlayniteName(InFile(apps)).ShouldBe(expected);

    [Fact]
    public void Diz_que_o_nome_esta_livre_quando_nao_ha_lista() => SunshineSetup.HasPlayniteName(null).ShouldBeFalse();

    [Theory]
    [InlineData(Playnite, Gate + " " + Playnite)]
    [InlineData(Playnite + " --hidesplashscreen", Gate + " " + Playnite + " --hidesplashscreen")]
    [InlineData(@"D:\Meus jogos\Playnite\playnite.fullscreenapp.exe --a ""b c""", Gate + @" ""D:\Meus jogos\Playnite\playnite.fullscreenapp.exe"" --a ""b c""")]
    [InlineData("D:/Playnite/Playnite.FullscreenApp.exe", Gate + " \"D:/Playnite/Playnite.FullscreenApp.exe\"")]
    public void Quem_abre_o_Playnite_direto_passa_pelo_porteiro_e_desfazer_devolve(string command, string expected)
    {
        string apps = InFile("[" + App("Sala", command) + "]");

        var plan = Plan(apps);

        plan.Changes.ShouldHaveSingleItem().ShouldBe(new SunshineChange(SunshineChangeKind.Command, "Sala", command, expected));
        SunshineSetup.PartOf(plan.Changes[0]).ShouldBe(SunshineParts.App);
        Plan(plan.Apps!).Changes.ShouldBeEmpty();
        SunshineSetup.Undo(string.Empty, plan.Apps, plan.Changes, _ => false)!.Apps.ShouldBe(apps);
    }

    [Theory]
    [InlineData(Gate + " " + Playnite)]
    [InlineData(@"C:\A\GameStreamingHelper.LaunchWait.exe " + Playnite)]
    [InlineData("Playnite.FullscreenApp.exe")]
    [InlineData(@"..\Playnite\Playnite.FullscreenApp.exe")]
    [InlineData(@"$(LOCALAPPDATA)\Playnite\Playnite.FullscreenApp.exe")]
    [InlineData(@"C:\$(X)\Playnite.FullscreenApp.exe")]
    [InlineData("cmd /c " + Playnite)]
    [InlineData(@"C:\tools\wait.exe C:\Playnite\Playnite.FullscreenApp.exe")]
    [InlineData(@"C:\tools\wait.exe ..\Playnite\Playnite.FullscreenApp.exe")]
    [InlineData(@"""C:\Playnite\Playnite.DesktopApp.exe"" --startfullscreen")]
    [InlineData(@"C:\Playnite\Playnite.FullscreenApp.exe.bak")]
    public void Qualquer_outro_comando_fica_como_esta(string command) =>
        Plan(InFile("[" + App("Playnite", command) + "]")).Changes.ShouldBeEmpty();

    // The gate would be a program any other can change, run as administrator.
    [Fact]
    public void Aplicativo_de_administrador_fica_como_esta() =>
        Plan(InFile("[" + App("Sala", Playnite, "\"elevated\": true") + "]")).Changes.ShouldBeEmpty();

    [Fact]
    public void Cada_parte_do_mesmo_aplicativo_e_escolhida_sozinha()
    {
        string apps = InFile("[" + App("Sala", Playnite) + "]");

        var both = SunshineSetup.Plan(string.Empty, apps, Folder, SunshineParts.App | SunshineParts.Commands)!;

        both.Changes.Select(SunshineSetup.PartOf).ShouldBe([SunshineParts.App, SunshineParts.Commands]);
        SunshineSetup.Undo(string.Empty, both.Apps, both.Changes, _ => false)!.Changes.Count.ShouldBe(2);
        SunshineSetup.Plan(string.Empty, apps, Folder, SunshineParts.Commands)!.Changes.ShouldHaveSingleItem().Kind.ShouldBe(SunshineChangeKind.Preparation);
    }

    // It is the person's by now.
    [Theory]
    [InlineData("--playnite", "--playnite --meu")]
    [InlineData("\"name\": \"Playnite\"", "\"name\": \"Sala\"")]
    [InlineData("\"name\": \"Playnite\"", "\"name\": \"Playnite\", \"elevated\": true")]
    [InlineData("\"name\": \"Playnite\"", "\"name\": \"Playnite\", \"detached\": [\"meu.exe\"]")]
    [InlineData("\"prep-cmd\": [", "\"prep-cmd\": [{\"do\": \"meu.exe\", \"undo\": \"\"}, ")]
    public void Desfazer_deixa_o_aplicativo_criado_que_a_pessoa_mudou(string from, string to)
    {
        var plan = Plan(InFile("[" + Desktop + "]"));
        string now = plan.Apps!.Replace(from, to, StringComparison.Ordinal);
        now.ShouldNotBe(plan.Apps);

        var undone = SunshineSetup.Undo(string.Empty, now, plan.Changes, _ => false)!;

        undone.Changes.ShouldNotContain(change => change.Kind == SunshineChangeKind.Application);
        SunshineSetup.HasPlayniteName(undone.Apps!.Replace("Sala", "Playnite", StringComparison.Ordinal)).ShouldBeTrue();
    }

    // What the page of Sunshine writes when the person only looks at it and saves.
    [Fact]
    public void Desfazer_tira_o_aplicativo_que_a_pagina_do_Sunshine_salvou_de_novo()
    {
        var plan = Plan(InFile("[" + Desktop + "]"));
        string now = plan.Apps!.Replace(
            "\"name\": \"Playnite\"",
            "\"auto-detach\": true, \"detached\": [], \"elevated\": false, \"exclude-global-prep-cmd\": false, \"name\": \"Playnite\"",
            StringComparison.Ordinal);

        SunshineSetup.Undo(string.Empty, now, plan.Changes, _ => false)!.Apps.ShouldBe(InFile("[" + Desktop + "]"));
    }

    // P3: Sunshine does not open a stream when the program is not there; the gate does.
    [Fact]
    public void Desfazer_nao_volta_para_um_Playnite_que_nao_existe_mais()
    {
        var plan = Plan(InFile("[" + App("Sala", Playnite) + "]"));

        SunshineSetup.Undo(string.Empty, plan.Apps, plan.Changes, path => path == Playnite.Trim('"'))!.Changes.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Trigger")]
    [InlineData("LaunchWait")]
    public void Diz_quando_falta_um_dos_programas_do_aplicativo_novo(string program) =>
        SunshineSetup.RunsWhatIsNotThere(Plan(InFile("[]")), path => path == $@"{Folder}\GameStreamingHelper.{program}.exe").ShouldBeTrue();

    private static SunshinePlan Plan(string apps) => SunshineSetup.Plan(string.Empty, apps, Folder, SunshineParts.App)!;

    private static string InFile(string apps) => $$"""{"env": {"PATH": "$(PATH)"}, "apps": {{apps}}}""";

    private static string App(string name, string command, string more = "\"image-path\": \"\"") =>
        $$"""{"name": "{{name}}", {{more}}, "cmd": "{{command.Replace(@"\", @"\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}}"}""";
}
