using System.Diagnostics;
using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Infrastructure.Components;
using GameStreamingHelper.Infrastructure.Sunshine;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Setup;

/// <summary>
/// The real thing, on a machine of its own that is thrown away afterwards: with one request, the published auxiliary installs a Sunshine that was
/// never there and changes it (docs/adr/0017-fechar-jogo-de-administrador.md, section 13).
/// </summary>
public sealed class PcSetupTrialTests
{
    [Fact]
    public async Task Um_pedido_so_instala_o_Sunshine_e_ja_o_deixa_configurado()
    {
        string? auxiliary = Environment.GetEnvironmentVariable("GSH_COMPONENT_AUXILIARY");
        Assert.SkipUnless(Environment.GetEnvironmentVariable("GSH_COMPONENT_TRIAL") == "1" && auxiliary is not null, "Instala programas de verdade; só roda na máquina de teste.");
        var token = TestContext.Current.CancellationToken;
        var sunshine = new WindowsSunshineConfiguration(auxiliary);
        Assert.SkipWhen(sunshine.Look().IsInstalled, "O Sunshine já está neste PC.");
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string programs = Directory.CreateDirectory(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GameStreamingHelper", "bin")).FullName;
        await File.WriteAllTextAsync(Path.Combine(programs, "GameStreamingHelper.Trigger.exe"), "x", token);
        await File.WriteAllTextAsync(Path.Combine(programs, "GameStreamingHelper.LaunchWait.exe"), "x", token);
        using var downloads = new ComponentDownloads();
        var administrator = new AdministratorInstaller(auxiliary);
        var together = new TogetherInstaller(administrator, administrator);
        var service = new ComponentService(new WindowsInstalledComponents(() => null), downloads, together, together, () => false, TimeProvider.System, new OutputLog());
        service.Look();
        ComponentId[] wanted = [ComponentId.Sunshine, ComponentId.ViGEmBus];

        together.TakeAlong(seen: null, () => SunshineParts.All, controllerWaits: true);
        await service.InstallAsync(wanted, token);

        together.TakeAnswer().Result.ShouldNotBeNull().Outcome.ShouldBe(SunshineSetupOutcome.Done);
        service.All.Where(state => wanted.Contains(state.Id)).ShouldAllBe(state => state.Standing == ComponentStanding.Ready);
        var after = sunshine.Look();
        after.CanUndo.ShouldBeTrue();
        after.HasViGEmBus.ShouldBeTrue();
        after.Files!.Apps.ShouldNotBeNull("Sunshine wrote its first list before the change");
        after.Files.Apps.ShouldContain("--playnite", customMessage: "its own list opens no Playnite");
        after.Files.Apps.ShouldContain("Steam", customMessage: "what was there stays");
        SunshineSetup.Plan(after.Files.Conf, after.Files.Apps, programs, SunshineParts.All)!.Changes.ShouldBeEmpty("everything asked for is there");
        Directory.GetFileSystemEntries(Path.Combine(programFiles, "GameStreamingHelper")).Select(Path.GetFileName).ShouldBe(["sunshine"], "only what undoing needs");

        // Nobody saw this one, and there is no file left to install: neither half does anything.
        var again = await administrator.RunAsync([ApprovedComponents.Sunshine], seen: null, SunshineParts.Screen, token);
        again.Programs.Single().Outcome.ShouldBe(ComponentInstallOutcome.WrongFile);
        again.Sunshine.ShouldBeNull();
        sunshine.Look().ShouldBe(after);

        (await sunshine.UndoAsync(after.Files, token)).Outcome.ShouldBe(SunshineSetupOutcome.Done);

        var undone = sunshine.Look();
        undone.CanUndo.ShouldBeFalse();
        SunshineSetup.Plan(undone.Files!.Conf, undone.Files.Apps, programs, SunshineParts.All)!.Changes.ShouldNotBeEmpty();
        using var query = Process.Start(new ProcessStartInfo("sc.exe", "query SunshineService") { RedirectStandardOutput = true, UseShellExecute = false })!;
        (await query.StandardOutput.ReadToEndAsync(token)).ShouldContain("RUNNING");
        Directory.Exists(Path.Combine(programFiles, "GameStreamingHelper")).ShouldBeFalse("the auxiliary cleans up after itself");
    }

    private sealed class OutputLog : IDiagnosticLog
    {
        public void Write(DiagnosticLevel level, string area, string message) => TestContext.Current.TestOutputHelper?.WriteLine(message);

        public void Write(DiagnosticLevel level, string area, DiagnosticEvent logEvent, string message) => Write(level, area, message);
    }
}
