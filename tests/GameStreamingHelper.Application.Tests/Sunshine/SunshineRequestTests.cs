using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain;
using GameStreamingHelper.Domain.Programs;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Sunshine;

/// <summary>E52b: the app and the auxiliary understand each other (ADR 0017, section 12).</summary>
public sealed class SunshineRequestTests
{
    private const string Sid = "S-1-5-21-1000-2000-3000-1001";
    private const string ProgramFiles = @"C:\Program Files";
    private static readonly SunshineFiles _files = new("a = 1\n", """{"apps":[]}""");

    [Theory]
    [InlineData(SunshineParts.Screen, "screen")]
    [InlineData(SunshineParts.Commands, "commands")]
    [InlineData(SunshineParts.Video, "video")]
    [InlineData(SunshineParts.Controller, "controller")]
    [InlineData(SunshineParts.Log, "log")]
    [InlineData(SunshineParts.App, "app")]
    [InlineData(SunshineParts.All, "screen app commands rescue controller log video")]
    [InlineData(SunshineParts.App | SunshineParts.RescueGreen | SunshineParts.PlayniteOwnOther, "app playniteownother rescuegreen")]
    public void O_pedido_so_leva_a_conta_a_impressao_dos_arquivos_e_nomes(SunshineParts parts, string expected)
    {
        string arguments = SunshineRequest.Apply(Sid, _files, parts);

        arguments.ShouldBe($"set-up-sunshine {Sid} {_files.Fingerprint} {expected}");
        SunshineSetupContract.ReadApply(arguments.Split(' ')[1..]).ShouldBe((Sid, _files.Fingerprint, parts));
    }

    [Fact]
    public void Toda_parte_que_existe_pode_ser_pedida() =>
        SunshineSetupContract.EachPart.Concat(SunshineCovers.Each).ShouldBe(Enum.GetValues<SunshineParts>().Where(part => part is not (SunshineParts.None or SunshineParts.All)), ignoreOrder: true);

    [Fact]
    public void O_pedido_de_desfazer_so_leva_a_conta_e_a_impressao()
    {
        string arguments = SunshineRequest.Undo(Sid, _files);

        arguments.ShouldBe($"undo-sunshine {Sid} {_files.Fingerprint}");
        SunshineSetupContract.ReadUndo(arguments.Split(' ')[1..]).ShouldBe((Sid, _files.Fingerprint));
    }

    [Theory]
    [InlineData()]
    [InlineData(Sid)]
    [InlineData(Sid, "ABC")]
    [InlineData(Sid, "ABC", "")]
    [InlineData(Sid, "ABC", "Screen")]
    [InlineData(Sid, "ABC", "all")]
    [InlineData(Sid, "ABC", "none")]
    [InlineData(Sid, "ABC", "screen", "screen")]
    [InlineData(Sid, "ABC", "rescuebrand", "rescuegreen")]
    [InlineData(Sid, "ABC", "playnitebrand", "playniteown")]
    [InlineData(Sid, "ABC", "rescueown")]
    [InlineData(Sid, "ABC", "screen", "commands", "gamepad")]
    [InlineData(Sid, "ABC", "screen", @"C:\Users\Public\evil.exe")]
    public void Qualquer_outra_coisa_e_recusada(params string[] arguments) => SunshineSetupContract.ReadApply(arguments).ShouldBeNull();

    [Fact]
    public void A_impressao_muda_com_qualquer_um_dos_arquivos()
    {
        string[] all =
        [
            new SunshineFiles("ab", "c").Fingerprint,
            new SunshineFiles("a", "bc").Fingerprint,
            new SunshineFiles("abc", "").Fingerprint,
            new SunshineFiles("abc", null).Fingerprint,
            new SunshineFiles("", "abc").Fingerprint,
        ];

        all.Distinct().Count().ShouldBe(all.Length);
        all.ShouldAllBe(one => one.Length == 64 && one.All(char.IsAsciiHexDigitUpper));
        new SunshineFiles("ab", "c").Fingerprint.ShouldBe(all[0]);
    }

    [Fact]
    public void Arquivo_que_falta_e_arquivo_vazio_nao_sao_a_mesma_coisa()
    {
        SunshineFiles.From(_ => null).ShouldBe(new SunshineFiles(string.Empty, null));
        SunshineFiles.From(_ => []).ShouldBe(new SunshineFiles(string.Empty, string.Empty));
        SunshineFiles.From(name => name == "sunshine.conf" ? [0xFF] : null).ShouldBeNull();
        SunshineFiles.From(name => name == "apps.json" ? [0xE9] : null).ShouldBeNull();
    }

    [Fact]
    public void Os_apps_de_outro_arquivo_nem_sao_lidos() =>
        SunshineFiles.From(name => name == "sunshine.conf" ? "file_apps = x.json"u8.ToArray() : throw new IOException())!.Apps.ShouldBeNull();

