using GameStreamingHelper.Application.Launcher;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Infrastructure.Launcher;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Launcher;

public sealed class WindowsPlayniteDesktopTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sh-playnitedesktop-").FullName;

    private string MarkPath => Path.Combine(_folder, "state", "mark.txt");

    [Fact]
    public void ReadsTheMarkTheGateWroteAndForgetsIt()
    {
        var gate = new WindowsPlayniteRestartProbe(
            Path.Combine(_folder, "Playnite.FullscreenApp.exe"), "game.json", MarkPath);

        gate.MarkDesktopClosed().ShouldBeNull();
        var desktop = new WindowsPlayniteDesktop(MarkPath);

        desktop.ReadMark().ShouldBe(new PlayniteDesktopMark(Path.Combine(_folder, "Playnite.DesktopApp.exe"), FromThisBoot: true));
        desktop.DeleteMark();
        desktop.ReadMark().ShouldBeNull();
    }

    [Fact]
    public void AMarkOlderThanTheLastStartOfThePcIsNotFromThisBoot()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(MarkPath)!);
        File.WriteAllText(MarkPath, "x");
        File.SetLastWriteTimeUtc(MarkPath, new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        new WindowsPlayniteDesktop(MarkPath).ReadMark()!.FromThisBoot.ShouldBeFalse();
    }

    [Theory]
    [InlineData("other.exe")]
    [InlineData("Playnite.DesktopApp.exe")]
    public void StartsNothingButAnExistingDesktopPlaynite(string file)
    {
        if (file == "other.exe")
        {
            File.WriteAllText(Path.Combine(_folder, file), "x");
        }

        new WindowsPlayniteDesktop(MarkPath).Start(Path.Combine(_folder, file)).ShouldBe(nameof(FileNotFoundException));
    }

    [Fact]
    public void RemovesOnlyTheSafeStartMarkerOfTheDesktopPlayniteTheMarkNames()
    {
        string installed = Path.Combine(_folder, "appdata");
        string portable = Path.Combine(_folder, "playnite");
        Directory.CreateDirectory(installed);
        Directory.CreateDirectory(portable);
        string program = Path.Combine(portable, "Playnite.DesktopApp.exe");
        string[] kept = [program, Path.Combine(portable, "config.json"), Path.Combine(installed, "config.json")];
        string[] markers = [Path.Combine(portable, "safestart.flag"), Path.Combine(installed, "safestart.flag")];
        foreach (string file in kept.Concat(markers))
        {
            File.WriteAllText(file, "x");
        }

        SafeStartClearResult result = new WindowsPlayniteDesktop(MarkPath, installed).ClearSafeStart(program);

        result.ShouldBe(new SafeStartClearResult(2, null));
        kept.ShouldAllBe(file => File.Exists(file));
        markers.ShouldAllBe(file => !File.Exists(file));
    }

    [Theory]
    [InlineData("other.exe", true)]
    [InlineData("Playnite.DesktopApp.exe", false)]
    public void RemovesNothingForAnyOtherProgram(string file, bool exists)
    {
        // The mark is a file the user can write.
        string marker = Path.Combine(_folder, "safestart.flag");
        File.WriteAllText(marker, "x");
        if (exists)
        {
            File.WriteAllText(Path.Combine(_folder, file), "x");
        }

        new WindowsPlayniteDesktop(MarkPath, _folder).ClearSafeStart(Path.Combine(_folder, file)).ShouldBe(new SafeStartClearResult(0, null));

        File.Exists(marker).ShouldBeTrue();
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
