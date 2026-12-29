using GameStreamingHelper.Elevated.ElevatedClose;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Elevated;

/// <summary>Who this process runs as, for the modes that work with something of the person who clicked.</summary>
internal static class ElevatedCaller
{
    /// <summary>Why to stop here; null when this is elevated and runs as the account that clicked.</summary>
    /// <param name="sid">The account that clicked. Only compared, never used.</param>
    public static ElevatedCloseSetupExitCode? Refuse(string sid)
    {
        if (!WindowsElevatedProcessSystem.IsCurrentProcessElevated())
        {
            return ElevatedCloseSetupExitCode.NotElevated;
        }

        if ((WindowsElevatedProcessSystem.CurrentUserSid() is { } own ? SidText.Format(own) : null) is not { } user)
        {
            return ElevatedCloseSetupExitCode.UserUnknown;
        }

        // Approved by another administrator: this process sees the folders of that one, not of whoever clicked.
        return string.Equals(sid, user, StringComparison.OrdinalIgnoreCase) ? null : ElevatedCloseSetupExitCode.OtherAccount;
    }
}
