using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Sunshine;

/// <summary>
/// Shows what would change in Sunshine, changes it and takes it back, only when asked and never with a stream on
/// (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E52). One thing at a time: what is asked meanwhile is ignored.
/// </summary>
/// <param name="sunshine">Sunshine on this PC.</param>
/// <param name="programsFolder">Where Sunshine should run the Trigger and the gate from (ADR 0028, section 2).</param>
/// <param name="programsThere">Whether both are there.</param>
/// <param name="streamOn">Whether there is a stream, or something of one: a session to undo, the gate running.</param>
/// <param name="log">The log.</param>
/// <param name="offersRescue">Whether the application that opens the rescue mode is made too (E13); null is never.</param>
/// <param name="covers">The pictures of the applications it makes; null in the tests that do not need them.</param>
public sealed class SunshineSetupService(
    ISunshineConfiguration sunshine,
    string programsFolder,
    Func<bool> programsThere,
    Func<bool> streamOn,
    IDiagnosticLog log,
    Func<bool>? offersRescue = null,
    ISunshineCovers? covers = null)
{
    private const string Area = "programs";

    private const int Free = 0;
    private const int Looking = 1;
    private const int Changing = 2;

    /// <summary>What Sunshine can only be told with the Trigger and the gate in their folder.</summary>
    private const SunshineParts WithPrograms = SunshineParts.Commands | SunshineParts.App | SunshineParts.Rescue;

    /// <summary>Without these, the app works all the same.</summary>
    private const SunshineParts Optional = SunshineParts.Video | SunshineParts.Rescue;

    /// <summary>With these, an application that opens Playnite would not be seen, or could not be made.</summary>
    private static readonly SunshineNote[] _cannotSay = [SunshineNote.FolderName, SunshineNote.ProgramsNotThere, SunshineNote.AppsElsewhere];

    /// <summary>A Sunshine nobody set up: no option of its own, and no application that opens Playnite. It brings others, which do not change.</summary>
    private static readonly SunshineFiles _new = new(string.Empty, """{"apps":[]}""");

    private volatile Seen? _seen;
    private int _doing = Free;
    private int _coversTried;

    /// <summary>Raised on any thread, after <see cref="State"/> or <see cref="IsBusy"/> changed.</summary>
    public event Action? Changed;

    /// <summary>Null before the first look.</summary>
    public SunshineSetupState? State => _seen?.State;

    /// <summary>Something is going on, even if only a look.</summary>
    public bool IsBusy => Volatile.Read(ref _doing) != Free;

    /// <summary>Between a click and its answer.</summary>
    public bool IsChanging => Volatile.Read(ref _doing) == Changing;

    /// <summary>Reads the files of Sunshine again. Not on the thread of the screen.</summary>
    public void Look()
    {
        if (!Begin(Looking))
        {
            return;
        }

        try
        {
            PutCovers();
            _seen = Read(null);
        }
        finally
        {
            End();
        }
    }

    /// <summary>What would change once these are on the PC. The card does not show it. Not on the thread of the screen.</summary>
    /// <param name="withSunshine">As in a Sunshine that was just installed, when there is none.</param>
    /// <param name="withViGEmBus">As if the driver of the controller were here.</param>
    /// <param name="withPlaynite">As if Playnite were here.</param>
    /// <returns>Also the files it was worked out from; null when there is no Sunshine yet, or when nothing would change.</returns>
    public (SunshineSetupState State, SunshineFiles? Seen) Foresee(bool withSunshine, bool withViGEmBus, bool withPlaynite)
    {
        PutCovers();
        var look = sunshine.Look();
        bool isNew = withSunshine && !look.IsInstalled;
        if (isNew)
        {
            look = look with { IsInstalled = true, Files = _new };
        }

        var seen = Read(look with { HasViGEmBus = look.HasViGEmBus || withViGEmBus, HasPlaynite = look.HasPlaynite || withPlaynite }, null);
        return (seen.State, isNew ? null : seen.Files);
    }

    /// <summary>Makes the changes of these parts that the person saw outside the card (<see cref="Foresee"/>).</summary>
    /// <returns>Null when something else is going on: nothing was asked for.</returns>
    public async Task<SunshineAnswer?> ApplyAsync(SunshineFiles seen, SunshineParts parts, CancellationToken cancellationToken)
    {
        if (!Begin(Changing))
        {
            return null;
        }

        try
        {
            Changed?.Invoke();
            var answer = streamOn()
                ? SunshineAnswer.StreamOn
                : await AskAsync(() => sunshine.ApplyAsync(seen, parts, cancellationToken), SunshineAnswer.Applied, cancellationToken).ConfigureAwait(false);
            _seen = Read(answer);
            return answer;
        }
        finally
        {
            End();
        }
    }

    /// <summary>The change went along with an installation: writes down how it went, and reads the files again.</summary>
    public SunshineAnswer Answered(SunshineSetupResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var answer = WriteDown(result, SunshineAnswer.Applied);

        // Busy, it is being read again already.
        if (Begin(Changing))
        {
            try
            {
                _seen = Read(answer);
            }
            finally
            {
                End();
            }
        }

        return answer;
    }

    /// <summary>Makes the changes of these parts, the ones in <see cref="State"/>.</summary>
    public Task ApplyAsync(SunshineParts parts, CancellationToken cancellationToken) => RunAsync(
        seen => seen.State.CountOf(parts) > 0,
        seen =>
        {
            KeepPictures(seen.State, parts);
            return sunshine.ApplyAsync(seen.Files!, PartsToAsk(seen.State, parts), cancellationToken);
        },
        SunshineAnswer.Applied,
        cancellationToken);

    /// <summary>Takes back what the app changed and is still as it was left.</summary>
    public Task UndoAsync(CancellationToken cancellationToken) => RunAsync(
        seen => seen.State.CanUndo, seen => sunshine.UndoAsync(seen.Files!, cancellationToken), SunshineAnswer.Undone, cancellationToken);

    /// <summary>Before anything can point to them. Once: without a picture, Sunshine sends its own and everything else works.</summary>
    private void PutCovers()
    {
        if (covers is null || Interlocked.Exchange(ref _coversTried, 1) != 0)
        {
            return;
        }

        TryFiles(covers.Put);
    }

    private void TryFiles(Action work)
    {
        try
        {
            work();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Write(DiagnosticLevel.Warning, Area, DiagnosticEvents.SunshineSetupFailed, "the pictures for Moonlight were not written: " + ex.GetType().Name);
        }
    }

    /// <summary>Makes a cover of Playnite out of a picture the person chose. Nothing changes in Sunshine. Not on the thread of the screen.</summary>
    /// <returns>Which cover it became; none when the picture cannot be used.</returns>
    public SunshineParts TakePicture(string path)
    {
        var current = State?.Apps?.FirstOrDefault(app => app.Covers == SunshineCovers.OfPlaynite)?.Current ?? SunshineParts.None;
        var taken = SunshineParts.None;
        TryFiles(() => taken = covers?.Take(path, current) ?? SunshineParts.None);
        return taken;
    }

    /// <summary>Where the file of a cover is.</summary>
    public string PathOf(SunshineParts cover) => SunshineCovers.PathOf(programsFolder, cover);

    /// <summary>The picture the person had goes on being one of the choices.</summary>
    private void KeepPictures(SunshineSetupState state, SunshineParts parts)
    {
        const SunshineParts drawn = SunshineCovers.OfPlaynite & ~SunshineCovers.Own;
        if (state.Apps?.FirstOrDefault(app => app is { IsNew: false, Covers: SunshineCovers.OfPlaynite, Picture: not null }) is { } app
            && (state.CoversIn(parts) & drawn) != SunshineParts.None)
        {
            TryFiles(() => covers?.Keep(app.Picture!));
        }
    }

    private async Task RunAsync(
        Func<Seen, bool> hasSomething, Func<Seen, Task<SunshineSetupResult>> ask, SunshineAnswer done, CancellationToken cancellationToken)
    {
        if (!Begin(Changing))
        {
            return;
        }

        try
        {
            if (_seen is not { Files: not null } seen || !hasSomething(seen))
            {
                return;
            }

            // Of the time before, it would look like the answer to this one.
            _seen = seen with { State = seen.State with { Answer = null } };
            Changed?.Invoke();
            var answer = streamOn() ? SunshineAnswer.StreamOn : await AskAsync(() => ask(seen), done, cancellationToken).ConfigureAwait(false);
            _seen = Read(answer);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            // The app is closing. What already began goes on by itself.
        }
        finally
        {
            End();
        }
    }

    private async Task<SunshineAnswer> AskAsync(Func<Task<SunshineSetupResult>> ask, SunshineAnswer done, CancellationToken cancellationToken)
    {
        SunshineSetupResult result;
        try
        {
            result = await ask().ConfigureAwait(false);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Any kind: the files are read again, and the person has to be able to try again. No message in the log: it can carry a folder (P11).
            log.Write(DiagnosticLevel.Warning, Area, DiagnosticEvents.SunshineSetupFailed, "the change did not run: " + ex.GetType().Name);
            return SunshineAnswer.Failed;
        }

        return WriteDown(result, done);
    }

    private SunshineAnswer WriteDown(SunshineSetupResult result, SunshineAnswer done)
    {
        var answer = AnswerOf(result.Outcome, done);
        bool wentWell = answer is SunshineAnswer.Applied or SunshineAnswer.Undone or SunshineAnswer.UndoneInPart;
        log.Write(
            wentWell ? DiagnosticLevel.Info : DiagnosticLevel.Warning,
            Area,
            wentWell ? DiagnosticEvents.SunshineSetUp : DiagnosticEvents.SunshineSetupFailed,
            $"Sunshine: {answer} (code {result.Code})");
        return answer;
    }

    private static SunshineAnswer AnswerOf(SunshineSetupOutcome outcome, SunshineAnswer done) => outcome switch
    {
        SunshineSetupOutcome.Done => done,
        SunshineSetupOutcome.DoneInPart => SunshineAnswer.UndoneInPart,
        SunshineSetupOutcome.NotAllowed => SunshineAnswer.NotAllowed,
        SunshineSetupOutcome.OtherAccount => SunshineAnswer.OtherAccount,
        SunshineSetupOutcome.NoSunshine => SunshineAnswer.NoSunshine,
        SunshineSetupOutcome.Changed => SunshineAnswer.Changed,
        SunshineSetupOutcome.StreamOn => SunshineAnswer.StreamOn,
        SunshineSetupOutcome.NotUnderstood => SunshineAnswer.NotUnderstood,
        SunshineSetupOutcome.ProgramMissing => SunshineAnswer.ProgramMissing,
        SunshineSetupOutcome.LeftInPart => SunshineAnswer.LeftInPart,
        SunshineSetupOutcome.SunshineClosed => SunshineAnswer.SunshineClosed,
        _ => SunshineAnswer.Failed,
    };

    /// <summary>Only parts with something to change, so nothing is asked for that the person did not see.</summary>
    private static SunshineParts PartsToAsk(SunshineSetupState state, SunshineParts parts) =>
        state.Of(parts).Aggregate(state.CoversIn(parts), (all, change) => all | SunshineSetup.PartOf(change));

    private Seen Read(SunshineAnswer? answer) => Read(sunshine.Look(), answer);

    private Seen Read(SunshineLook look, SunshineAnswer? answer)
    {
        if (!look.IsInstalled)
        {
            return new Seen(null, new SunshineSetupState(SunshineStanding.Missing, [], Answer: answer));
        }

        var parts = SunshineParts.All
            & ~(look.UsesAmd ? SunshineParts.None : SunshineParts.Video)
            & ~(look.HasViGEmBus ? SunshineParts.None : SunshineParts.Controller)
            & ~(look.HasPlaynite ? SunshineParts.None : SunshineParts.App)
            & ~(offersRescue?.Invoke() == true ? SunshineParts.None : SunshineParts.Rescue);
        if (look.Files is not { } files || SunshineSetup.Plan(files.Conf, files.Apps, programsFolder, parts) is not { } plan)
        {
            return new Seen(null, new SunshineSetupState(SunshineStanding.NotUnderstood, [], Answer: answer));
        }

        var state = new SunshineSetupState(SunshineStanding.ToChange, plan.Changes, CanUndo: look.CanUndo, Answer: answer);
        state = state with { OpensPlaynite = state.Of(SunshineParts.Commands).Count > 0 || SunshineSetup.CallsTheTrigger(files.Conf, files.Apps) };
        var note = NoteOf(files, state, look);
        if (note == SunshineNote.ProgramsNotThere)
        {
            state = state with { Changes = state.Of(~WithPrograms) };
        }

        return new Seen(files, state with { Note = note, Standing = StandingOf(state, note), Apps = AppsOf(files, state) });
    }

    /// <summary>One for Playnite and one for the rescue mode, at most: a cover goes to every application that opens the same thing.</summary>
    private List<SunshineCoveredApp> AppsOf(SunshineFiles files, SunshineSetupState state)
    {
        if (covers is null || !SunshineSetup.CanRunFrom(programsFolder) || SunshineSetup.KeepsAppsElsewhere(files.Conf))
        {
            return [];
        }

        var there = SunshineSetup.CoveredApps(files.Apps);
        List<SunshineCoveredApp> apps = [];
        foreach (var of in (SunshineParts[])[SunshineCovers.OfPlaynite, SunshineCovers.OfRescue])
        {
            var own = of == SunshineCovers.OfPlaynite ? covers.FindOwn() : SunshineParts.None;
            if (there.FirstOrDefault(app => app.Covers == of) is { Name: { } name } found)
            {
                var current = SunshineCovers.At(found.Picture);
                string? other = current == SunshineParts.None && !string.IsNullOrWhiteSpace(found.Picture) ? found.Picture : null;
                apps.Add(new SunshineCoveredApp(of, name, IsNew: false, current, other, (current & SunshineCovers.Own) != SunshineParts.None ? current : own));
            }
            else if (state.Changes.FirstOrDefault(change => change.Kind == SunshineChangeKind.Application
                && SunshineSetup.PartOf(change) == (of == SunshineCovers.OfRescue ? SunshineParts.Rescue : SunshineParts.App)) is { Name: { } newName })
            {
                apps.Add(new SunshineCoveredApp(of, newName, IsNew: true, Own: own));
            }
        }

        return apps;
    }

    private SunshineNote NoteOf(SunshineFiles files, SunshineSetupState state, SunshineLook look)
    {
        // The Trigger and the gate only matter when a command would change.
        if (!SunshineSetup.CanRunFrom(programsFolder))
        {
            return SunshineNote.FolderName;
        }

        if (state.Of(WithPrograms).Count > 0 && !programsThere())
        {
            return SunshineNote.ProgramsNotThere;
        }

        if (SunshineSetup.KeepsAppsElsewhere(files.Conf))
        {
            return SunshineNote.AppsElsewhere;
        }

        bool lacksPlaynite = !state.OpensPlaynite && state.Of(SunshineParts.App).Count == 0;
        return lacksPlaynite && !look.HasPlaynite ? SunshineNote.NoPlaynite
            : lacksPlaynite && SunshineSetup.HasPlayniteName(files.Apps) ? SunshineNote.NameTaken
            : !look.HasViGEmBus ? SunshineNote.NoViGEmBus
            : SunshineNote.None;
    }

    private static SunshineStanding StandingOf(SunshineSetupState state, SunshineNote note) =>
        state.Of(~Optional).Count > 0 ? SunshineStanding.ToChange
        : !state.OpensPlaynite && !_cannotSay.Contains(note) ? SunshineStanding.NoPlaynite
        : state.Changes.Count > 0 ? SunshineStanding.Suggestion
        : SunshineStanding.Ready;

    private bool Begin(int what) => Interlocked.CompareExchange(ref _doing, what, Free) == Free;

    private void End()
    {
        Volatile.Write(ref _doing, Free);
        Changed?.Invoke();
    }

    /// <summary>The files the person sees on the screen: the auxiliary changes these and no others.</summary>
    private sealed record Seen(SunshineFiles? Files, SunshineSetupState State);
}
