using System.Reflection;
using System.Text.RegularExpressions;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.App.Tests.Rendering;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Domain;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Infrastructure.Audio;
using GameStreamingHelper.Infrastructure.Launcher;
using GameStreamingHelper.Infrastructure.Session;
using GameStreamingHelper.Infrastructure.Startup;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Architecture;

/// <summary>The app's name is written once (docs/adr/0071, NM1), so that changing it cannot leave half of the programs with the
/// old one: they find each other by name, and a wrong name fails without an error.</summary>
public sealed partial class ProductNameTests
{
    /// <summary>Protocol cannot see Domain, and the administrator program only changes with a security review: their names
    /// stay where they are, and <see cref="The_programs_agree_on_the_name"/> holds them to the same one.</summary>
    [Fact]
    public void The_name_is_written_in_one_place() =>
        SourceCode.FilesWith(LiteralName()).Distinct().ShouldBe(
            ["ChannelPipe.cs", "ElevatedCloseContract.cs", "ElevatedCloseRules.cs", "ProductName.cs"]);

    [Fact]
    public void No_window_writes_the_name_by_itself()
    {
        string app = Path.Combine(ReferencePictures.RepositoryRoot, "src", "GameStreamingHelper.App");
        Directory.EnumerateFiles(app, "*.xaml", SearchOption.AllDirectories)
            .Where(path => WindowTitle().IsMatch(File.ReadAllText(path)))
            .Select(Path.GetFileName)
            .ShouldBeEmpty();
    }

    [Fact]
    public void The_programs_agree_on_the_name()
    {
        ChannelPipe.Name.ShouldBe(ProductName.Id + ".v1");
        ElevatedCloseContract.InstallFolderName.ShouldBe(ProductName.Id);
        // Windows writes this one on every notification.
        typeof(AppHost).Assembly.GetCustomAttribute<AssemblyTitleAttribute>()!.Title.ShouldBe(ProductName.Display);
        ElevatedCloseContract.OldInstallFolderName.ShouldBe(ProductName.OldId);
        ElevatedCloseContract.ExecutableName.ShouldBe(ProductName.ElevatedProgram + ".exe");
        ComponentSetupContract.DataFolderName.ShouldBe(ProductName.Id);
        ComponentSetupContract.GateProcessName.ShouldBe(ProductName.LaunchWaitProgram);

        AssemblyNameOf("src", "GameStreamingHelper.App", "GameStreamingHelper.App.csproj").ShouldBe(ProductName.Id);
        AssemblyNameOf("src", "GameStreamingHelper.Trigger", "GameStreamingHelper.Trigger.csproj").ShouldBe(ProductName.TriggerProgram);
        AssemblyNameOf("src", "GameStreamingHelper.Elevated", "GameStreamingHelper.Elevated.csproj").ShouldBe(ProductName.ElevatedProgram);
        AssemblyNameOf("src", "GameStreamingHelper.LaunchWait", "GameStreamingHelper.LaunchWait.csproj").ShouldBe(ProductName.LaunchWaitProgram);
    }

    /// <summary>The proofs of the CI speak to the programs by the same names; a wrong one only shows up there, after minutes.</summary>
    [Fact]
    public void The_scripts_of_the_CI_agree_on_the_name()
    {
        Read("scripts", "ci-smoke-launchwait.ps1").ShouldContain($"'{LaunchWaitRelease.DefaultName}.LeaveLast'");
        Read("scripts", "make-installer.ps1").ShouldContain($"$packId = '{AppProgramNote.InstallFolderName}'");
        Read("scripts", "ci-smoke-launchwait.ps1").ShouldContain($"'{LaunchWaitRelease.DefaultName}.PlayniteClosed'");
        foreach (string script in new[] { "ci-smoke-published.ps1", "ci-smoke-restore.ps1", "ci-smoke-fixed-folder.ps1", "ci-smoke-installer.ps1" })
        {
            Read("scripts", script).ShouldContain($@"\\.\pipe\{ChannelPipe.Name}'");
        }
    }

    [Fact]
    public void The_Playnite_extension_agrees_on_the_name()
    {
        Read("playnite-extension", "GameStreamingHelper.PlayniteBridge", "extension.yaml").ShouldContain($"Id: {PlayniteExtensionService.ExtensionId}");
        Read("playnite-extension", "GameStreamingHelper.PlayniteBridge", "Core", "BridgeFiles.cs")
            .ShouldContain($"Environment.SpecialFolder.LocalApplicationData), \"{Path.GetFileName(AppDataFolder.Path)}\")");
    }

    /// <summary>What the versions up to v0.2.0-rc.1 left on the PC has this name for ever: a mechanical rename of the code may not
    /// touch it (NM5). Written in two pieces so that the rename does not find it here.</summary>
    [Fact]
    public void The_old_name_never_changes() => ProductName.OldId.ShouldBe("Sunshine" + "Helper");

    /// <summary>The rule of what moves to the new folder writes the names of the files by itself (Domain cannot see who writes
    /// them): every record of something to undo on the PC has to be in it (P2).</summary>
    [Fact]
    public void Every_record_that_puts_the_PC_back_goes_to_the_new_folder()
    {
        string[] records =
        [
            FileSessionSnapshotStore.DefaultPath(),
            AppHost.PausedGamePath,
            Path.Combine(Path.GetDirectoryName(AppHost.PausedGamePath)!, "launchers-to-close.json"),
            Path.Combine(FilePlayniteMuteNote.DataFolder(), FilePlayniteMuteNote.FileName),
            WindowsPlayniteRestartProbe.DefaultDesktopMarkPath,
        ];

        records.Select(path => Path.GetRelativePath(AppDataFolder.Path, path)).Where(file => !OldDataHandover.PutsThePcBack(file)).ShouldBeEmpty();
        OldDataHandover.FilesToCopy([.. new[] { AppHost.SettingsPath, AppHost.DevicesPath }.Select(path => Path.GetRelativePath(AppDataFolder.Path, path))], [])
            .Count.ShouldBe(2);
    }

    private static string AssemblyNameOf(params string[] parts) =>
        AssemblyName().Match(Read(parts)).Groups[1].Value;

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([ReferencePictures.RepositoryRoot, .. parts]));

    [GeneratedRegex("""(?<!//[^\n]*)"[^"\n]*([Ss]unshine|[Gg]ame[ -]?[Ss]treaming)[ -]?[Hh]elper[^"\n]*(?=")""")]
    private static partial Regex LiteralName();

    [GeneratedRegex("""\bTitle="(SunshineHelper|Game ?Streaming ?Helper)""")]
    private static partial Regex WindowTitle();

    [GeneratedRegex("<AssemblyName>([^<]+)</AssemblyName>")]
    private static partial Regex AssemblyName();
}
