using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Infrastructure.Playnite;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Playnite;

/// <summary>E12a: the C# extension's DLL is locked while Playnite runs; an update must then change nothing.</summary>
public sealed class FilePlayniteFilesTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("sh-playnitefiles-").FullName;
    private readonly FilePlayniteFiles _files = new();

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Source => Path.Combine(_root, "source");

    private string Target => Path.Combine(_root, "Extensions", "Bridge");

    private static void Make(string folder, string version)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "extension.yaml"), "Version: " + version);
        File.WriteAllText(Path.Combine(folder, "Bridge.dll"), version);
    }

    [Fact]
    public void Replace_installs_the_new_copy_and_leaves_nothing_aside()
    {
        Make(Source, "2");
        Make(Target, "1");

        _files.ReplaceDirectory(Source, Target);

        File.ReadAllText(Path.Combine(Target, "extension.yaml")).ShouldBe("Version: 2");
        Directory.Exists(Target + ".old").ShouldBeFalse();
    }

    [Fact]
    public void Replace_with_a_file_in_use_throws_and_keeps_the_old_copy_whole()
    {
        Make(Source, "2");
        Make(Target, "1");

        using (new FileStream(Path.Combine(Target, "Bridge.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Should.Throw<IOException>(() => _files.ReplaceDirectory(Source, Target));
        }

        File.ReadAllText(Path.Combine(Target, "extension.yaml")).ShouldBe("Version: 1");
        File.ReadAllText(Path.Combine(Target, "Bridge.dll")).ShouldBe("1");
        Directory.Exists(Target + ".old").ShouldBeFalse();
    }

    [Fact]
    public void Playnite_counts_as_open_only_while_one_of_its_programs_runs()
    {
        using var self = System.Diagnostics.Process.GetCurrentProcess();

        string absent = "no-such-program-" + Guid.NewGuid().ToString("N");

        new FilePlayniteFiles([absent, self.ProcessName]).IsPlayniteOpen().ShouldBeTrue();
        new FilePlayniteFiles([absent]).IsPlayniteOpen().ShouldBeFalse();
    }

    // ADR 0071, item 7, on a real disk: the extension of the old name leaves and nothing else of Playnite is touched.
    [Fact]
    public void Updating_swaps_the_extension_of_the_old_name_for_the_new_one()
    {
        var service = PlayniteWithTheOldExtension(out string extensions);

        service.GetState(_root).ShouldBe(PlayniteExtensionState.Outdated);
        service.Install(_root).ShouldBe(new PlayniteExtensionResult(PlayniteExtensionOutcome.Done, PlayniteExtensionState.Installed));

        Directory.GetDirectories(extensions).Select(Path.GetFileName).ShouldBe(["GameStreamingHelper.PlayniteBridge", "SomebodyElse"], ignoreOrder: true);
        File.ReadAllText(Path.Combine(extensions, "GameStreamingHelper.PlayniteBridge", "extension.yaml")).ShouldContain("Id: " + PlayniteExtensionService.ExtensionId);
    }

    [Fact]
    public void With_Playnite_open_the_swap_changes_nothing()
    {
        var service = PlayniteWithTheOldExtension(out string extensions);

        using (new FileStream(Path.Combine(extensions, "SunshineHelper.PlayniteBridge", "Bridge.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var result = service.Install(_root);
            (result.Outcome, result.State).ShouldBe((PlayniteExtensionOutcome.Failed, PlayniteExtensionState.Outdated));
        }

        Directory.GetDirectories(extensions).Select(Path.GetFileName).ShouldBe(["SomebodyElse", "SunshineHelper.PlayniteBridge"], ignoreOrder: true);
        File.Exists(Path.Combine(extensions, "SunshineHelper.PlayniteBridge", "extension.yaml")).ShouldBeTrue();
    }

    private PlayniteExtensionService PlayniteWithTheOldExtension(out string extensions)
    {
        extensions = Path.Combine(_root, "Extensions");
        File.WriteAllText(Path.Combine(_root, "config.json"), "{}");
        Make(Source, "1.7.0\nId: " + PlayniteExtensionService.ExtensionId);
        Make(Path.Combine(extensions, "SunshineHelper.PlayniteBridge"), "1.6.0\nId: SunshineHelper_PlayniteBridge");
        Make(Path.Combine(extensions, "SomebodyElse"), "3\nId: SomebodyElse");
        return new PlayniteExtensionService(_files, Source);
    }

    [Fact]
    public void Delete_with_a_file_in_use_throws_and_keeps_the_folder_whole()
    {
        Make(Target, "1");

        using (new FileStream(Path.Combine(Target, "Bridge.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Should.Throw<IOException>(() => _files.DeleteDirectory(Target));
        }

        File.Exists(Path.Combine(Target, "extension.yaml")).ShouldBeTrue();
    }

    [Fact]
    public void Delete_removes_the_folder()
    {
        Make(Target, "1");

        _files.DeleteDirectory(Target);

        Directory.Exists(Target).ShouldBeFalse();
        Directory.Exists(Target + ".old").ShouldBeFalse();
    }
}
