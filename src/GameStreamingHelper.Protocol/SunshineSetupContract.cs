using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GameStreamingHelper.Protocol;

/// <summary>
/// What the app and the auxiliary agree on for changing the configuration of Sunshine (docs/adr/0017-fechar-jogo-de-administrador.md,
/// section 12). The auxiliary receives names and a fingerprint, never a path, a value or a command: it works out the change by itself, with
/// <see cref="SunshineSetup"/>.
/// </summary>
public static class SunshineSetupContract
{
    /// <summary>Makes the changes. Run elevated, through UAC, followed by the SID of the account that clicked, the fingerprint of the files
    /// the person saw, and the parts.</summary>
    public const string ApplyVerb = "set-up-sunshine";

    /// <summary>Takes them back. Followed by the SID and the fingerprint.</summary>
    public const string UndoVerb = "undo-sunshine";

    /// <summary>The Windows service of Sunshine, its program, and Sunshine itself, which that one opens.</summary>
    public const string ServiceName = "SunshineService";
    public const string ServiceProgram = "sunshinesvc";
    public const string Program = "sunshine";

    public const string ConfFile = "sunshine.conf";
    public const string AppsFile = "apps.json";

    /// <summary>Inside the auxiliary's folder in Program Files: only administrators write there, anyone reads.</summary>
    public const string RecordFolder = "sunshine";

    /// <summary>What was changed. While it is there, there is something to undo.</summary>
    public const string RecordFile = "changes.json";

    /// <summary>The folder of the Trigger and of the gate, inside the app's data (ADR 0028, section 2).</summary>
    public const string ProgramsFolder = "bin";

    /// <summary>What the gate gets instead of a program: it finds the Playnite of the person by itself (ADR 0062, addendum 16).</summary>
    public const string OpenPlaynite = "--playnite";

    /// <summary>What the gate gets instead of a program for the rescue mode, and the word the app opens it with (ADR 0027, decision of E13).</summary>
    public const string OpenRescue = "--rescue";

    /// <summary>Neither file of Sunshine comes near this size.</summary>
    public const int MaxFileBytes = 4 * 1024 * 1024;

    /// <summary>Every part, in the order they are asked for and shown. The pictures are in <see cref="SunshineCovers.Each"/>.</summary>
    public static IReadOnlyList<SunshineParts> EachPart { get; } =
        [SunshineParts.Screen, SunshineParts.App, SunshineParts.Commands, SunshineParts.Rescue, SunshineParts.Controller, SunshineParts.Log, SunshineParts.Video];

    /// <summary>The name of a part in the arguments.</summary>
    public static string NameOf(SunshineParts part) => part.ToString().ToLowerInvariant();

    /// <summary>The names of these, as they go in the arguments.</summary>
    public static IEnumerable<string> NamesOf(SunshineParts parts) => EachPart.Concat(SunshineCovers.Each).Where(part => parts.HasFlag(part)).Select(NameOf);

    /// <summary>The arguments after the verb of <see cref="ApplyVerb"/>: null unless they are a SID, a fingerprint and one or more known parts,
    /// none of them twice, and no two pictures for one application.</summary>
    public static (string Sid, string Fingerprint, SunshineParts Parts)? ReadApply(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Count < 3)
        {
            return null;
        }

        var parts = SunshineParts.None;
        foreach (string name in arguments.Skip(2))
        {
            // None, which is not in the list, when nothing has this name.
            var part = EachPart.Concat(SunshineCovers.Each).FirstOrDefault(one => NameOf(one) == name);
            if (part == SunshineParts.None || parts.HasFlag(part))
            {
                return null;
            }

            parts |= part;
        }

