namespace GameStreamingHelper.Protocol;

/// <summary>The application of Sunshine that opens Playnite (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E22).</summary>
public static partial class SunshineSetup
{
    /// <summary>The name of the application the app makes, as Moonlight shows it.</summary>
    public const string PlayniteApp = "Playnite";

    /// <summary>Some application has the name the app would give to the new one.</summary>
    /// <param name="apps">The text of <c>apps.json</c>; null when there is none.</param>
    public static bool HasPlayniteName(string? apps) => apps is not null && AppsOf(Bytes(apps)) is { } list && HasPlayniteName(list);

    private static bool HasPlayniteName(JsonSpan list) =>
        list.Items.Any(app => string.Equals(app["name"]?.AsString, PlayniteApp, StringComparison.OrdinalIgnoreCase));

    private static bool PutsPlayniteThroughTheGate(SunshineChange change) =>
        change.Kind == SunshineChangeKind.Command && SunshineProgramText.PathOfPlaynite(change.Before) is not null;

    /// <summary>Puts the gate before every Playnite Sunshine opens by itself, and makes the application when there is none.</summary>
    /// <returns>False when the list was not understood.</returns>
    private static bool OpenPlaynite(string conf, ref string apps, string folder, SunshineParts parts, List<SunshineChange> changes)
    {
        byte[] json = Bytes(apps);
        if (AppsOf(json) is not { } list)
        {
            return false;
        }

        List<(int, int, string)> edits = [];
        foreach (var app in list.Items)
        {
            // Run as administrator, it is left alone, as in the commands.
            if (app["name"]?.AsString is { } name
                && app["cmd"] is { AsString: { } command } place
                && !IsOn(app["elevated"])
                && SunshineProgramText.ByTheGate(command, folder) is { } byTheGate)
            {
                edits.Add((place.Start, place.End, JsonSpan.Quote(byTheGate)));
                changes.Add(new SunshineChange(SunshineChangeKind.Command, name, command, byTheGate));
            }
        }

        // With the Trigger in some other application, the person already chose where the app works.
        if (!list.Items.Any(OpensPlaynite) && !HasPlayniteName(list) && !CallsTheTrigger(conf, apps))
        {
            string command = SunshineProgramText.PlayniteCommand(folder);
            string start = SunshineProgramText.TriggerCommand(folder, "start");
            string end = SunshineProgramText.TriggerCommand(folder, "end");
            string app = $"{{\"name\": {JsonSpan.Quote(PlayniteApp)}, \"cmd\": {JsonSpan.Quote(command)}, "
                + $"{PictureOfNew(folder, SunshineCovers.OfPlaynite, parts)}, \"prep-cmd\": [{Preparation(start, end)}]}}";
            edits.Add(Added(list, app));
            changes.Add(new SunshineChange(SunshineChangeKind.Application, PlayniteApp, null, command));
            changes.Add(new SunshineChange(SunshineChangeKind.Preparation, PlayniteApp, null, start, null, end, IsOfNewApp: true));
        }

        apps = JsonSpan.Change(json, edits);
        return true;
    }

    /// <summary>Only while it is as the app made it: with a command of the person in it, it is theirs.</summary>
    private static bool UndoApplication(ref string? apps, SunshineChange change)
    {
        if (apps is null)
        {
            return false;
        }

        byte[] json = Bytes(apps);
        var all = AppsOf(json)?.Items ?? [];
        for (int index = 0; index < all.Count; index++)
        {
            var app = all[index];
            if (app["name"]?.AsString == change.Name
                && app["cmd"]?.AsString == change.After
                && !IsOn(app["elevated"])
                && app["prep-cmd"] is null or { Items: [] }
                && app["detached"] is null or { Items: [] })
            {
                apps = JsonSpan.Change(json, [Without(all, index)]);
                return true;
            }
        }

        return false;
    }

    private static bool OpensPlaynite(JsonSpan app) =>
        SunshineProgramText.OpensPlaynite(app["cmd"]?.AsString)
        || (app["detached"]?.Items.Any(one => SunshineProgramText.OpensPlaynite(one.AsString)) ?? false);

    /// <summary>One of the Command Preparations, as it goes in the file.</summary>
    private static string Preparation(string start, string end) =>
        $"{{\"do\": {JsonSpan.Quote(start)}, \"elevated\": false, \"undo\": {JsonSpan.Quote(end)}}}";
}
