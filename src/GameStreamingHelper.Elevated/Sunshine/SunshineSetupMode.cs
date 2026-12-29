using GameStreamingHelper.Elevated.ElevatedClose;
using GameStreamingHelper.Protocol;
using Microsoft.Win32;

namespace GameStreamingHelper.Elevated.Sunshine;

/// <summary>
/// The <c>set-up-sunshine</c> and <c>undo-sunshine</c> modes of the auxiliary (docs/adr/0017-fechar-jogo-de-administrador.md, section 12). The
/// app starts them through UAC when the person clicks; the scheduled task can never reach them, because it always passes
/// <c>elevated-close</c> first.
/// </summary>
internal static class SunshineSetupMode
{
    private const string ServiceKey = @"SYSTEM\CurrentControlSet\Services\" + SunshineSetupContract.ServiceName;

    public static bool IsVerb(string verb) => verb is SunshineSetupContract.ApplyVerb or SunshineSetupContract.UndoVerb;

    public static int Run(string[] args)
    {
        try
        {
            string verb = args.Length > 0 ? args[0] : string.Empty;
            string[] rest = args.Length > 0 ? args[1..] : [];
            var apply = verb == SunshineSetupContract.ApplyVerb ? SunshineSetupContract.ReadApply(rest) : null;
            var undo = verb == SunshineSetupContract.UndoVerb ? SunshineSetupContract.ReadUndo(rest) : null;
            if ((apply?.Sid ?? undo?.Sid) is not { } sid)
            {
                return (int)ElevatedCloseSetupExitCode.BadArguments;
            }

            if (ElevatedCaller.Refuse(sid) is { } refused)
            {
                return (int)refused;
            }

            if (Changer() is not { } changer)
            {
                return (int)SunshineSetupExitCode.NotFound;
            }

            return apply is { } wanted ? changer.Apply(wanted.Fingerprint, wanted.Parts) : changer.Undo(undo!.Value.Fingerprint);
        }
        catch (Exception)
        {
            // Any failure means "stop here"; the exit code reports it, and the app reads the files of Sunshine again.
            return (int)ElevatedCloseSetupExitCode.UnexpectedError;
        }
    }

    /// <summary>Over the Sunshine of this PC; null when there is none inside Program Files.</summary>
    internal static SunshineChanger? Changer()
    {
        // Known-folder lookups, not environment variables: the user's environment could point them somewhere they can write.
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (SunshineSetupContract.ConfigFolderOf(ServiceProgramPath(), programFiles) is not { } config)
        {
            return null;
        }

        string programs = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            ComponentSetupContract.DataFolderName,
            SunshineSetupContract.ProgramsFolder);
        return new SunshineChanger(
            config, programs, ElevatedCloseInstallPaths.Under(programFiles).Folder, ProtectedFolder.LockToAdministrators, new WindowsSunshineService());
    }

    /// <summary>Some Sunshine is here, or was: a service, wherever it is, or files left in the place where the approved one goes.</summary>
    internal static bool IsAnyThere() =>
        ServiceProgramPath() is not null
        || Directory.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Sunshine", "config"));

    /// <summary>From the part of the registry only administrators can write. A variable in it is not filled in: it could come from the person.</summary>
    private static string? ServiceProgramPath()
    {
        using var key = Registry.LocalMachine.OpenSubKey(ServiceKey);
        return key?.GetValue("ImagePath", null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
    }
}
