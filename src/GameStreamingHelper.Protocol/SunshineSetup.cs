using System.Text;
using System.Text.Json;

namespace GameStreamingHelper.Protocol;

/// <summary>
/// The least that has to change in Sunshine for the app to work, worked out from its two files (docs/adr/0027-instalacao-completa-e-smart-wizard.md,
/// decisions of E52, E5 and E22): its screen options off, the commands of the Trigger and of the gate running from the folder that no update
/// touches, an application that opens Playnite, the controller the overlay reads, and the log the app reads. Bitrate, network and everything
/// else stay as the person left them; the encoder too, except for what an AMD card lacks. The app uses it to show the difference and the
/// auxiliary to make it, so what the person saw is what is done. It only works out texts: it reads and writes no file.
/// </summary>
public static partial class SunshineSetup
{
    /// <summary>With it off, Sunshine ignores all its other options that change the screen.</summary>
    public const string ScreenOption = "dd_configuration_option";
    public const string ScreenOff = "disabled";

    private const string AllAppsPreparations = "global_prep_cmd";
    private const string AppsFileOption = "file_apps";

    /// <summary>The largest frame, in bits: above it Sunshine sends the frame without protection against losses in the network.</summary>
    public const string FrameSizeOption = "amd_max_au_size";
    public const string FrameSize = "6400000";

    /// <summary>The limit above does nothing in AV1, so Sunshine stops offering it.</summary>
    public const string Av1Option = "av1_mode";
    public const string Av1Off = "1";

    /// <summary>The controller Sunshine creates, and the driver it creates it with.</summary>
    public const string GamepadOption = "gamepad";
    public const string Gamepad = "x360";
    public const string GamepadDriverOption = "gamepad_driver";
    public const string GamepadDriver = "vigembus";

    /// <summary>The lines that say how a session ends are only written from "debug" (1) down.</summary>
    public const string LogLevelOption = "min_log_level";
    public const string LogLevel = "1";

    private static readonly (string Name, string Value)[] _video = [(FrameSizeOption, FrameSize), (Av1Option, Av1Off)];
    private static readonly (string Name, string Value)[] _controller = [(GamepadOption, Gamepad), (GamepadDriverOption, GamepadDriver)];

    // Sunshine takes the word, or the first digit.
    private static readonly string[] _enoughLog = ["verbose", "debug"];

    // What Sunshine takes as "change the screen"; any other word is the same as off to it.
    private static readonly string[] _screenOn = ["verify_only", "ensure_active", "ensure_primary", "ensure_only_display"];

    /// <summary>Sunshine was told to keep its applications in another file: <c>apps.json</c> is not the one it reads.</summary>
    public static bool KeepsAppsElsewhere(string conf) => SunshineOptions.Find(conf, AppsFileOption) is not null;

    /// <summary>Whether Sunshine can run the Trigger and the gate from this folder: one of this PC, in full, because a command that is not found
    /// keeps the stream from opening (P3), and without a "$", which to Sunshine begins a variable.</summary>
    public static bool CanRunFrom(string folder) => folder is [_, ':', '\\', ..] && !folder.Contains('$', StringComparison.Ordinal);

    /// <summary>The part of the choice a change belongs to.</summary>
    public static SunshineParts PartOf(SunshineChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return change.Kind == SunshineChangeKind.Cover ? SunshineCovers.At(change.After)
            : IsOfTheRescue(change) ? SunshineParts.Rescue
            : change.Kind == SunshineChangeKind.Application || change.IsOfNewApp || PutsPlayniteThroughTheGate(change) ? SunshineParts.App
            : change.Kind != SunshineChangeKind.Option ? SunshineParts.Commands
            : _video.Any(option => option.Name == change.Name) ? SunshineParts.Video
            : _controller.Any(option => option.Name == change.Name) ? SunshineParts.Controller
            : change.Name == LogLevelOption ? SunshineParts.Log
            : SunshineParts.Screen;
    }

