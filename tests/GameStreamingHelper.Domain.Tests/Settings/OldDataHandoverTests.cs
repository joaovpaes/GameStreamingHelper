using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Domain.Tests.Settings;

// ADR 0071, item 3: what the app takes from the folder of its old name on the first start.
public class OldDataHandoverTests
{
    private const string Settings = "settings.json";
    private const string Devices = "devices.json";
    private const string Backup = @"backups\settings-20261227.json";
    private const string Session = @"state\current-session.json";
    private const string Paused = @"state\paused.json";

    [Fact]
    public void A_new_folder_without_settings_gets_them_last()
    {
        // Last is what makes an interrupted copy start over: until settings.json is there, nothing counts as brought.
        OldDataHandover.FilesToCopy([Settings, Backup, Devices], []).ShouldBe([Backup, Devices, Settings]);
    }

    [Fact]
    public void What_is_there_without_the_settings_is_an_interrupted_copy_and_is_made_again()
    {
        OldDataHandover.FilesToCopy([Settings, Backup, Devices], [Backup, Devices, @"logs\app.log"]).ShouldBe([Backup, Devices, Settings]);
    }

    [Fact]
    public void A_new_folder_already_in_use_is_never_overwritten()
    {
        OldDataHandover.FilesToCopy([Settings, Backup, Devices], [Settings]).ShouldBeEmpty();
    }

    [Fact]
    public void Without_old_settings_nothing_is_copied()
    {
        // With no settings.json to close the copy, it would be made again at every start, over newer files.
        OldDataHandover.FilesToCopy([Backup, Devices], []).ShouldBeEmpty();
    }

    [Fact]
    public void The_pictures_of_the_device_cards_go_with_the_settings_that_point_at_them()
    {
        OldDataHandover.FilesToCopy([Settings, @"cartoes\tv.png", @"cartoes\tv.png.tmp"], []).ShouldBe([@"cartoes\tv.png", Settings]);
        // Without its picture a card shows its icon: no reason for the app not to open.
        OldDataHandover.IsEssential(@"cartoes\tv.png").ShouldBeFalse();
        OldDataHandover.IsEssential(Settings).ShouldBeTrue();
        OldDataHandover.IsEssential(Devices).ShouldBeTrue();
    }

    [Theory]
    [InlineData("playnite-game.json")]
    [InlineData("stream-group.txt")]
    [InlineData(@"logs\app.log")]
    [InlineData(@"cache\capas\a.png")]
    [InlineData(@"diagnosticos\diagnostico-20261227-1200.md")]
    [InlineData(@"backups\teste-tablet\settings.json")]
    [InlineData("settings.json.tmp")]
    public void What_the_app_makes_again_by_itself_stays(string file)
    {
        OldDataHandover.FilesToCopy([Settings, file], []).ShouldBe([Settings]);
        OldDataHandover.FilesToMove([Settings, file], []).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(Session)]
    [InlineData(Paused)]
    [InlineData(@"state\launchers-to-close.json")]
    [InlineData("playnite-audio-muted.json")]
    [InlineData("playnite-desktop-closed.txt")]
    public void What_puts_the_PC_back_is_moved_and_never_copied(string file)
    {
        OldDataHandover.FilesToMove([Settings, file], []).ShouldBe([file]);
        OldDataHandover.FilesToCopy([Settings, file], []).ShouldBe([Settings]);
    }

    [Fact]
    public void A_pending_session_moves_even_when_the_new_folder_is_in_use()
    {
        // The person went back to the old version for a day and it stopped in the middle of a session.
        OldDataHandover.FilesToMove([Settings, Session, Paused], [Settings]).ShouldBe([Session, Paused]);
    }

    [Fact]
    public void The_session_goes_first()
    {
        OldDataHandover.FilesToMove(["playnite-audio-muted.json", Paused, Session], [])[0].ShouldBe(Session);
    }

    [Fact]
    public void A_pending_file_of_the_new_app_is_never_overwritten()
    {
        OldDataHandover.FilesToMove([Session, Paused], [Session]).ShouldBe([Paused]);
        OldDataHandover.FilesLeft([Session, Paused], [Session]).ShouldBe([Session]);
    }

    [Fact]
    public void Names_match_in_any_case()
    {
        OldDataHandover.FilesToCopy(["Settings.JSON"], ["SETTINGS.json"]).ShouldBeEmpty();
        OldDataHandover.FilesToMove([@"State\Current-Session.json"], [Session]).ShouldBeEmpty();
    }
}
