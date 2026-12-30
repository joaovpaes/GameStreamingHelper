using System.Text;

namespace GameStreamingHelper.Protocol;

/// <summary>The picture of an application of Sunshine (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E13g).</summary>
public static partial class SunshineSetup
{
    private const string Picture = "image-path";

    /// <summary>The applications of Sunshine that can have a cover: which covers are for it, its name and the picture it has now. None when the
    /// list was not understood.</summary>
    public static IReadOnlyList<(SunshineParts Covers, string Name, string? Picture)> CoveredApps(string? apps) =>
        apps is null || AppsOf(Bytes(apps)) is not { } list ? []
        : [.. list.Items
            .Select(app => (Covers: CoversFor(app), Name: app["name"]?.AsString, Picture: app[Picture]?.AsString))
            .Where(app => app.Covers != SunshineParts.None && app.Name is not null)
            .Select(app => (app.Covers, app.Name!, app.Picture))];

    private static SunshineParts CoversFor(JsonSpan app) =>
        OpensRescue(app) ? SunshineCovers.OfRescue : OpensPlaynite(app) ? SunshineCovers.OfPlaynite : SunshineParts.None;

    /// <summary>The picture of an application the app makes: the one the person chose, or the usual one.</summary>
    private static string PictureOfNew(string folder, SunshineParts application, SunshineParts parts)
    {
        var chosen = SunshineCovers.ChosenIn(application, parts);
        return $"\"{Picture}\": {JsonSpan.Quote(SunshineCovers.PathOf(folder, chosen == SunshineParts.None ? SunshineCovers.ChosenIn(application, application) : chosen))}";
    }

    /// <summary>Gives the applications that are there the pictures the person chose. The others keep theirs.</summary>
    /// <returns>False when the list was not understood.</returns>
    private static bool SetCovers(ref string apps, string folder, SunshineParts parts, List<SunshineChange> changes)
    {
        byte[] json = Bytes(apps);
        if (AppsOf(json) is not { } list)
        {
            return false;
        }

        List<(int, int, string)> edits = [];
        foreach (var app in list.Items)
        {
            var cover = SunshineCovers.ChosenIn(CoversFor(app), parts);
            if (cover == SunshineParts.None || app["name"]?.AsString is not { } name)
            {
                continue;
            }

            var place = app[Picture];
            string path = SunshineCovers.PathOf(folder, cover);
            if (!string.Equals(place?.AsString, path, StringComparison.OrdinalIgnoreCase))
            {
                // The application has a name, so something comes after a picture put in front.
                edits.Add(place is null ? (app.Start + 1, app.Start + 1, $"\"{Picture}\": {JsonSpan.Quote(path)}, ") : (place.Start, place.End, JsonSpan.Quote(path)));
                changes.Add(new SunshineChange(SunshineChangeKind.Cover, name, place?.AsString, path));
            }
        }

        apps = JsonSpan.Change(json, edits);
        return true;
    }

    private static bool UndoCover(ref string? apps, SunshineChange change)
    {
        if (apps is null)
        {
            return false;
        }

        byte[] json = Bytes(apps);
        foreach (var app in Named(json, change.Name))
        {
            if (app[Picture] is { } place && place.AsString == change.After)
            {
                apps = JsonSpan.Change(json, [change.Before is null ? WithoutPicture(json, place) : (place.Start, place.End, JsonSpan.Quote(change.Before))]);
                return true;
            }
        }

        return false;
    }

    /// <summary>Takes the option out, with its name and the comma it no longer needs.</summary>
    private static (int, int, string) WithoutPicture(byte[] json, JsonSpan value)
    {
        int start = json.AsSpan(0, value.Start).LastIndexOf(Encoding.UTF8.GetBytes($"\"{Picture}\""));
        if (start < 0)
        {
            // Its name is written in some other way. To Sunshine, an empty one is none.
            return (value.Start, value.End, "\"\"");
        }

        int next = SkipSpaces(json, value.End);
        if (json[next] == ',')
        {
            return (start, SkipSpaces(json, next + 1), string.Empty);
        }

        int before = json.AsSpan(0, start).LastIndexOfAnyExcept(" \t\r\n"u8);
        return (json[before] == ',' ? before : start, value.End, string.Empty);
    }

    private static int SkipSpaces(byte[] json, int from) => from + json.AsSpan(from).IndexOfAnyExcept(" \t\r\n"u8);
}
