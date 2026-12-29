namespace GameStreamingHelper.Application.Updates;

public enum AppUpdateStep
{
    /// <summary>Nobody has looked yet.</summary>
    None,
    Looking,
    UpToDate,
    Available,
    Downloading,

    /// <summary>On the PC, waiting for "Update now".</summary>
    Downloaded,

    /// <summary>The app is closing for the new version to come in.</summary>
    Installing,
}

/// <summary>Why the last thing the person asked for did not happen.</summary>
public enum AppUpdateProblem
{
    None,
    LookFailed,
    DownloadFailed,

    /// <summary>The app opened again in the same version.</summary>
    NotInstalled,

    /// <summary>There is a stream, or something of one: nothing is looked for, downloaded or installed.</summary>
    StreamOn,
}

/// <param name="Step">How far it is.</param>
/// <param name="Update">The version found, from the look on.</param>
/// <param name="Percent">Of the download.</param>
/// <param name="Problem">Stays until the next step begins.</param>
public sealed record AppUpdateState(
    AppUpdateStep Step,
    AppUpdate? Update = null,
    int Percent = 0,
    AppUpdateProblem Problem = AppUpdateProblem.None);