    /// <summary>Null when <c>apps.json</c> is there and could not be understood: then nothing is changed.</summary>
    /// <param name="conf">The text of <c>sunshine.conf</c>.</param>
    /// <param name="apps">The text of <c>apps.json</c>; null when there is none, or when Sunshine keeps it elsewhere.</param>
    /// <param name="folder">Where Sunshine should run the Trigger and the gate from (ADR 0028).</param>
    /// <param name="parts">What the person chose.</param>
    public static SunshinePlan? Plan(string conf, string? apps, string folder, SunshineParts parts)
    {
        ArgumentNullException.ThrowIfNull(conf);
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);

        List<SunshineChange> changes = [];
        // A space before a comment makes Sunshine not know the word. It says "on" to a person, though, and may to another version of Sunshine.
        if (parts.HasFlag(SunshineParts.Screen)
            && ValueOf(conf, ScreenOption) is { } screen
            && _screenOn.Contains(screen, StringComparer.Ordinal))
        {
            SetOption(ref conf, ScreenOption, ScreenOff, changes);
        }

        if (parts.HasFlag(SunshineParts.App) && CanRunFrom(folder) && apps is not null && !OpenPlaynite(conf, ref apps, folder, parts, changes))
        {
            return null;
        }

        if (parts.HasFlag(SunshineParts.Commands) && CanRunFrom(folder))
        {
            bool allAppsHaveIt = PointPreparationsOfAll(ref conf, folder, changes);
            if (apps is not null && !PointApps(ref apps, folder, allAppsHaveIt, changes))
            {
                return null;
            }
        }

        if (parts.HasFlag(SunshineParts.Rescue) && CanRunFrom(folder) && apps is not null && !OpenRescue(ref apps, folder, parts, changes))
        {
            return null;
        }

        if ((parts & SunshineCovers.All) != SunshineParts.None && CanRunFrom(folder) && apps is not null && !SetCovers(ref apps, folder, parts, changes))
        {
            return null;
        }

        if (parts.HasFlag(SunshineParts.Controller))
        {
            foreach (var (name, value) in _controller)
            {
                if (ValueOf(conf, name) != value)
                {
                    SetOption(ref conf, name, value, changes);
                }
            }
        }

        if (parts.HasFlag(SunshineParts.Log) && !SaysEnough(ValueOf(conf, LogLevelOption)))
        {
            SetOption(ref conf, LogLevelOption, LogLevel, changes);
        }

        if (parts.HasFlag(SunshineParts.Video))
        {
            foreach (var (name, value) in _video)
            {
                // Only what is missing: a value the person chose stays.
                if (ValueOf(conf, name) is null)
                {
                    SetOption(ref conf, name, value, changes);
                }
            }
        }

