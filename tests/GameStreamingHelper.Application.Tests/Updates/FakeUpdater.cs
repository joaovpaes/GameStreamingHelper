using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Updates;

namespace GameStreamingHelper.Application.Tests.Updates;

/// <summary>Whoever would bring the versions from the internet.</summary>
internal sealed class FakeUpdater : IAppUpdater
{
    public string CurrentVersion => "0.3.0";

    public AppUpdate? Newest { get; set; }

    public Exception? LookFails { get; set; }

    public Exception? InstallFails { get; set; }

    /// <summary>Keeps the download going until it is set.</summary>
    public TaskCompletionSource? Hold { get; set; }

    public Action<Action<int>> OnDownload { get; set; } = _ => { };

    public int Looks { get; private set; }

    public int Downloads { get; private set; }

    public IReadOnlyList<string>? RestartArguments { get; private set; }

    public Task<AppUpdate?> LookAsync(CancellationToken cancellationToken)
    {
        Looks++;
        return LookFails is null ? Task.FromResult(Newest) : Task.FromException<AppUpdate?>(LookFails);
    }

    public async Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken)
    {
        Downloads++;
        OnDownload(progress);
        if (Hold is not null)
        {
            await Hold.Task.WaitAsync(cancellationToken);
        }
    }

    public void InstallOnceClosed(IReadOnlyList<string> restartArguments)
    {
        if (InstallFails is not null)
        {
            throw InstallFails;
        }

        RestartArguments = restartArguments;
    }
}

internal sealed class UpdateLog : IDiagnosticLog
{
    public List<string> Lines { get; } = [];

    public List<DiagnosticEvent> Events { get; } = [];

    public void Write(DiagnosticLevel level, string area, string message) => Lines.Add(message);

    public void Write(DiagnosticLevel level, string area, DiagnosticEvent logEvent, string message)
    {
        Events.Add(logEvent);
        Lines.Add(message);
    }
}
