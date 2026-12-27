using System.Text.RegularExpressions;
using Shouldly;
using SunshineHelper.App.Tests.Rendering;
using SunshineHelper.Application.Playnite;
using SunshineHelper.Application.Settings;
using SunshineHelper.Domain;
using SunshineHelper.Protocol;
using Xunit;

namespace SunshineHelper.App.Tests.Architecture;

/// <summary>The app's name is written once (docs/adr/0071, NM1), so that changing it cannot leave half of the programs with the
/// old one: they find each other by name, and a wrong name fails without an error.</summary>
public sealed partial class ProductNameTests
{
    /// <summary>Protocol cannot see Domain, and the administrator program only changes with a security review (NM3): their names
    /// stay where they are, and <see cref="The_programs_agree_on_the_name"/> holds them to the same one.</summary>
    [Fact]
    public void The_name_is_written_in_one_place() =>
        SourceCode.FilesWith(LiteralName()).Distinct().ShouldBe(
            ["ChannelPipe.cs", "ElevatedCloseContract.cs", "ElevatedCloseReason.cs", "ElevatedCloseRules.cs", "ProductName.cs"]);

    [Fact]
    public void No_window_writes_the_name_by_itself()
    {
        string app = Path.Combine(ReferencePictures.RepositoryRoot, "src", "SunshineHelper.App");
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
        ElevatedCloseContract.ExecutableName.ShouldBe(ProductName.ElevatedProgram + ".exe");

        AssemblyNameOf("src", "SunshineHelper.App", "SunshineHelper.App.csproj").ShouldBe(ProductName.Id);
        AssemblyNameOf("src", "SunshineHelper.Trigger", "SunshineHelper.Trigger.csproj").ShouldBe(ProductName.TriggerProgram);
        AssemblyNameOf("src", "SunshineHelper.Elevated", "SunshineHelper.Elevated.csproj").ShouldBe(ProductName.ElevatedProgram);
        AssemblyNameOf("src", "SunshineHelper.LaunchWait", "SunshineHelper.LaunchWait.csproj").ShouldBe(ProductName.LaunchWaitProgram);
    }

    [Fact]
    public void The_Playnite_extension_agrees_on_the_name()
    {
        Read("playnite-extension", "SunshineHelper.PlayniteBridge", "extension.yaml").ShouldContain($"Id: {PlayniteExtensionService.ExtensionId}");
        Read("playnite-extension", "SunshineHelper.PlayniteBridge", "Core", "BridgeFiles.cs")
            .ShouldContain($"Environment.SpecialFolder.LocalApplicationData), \"{Path.GetFileName(AppDataFolder.Path)}\")");
    }

    private static string AssemblyNameOf(params string[] parts) =>
        AssemblyName().Match(Read(parts)).Groups[1].Value;

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([ReferencePictures.RepositoryRoot, .. parts]));

    [GeneratedRegex("""(?<!//[^\n]*)"[^"\n]*[Ss]unshine[ -]?[Hh]elper[^"\n]*(?=")""")]
    private static partial Regex LiteralName();

    [GeneratedRegex("""\bTitle="SunshineHelper""")]
    private static partial Regex WindowTitle();

    [GeneratedRegex("<AssemblyName>([^<]+)</AssemblyName>")]
    private static partial Regex AssemblyName();
}
