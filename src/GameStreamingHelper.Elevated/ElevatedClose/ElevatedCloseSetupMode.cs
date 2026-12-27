using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Security;
using System.Text;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Elevated.ElevatedClose;

/// <summary>Where the auxiliary lives once installed (docs/adr/0017-fechar-jogo-de-administrador.md,
/// section 5): a folder under <c>%ProgramFiles%</c>, where only administrators can write.</summary>
/// <param name="Folder">The install folder.</param>
/// <param name="Executable">The installed auxiliary.</param>
/// <param name="OldFolder">The install folder of the app's old name; only ever cleaned (section 10).</param>
internal sealed record ElevatedCloseInstallPaths(string Folder, string Executable, string OldFolder)
{
    /// <summary>The paths under the given Program Files folder.</summary>
    public static ElevatedCloseInstallPaths Under(string programFiles)
    {
        string folder = Path.Combine(programFiles, ElevatedCloseContract.InstallFolderName);
        return new ElevatedCloseInstallPaths(
            folder,
            Path.Combine(folder, ElevatedCloseContract.ExecutableName),
            Path.Combine(programFiles, ElevatedCloseContract.OldInstallFolderName));
    }
}

/// <summary>
/// The <c>install</c> and <c>uninstall</c> modes of the auxiliary (ADR 0017, section 5). The app
/// starts them through UAC when the user clicks "Permitir" or "Remover"; the scheduled task can never
/// reach them, because it always passes <c>elevated-close</c> first. Install copies this executable
/// to the protected folder and registers the task; uninstall deletes both. Either one also takes away
/// what the app left under its old name (section 10), in the same UAC prompt.
/// </summary>
internal static class ElevatedCloseSetupMode
{
    private const int ToolTimeoutMs = 30_000;

    // icacls, applied to the install folder and everything in it: first the Administrators group
    // becomes the owner (an owner can always rewrite permissions, so a folder left by someone else
    // must not keep its old owner), then every permission goes back to what Program Files hands
    // down (only administrators and the system write), dropping any extra one found there.
    private static readonly string[] _ownByAdministrators = ["/setowner", "*S-1-5-32-544", "/T"];
    private static readonly string[] _resetToInherited = ["/reset", "/T"];

    /// <summary>Whether <paramref name="verb"/> selects one of these modes.</summary>
    public static bool IsSetupVerb(string verb) =>
        string.Equals(verb, ElevatedCloseContract.InstallVerb, StringComparison.Ordinal)
        || string.Equals(verb, ElevatedCloseContract.UninstallVerb, StringComparison.Ordinal);