        return new SunshinePlan(conf, apps, changes);
    }

    /// <summary>Takes back the changes that are still there as they were made. What the person changed since then stays, and so does a command
    /// whose program from before is gone: Sunshine does not open a stream when a command does not run (P3). The Trigger never goes back to
    /// running as administrator: the file that was in its place before may be another one by now.</summary>
    /// <param name="conf">The text of <c>sunshine.conf</c> now.</param>
    /// <param name="apps">The text of <c>apps.json</c> now.</param>
    /// <param name="done">What was changed, the first one first.</param>
    /// <param name="isGone">Whether the program with this full path is not on the PC.</param>
    /// <returns>With what was taken back in <see cref="SunshinePlan.Changes"/>; null when <c>apps.json</c> could not be understood.</returns>
    public static SunshinePlan? Undo(string conf, string? apps, IReadOnlyList<SunshineChange> done, Func<string, bool> isGone)
    {
        ArgumentNullException.ThrowIfNull(conf);
        ArgumentNullException.ThrowIfNull(done);
        ArgumentNullException.ThrowIfNull(isGone);
        if (apps is not null && AppsOf(Bytes(apps)) is null)
        {
            return null;
        }

        List<SunshineChange> undone = [];
        foreach (var change in done.Reverse())
        {
            bool wasUndone = change switch
            {
                { Kind: SunshineChangeKind.Option } => UndoOption(ref conf, change),
                { Kind: SunshineChangeKind.Cover } => UndoCover(ref apps, change),
                _ when SunshineProgramText.AnyGone([change.Before, change.UndoBefore], isGone) => false,
                { WasElevated: true } when change.Before == change.After && change.UndoBefore == change.UndoAfter => false,
                // The gate opens the stream without it; Sunshine by itself does not.
                { Kind: SunshineChangeKind.Command } when SunshineProgramText.PathOfPlaynite(change.Before) is { } playnite && isGone(playnite) => false,
                { Kind: SunshineChangeKind.Command } => UndoCommand(ref apps, change),
                { Kind: SunshineChangeKind.Application } => UndoApplication(ref apps, change),
                { Name: null } => UndoPreparationOfAll(ref conf, change),
                _ => UndoPreparation(ref apps, change),
            };
            if (wasUndone)
            {
                undone.Add(change);
            }
        }

        return new SunshinePlan(conf, apps, undone);
    }

    /// <summary>Some application of Sunshine tells the app when a stream begins and ends. The one of the rescue mode does not count: it is not
    /// for playing.</summary>
    /// <param name="conf">The text of <c>sunshine.conf</c>.</param>
    /// <param name="apps">The text of <c>apps.json</c>; null when there is none.</param>
    public static bool CallsTheTrigger(string conf, string? apps) =>
        HasTheTrigger(PreparationsOfAll(conf)?.List)
        || (apps is not null && (AppsOf(Bytes(apps))?.Items.Any(app => !OpensRescue(app) && HasTheTrigger(app["prep-cmd"])) ?? false));

    /// <summary>A command of the plan runs a program that is not there: Sunshine would open no stream (P3).</summary>
    /// <param name="plan">The changes to make.</param>
    /// <param name="isGone">Whether the program with this full path is not on the PC.</param>
    public static bool RunsWhatIsNotThere(SunshinePlan plan, Func<string, bool> isGone)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return SunshineProgramText.AnyGone(plan.Changes.SelectMany(change => new[] { change.After, change.UndoAfter }), isGone);
    }

    private static string? ValueOf(string conf, string name) => SunshineOptions.Find(conf, name)?.Value.Trim();

    private static bool SaysEnough(string? logLevel) => logLevel is ['0' or '1', ..] || _enoughLog.Contains(logLevel, StringComparer.Ordinal);

    private static void SetOption(ref string conf, string name, string value, List<SunshineChange> changes)
    {
        changes.Add(new SunshineChange(SunshineChangeKind.Option, name, ValueOf(conf, name), value));
        conf = SunshineOptions.Set(conf, name, value);
    }

    private static bool UndoOption(ref string conf, SunshineChange change)
    {
        // The page of Sunshine takes out of the file an option that is as it comes from the factory: for the screen, off.
        string? now = ValueOf(conf, change.Name!) ?? (change.Name == ScreenOption ? ScreenOff : null);
        if (now != change.After)
        {
            return false;
        }

        conf = change.Before is null ? SunshineOptions.Remove(conf, change.Name!) : SunshineOptions.Set(conf, change.Name!, change.Before);
        return true;
    }

    /// <summary>The preparations for all applications, in <c>sunshine.conf</c>. None is added: the Trigger goes only where Playnite is opened
    /// (João, 2026-12-22).</summary>
    /// <returns>Whether the Trigger is there.</returns>
    private static bool PointPreparationsOfAll(ref string conf, string folder, List<SunshineChange> changes)
    {
        if (PreparationsOfAll(conf) is not var (option, json, list))
        {
            return false;
        }

        // Sunshine reads this one by counting brackets, and takes "#" as the beginning of a comment.
        if (folder.AsSpan().IndexOfAny("[]#") < 0)
        {
            List<(int, int, string)> edits = [];
            PointPreparations(list, null, folder, edits, changes);
            conf = conf[..option.Start] + JsonSpan.Change(json, edits) + conf[option.End..];
        }

        return HasTheTrigger(list);
    }

    private static bool UndoPreparationOfAll(ref string conf, SunshineChange change)
    {
        if (PreparationsOfAll(conf) is not var (option, json, list) || UndoIn(list, change) is not { } edits)
        {
            return false;
        }

        conf = conf[..option.Start] + JsonSpan.Change(json, edits) + conf[option.End..];
        return true;
    }

    private static (SunshineOption Option, byte[] Json, JsonSpan List)? PreparationsOfAll(string conf)
    {
        if (SunshineOptions.Find(conf, AllAppsPreparations) is not { } option)
        {
            return null;
        }

        string written = conf[option.Start..option.End];
        byte[] json = Bytes(written);
        return !written.Contains('#', StringComparison.Ordinal) && JsonSpan.Read(json) is { Kind: JsonTokenType.StartArray } list ? (option, json, list) : null;
    }

    private static bool PointApps(ref string apps, string folder, bool allAppsHaveIt, List<SunshineChange> changes)
    {
        byte[] json = Bytes(apps);
        if (AppsOf(json) is not { } list)
        {
            return false;
        }

        List<(int, int, string)> edits = [];
        foreach (var app in list.Items)
        {
            // Sunshine opens none of its applications when one has no name; there is nothing to say about it either.
            if (app["name"]?.AsString is { } name)
            {
                PointApp(app, name, folder, allAppsHaveIt, edits, changes);
            }
        }

        apps = JsonSpan.Change(json, edits);
        return true;
    }

    private static void PointApp(
        JsonSpan app, string name, string folder, bool allAppsHaveIt, List<(int, int, string)> edits, List<SunshineChange> changes)
    {
        var preparations = app["prep-cmd"];
        if (preparations is { Kind: JsonTokenType.StartArray })
        {
            PointPreparations(preparations, name, folder, edits, changes);
        }

        // Run as administrator, it is left alone: it would run a file that any program of the person can change.
        if (app["cmd"] is { AsString: { } command } place
            && !IsOn(app["elevated"])
            && SunshineProgramText.PointTo(command, folder) is { } pointed
            && pointed != command)
        {
            edits.Add((place.Start, place.End, JsonSpan.Quote(pointed)));
            changes.Add(new SunshineChange(SunshineChangeKind.Command, name, command, pointed));
        }

        bool hasIt = HasTheTrigger(preparations) || (allAppsHaveIt && !IsOn(app["exclude-global-prep-cmd"]));
        if (OpensPlaynite(app) && !hasIt)
        {
            Add(app, preparations, name, folder, edits, changes);
        }
    }

    private static void Add(
        JsonSpan app, JsonSpan? preparations, string name, string folder, List<(int, int, string)> edits, List<SunshineChange> changes)
    {
        string start = SunshineProgramText.TriggerCommand(folder, "start");
        string end = SunshineProgramText.TriggerCommand(folder, "end");
        string entry = Preparation(start, end);
        edits.Add(preparations switch
        {
            null => (app.Start + 1, app.Start + 1, $"\"prep-cmd\": [{entry}], "), // the application has a name, so something comes after it
            { Kind: JsonTokenType.StartArray, Items: [.., var last] } => (last.End, last.End, ", " + entry),
            _ => (preparations.Start, preparations.End, $"[{entry}]"),
        });
        changes.Add(new SunshineChange(SunshineChangeKind.Preparation, name, null, start, null, end));
    }

    private static void PointPreparations(JsonSpan list, string? app, string folder, List<(int, int, string)> edits, List<SunshineChange> changes)
    {
        foreach (var entry in list.Items)
        {
            var start = entry["do"];
            var undo = entry["undo"];
            if (!HasTheTrigger(entry))
            {
                continue;
            }

            bool elevated = IsOn(entry["elevated"]);
            if (elevated && !(IsOnlyOurs(start) && IsOnlyOurs(undo)))
            {
                // Something else runs with it, and may need the administrator.
                continue;
            }

            string? newStart = Point(start, folder, edits);
            string? newUndo = Point(undo, folder, edits);
            if (elevated)
            {
                edits.Add((entry["elevated"]!.Start, entry["elevated"]!.End, "false"));
            }

            if (elevated || newStart != start?.AsString || newUndo != undo?.AsString)
            {
                changes.Add(new SunshineChange(
                    SunshineChangeKind.Preparation, app, start?.AsString, newStart, undo?.AsString, newUndo, elevated));
            }
        }
    }

    private static string? Point(JsonSpan? place, string folder, List<(int, int, string)> edits)
    {
        if (place?.AsString is not { } command)
        {
            return null;
        }

        string pointed = SunshineProgramText.PointTo(command, folder);
        if (pointed != command)
        {
            edits.Add((place.Start, place.End, JsonSpan.Quote(pointed)));
        }

        return pointed;
    }

    private static bool UndoPreparation(ref string? apps, SunshineChange change)
    {
        if (apps is null)
        {
            return false;
        }

        byte[] json = Bytes(apps);
        foreach (var app in Named(json, change.Name))
        {
            if (app["prep-cmd"] is { } list && UndoIn(list, change) is { } edits)
            {
                apps = JsonSpan.Change(json, edits);
                return true;
            }
        }

        return false;
    }

    private static bool UndoCommand(ref string? apps, SunshineChange change)
    {
        if (apps is null || change.Before is null)
        {
            return false;
        }

        byte[] json = Bytes(apps);
        foreach (var app in Named(json, change.Name))
        {
            // Made to run as administrator since then: a file from the folder of before may be another one by now.
            if (app["cmd"] is { AsString: { } command } place && command == change.After && !IsOn(app["elevated"]))
            {
                apps = JsonSpan.Change(json, [(place.Start, place.End, JsonSpan.Quote(change.Before))]);
                return true;
            }
        }

        return false;
    }

    private static List<(int, int, string)>? UndoIn(JsonSpan list, SunshineChange change)
    {
        for (int index = 0; index < list.Items.Count; index++)
        {
            var entry = list.Items[index];
            if (entry["do"]?.AsString != change.After || entry["undo"]?.AsString != change.UndoAfter || IsOn(entry["elevated"]))
            {
                continue;
            }

            if (change.IsNew)
            {
                return [Without(list.Items, index)];
            }

            List<(int, int, string)> edits = [];
            PutBack(entry["do"], change.Before, edits);
            PutBack(entry["undo"], change.UndoBefore, edits);
            return edits;
        }

        return null;
    }

    private static void PutBack(JsonSpan? place, string? before, List<(int, int, string)> edits)
    {
        if (place is not null && before is not null)
        {
            edits.Add((place.Start, place.End, JsonSpan.Quote(before)));
        }
    }

    /// <summary>Takes one out of the list, with the comma it no longer needs.</summary>
    private static (int, int, string) Without(IReadOnlyList<JsonSpan> items, int index) =>
        index > 0 ? (items[index - 1].End, items[index].End, string.Empty)
        : items.Count > 1 ? (items[0].Start, items[1].Start, string.Empty)
        : (items[0].Start, items[0].End, string.Empty);

    private static IEnumerable<JsonSpan> Named(byte[] json, string? name) =>
        (AppsOf(json)?.Items ?? []).Where(app => app["name"]?.AsString == name);

    private static JsonSpan? AppsOf(byte[] json) => JsonSpan.Read(json)?["apps"] is { Kind: JsonTokenType.StartArray } apps ? apps : null;

    /// <summary>In the list, or in one preparation of it.</summary>
    private static bool HasTheTrigger(JsonSpan? value) => value is not null
        && (value.Items.Any(HasTheTrigger)
            || SunshineProgramText.Runs(value["do"]?.AsString, SunshineProgramText.Trigger)
            || SunshineProgramText.Runs(value["undo"]?.AsString, SunshineProgramText.Trigger));

    private static bool IsOnlyOurs(JsonSpan? command) =>
        string.IsNullOrWhiteSpace(command?.AsString) || SunshineProgramText.IsOnlyTheTrigger(command.AsString);

    /// <summary>Sunshine takes true and "true"; anything it might take as yes counts as yes.</summary>
    private static bool IsOn(JsonSpan? value) => value is not null && value.Kind != JsonTokenType.Null && value.Text is not ("false" or "0" or "");

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);
}
