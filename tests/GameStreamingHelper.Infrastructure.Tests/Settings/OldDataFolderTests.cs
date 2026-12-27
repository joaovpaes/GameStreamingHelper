using System.Security.AccessControl;
using System.Security.Principal;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Infrastructure.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Settings;

// ADR 0071, item 3, over real files: every case of the plan (docs/plano/plano-troca-de-nome.md, NM2).
public sealed class OldDataFolderTests : IDisposable
{
    private const string Session = @"state\current-session.json";
    private const string Paused = @"state\paused.json";

    private readonly string _root = Directory.CreateTempSubdirectory("sh-old-data-").FullName;
    private readonly string _old;
    private readonly string _new;

    public OldDataFolderTests()
    {
        _old = Path.Combine(_root, "old");
        _new = Path.Combine(_root, "new");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task The_first_start_brings_settings_devices_and_backups_and_leaves_the_old_folder_as_it_was()
    {
        FillOld();

        var result = await BringAsync();

        result.ShouldBe(new OldDataResult(Copied: 3, Moved: 0, Left: 0, Skipped: 0, Failure: null));
        Read(_new, "settings.json").ShouldBe("old settings ção");
        Read(_new, "devices.json").ShouldBe("old devices");
        Read(_new, @"backups\settings-20261227.json").ShouldBe("old backup");
        Read(_old, "settings.json").ShouldBe("old settings ção");
        Files(_new).ShouldBe([@"backups\settings-20261227.json", "devices.json", "settings.json"]);
    }

    [Fact]
    public async Task The_pictures_of_the_device_cards_come_too()
    {
        FillOld();
        Write(_old, @"cartoes\tv.png", "picture");

        (await BringAsync()).Copied.ShouldBe(4);

        Read(_new, @"cartoes\tv.png").ShouldBe("picture");
        Read(_old, @"cartoes\tv.png").ShouldBe("picture");
    }

    [Fact]
    public async Task The_log_the_app_already_opened_there_does_not_count_as_in_use()
    {
        FillOld();
        Write(_new, @"logs\app.log", "started");

        (await BringAsync()).Copied.ShouldBe(3);
    }

    [Fact]
    public async Task A_new_folder_in_use_keeps_everything_it_has()
    {
        FillOld();
        Write(_new, "settings.json", "new settings");

        (await BringAsync()).ShouldBe(new OldDataResult(0, 0, 0, 0, null));

        Read(_new, "settings.json").ShouldBe("new settings");
        File.Exists(Path.Combine(_new, "devices.json")).ShouldBeFalse();
    }

    [Fact]
    public async Task The_second_start_has_nothing_to_do()
    {
        FillOld();
        Write(_old, Session, "pending");
        await BringAsync();
        Write(_new, "devices.json", "changed later");

        (await BringAsync()).ShouldBe(new OldDataResult(0, 0, 0, 0, null));

        Read(_new, "devices.json").ShouldBe("changed later");
    }

    [Fact]
    public async Task Without_the_old_folder_nothing_is_made()
    {
        (await BringAsync()).ShouldBe(new OldDataResult(0, 0, 0, 0, null));

        Directory.Exists(_new).ShouldBeFalse();
    }

    [Fact]
    public async Task While_the_name_is_the_same_nothing_happens()
    {
        FillOld();
        Write(_old, Session, "pending");

        var result = await new OldDataFolder(_old, _old.ToUpperInvariant() + @"\").BringAsync(TestContext.Current.CancellationToken);

        result.ShouldBe(new OldDataResult(0, 0, 0, 0, null));
        Read(_old, Session).ShouldBe("pending");
    }

    [Fact]
    public async Task A_copy_that_stopped_halfway_is_made_again()
    {
        FillOld();
        Write(_new, "devices.json", "old dev");
        Write(_new, "settings.json.tmp", "old set");

        (await BringAsync()).Copied.ShouldBe(3);

        Read(_new, "devices.json").ShouldBe("old devices");
        Read(_new, "settings.json").ShouldBe("old settings ção");
        File.Exists(Path.Combine(_new, "settings.json.tmp")).ShouldBeFalse();
    }

    [Fact]
    public async Task Without_permission_to_write_it_says_so_and_the_pending_session_stays_with_the_old_app()
    {
        FillOld();
        Write(_old, Session, "pending");
        using var denied = new DeniedFolder(_new);

        var result = await BringAsync();

        result.Failure.ShouldNotBeNull().ShouldContain("UnauthorizedAccessException");
        result.Moved.ShouldBe(0);
        Read(_old, Session).ShouldBe("pending");
        File.Exists(Path.Combine(_new, "settings.json")).ShouldBeFalse();
    }

    [Fact]
    public async Task A_file_another_program_holds_for_a_moment_is_waited_for()
    {
        FillOld();
        var held = Hold(_old, "settings.json");
        Task<OldDataResult> bringing = BringAsync();
        await Task.Delay(300, TestContext.Current.CancellationToken);
        await held.DisposeAsync();

        (await bringing).ShouldBe(new OldDataResult(3, 0, 0, 0, null));
    }

    [Fact]
    public async Task Settings_that_never_open_stop_everything_before_the_session_moves()
    {
        FillOld();
        Write(_old, Session, "pending");
        await using var held = Hold(_old, "settings.json");

        var result = await BringAsync();

        result.Failure.ShouldBe("settings.json: IOException");
        File.Exists(Path.Combine(_new, "settings.json")).ShouldBeFalse();
        Read(_old, Session).ShouldBe("pending");
    }

    [Fact]
    public async Task A_backup_that_does_not_open_is_skipped()
    {
        FillOld();
        await using var held = Hold(_old, @"backups\settings-20261227.json");

        (await BringAsync()).ShouldBe(new OldDataResult(Copied: 2, Moved: 0, Left: 0, Skipped: 1, Failure: null));

        Read(_new, "settings.json").ShouldBe("old settings ção");
    }

    [Fact]
    public async Task What_puts_the_PC_back_changes_folder_and_keeps_its_time()
    {
        FillOld();
        string[] pending = [Session, Paused, @"state\launchers-to-close.json", "playnite-audio-muted.json", "playnite-desktop-closed.txt"];
        var written = new DateTime(2026, 12, 27, 10, 0, 0, DateTimeKind.Utc);
        foreach (string file in pending)
        {
            Write(_old, file, "pending " + file);
            File.SetLastWriteTimeUtc(Path.Combine(_old, file), written);
        }

        (await BringAsync()).Moved.ShouldBe(pending.Length);

        foreach (string file in pending)
        {
            Read(_new, file).ShouldBe("pending " + file);
            // The mark of Playnite's desktop is only good for the boot it was made in, told by this time.
            File.GetLastWriteTimeUtc(Path.Combine(_new, file)).ShouldBe(written);
            File.Exists(Path.Combine(_old, file)).ShouldBeFalse();
        }
    }

    [Fact]
    public async Task A_session_left_by_a_return_to_the_old_version_is_moved_too()
    {
        FillOld();
        Write(_old, Session, "pending");
        Write(_new, "settings.json", "new settings");

        (await BringAsync()).ShouldBe(new OldDataResult(Copied: 0, Moved: 1, Left: 0, Skipped: 0, Failure: null));

        Read(_new, Session).ShouldBe("pending");
        Read(_new, "settings.json").ShouldBe("new settings");
    }

    [Fact]
    public async Task Two_pending_sessions_are_never_mixed()
    {
        FillOld();
        Write(_old, Session, "pending of the old");
        Write(_new, Session, "pending of the new");

        (await BringAsync()).Left.ShouldBe(1);

        Read(_new, Session).ShouldBe("pending of the new");
        Read(_old, Session).ShouldBe("pending of the old");
    }

    [Fact]
    public async Task A_pending_session_that_cannot_move_stops_the_start()
    {
        // Going on would take today's screen, already changed, for the person's own (P2).
        FillOld();
        Write(_old, Session, "pending");
        await using var held = Hold(_old, Session);

        (await BringAsync()).Failure.ShouldBe(Session + ": IOException");
    }

    private Task<OldDataResult> BringAsync() =>
        new OldDataFolder(_old, _new).BringAsync(TestContext.Current.CancellationToken);

    private void FillOld()
    {
        Write(_old, "settings.json", "old settings ção");
        Write(_old, "devices.json", "old devices");
        Write(_old, @"backups\settings-20261227.json", "old backup");
        Write(_old, @"logs\app.log", "old log");
        Write(_old, "playnite-game.json", "old game");
    }

    private static void Write(string folder, string file, string text)
    {
        string path = Path.Combine(folder, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static string Read(string folder, string file) => File.ReadAllText(Path.Combine(folder, file));

    private static FileStream Hold(string folder, string file) =>
        new(Path.Combine(folder, file), FileMode.Open, FileAccess.Read, FileShare.None);

    private static string[] Files(string folder) =>
        [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(folder, path)).Order(StringComparer.Ordinal)];

    /// <summary>A folder this user may read but not write to, until the test ends.</summary>
    private sealed class DeniedFolder : IDisposable
    {
        private readonly DirectoryInfo _folder;
        private readonly FileSystemAccessRule _rule;

        public DeniedFolder(string path)
        {
            _folder = Directory.CreateDirectory(path);
            using var identity = WindowsIdentity.GetCurrent();
            _rule = new FileSystemAccessRule(
                identity.User!, FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories, AccessControlType.Deny);
            DirectorySecurity security = _folder.GetAccessControl();
            security.AddAccessRule(_rule);
            _folder.SetAccessControl(security);
        }

        public void Dispose()
        {
            DirectorySecurity security = _folder.GetAccessControl();
            security.RemoveAccessRule(_rule);
            _folder.SetAccessControl(security);
        }
    }
}
