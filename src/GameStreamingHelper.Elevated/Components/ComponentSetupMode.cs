using GameStreamingHelper.Elevated.ElevatedClose;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Elevated.Components;

/// <summary>
/// The <c>install-programs</c> mode of the auxiliary (docs/adr/0017-fechar-jogo-de-administrador.md, section 11): installs Sunshine, ViGEmBus
/// and RTSS, only the versions of <see cref="ApprovedComponents"/>. The app starts it through UAC when the person clicks; the scheduled task
/// can never reach it, because it always passes <c>elevated-close</c> first.
/// </summary>
internal static class ComponentSetupMode
{
    public static bool IsVerb(string verb) => string.Equals(verb, ComponentSetupContract.Verb, StringComparison.Ordinal);

    public static int Run(string[] args)
    {
        try
        {
            if (args.Length == 0 || !IsVerb(args[0]) || ComponentSetupContract.Read(args[1..]) is not var (sid, programs))
            {
                return (int)ElevatedCloseSetupExitCode.BadArguments;
            }

            if (!WindowsElevatedProcessSystem.IsCurrentProcessElevated())
            {
                return (int)ElevatedCloseSetupExitCode.NotElevated;
            }

            if ((WindowsElevatedProcessSystem.CurrentUserSid() is { } own ? SidText.Format(own) : null) is not { } user)
            {
                return (int)ElevatedCloseSetupExitCode.UserUnknown;
            }

            // Approved by another administrator: the files are in the folder of whoever clicked, and this process sees its own.
            if (!string.Equals(sid, user, StringComparison.OrdinalIgnoreCase))
            {
                return (int)ElevatedCloseSetupExitCode.OtherAccount;
            }

            // Known-folder lookups, not environment variables: the user's environment could point them somewhere they can write.
            string downloads = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                ComponentSetupContract.DataFolderName,
                ComponentSetupContract.DownloadsFolderName);
            var paths = ElevatedCloseInstallPaths.Under(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
            return new ComponentSetup(downloads, paths.Folder, ProtectedFolder.LockToAdministrators, new WindowsComponentSetupSystem()).Install(programs);
        }
        catch (Exception)
        {
            // Any failure means "stop here"; the exit code reports it, and the app looks at what is on the PC.
            return (int)ElevatedCloseSetupExitCode.UnexpectedError;
        }
    }
}