        return SunshineCovers.IsClear(parts) ? (arguments[0], arguments[1], parts) : null;
    }

    /// <summary>The same for <see cref="UndoVerb"/>: exactly a SID and a fingerprint.</summary>
    public static (string Sid, string Fingerprint)? ReadUndo(IReadOnlyList<string> arguments) =>
        arguments is [var sid, var fingerprint] ? (sid, fingerprint) : null;

    /// <summary>Where Sunshine keeps its files, from the program of its service. Null when it is not an installed Sunshine inside Program Files:
    /// elsewhere, any program could be able to change that folder.</summary>
    /// <param name="servicePath">As Windows has it: between quotes, or not.</param>
    /// <param name="programFiles">The folder of Program Files.</param>
    public static string? ConfigFolderOf(string? servicePath, string programFiles)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(programFiles);
        const string program = @"\tools\" + ServiceProgram + ".exe";
        string path = servicePath?.Trim().Trim('"') ?? string.Empty;
        string inside = programFiles.TrimEnd('\\') + '\\';
        return path.StartsWith(inside, StringComparison.OrdinalIgnoreCase)
            && path.EndsWith(program, StringComparison.OrdinalIgnoreCase)
            && path.Length > inside.Length + program.Length
            && !path.Contains("..", StringComparison.Ordinal)
            && !path.Contains('/', StringComparison.Ordinal)
                ? path[..^program.Length] + @"\config"
                : null;
    }

    public static string WriteRecord(IReadOnlyList<SunshineChange> changes) =>
        JsonSerializer.Serialize(new SunshineRecord(SunshineRecord.CurrentVersion, changes), SunshineRecordContext.Default.SunshineRecord);

    /// <summary>Null when it is not a record this version understands.</summary>
    public static IReadOnlyList<SunshineChange>? ReadRecord(string text)
    {
        try
        {
            return JsonSerializer.Deserialize(text, SunshineRecordContext.Default.SunshineRecord) is { Version: SunshineRecord.CurrentVersion, Changes: { } changes }
                ? changes
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>The two files of Sunshine, read the same way by the app and by the auxiliary.</summary>
/// <param name="Conf">The text of <c>sunshine.conf</c>; empty when there is none yet.</param>
/// <param name="Apps">The text of <c>apps.json</c>; null when there is none, or when Sunshine was told to use another file.</param>
public sealed record SunshineFiles(string Conf, string? Apps)
{
    // Text that is not UTF-8 is not changed: written back, it would not be what it was.
    private static readonly UTF8Encoding _strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>What the two say, in 64 digits: the auxiliary only changes the files the person saw.</summary>
    public string Fingerprint
    {
        get
        {
            // Each one by itself first, so that nothing of one passes for the beginning of the other.
            byte[] both =
            [
                .. SHA256.HashData(Encoding.UTF8.GetBytes(Conf)),
                .. SHA256.HashData(Encoding.UTF8.GetBytes(Apps ?? string.Empty)),
                (byte)(Apps is null ? 0 : 1),
            ];
            return Convert.ToHexString(SHA256.HashData(both));
        }
    }

    /// <param name="read">The content of a file of the folder of Sunshine, by its name; null when it is not there.</param>
    /// <returns>Null when one of them is not text.</returns>
    public static SunshineFiles? From(Func<string, byte[]?> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        try
        {
            string conf = _strict.GetString(read(SunshineSetupContract.ConfFile) ?? []);
            byte[]? apps = SunshineSetup.KeepsAppsElsewhere(conf) ? null : read(SunshineSetupContract.AppsFile);
            return new SunshineFiles(conf, apps is null ? null : _strict.GetString(apps));
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }
}

/// <summary>What was changed in Sunshine, the first change first.</summary>
internal sealed record SunshineRecord(int Version, IReadOnlyList<SunshineChange> Changes)
{
    public const int CurrentVersion = 1;
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, WriteIndented = true)]
[JsonSerializable(typeof(SunshineRecord))]
internal sealed partial class SunshineRecordContext : JsonSerializerContext;

/// <summary>Exit codes of <see cref="SunshineSetupContract.ApplyVerb"/> and <see cref="SunshineSetupContract.UndoVerb"/>. When everything was
/// refused before looking at Sunshine it is one of <see cref="ElevatedCloseSetupExitCode"/> instead.</summary>
public enum SunshineSetupExitCode
{
    Done = 0,

    /// <summary>Undone, except for what the person changed since then, what would leave Sunshine without a program to run, or the administrator
    /// the Trigger once had.</summary>
    DoneInPart = 60,

    /// <summary>There is no Sunshine installed in Program Files.</summary>
    NotFound = 61,

    /// <summary>The files are not the ones the person saw.</summary>
    Changed = 62,

    /// <summary>A stream is on: restarting Sunshine would end it.</summary>
    StreamOn = 63,

    /// <summary>One of the files could not be read or understood.</summary>
    Unreadable = 64,

    /// <summary>The Trigger or the gate is not in the folder Sunshine would run it from.</summary>
    ProgramMissing = 65,

    /// <summary>Sunshine did not stop, so nothing was changed.</summary>
    NotStopped = 66,

    /// <summary>The files could not be written; they are as they were.</summary>
    NotWritten = 67,

    /// <summary>Sunshine did not start with the change; the files are as they were.</summary>
    NotStarted = 68,

    /// <summary>There is nothing to undo.</summary>
    NothingToUndo = 69,

    /// <summary>It went wrong, and one of the files could not be put back: part of the change is there, and undoing takes it back.</summary>
    NotPutBack = 70,

    /// <summary>The files are as they were, but Sunshine did not open again.</summary>
    NotRunning = 71,
}