    [Theory]
    [InlineData(@"""C:\Program Files\Sunshine\tools\sunshinesvc.exe""", @"C:\Program Files\Sunshine\config")]
    [InlineData(@"c:\program files\Sunshine\TOOLS\sunshinesvc.exe", @"c:\program files\Sunshine\config")]
    [InlineData(@"C:\Program Files\Streaming\Sunshine\tools\sunshinesvc.exe", @"C:\Program Files\Streaming\Sunshine\config")]
    // Elsewhere any program could change the folder.
    [InlineData(@"D:\Sunshine\tools\sunshinesvc.exe", null)]
    [InlineData(@"C:\Program Files (x86)\Sunshine\tools\sunshinesvc.exe", null)]
    [InlineData(@"C:\Program Files\..\Users\Public\tools\sunshinesvc.exe", null)]
    [InlineData(@"C:\Program Files\Sunshine/../../Users/tools\sunshinesvc.exe", null)]
    [InlineData(@"%ProgramFiles%\Sunshine\tools\sunshinesvc.exe", null)]
    [InlineData(@"C:\Program Files\tools\sunshinesvc.exe", null)]
    [InlineData(@"C:\Program Files\Apollo\tools\apollosvc.exe", null)]
    [InlineData(@"""C:\Program Files\Sunshine\tools\sunshinesvc.exe"" -x", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void So_vale_o_Sunshine_instalado_em_Program_Files(string? service, string? expected) =>
        SunshineSetupContract.ConfigFolderOf(service, ProgramFiles).ShouldBe(expected);

    [Fact]
    public void O_registro_das_mudancas_volta_igual()
    {
        SunshineChange[] changes =
        [
            new(SunshineChangeKind.Option, "dd_configuration_option", "ensure_active", "disabled"),
            new(SunshineChangeKind.Preparation, null, "a \"b\" ç", "c", null, "d", WasElevated: true),
            new(SunshineChangeKind.Command, "Playnite", "x", "y"),
        ];

        SunshineSetupContract.ReadRecord(SunshineSetupContract.WriteRecord(changes)).ShouldBe(changes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("null")]
    [InlineData("""{"Version":2,"Changes":[]}""")]
    [InlineData("""{"Version":1}""")]
    [InlineData("""{"Version":1,"Changes":[{"Kind":"Other"}]}""")]
    public void Registro_que_nao_se_entende_nao_vale(string text) => SunshineSetupContract.ReadRecord(text).ShouldBeNull();

    [Fact]
    public void Cada_resposta_do_auxiliar_tem_um_significado()
    {
        SunshineRequest.OutcomeOf(null).ShouldBe(SunshineSetupOutcome.NotAllowed);
        SunshineRequest.OutcomeOf((int)ElevatedCloseSetupExitCode.OtherAccount).ShouldBe(SunshineSetupOutcome.OtherAccount);
        Enum.GetValues<SunshineSetupExitCode>().ToDictionary(code => code, code => SunshineRequest.OutcomeOf((int)code)).ShouldBe(new Dictionary<SunshineSetupExitCode, SunshineSetupOutcome>
        {
            [SunshineSetupExitCode.Done] = SunshineSetupOutcome.Done,
            [SunshineSetupExitCode.DoneInPart] = SunshineSetupOutcome.DoneInPart,
            [SunshineSetupExitCode.NotFound] = SunshineSetupOutcome.NoSunshine,
            [SunshineSetupExitCode.Changed] = SunshineSetupOutcome.Changed,
            [SunshineSetupExitCode.StreamOn] = SunshineSetupOutcome.StreamOn,
            [SunshineSetupExitCode.Unreadable] = SunshineSetupOutcome.NotUnderstood,
            [SunshineSetupExitCode.ProgramMissing] = SunshineSetupOutcome.ProgramMissing,
            [SunshineSetupExitCode.NotStopped] = SunshineSetupOutcome.Failed,
            [SunshineSetupExitCode.NotWritten] = SunshineSetupOutcome.Failed,
            [SunshineSetupExitCode.NotStarted] = SunshineSetupOutcome.Failed,
            [SunshineSetupExitCode.NothingToUndo] = SunshineSetupOutcome.Done,
            [SunshineSetupExitCode.NotPutBack] = SunshineSetupOutcome.LeftInPart,
            [SunshineSetupExitCode.NotRunning] = SunshineSetupOutcome.SunshineClosed,
        });
        int[] others = [.. Enum.GetValues<ElevatedCloseSetupExitCode>().Where(code => code is not (ElevatedCloseSetupExitCode.Done or ElevatedCloseSetupExitCode.OtherAccount)).Select(code => (int)code), 1, -1, unchecked((int)0xC0000005)];
        others.ShouldAllBe(code => SunshineRequest.OutcomeOf(code) == SunshineSetupOutcome.Failed);
    }

    // Protocol cannot see where the names live.
    [Fact]
    public void A_pasta_e_os_programas_sao_os_do_app()
    {
        SunshineSetupContract.ProgramsFolder.ShouldBe(FixedProgramRule.FolderName);
        ComponentSetupContract.DataFolderName.ShouldBe(ProductName.Id);
        var plan = SunshineSetup.Plan(string.Empty, """{"apps":[{"name":"P","cmd":"SunshineHelper.LaunchWait.exe Playnite.FullscreenApp.exe"}]}""", @"D:\b", SunshineParts.Commands)!;
        plan.Changes.Select(change => change.After).ShouldBe([$"\"D:\\b\\{ProductName.LaunchWaitProgram}.exe\" Playnite.FullscreenApp.exe", $"\"D:\\b\\{ProductName.TriggerProgram}.exe\" start"]);
    }
}
