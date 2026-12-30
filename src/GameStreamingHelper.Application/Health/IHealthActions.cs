namespace GameStreamingHelper.Application.Health;

/// <summary>How what a button of the Health screen did ended. The UI string is <c>Health.Answer.&lt;name&gt;</c>.</summary>
public enum HealthAnswer
{
    /// <summary>Nothing to say: the line itself tells what is there now.</summary>
    None,

    /// <summary>Windows did not get the permission.</summary>
    NotAllowed,

    /// <summary>Playnite holds the files of its extension.</summary>
    PlayniteOpen,

    /// <summary>Playnite is on the screen, and the rest is up to the person.</summary>
    PlayniteOpened,
    RtssDidNotOpen,

    /// <summary>Nothing changes during a stream.</summary>
    StreamOn,
    Failed,
}

/// <summary>What the Health screen can do about Windows, RTSS and Playnite. Only when the person asks.</summary>
public interface IHealthActions
{
    /// <param name="fullScreen">The one for the controller, and not the one for the mouse.</param>
    HealthAnswer OpenPlaynite(bool fullScreen);

    /// <summary>Opens RTSS without administrator and waits for it to be there.</summary>
    Task<HealthAnswer> StartRtssAsync(CancellationToken cancellationToken);

    /// <summary>Asks Windows once for the write permission on the one file of RTSS the app changes (ADR 0012).</summary>
    Task<HealthAnswer> AllowRtssAsync(CancellationToken cancellationToken);

    /// <summary>Asks Windows once for the task that closes games that run as administrator (ADR 0017).</summary>
    Task<HealthAnswer> AllowAdministratorAsync(CancellationToken cancellationToken);
}
