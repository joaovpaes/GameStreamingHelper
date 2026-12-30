using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Sunshine;

/// <summary>E13e: the application of Sunshine that opens the rescue mode (docs/adr/0027, decision of E13).</summary>
public sealed class SunshineRescueAppTests
{
    private const string Folder = @"C:\Users\José\AppData\Local\GameStreamingHelper\bin";
    private const string Trigger = "\"" + Folder + @"\GameStreamingHelper.Trigger.exe""";
    private const string Gate = "\"" + Folder + @"\GameStreamingHelper.LaunchWait.exe""";
    private const string Desktop = """{"name": "Desktop", "image-path": "desktop.png"}""";

    private const string New =
        """{"name": "Resgate (Rescue)", "cmd": "\"C:\\Users\\José\\AppData\\Local\\GameStreamingHelper\\bin\\GameStreamingHelper.LaunchWait.exe\" --rescue",""" + " "
        + """
        "exclude-global-prep-cmd": true, "image-path": "C:\\Users\\José\\AppData\\Local\\GameStreamingHelper\\bin\\covers\\rescuebrand.png", "prep-cmd": [{"do": "", "elevated": false, "undo": "\"C:\\Users\\José\\AppData\\Local\\GameStreamingHelper\\bin\\GameStreamingHelper.Trigger.exe\" end"}]}
        """;

    [Theory]
    [InlineData("[" + Desktop + "]", "[" + Desktop + ", " + New + "]")]
    [InlineData("[]", "[" + New + "]")]
    public void It_is_made_once_and_undoing_takes_it_out(string before, string after)
    {
        string apps = InFile(before);

        var plan = Plan(apps);

        plan.Changes.ShouldBe(
        [
            new(SunshineChangeKind.Application, SunshineSetup.RescueApp, null, Gate + " --rescue"),
            new(SunshineChangeKind.Preparation, SunshineSetup.RescueApp, null, string.Empty, null, Trigger + " end", IsOfNewApp: true),
        ]);
        plan.Changes.ShouldAllBe(change => SunshineSetup.PartOf(change) == SunshineParts.Rescue);
        plan.Apps.ShouldBe(InFile(after));
        Plan(plan.Apps!).Changes.ShouldBeEmpty();
        SunshineSetup.Undo(string.Empty, plan.Apps, plan.Changes, _ => false)!.Apps.ShouldBe(apps);
    }

    [Fact]
    public void One_the_person_changed_stays()
    {
        var plan = Plan(InFile("[]"));
        string changed = plan.Apps!.Replace("\"do\": \"\"", "\"do\": \"mine.exe\"", StringComparison.Ordinal);

        SunshineSetup.Undo(string.Empty, changed, plan.Changes, _ => false)!.Apps.ShouldBe(changed);
    }

    [Theory]
    [InlineData("""{"name": "SOS", "cmd": "\"C:\\A\\GameStreamingHelper.LaunchWait.exe\" --rescue"}""")]
    [InlineData("""{"name": "resgate (rescue)", "cmd": "x"}""")]
    public void Another_that_does_it_or_has_the_name_is_enough(string app) => Plan(InFile("[" + app + "]")).Changes.ShouldBeEmpty();

    [Fact]
    public void It_does_not_pass_for_the_one_of_Playnite()
    {
        string apps = Plan(InFile("[]")).Apps!;

        SunshineSetup.CallsTheTrigger(string.Empty, apps).ShouldBeFalse();
        SunshineSetup.Plan(string.Empty, apps, Folder, SunshineParts.Commands)!.Changes.ShouldBeEmpty("it needs no other command");
        SunshineSetup.Plan(string.Empty, apps, Folder, SunshineParts.App)!.Changes[0].Name.ShouldBe(SunshineSetup.PlayniteApp);
    }

    [Fact]
    public void Both_can_be_made_together_and_undone_together()
    {
        string apps = InFile("[" + Desktop + "]");

        var plan = SunshineSetup.Plan(string.Empty, apps, Folder, SunshineParts.All)!;

        plan.Changes.Where(change => change.Kind == SunshineChangeKind.Application).Select(change => change.Name)
            .ShouldBe([SunshineSetup.PlayniteApp, SunshineSetup.RescueApp]);
        SunshineSetup.Undo(plan.Conf, plan.Apps, plan.Changes, _ => false)!.Apps.ShouldBe(apps);
    }

    /// <summary>From the folder of a version that is gone to the fixed one, as with every other.</summary>
    [Fact]
    public void Its_commands_follow_the_folder_of_the_programs()
    {
        string old = Plan(InFile("[]")).Apps!.Replace(@"\\bin\\GameStreamingHelper", @"\\old\\GameStreamingHelper", StringComparison.Ordinal);

        SunshineSetup.Plan(string.Empty, old, Folder, SunshineParts.Commands)!.Apps.ShouldBe(Plan(InFile("[]")).Apps);
    }

    [Fact]
    public void Without_the_list_or_the_folder_nothing_is_made()
    {
        SunshineSetup.Plan(string.Empty, null, Folder, SunshineParts.Rescue)!.Changes.ShouldBeEmpty();
        SunshineSetup.Plan(string.Empty, InFile("[]"), @"C:\Users\a$b\bin", SunshineParts.Rescue)!.Changes.ShouldBeEmpty();
        SunshineSetup.Plan(string.Empty, "{", Folder, SunshineParts.Rescue).ShouldBeNull();
    }

    private static SunshinePlan Plan(string apps) => SunshineSetup.Plan(string.Empty, apps, Folder, SunshineParts.Rescue)!;

    private static string InFile(string list) => "{\"env\": {}, \"apps\": " + list + "}";
}