    /// <summary>Runs <c>install</c> or <c>uninstall</c> and returns its exit code.</summary>
    public static int Run(string[] args)
    {
        try
        {
            // install <SID of the account that clicked>; uninstall alone.
            bool install = args is [ElevatedCloseContract.InstallVerb, _];
            bool uninstall = args is [ElevatedCloseContract.UninstallVerb];
            if (!install && !uninstall)
            {
                return (int)ElevatedCloseSetupExitCode.BadArguments;
            }

            if (!WindowsElevatedProcessSystem.IsCurrentProcessElevated())
            {
                return (int)ElevatedCloseSetupExitCode.NotElevated;
            }

            // Known-folder lookups, not environment variables: the user's environment could point
            // %ProgramFiles% or %SystemRoot% somewhere they can write.
            var paths = ElevatedCloseInstallPaths.Under(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
            ElevatedCloseSetupExitCode result = install ? Install(paths, args[1]) : Uninstall(paths);
            return (int)result;
        }
        catch (Exception)
        {
            // Any failure means "stop here"; the exit code reports it.
            return (int)ElevatedCloseSetupExitCode.UnexpectedError;
        }
    }

    private static ElevatedCloseSetupExitCode Install(ElevatedCloseInstallPaths paths, string requestedSid)
    {
        string? source = Environment.ProcessPath;
        if (string.IsNullOrEmpty(source) || !File.Exists(source))
        {
            return ElevatedCloseSetupExitCode.SourceMissing;
        }

        byte[]? sid = WindowsElevatedProcessSystem.CurrentUserSid();
        string? userSid = sid is null ? null : SidText.Format(sid);
        if (userSid is null)
        {
            return ElevatedCloseSetupExitCode.UserUnknown;
        }

        // The SID from the app is only compared, never used: the task always runs as the account
        // this elevated process belongs to. A different one means another administrator approved
        // the UAC prompt, and the task would be useless (and run for the wrong person).
        if (!string.Equals(requestedSid, userSid, StringComparison.OrdinalIgnoreCase))
        {
            return ElevatedCloseSetupExitCode.OtherAccount;
        }

        try
        {
            Directory.CreateDirectory(paths.Folder);

            // The whole design rests on this folder being writable by administrators only. A folder
            // that already existed (left by something else) is not trusted as found.
            if (!Secure(paths.Folder, LockToAdministrators))
            {
                return ElevatedCloseSetupExitCode.UnsafeFolder;
            }

            if (!SamePath(source, paths.Executable))
            {
                CopyLocked(source, paths.Executable);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ElevatedCloseSetupExitCode.FileFailed;
        }

        // The definition is written inside the protected folder, never in the user's temp folder.
        string definition = Path.Combine(paths.Folder, "task.xml");
        try
        {
            File.Delete(definition);
            File.WriteAllText(definition, ElevatedCloseTaskDefinition.Build(userSid, paths), Encoding.Unicode);
            // A task with this name made earlier by anyone else goes first, so nothing of it (its
            // permissions included) survives into the new one.
            _ = DeleteTask(ElevatedCloseContract.TaskName);
            string[] create = ["/Create", "/TN", ElevatedCloseContract.TaskName, "/XML", definition, "/F"];
            if (RunSystemTool("schtasks.exe", create) != 0)
            {
                return ElevatedCloseSetupExitCode.TaskFailed;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ElevatedCloseSetupExitCode.FileFailed;
        }
        finally
        {
            // Left behind it is harmless: it sits in the protected folder and nothing points at it.
            _ = TryDelete(definition);
        }

        // Last, with the new permission in place, and it does not fail it: the app looks for the old
        // task by itself and offers to try again while it is there.
        _ = RemoveOld(paths);
        return ElevatedCloseSetupExitCode.Done;
    }

    private static ElevatedCloseSetupExitCode Uninstall(ElevatedCloseInstallPaths paths)
    {
        // The new one first; the old one is tried even when that fails, and the first failure is the answer.
        ElevatedCloseSetupExitCode current = DeleteTask(ElevatedCloseContract.TaskName)
            // Locked when it was installed, so here only a link stops it.
            ? CleanFolder(paths.Folder, ElevatedCloseContract.InstalledFileNames, folder => !HasLinks(folder))
            : ElevatedCloseSetupExitCode.TaskFailed;
        ElevatedCloseSetupExitCode old = RemoveOld(paths);
        return current != ElevatedCloseSetupExitCode.Done ? current : old;
    }

    /// <summary>Takes away the permission given under the app's old name (section 10): the task first,
    /// so nothing points at the folder any more, then what the app had put in the folder.</summary>
    private static ElevatedCloseSetupExitCode RemoveOld(ElevatedCloseInstallPaths paths) =>
        DeleteTask(ElevatedCloseContract.OldTaskName)
            ? RemoveOldFolder(paths.OldFolder, Environment.ProcessPath, LockToAdministrators)
            : ElevatedCloseSetupExitCode.TaskFailed;

    /// <summary>The folder half of <see cref="RemoveOld"/>, apart so the tests can point it at a throwaway folder.</summary>
    /// <param name="folder">The old install folder.</param>
    /// <param name="running">The program running this mode.</param>
    /// <param name="lockFolder">Leaves the folder writable by administrators only; false when it could not.</param>
    internal static ElevatedCloseSetupExitCode RemoveOldFolder(string folder, string? running, Func<string, bool> lockFolder)
    {
        // The person may have unzipped the app itself there. Then these files are the app's, not a copy
        // of the permission, and Sunshine may start that Trigger: without it the stream does not open.
        bool appLivesThere = File.Exists(Path.Combine(folder, ElevatedCloseContract.OldAppFileName))
            || (running is not null && SamePath(Path.GetDirectoryName(running), folder));
        return appLivesThere
            ? ElevatedCloseSetupExitCode.Done
            : CleanFolder(folder, ElevatedCloseContract.OldFileNames, path => Secure(path, lockFolder));
    }

    /// <summary>Makes a folder found on the PC safe to write in and delete from: no link anywhere in it
    /// (going through one would land somewhere else), and only administrators able to change it. The
    /// links are looked for again once it is locked: until then another program could have made one.</summary>
    private static bool Secure(string folder, Func<string, bool> lockFolder) =>
        !HasLinks(folder) && lockFolder(folder) && !HasLinks(folder);

    private static bool LockToAdministrators(string folder)
    {
        string[] own = [folder, .. _ownByAdministrators];
        string[] reset = [folder, .. _resetToInherited];
        return RunSystemTool("icacls.exe", own) == 0 && RunSystemTool("icacls.exe", reset) == 0;
    }

    /// <summary>Deletes the named files, and the folder when nothing is left. Never recursive, and
    /// nothing at all when the folder is not safe. A file in use does not keep the others there.</summary>
    private static ElevatedCloseSetupExitCode CleanFolder(string folder, IReadOnlyList<string> fileNames, Func<string, bool> isSafe)
    {
        try
        {
            if (!Directory.Exists(folder))
            {
                return ElevatedCloseSetupExitCode.Done;
            }

            if (!isSafe(folder))
            {
                return ElevatedCloseSetupExitCode.UnsafeFolder;
            }

            bool allGone = true;
            foreach (string name in fileNames)
            {
                // A copy running this very mode cannot delete itself; the app always starts the one
                // next to it, so this only matters if that one is missing.
                string path = Path.Combine(folder, name);
                if (!SamePath(Environment.ProcessPath, path))
                {
                    allGone &= TryDelete(path);
                }
            }

            if (!Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
            }

            return allGone ? ElevatedCloseSetupExitCode.Done : ElevatedCloseSetupExitCode.FileFailed;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ElevatedCloseSetupExitCode.FileFailed;
        }
    }

    /// <summary>Deletes a scheduled task, then makes sure it is gone: "not found" and "deleted" both end
    /// with no task. No answer from the Task Scheduler is not "gone".</summary>
    private static bool DeleteTask(string name)
    {
        string[] delete = ["/Delete", "/TN", name, "/F"];
        string[] query = ["/Query", "/TN", name];
        _ = RunSystemTool("schtasks.exe", delete);
        return RunSystemTool("schtasks.exe", query) is int code && code != 0;
    }

    /// <summary>Runs a Windows tool from System32 by its full path (never through PATH), from
    /// System32, without a window; its exit code, or null when it did not start or did not finish.</summary>
    private static int? RunSystemTool(string tool, string[] arguments)
    {
        string system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var info = new ProcessStartInfo(Path.Combine(system, tool))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = system,
        };
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(info);
            if (process is null)
            {
                return null;
            }

            if (!process.WaitForExit(ToolTimeoutMs))
            {
                process.Kill();
                return null;
            }

            return process.ExitCode;
        }
        catch (Win32Exception)
        {
            return null;
        }
    }

    /// <summary>Copies while holding the source open for reading only, so it cannot be renamed or
    /// changed halfway; writes next to the target first, then swaps, so a failed copy never leaves
    /// half a file.</summary>
    private static void CopyLocked(string source, string target)
    {
        string staging = target + ".new";
        File.Delete(staging);
        using (var from = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var to = new FileStream(staging, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            from.CopyTo(to);
        }

        File.Move(staging, target, overwrite: true);
    }

    private static bool HasLinks(string folder) => IsLink(folder) || ContainsLinks(folder);

    private static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    private static bool ContainsLinks(string folder)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false };
        foreach (string entry in Directory.EnumerateFileSystemEntries(folder, "*", options))
        {
            if (IsLink(entry))
            {
                return true;
            }
        }

        return false;
    }

