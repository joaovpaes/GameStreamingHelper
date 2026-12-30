using System.Text;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Elevated.Sunshine;

/// <summary>What <see cref="SunshineChanger"/> needs from the PC, apart so the tests stop no service.</summary>
internal interface ISunshineService
{
    bool IsStreamOn();

    /// <summary>True when it was running and stopped; false when it was not running; null when it did not stop.</summary>
    bool? Stop();

    /// <summary>True when it is running.</summary>
    bool Start();
}

/// <summary>
/// Changes the configuration of Sunshine, and takes the change back (docs/adr/0017-fechar-jogo-de-administrador.md, section 12). What to change
/// comes from <see cref="SunshineSetup"/>, never from who called: that one only says which files the person saw. Before any change, a copy of the
/// files and the list of changes go to a folder only administrators can write in.
/// </summary>
/// <param name="config">The folder of Sunshine's files.</param>
/// <param name="programs">The folder of the Trigger and of the gate.</param>
/// <param name="protectedFolder">The folder of the auxiliary in Program Files.</param>
/// <param name="lockFolder">Leaves a folder writable by administrators only; false when it could not.</param>
/// <param name="service">Sunshine itself.</param>
internal sealed class SunshineChanger(
    string config, string programs, string protectedFolder, Func<string, bool> lockFolder, ISunshineService service)
{
    private const string NewFileSuffix = ".gsh-new";

    /// <summary>What changes the list of applications.</summary>
    private const SunshineParts InTheList = SunshineParts.Commands | SunshineParts.App | SunshineParts.Rescue | SunshineCovers.All;

    // Program Files: both folders are in it.
    private readonly string _root = Path.GetDirectoryName(protectedFolder)!;
    private readonly string _recordFolder = Path.Combine(protectedFolder, SunshineSetupContract.RecordFolder);
    private readonly string _record = Path.Combine(protectedFolder, SunshineSetupContract.RecordFolder, SunshineSetupContract.RecordFile);

    /// <summary>How many times the change starts again when a new Sunshine writes its first files meanwhile.</summary>
    private const int TriesOnNew = 3;

    /// <summary>How long a new Sunshine has to write its list of applications, which it does as soon as it opens.</summary>
    internal int NewListMs { get; init; } = 10_000;

    /// <summary>Makes the changes that are missing.</summary>
    /// <param name="fingerprint">Of the files the person saw.</param>
    /// <param name="parts">What the person chose.</param>
    public int Apply(string fingerprint, SunshineParts parts) => Alone(() => Apply(parts, fingerprint));

    /// <summary>The same in a Sunshine this run has just installed, which has no files anybody could have seen.</summary>
    public int ApplyToNew(SunshineParts parts) => Alone(() =>
    {
        // Its first files are written by itself, when it opens.
        if (!service.Start())
        {
            return SunshineSetupExitCode.NotRunning;
        }

        // Without the list, the application would be left out, and nobody would know.
        if ((parts & InTheList) != SunshineParts.None)
        {
            _ = SpinWait.SpinUntil(() => File.Exists(Path.Combine(config, SunshineSetupContract.AppsFile)), NewListMs);
        }

        var result = SunshineSetupExitCode.Changed;
        for (int tried = 0; tried < TriesOnNew && result == SunshineSetupExitCode.Changed; tried++)
        {
            result = Apply(parts, fingerprint: null);
        }

        return result;
    });

    /// <param name="parts">What the person chose.</param>
    /// <param name="fingerprint">Of the files the person saw; null when there were none.</param>
    private SunshineSetupExitCode Apply(SunshineParts parts, string? fingerprint)
    {
        if (!Directory.Exists(config))
        {
            return SunshineSetupExitCode.NotFound;
        }

        if (Read() is not { } before || ReadRecord() is not { } done)
        {
            return SunshineSetupExitCode.Unreadable;
        }

        if (fingerprint is not null && before.Fingerprint != fingerprint)
        {
            return SunshineSetupExitCode.Changed;
        }

        if ((parts & InTheList) != SunshineParts.None && !SunshineSetup.CanRunFrom(programs))
        {
            return SunshineSetupExitCode.ProgramMissing;
        }

        if (SunshineSetup.Plan(before.Conf, before.Apps, programs, parts) is not { } plan)
        {
            return SunshineSetupExitCode.Unreadable;
        }

        if (SunshineSetup.RunsWhatIsNotThere(plan, IsGone))
        {
            return SunshineSetupExitCode.ProgramMissing;
        }

        if (plan.Changes.Count == 0)
        {
            return SunshineSetupExitCode.Done;
        }

        // Written down first: if this stops halfway, there is a way back.
        if (done.Count == 0)
        {
            KeepCopy(before);
        }

        WriteRecord([.. done, .. plan.Changes]);
        var result = Change(before, plan);
        if (result is not (SunshineSetupExitCode.Done or SunshineSetupExitCode.NotPutBack))
        {
            Forget(done);
        }

        return result;
    }

    /// <summary>Takes back what is still as it was left.</summary>
    /// <param name="fingerprint">Of the files the app saw.</param>
    public int Undo(string fingerprint) => Alone(() =>
    {
        if (!Directory.Exists(config))
        {
            return SunshineSetupExitCode.NotFound;
        }

        if (Read() is not { } before || ReadRecord() is not { } done)
        {
            return SunshineSetupExitCode.Unreadable;
        }

        if (done.Count == 0)
        {
            return SunshineSetupExitCode.NothingToUndo;
        }

        if (before.Fingerprint != fingerprint)
        {
            return SunshineSetupExitCode.Changed;
        }

        if (SunshineSetup.Undo(before.Conf, before.Apps, done, IsGone) is not { } plan)
        {
            return SunshineSetupExitCode.Unreadable;
        }

        var result = plan.Changes.Count == 0 ? SunshineSetupExitCode.Done : Change(before, plan);
        if (result != SunshineSetupExitCode.Done)
        {
            return result;
        }

        Forget([]);
        return plan.Changes.Count == done.Count && !done.Any(change => change.WasElevated) ? SunshineSetupExitCode.Done : SunshineSetupExitCode.DoneInPart;
    });

    /// <summary>One run at a time, in a folder that is safe to write in, which goes away when nothing is left in it.</summary>
    private int Alone(Func<SunshineSetupExitCode> work)
    {
        Directory.CreateDirectory(protectedFolder);
        try
        {
            if (!ProtectedFolder.Secure(protectedFolder, lockFolder))
            {
                return (int)ElevatedCloseSetupExitCode.UnsafeFolder;
            }

            using var alone = new FileStream(_recordFolder + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            return (int)work();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (int)SunshineSetupExitCode.NotWritten;
        }
        finally
        {
            ProtectedFolder.DeleteIfEmpty(_recordFolder);
            ProtectedFolder.DeleteIfEmpty(protectedFolder);
        }
    }

    /// <summary>With Sunshine stopped, so that its page saves nothing meanwhile, and so that it reads the files again.</summary>
    private SunshineSetupExitCode Change(SunshineFiles before, SunshinePlan plan)
    {
        if (service.IsStreamOn())
        {
            return SunshineSetupExitCode.StreamOn;
        }

        SunshineSetupExitCode result;
        bool? wasRunning = null;
        bool isUp;
        try
        {
            wasRunning = service.Stop();
            result = wasRunning is null ? SunshineSetupExitCode.NotStopped : WhileStopped(before, plan);
        }
        finally
        {
            // Whatever happened: without Sunshine there is no stream at all.
            isUp = wasRunning == false || service.Start();
        }

        if (isUp)
        {
            return result;
        }

        if (result != SunshineSetupExitCode.Done)
        {
            return result == SunshineSetupExitCode.NotPutBack ? result : SunshineSetupExitCode.NotRunning;
        }

        bool isBack = PutBack(before);
        bool isUpNow = service.Start();
        return !isBack ? SunshineSetupExitCode.NotPutBack : isUpNow ? SunshineSetupExitCode.NotStarted : SunshineSetupExitCode.NotRunning;
    }

    private SunshineSetupExitCode WhileStopped(SunshineFiles before, SunshinePlan plan)
    {
        SunshineFiles? now;
        try
        {
            now = Read();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return SunshineSetupExitCode.Unreadable;
        }

        if (now != before)
        {
            return SunshineSetupExitCode.Changed;
        }

        if (TryWrite(SunshineSetupContract.ConfFile, plan.Conf) && TryWrite(SunshineSetupContract.AppsFile, plan.Apps))
        {
            return SunshineSetupExitCode.Done;
        }

        return PutBack(before) ? SunshineSetupExitCode.NotWritten : SunshineSetupExitCode.NotPutBack;
    }

    /// <summary>Both, even if the first does not go back.</summary>
    private bool PutBack(SunshineFiles before) =>
        TryWrite(SunshineSetupContract.ConfFile, before.Conf) & TryWrite(SunshineSetupContract.AppsFile, before.Apps);

    /// <summary>True when the file says this; null is a file this app leaves alone.</summary>
    private bool TryWrite(string name, string? text)
    {
        try
        {
            if (text is not null && !Encoding.UTF8.GetBytes(text).AsSpan().SequenceEqual(ReadFile(name) ?? []))
            {
                PutInPlace(Path.Combine(config, name), text);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Beside it first and then in its place at once: nobody finds half a file. It keeps the permissions it had.</summary>
    private static void PutInPlace(string target, string text)
    {
        string beside = target + NewFileSuffix;
        File.Delete(beside);
        try
        {
            using (var stream = new FileStream(beside, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(Encoding.UTF8.GetBytes(text));
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(target))
            {
                File.Replace(beside, target, destinationBackupFileName: null);
            }
            else
            {
                File.Move(beside, target);
            }
        }
        finally
        {
            // In place, it is no longer here; when that failed, it is of no use.
            File.Delete(beside);
        }
    }

    private SunshineFiles? Read() => SunshineFiles.From(ReadFile);

    /// <summary>Null when it is not there. A link, or a file too big to be one of these, is an error.</summary>
    private byte[]? ReadFile(string name)
    {
        string path = Path.Combine(config, name);
        for (string? folder = config; folder is not null && folder.Length > _root.Length; folder = Path.GetDirectoryName(folder))
        {
            if (ProtectedFolder.IsLink(folder))
            {
                throw new IOException("The folder is a link, or is in one.");
            }
        }

        if (!File.Exists(path))
        {
            return null;
        }

        if (ProtectedFolder.IsLink(path) || new FileInfo(path).Length > SunshineSetupContract.MaxFileBytes)
        {
            throw new IOException("Not a file of Sunshine.");
        }

        return File.ReadAllBytes(path);
    }

    /// <summary>What was changed before; empty when nothing was, null when it cannot be understood.</summary>
    private IReadOnlyList<SunshineChange>? ReadRecord() => File.Exists(_record) ? SunshineSetupContract.ReadRecord(File.ReadAllText(_record)) : [];

    /// <summary>The files from before the first change, for a person to look at. Undoing does not use them: it would take away what the
    /// person changed in Sunshine since then.</summary>
    private void KeepCopy(SunshineFiles before)
    {
        Directory.CreateDirectory(_recordFolder);
        File.WriteAllText(Path.Combine(_recordFolder, SunshineSetupContract.ConfFile), before.Conf);
        if (before.Apps is not null)
        {
            File.WriteAllText(Path.Combine(_recordFolder, SunshineSetupContract.AppsFile), before.Apps);
        }
    }

    private void WriteRecord(IReadOnlyList<SunshineChange> changes) => PutInPlace(_record, SunshineSetupContract.WriteRecord(changes));

    /// <summary>Goes back to the changes there were before; with none, nothing is left to undo. A change that stays in the list without being in
    /// Sunshine does no harm: undoing it finds nothing to take back.</summary>
    private void Forget(IReadOnlyList<SunshineChange> done)
    {
        try
        {
            if (done.Count > 0)
            {
                WriteRecord(done);
            }
            else
            {
                Directory.Delete(_recordFolder, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Some program is reading it. How the change went is what matters to who called.
        }
    }

    private static bool IsGone(string program) => !File.Exists(program);
}
