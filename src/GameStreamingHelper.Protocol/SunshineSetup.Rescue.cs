namespace GameStreamingHelper.Protocol;

/// <summary>The application of Sunshine that opens the rescue mode (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E13).</summary>
public static partial class SunshineSetup
{
    /// <summary>Its name, as Moonlight shows it. One for both languages of the app: the auxiliary works the change out by itself, and does not
    /// know which one the person uses.</summary>
    public const string RescueApp = "Resgate (Rescue)";

    private static bool IsOfTheRescue(SunshineChange change) =>
        change.Name == RescueApp && (change.Kind == SunshineChangeKind.Application || change.IsOfNewApp);

    /// <summary>Makes the application when there is none. It tells the app nothing as it opens, since the app may be the one that is stuck; as
    /// it ends, it does, for the profile applied when the person goes on to Playnite.</summary>
    /// <returns>False when the list was not understood.</returns>
    private static bool OpenRescue(ref string apps, string folder, SunshineParts parts, List<SunshineChange> changes)
    {
        byte[] json = Bytes(apps);
        if (AppsOf(json) is not { } list)
        {
            return false;
        }

        if (list.Items.Any(app => OpensRescue(app) || string.Equals(app["name"]?.AsString, RescueApp, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        string command = SunshineProgramText.RescueCommand(folder);
        string end = SunshineProgramText.TriggerCommand(folder, "end");

        // Without the commands of all applications: one of them may be the Trigger.
        string app = $"{{\"name\": {JsonSpan.Quote(RescueApp)}, \"cmd\": {JsonSpan.Quote(command)}, \"exclude-global-prep-cmd\": true, "
            + $"{PictureOfNew(folder, SunshineCovers.OfRescue, parts)}, \"prep-cmd\": [{Preparation(string.Empty, end)}]}}";
        apps = JsonSpan.Change(json, [Added(list, app)]);
        changes.Add(new SunshineChange(SunshineChangeKind.Application, RescueApp, null, command));
        changes.Add(new SunshineChange(SunshineChangeKind.Preparation, RescueApp, null, string.Empty, null, end, IsOfNewApp: true));
        return true;
    }

    private static bool OpensRescue(JsonSpan app) => SunshineProgramText.OpensRescue(app["cmd"]?.AsString);

    /// <summary>One more at the end of the list of applications.</summary>
    private static (int, int, string) Added(JsonSpan list, string app) =>
        list.Items is [.., var last] ? (last.End, last.End, ", " + app) : (list.Start, list.End, $"[{app}]");
}
