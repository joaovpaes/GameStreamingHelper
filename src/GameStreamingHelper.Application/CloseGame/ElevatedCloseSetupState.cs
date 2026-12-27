using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.CloseGame;

/// <summary>Where the permission to close games that run as administrator stands
/// (docs/adr/0017-fechar-jogo-de-administrador.md, section 5), for the General screen.</summary>
public enum ElevatedCloseSetupState
{
    /// <summary>Not allowed yet; the button can allow it.</summary>
    NotAllowed,

    /// <summary>Allowed and up to date.</summary>
    Allowed,

    /// <summary>Allowed, but the installed auxiliary differs from the one next to the app (the app
    /// was updated), or the task of the app's old name is still there; allowing again settles both.</summary>
    Outdated,

    /// <summary>Not allowed, and this Windows account is not an administrator: "highest
    /// privileges" would not raise anything.</summary>
    NotAdminAccount,

    /// <summary>Not allowed, and the auxiliary is not next to the app, so there is nothing to
    /// install from.</summary>
    AuxiliaryMissing,

    /// <summary>The task exists but does not run the current auxiliary, or the only one is of the app's
    /// old name; the app does not use it, and allowing again replaces it
    /// (docs/adr/0061-auxiliar-elevado-separado-do-trigger.md, section 2; ADR 0017, section 10).</summary>
    NeedsReinstall,

    /// <summary>Only one of the installed copy and the task is there: something removed the other,
    /// possibly the antivirus (ADR 0061, section 3).</summary>
    Removed,
}

/// <summary>What the app found on the PC; <see cref="Decide"/> turns it into a state.</summary>
/// <param name="AdminAccount">The Windows account is an administrator (even if the app itself
/// runs without elevation).</param>
/// <param name="BundledPresent">The auxiliary is next to the app.</param>
/// <param name="InstalledPresent">The auxiliary is in the protected install folder.</param>
/// <param name="TaskRegistered">The scheduled task exists.</param>
/// <param name="SameFile">The installed auxiliary is byte for byte the one next to the app.</param>
/// <param name="TaskTarget">Which program the task runs; only meaningful when it exists.</param>
/// <param name="OldTaskRegistered">The scheduled task of the app's old name exists (ADR 0017, section 10).</param>
public sealed record ElevatedCloseSetupFacts(
    bool AdminAccount,
    bool BundledPresent,
    bool InstalledPresent,
    bool TaskRegistered,
    bool SameFile,
    ElevatedCloseTaskTarget TaskTarget,
    bool OldTaskRegistered)
{
    /// <summary>The state to show. Allowed means both the installed copy and the task exist and the
    /// task runs that copy; allowing again repairs every other case. Taking the old permission away needs
    /// the auxiliary next to the app, so without it that is not offered.</summary>
    public ElevatedCloseSetupState Decide()
    {
        bool oldToRemove = OldTaskRegistered && BundledPresent;
        if (TaskRegistered && TaskTarget != ElevatedCloseTaskTarget.Current)
        {
            return ElevatedCloseSetupState.NeedsReinstall;
        }

        if (InstalledPresent && TaskRegistered)
        {
            return oldToRemove || (BundledPresent && !SameFile) ? ElevatedCloseSetupState.Outdated : ElevatedCloseSetupState.Allowed;
        }

        if (oldToRemove)
        {
            return ElevatedCloseSetupState.NeedsReinstall;
        }

        if (InstalledPresent || TaskRegistered)
        {
            return ElevatedCloseSetupState.Removed;
        }

        if (!AdminAccount)
        {
            return ElevatedCloseSetupState.NotAdminAccount;
        }

        return BundledPresent ? ElevatedCloseSetupState.NotAllowed : ElevatedCloseSetupState.AuxiliaryMissing;
    }
}

/// <summary>How a click on "Permitir" or "Remover" went.</summary>
public enum ElevatedCloseSetupOutcome
{
    /// <summary>Done.</summary>
    Done,

    /// <summary>The user said no to the UAC prompt.</summary>
    Canceled,

    /// <summary>It ran and failed, or could not start; see the exit code.</summary>
    Failed,
}

/// <summary>The outcome of allowing or removing, with the auxiliary's exit code when it ran.</summary>
public sealed record ElevatedCloseSetupResult(ElevatedCloseSetupOutcome Outcome, ElevatedCloseSetupExitCode? ExitCode = null);
