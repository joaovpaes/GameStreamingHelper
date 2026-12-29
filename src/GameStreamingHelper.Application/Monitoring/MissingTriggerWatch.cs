using System.Globalization;
using GameStreamingHelper.Application.Channel;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Domain.Monitoring;

namespace GameStreamingHelper.Application.Monitoring;

/// <summary>
/// Notices when the Trigger that Sunshine is configured to run is gone, typically because the
/// antivirus quarantined it (docs/adr/0061-auxiliar-elevado-separado-do-trigger.md, section 3).
/// It only detects and warns (P8): nothing is restored, excluded or reinstalled.
/// In the same look, the commands that still call the app by its old name (docs/adr/0071-nome-game-streaming-helper.md, item 8):
/// that Trigger does not reach this app either.
/// </summary>
/// <remarks>
/// Checked when the app starts and then on an interval: with the Trigger gone Sunshine fails to
/// open the stream, so no signal of a session about to start ever reaches the app.
/// </remarks>
public sealed class MissingTriggerWatch
{
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(30);

    private readonly ITriggerFiles _files;
    private readonly ICurrentSettingsProvider _settingsProvider;
    private readonly string _appFolder;
    private readonly Func<string>? _helpersFolder;
    private readonly TimeProvider _timeProvider;
    private readonly IDiagnosticLog _log;
    private readonly HashSet<string> _warned = new(StringComparer.OrdinalIgnoreCase);
    private volatile IReadOnlyList<string> _missing = [];
    private volatile IReadOnlyList<SunshineCommand> _oldCommands = [];

    /// <param name="files">The files of Sunshine.</param>
    /// <param name="settingsProvider">Says where Sunshine is.</param>
    /// <param name="appFolder">Where the programs of this app are, for the commands to paste.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <param name="log">The log.</param>
    /// <param name="helpersFolder">Where Sunshine should run the Trigger and the gate from, asked at each check; null when next to the
    /// app.</param>
    public MissingTriggerWatch(
        ITriggerFiles files,
        ICurrentSettingsProvider settingsProvider,
        string appFolder,
        TimeProvider? timeProvider = null,
        IDiagnosticLog? log = null,
        Func<string>? helpersFolder = null)
    {
        _files = files;
        _settingsProvider = settingsProvider;
        _appFolder = appFolder;
        _helpersFolder = helpersFolder;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _log = log ?? NullDiagnosticLog.Instance;
    }

    /// <summary>The configured Trigger paths that were gone at the last check.</summary>
    public IReadOnlyList<string> Missing => _missing;

    /// <summary>Raised, on a background thread, when a Trigger is found gone for the first time
    /// since it was last seen.</summary>
    public event Action? Disappeared;

    /// <summary>The commands of Sunshine with the app's old name at the last check, already with the text to paste.</summary>
    public IReadOnlyList<SunshineCommand> OldCommands => _oldCommands;

    /// <summary>Raised, on a background thread, when commands with the old name show up.</summary>
    public event Action? OldNameFound;

    public async Task RunAsync(TimeSpan interval, CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                try
                {
                    Check();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // One bad check must not stop the watching for the rest of the app's life.
                    _log.Write(DiagnosticLevel.Error, "trigger", DiagnosticEvents.TriggerCheckFailed, "check failed: " + ex.Message);
                }

                await Task.Delay(interval, _timeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The app is shutting down.
        }
    }

    /// <summary>One look. The Sunshine configuration sits in the folder of the log the user
    /// pointed the app at; without a log path there is nothing to read.</summary>
    public void Check()
    {
        string? logPath = _settingsProvider.Current.SunshineLogPath;
        string? folder = string.IsNullOrWhiteSpace(logPath) ? null : Path.GetDirectoryName(logPath);
        if (string.IsNullOrEmpty(folder))
        {
            _missing = [];
            _oldCommands = [];
            return;
        }

        string? conf = _files.ReadText(Path.Combine(folder, "sunshine.conf"));
        string? apps = _files.ReadText(Path.Combine(folder, "apps.json"));
        CheckOldName(conf, apps);
        var referenced = TriggerCommandPaths.Find(conf, apps);

        List<string> missing = [];
        bool isNew = false;
        foreach (string path in referenced)
        {
            if (_files.IsGone(path))
            {
                missing.Add(path);
                isNew |= _warned.Add(path);
            }
            else if (_warned.Remove(path))
            {
                _log.Write(DiagnosticLevel.Info, "trigger", DiagnosticEvents.TriggerBack, "a missing Trigger is back");
            }
        }

        _missing = missing;
        if (!isNew)
        {
            return;
        }

        // No paths in the log: they usually carry the Windows user name (P11).
        _log.Write(
            DiagnosticLevel.Warning,
            "trigger",
            DiagnosticEvents.TriggerMissing,
            string.Create(
                CultureInfo.InvariantCulture,
                $"Sunshine runs a Trigger that is gone ({missing.Count} of {referenced.Count} path(s)); the antivirus may have quarantined it"));
        Disappeared?.Invoke();
    }

    private void CheckOldName(string? conf, string? apps)
    {
        var found = OldSunshineCommands.Find(conf, apps, _appFolder, _helpersFolder?.Invoke());
        if (conf is null && apps is null)
        {
            // Nothing is known now, and what was known stays.
            return;
        }

        bool isNew = found.Count > 0 && _oldCommands.Count == 0;
        _oldCommands = found;
        if (isNew)
        {
            // Only the count: the commands carry folders of the person (P11).
            _log.Write(
                DiagnosticLevel.Warning,
                "trigger",
                DiagnosticEvents.SunshineOldName,
                string.Create(CultureInfo.InvariantCulture, $"Sunshine still calls the app by its old name in {found.Count} command(s)"));
            OldNameFound?.Invoke();
        }
    }
}