    private static bool SamePath(string? first, string second) =>
        first is not null
        && string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the file is not there any more, false when Windows did not let it go.</summary>
    private static bool TryDelete(string path)
    {
        try
        {
            File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}

/// <summary>The scheduled task's definition, in the Task Scheduler's XML format.</summary>
internal static class ElevatedCloseTaskDefinition
{
    /// <summary>
    /// A task that runs as <paramref name="userSid"/>, only while that user is signed in (no stored
    /// password), with the highest privileges the account has; hidden, with no trigger (started on
    /// demand only), stopped after 30 seconds, and never twice at once. Its single action is the
    /// installed auxiliary with <c>elevated-close</c> fixed in front of the three values the app
    /// passes (ADR 0017, section 2).
    /// </summary>
    public static string Build(string userSid, ElevatedCloseInstallPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        string user = SecurityElement.Escape(userSid);
        string command = SecurityElement.Escape("\"" + paths.Executable + "\"");
        string folder = SecurityElement.Escape(paths.Folder);
        string name = SecurityElement.Escape("\\" + ElevatedCloseContract.TaskName);
        string arguments = ElevatedCloseRequest.Verb + " $(Arg0) $(Arg1) $(Arg2)";

        return $$"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo>
                <Author>Game Streaming Helper</Author>
                <Description>Game Streaming Helper: closes a game that runs as administrator when you hold the close-game combo during a stream. Remove it from the app's General screen.</Description>
                <URI>{{name}}</URI>
              </RegistrationInfo>
              <Principals>
                <Principal id="Author">
                  <UserId>{{user}}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>false</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <IdleSettings>
                  <StopOnIdleEnd>false</StopOnIdleEnd>
                  <RestartOnIdle>false</RestartOnIdle>
                </IdleSettings>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>true</Hidden>
                <RunOnlyIfIdle>false</RunOnlyIfIdle>
                <WakeToRun>false</WakeToRun>
                <ExecutionTimeLimit>PT30S</ExecutionTimeLimit>
                <Priority>4</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>{{command}}</Command>
                  <Arguments>{{arguments}}</Arguments>
                  <WorkingDirectory>{{folder}}</WorkingDirectory>
                </Exec>
              </Actions>
            </Task>
            """;
    }
}

/// <summary>Writes a binary SID in its usual text form (<c>S-1-5-21-...</c>).</summary>
internal static class SidText
{
    /// <summary>The text form of <paramref name="sid"/>; null when the bytes are not a valid SID.</summary>
    public static string? Format(ReadOnlySpan<byte> sid)
    {
        if (sid.Length < 8)
        {
            return null;
        }

        int revision = sid[0];
        int count = sid[1];
        if (revision != 1 || count > 15 || sid.Length != 8 + (4 * count))
        {
            return null;
        }

        ulong authority = 0;
        for (int index = 2; index < 8; index++)
        {
            authority = (authority << 8) | sid[index];
        }

        var text = new StringBuilder("S-1-");
        text.Append(authority.ToString(CultureInfo.InvariantCulture));
        for (int index = 0; index < count; index++)
        {
            uint part = BinaryPrimitives.ReadUInt32LittleEndian(sid.Slice(8 + (4 * index), 4));
            text.Append('-').Append(part.ToString(CultureInfo.InvariantCulture));
        }

        return text.ToString();
    }
}
