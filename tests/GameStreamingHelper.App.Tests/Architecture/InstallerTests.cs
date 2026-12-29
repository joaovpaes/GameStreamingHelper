using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using GameStreamingHelper.App.Tests.Rendering;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Domain;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Architecture;

/// <summary>The identity of the installer (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, sections 1 and 5). Installing empties the
/// folder with the name of the package and uninstalling deletes it, so a wrong name here takes the person's profiles.</summary>
public sealed partial class InstallerTests
{
    /// <summary>Written by hand: after the first version with an installer, this name never changes again.</summary>
    [Fact]
    public void The_package_never_changes_its_name() => ProductName.InstallerId.ShouldBe("GameStreamingHelperApp");

    [Fact]
    public void The_folder_of_the_installer_is_not_a_folder_with_data_of_the_person()
    {
        string local = Path.GetDirectoryName(AppDataFolder.Path)!;
        string installer = Path.Combine(local, ProductName.InstallerId);

        foreach (string data in new[] { AppDataFolder.Path, AppDataFolder.OldPath })
        {
            Path.GetRelativePath(installer, data).ShouldStartWith("..");
            Path.GetRelativePath(data, installer).ShouldStartWith("..");
        }
    }

    [Fact]
    public void The_script_makes_the_package_with_that_name()
    {
        string script = Read("scripts", "make-installer.ps1");

        PackId().Matches(script).Select(match => match.Groups[1].Value).ShouldBe([ProductName.InstallerId]);
        script.ShouldContain("'--packId', $packId");
        script.ShouldContain($"'--packTitle', '{ProductName.Display}'");
        script.ShouldContain($"'--mainExe', '{ProductName.Id}.exe'");
        Read("scripts", "ci-smoke-installer.ps1").ShouldContain($"Join-Path $env:LOCALAPPDATA '{ProductName.InstallerId}'");
    }

    /// <summary>The packer and the library talk to each other; Dependabot could update only one.</summary>
    [Fact]
    public void The_packer_and_the_library_are_of_the_same_version()
    {
        string? library = XDocument.Parse(Read("Directory.Packages.props")).Descendants("PackageVersion")
            .Single(package => (string?)package.Attribute("Include") == "Velopack").Attribute("Version")?.Value;
        using JsonDocument tools = JsonDocument.Parse(Read(".config", "dotnet-tools.json"));

        tools.RootElement.GetProperty("tools").GetProperty("vpk").GetProperty("version").GetString().ShouldBe(library);
    }

    /// <summary>Installing without the person's click is what ADR 0028 (section 3) forbids, and it is Velopack's default.</summary>
    [Fact]
    public void No_update_installs_itself_when_the_app_opens() =>
        Read("src", "GameStreamingHelper.App", "Program.cs").ShouldContain(".SetAutoApplyOnStartup(false)");

    /// <summary>The app only reads the stable list (section 3), and a preview with these files would be 75 MB that nobody downloads.</summary>
    [Fact]
    public void Only_a_stable_version_publishes_the_update_files()
    {
        string workflow = Read(".github", "workflows", "build-package.yml");

        int gate = workflow.IndexOf("if ($channel -eq 'stable' -and", StringComparison.Ordinal);
        gate.ShouldBeGreaterThan(0);
        workflow.IndexOf("$updates.UpdatesFolder", StringComparison.Ordinal).ShouldBeGreaterThan(gate);
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine([ReferencePictures.RepositoryRoot, .. parts]));

    [GeneratedRegex(@"\$packId = '([^']+)'")]
    private static partial Regex PackId();
}
