using System.Diagnostics;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Infrastructure.Sunshine;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Sunshine;

/// <summary>
/// The real thing, on a machine that is thrown away afterwards: the published auxiliary changes the installed Sunshine, Sunshine reads the
/// change, and undoing gives the files back (docs/adr/0017-fechar-jogo-de-administrador.md, section 12). Runs where <c>ComponentTrialTests</c>
/// does, right after it.
/// </summary>
public sealed class SunshineTrialTests
{
    private const string Conf = "min_log_level = 2\ndd_configuration_option = ensure_primary\n";
    private const string Apps = """{"apps": [{"name": "Playnite", "cmd": "C:\\Playnite\\Playnite.FullscreenApp.exe", "prep-cmd": [{"do": "cmd /c echo before", "undo": "", "elevated": true}]}], "env": {}}""";

    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(60);

    [Fact]
    public async Task O_Sunshine_de_verdade_aceita_a_mudanca_e_volta_a_ser_como_era()
    {
        string? auxiliary = Environment.GetEnvironmentVariable("GSH_COMPONENT_AUXILIARY");
        Assert.SkipUnless(Environment.GetEnvironmentVariable("GSH_COMPONENT_TRIAL") == "1" && auxiliary is not null, "Muda o Sunshine de verdade; só roda na máquina de teste.");
        var token = TestContext.Current.CancellationToken;
        var sunshine = new WindowsSunshineConfiguration(auxiliary, hasPlaynite: () => true);
        sunshine.Look().IsInstalled.ShouldBeTrue("the step before installs it");
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string config = Path.Combine(programFiles, "Sunshine", "config");
        string programs = Directory.CreateDirectory(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GameStreamingHelper", "bin")).FullName;
        await File.WriteAllTextAsync(Path.Combine(programs, "GameStreamingHelper.Trigger.exe"), "x", token);
        await File.WriteAllTextAsync(Path.Combine(programs, "GameStreamingHelper.LaunchWait.exe"), "x", token);
        // The one of the list below: undoing never points Sunshine at a program that is gone.
        await File.WriteAllTextAsync(Path.Combine(Directory.CreateDirectory(@"C:\Playnite").FullName, "Playnite.FullscreenApp.exe"), "x", token);
        await File.WriteAllTextAsync(Path.Combine(config, "sunshine.conf"), Conf, token);
        await File.WriteAllTextAsync(Path.Combine(config, "apps.json"), Apps, token);
        string permissions = Run("icacls.exe", $"\"{config}\\apps.json\"");

        var before = sunshine.Look();
        before.ShouldBe(new SunshineLook(IsInstalled: true, new SunshineFiles(Conf, Apps), CanUndo: false, UsesAmd: false, HasViGEmBus: true, HasPlaynite: true), "the step before installs ViGEmBus too");
        (await sunshine.ApplyAsync(before.Files! with { Conf = "other" }, SunshineParts.All, token)).Outcome.ShouldBe(SunshineSetupOutcome.Changed);
        new SunshineCoverFiles(programs).Put();
        const SunshineParts asked = SunshineParts.All | SunshineParts.PlayniteGreen;
        (await sunshine.ApplyAsync(before.Files!, asked, token)).ShouldBe(new SunshineSetupResult(SunshineSetupOutcome.Done, 0));

        var after = sunshine.Look();
        after.CanUndo.ShouldBeTrue();
        SunshineSetup.Plan(after.Files!.Conf, after.Files.Apps, programs, asked)!.Changes.ShouldBeEmpty("everything asked for is there");
        after.Files.Apps!.ShouldContain(@"\\covers\\playnitegreen.png");
        after.Files.Apps!.ShouldContain(@"\\covers\\rescuebrand.png");
        after.Files.Apps!.ShouldContain("GameStreamingHelper.LaunchWait.exe");
        // Its own words: it read the file, and it read this value.
        (await SaysAsync(config, "config: 'dd_configuration_option' = disabled", token)).ShouldBeTrue();
        (await SaysAsync(config, "config: 'amd_max_au_size' = 6400000", token)).ShouldBeTrue();
        (await SaysAsync(config, "config: 'av1_mode' = 1", token)).ShouldBeTrue();
        (await SaysAsync(config, "config: 'gamepad' = x360", token)).ShouldBeTrue();
        (await SaysAsync(config, "config: 'gamepad_driver' = vigembus", token)).ShouldBeTrue();
        (await SaysAsync(config, "config: 'min_log_level' = 1", token)).ShouldBeTrue();
        Run("sc.exe", "query SunshineService").ShouldContain("RUNNING");
        Run("icacls.exe", $"\"{config}\\apps.json\"").ShouldBe(permissions);

        (await sunshine.UndoAsync(after.Files, token)).ShouldBe(new SunshineSetupResult(SunshineSetupOutcome.Done, 0));

        sunshine.Look().ShouldBe(before);
        (await SaysAsync(config, "config: 'dd_configuration_option' = ensure_primary", token)).ShouldBeTrue();
        Run("sc.exe", "query SunshineService").ShouldContain("RUNNING");
        Directory.Exists(Path.Combine(programFiles, "GameStreamingHelper")).ShouldBeFalse("the auxiliary cleans up after itself");
    }

    private static async Task<bool> SaysAsync(string config, string line, CancellationToken cancellationToken)
    {
        var waited = Stopwatch.StartNew();
        while (waited.Elapsed < _patience)
        {
            string log = Path.Combine(config, "sunshine.log");
            if (File.Exists(log))
            {
                using var reader = new StreamReader(new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
                if ((await reader.ReadToEndAsync(cancellationToken)).Contains(line, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        }

        return false;
    }

    private static string Run(string program, string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true, UseShellExecute = false })!;
        return process.StandardOutput.ReadToEnd();
    }
}
