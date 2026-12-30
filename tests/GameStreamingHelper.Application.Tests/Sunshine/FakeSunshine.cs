using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Tests.Sunshine;

/// <summary>A Sunshine made of two texts. It does what the auxiliary does: the same rule, over the files it has now.</summary>
internal sealed class FakeSunshine(string programs) : ISunshineConfiguration
{
    /// <summary>The controller and the log as the app needs them, for the tests about something else.</summary>
    public const string RestIsReady = "gamepad = x360\ngamepad_driver = vigembus\nmin_log_level = 1\n";

    private readonly List<SunshineChange> _done = [];

    public bool IsInstalled { get; set; } = true;

    /// <summary>All set, until a test says otherwise. Null when they cannot be read.</summary>
    public SunshineFiles? Files { get; set; } = new(
        RestIsReady, SunshineSetup.Plan(string.Empty, """{"apps":[]}""", programs.Length > 0 ? programs : @"C:\bin", SunshineParts.App)!.Apps);

    public bool UsesAmd { get; set; }

    public bool HasViGEmBus { get; set; } = true;

    public bool HasPlaynite { get; set; } = true;

    /// <summary>What the auxiliary was asked for.</summary>
    public List<string> Asked { get; } = [];

    /// <summary>Instead of doing it.</summary>
    public SunshineSetupResult? Answer { get; set; }

    public Exception? Breaks { get; set; }

    /// <summary>Holds the answer until it is set.</summary>
    public TaskCompletionSource? Hold { get; set; }

    public SunshineLook Look() => new(IsInstalled, IsInstalled ? Files : null, IsInstalled && _done.Count > 0, UsesAmd, HasViGEmBus, HasPlaynite);

    public Task<SunshineSetupResult> ApplyAsync(SunshineFiles files, SunshineParts parts, CancellationToken cancellationToken) =>
        RunAsync("apply " + parts, files, () =>
        {
            var plan = SunshineSetup.Plan(files.Conf, files.Apps, programs, parts)!;
            Files = new SunshineFiles(plan.Conf, plan.Apps);
            _done.AddRange(plan.Changes);
        });

    public Task<SunshineSetupResult> UndoAsync(SunshineFiles files, CancellationToken cancellationToken) =>
        RunAsync("undo", files, () =>
        {
            var plan = SunshineSetup.Undo(files.Conf, files.Apps, _done, _ => false)!;
            Files = new SunshineFiles(plan.Conf, plan.Apps);
            _done.Clear();
        });

    private async Task<SunshineSetupResult> RunAsync(string what, SunshineFiles files, Action work)
    {
        Asked.Add(what);
        if (Hold is { } hold)
        {
            await hold.Task;
        }

        if (Breaks is { } problem)
        {
            throw problem;
        }

        if (Answer is { } answer)
        {
            return answer;
        }

        if (files != Files)
        {
            return new SunshineSetupResult(SunshineSetupOutcome.Changed, (int)SunshineSetupExitCode.Changed);
        }

        work();
        return new SunshineSetupResult(SunshineSetupOutcome.Done, 0);
    }
}
