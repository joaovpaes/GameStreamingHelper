using System.Text;
using System.Text.Json;

namespace GameStreamingHelper.Domain.Monitoring;

/// <summary>Where in Sunshine a command is written.</summary>
public enum SunshineCommandPlace
{
    /// <summary>"Do" of Command Preparations.</summary>
    Do,

    /// <summary>"Undo" of Command Preparations.</summary>
    Undo,

    /// <summary>The command of an application.</summary>
    Command,

    /// <summary>One of the detached commands of an application.</summary>
    Detached,
}

/// <summary>One command of Sunshine's configuration.</summary>
/// <param name="Place">Where it is written.</param>
/// <param name="App">The application it belongs to; null for the general ones, and for an application without a name.</param>
/// <param name="Text">The command as Sunshine runs it.</param>
public sealed record SunshineCommand(SunshineCommandPlace Place, string? App, string Text);

/// <summary>
/// Reads the commands Sunshine is told to run: the general preparations in <c>sunshine.conf</c>, and the preparations and the
/// commands of each application in <c>apps.json</c>. A file that is not there, or that it does not understand, has none.
/// </summary>
public static class SunshineCommands
{
    private const string GlobalKey = "global_prep_cmd";

    public static IReadOnlyList<SunshineCommand> Read(string? sunshineConf, string? appsJson)
    {
        List<SunshineCommand> commands = [];
        AddGlobalCommands(sunshineConf, commands);
        AddAppCommands(appsJson, commands);
        return commands;
    }

    private static void AddGlobalCommands(string? conf, List<SunshineCommand> commands)
    {
        if (conf is null)
        {
            return;
        }

        var lines = conf.Split('\n');
        for (int index = 0; index < lines.Length; index++)
        {
            string line = lines[index].TrimStart();
            int equals = line.IndexOf('=', StringComparison.Ordinal);
            if (equals < 0 || !line.AsSpan(0, equals).Trim().Equals(GlobalKey, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // The list may go on over the next lines: the reader takes one JSON value and
            // ignores whatever comes after it.
            string rest = string.Join('\n', lines[(index + 1)..].Prepend(line[(equals + 1)..]));
            try
            {
                var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(rest));
                using var document = JsonDocument.ParseValue(ref reader);
                AddPrepCommands(document.RootElement, null, commands);
            }
            catch (JsonException)
            {
                // Not a list we understand: nothing to check there.
            }
        }
    }

    private static void AddAppCommands(string? json, List<SunshineCommand> commands)
    {
        if (json is null)
        {
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("apps", out var apps)
                || apps.ValueKind != JsonValueKind.Array)
            {
                return;
            }

            foreach (var app in apps.EnumerateArray().Where(app => app.ValueKind == JsonValueKind.Object))
            {
                string? name = app.TryGetProperty("name", out var given) ? TextOf(given) : null;
                if (app.TryGetProperty("prep-cmd", out var prep))
                {
                    AddPrepCommands(prep, name, commands);
                }

                if (app.TryGetProperty("cmd", out var command))
                {
                    Add(command, SunshineCommandPlace.Command, name, commands);
                }

                if (app.TryGetProperty("detached", out var detached) && detached.ValueKind == JsonValueKind.Array)
                {
                    foreach (var one in detached.EnumerateArray())
                    {
                        Add(one, SunshineCommandPlace.Detached, name, commands);
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Sunshine may be rewriting the file; the next check reads it again.
        }
    }

    private static void AddPrepCommands(JsonElement list, string? app, List<SunshineCommand> commands)
    {
        if (list.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var entry in list.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object))
        {
            if (entry.TryGetProperty("do", out var start))
            {
                Add(start, SunshineCommandPlace.Do, app, commands);
            }

            if (entry.TryGetProperty("undo", out var undo))
            {
                Add(undo, SunshineCommandPlace.Undo, app, commands);
            }
        }
    }

    private static void Add(JsonElement value, SunshineCommandPlace place, string? app, List<SunshineCommand> commands)
    {
        if (TextOf(value) is { Length: > 0 } text)
        {
            commands.Add(new SunshineCommand(place, app, text));
        }
    }

    private static string? TextOf(JsonElement value) => value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
