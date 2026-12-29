using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Components;

public enum ComponentStep
{
    /// <summary>Nothing is going on.</summary>
    Idle,
    Downloading,

    /// <summary>The approved file is on the PC, checked, waiting to be installed.</summary>
    Downloaded,
    Installing,
}

/// <summary>Why the last thing the person asked for did not happen.</summary>
public enum ComponentProblem
{
    None,

    /// <summary>There is a stream, or something of one: nothing is downloaded or installed.</summary>
    StreamOn,
    DownloadFailed,

    /// <summary>The site the file comes from does not answer: trying again now would not help.</summary>
    SiteOut,

    /// <summary>What came is not the approved file, and was thrown away.</summary>
    WrongFile,

    /// <summary>The program has to be closed first.</summary>
    ProgramOpen,

    /// <summary>The person, or Windows, said no to the administrator prompt.</summary>
    NotAllowed,

    /// <summary>The administrator prompt was approved with another account, which does not see the files of this one.</summary>
    OtherAccount,

    /// <summary>Windows is installing something else.</summary>
    WindowsBusy,

    /// <summary>The installer ran, and the approved version is not there.</summary>
    NotInstalled,
}

/// <summary>One component on the screen.</summary>
/// <param name="Id">Which one.</param>
/// <param name="Standing">Where it stands against the approved version.</param>
/// <param name="Version">The one on the PC; null when there is none, or it cannot be read.</param>
/// <param name="Step">What is going on with it.</param>
/// <param name="Percent">Of the download.</param>
/// <param name="Problem">Stays until the person asks for something else.</param>
/// <param name="RestartNeeded">Installed; Windows has to restart before it works.</param>
/// <param name="JustArrived">The app installed it now, on a PC that did not have it.</param>
public sealed record ComponentState(
    ComponentId Id,
    ComponentStanding Standing,
    string? Version,
    ComponentStep Step = ComponentStep.Idle,
    int Percent = 0,
    ComponentProblem Problem = ComponentProblem.None,
    bool RestartNeeded = false,
    bool JustArrived = false)
{
    /// <summary>The app has something to offer for it.</summary>
    public bool CanInstall => Standing is ComponentStanding.Missing or ComponentStanding.Old;
}
