using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Elevated.Components;

/// <summary>What <see cref="ComponentSetup"/> needs from the PC, apart so the tests install nothing.</summary>
internal interface IComponentSetupSystem
{
    bool IsStreamOn();

    /// <summary>A program or library of the installed version is in use.</summary>
    bool IsInUse(ComponentId id);

    /// <summary>Where RTSS is, or where it goes on a PC without it.</summary>
    string RtssFolder { get; }

    /// <summary>Runs an installer to the end, with nothing of the person's environment, and <paramref name="temporary"/> as the temporary
    /// folder. Its exit code, or null when it did not start or did not end.</summary>
    int? Run(string program, string arguments, string temporary);
}

/// <summary>
/// Installs programs of the approved list from a folder only administrators can write in (docs/adr/0017-fechar-jogo-de-administrador.md,
/// section 11). The downloaded files are in a folder of the person, where any program can change them: each one is copied first, and it is the
/// copy that is checked and run.
/// </summary>
/// <param name="downloads">Where the app left the files.</param>
/// <param name="protectedFolder">The folder of the auxiliary in Program Files.</param>
/// <param name="lockFolder">Leaves a folder writable by administrators only; false when it could not.</param>
/// <param name="system">The PC.</param>
internal sealed class ComponentSetup(string downloads, string protectedFolder, Func<string, bool> lockFolder, IComponentSetupSystem system)
{
    private const int CopyBufferBytes = 128 * 1024;

    /// <summary>Where the installer of ViGEmBus leaves its package for 64-bit Windows, next to itself. Left alone it would unpack to
    /// ProgramData, where any program can make the folder first and change the package on its way.</summary>
    private const string ViGEmBusPackage = @"A4E9077\ViGEmBus.x64.msi";

    private readonly string _work = Path.Combine(protectedFolder, "setup");

    public int Install(IReadOnlyList<ApprovedComponent> programs)
    {
        Directory.CreateDirectory(protectedFolder);
        try
        {
            if (!ProtectedFolder.Secure(protectedFolder, lockFolder))
            {
                return (int)ElevatedCloseSetupExitCode.UnsafeFolder;
            }

            return ComponentSetupAnswer.Of(InstallAlone(programs));
        }
        finally
        {
            DeleteIfEmpty(protectedFolder);
        }
    }

    /// <summary>One run at a time: another one would delete these files while they are used.</summary>
    private Dictionary<ComponentId, ComponentSetupOutcome> InstallAlone(IReadOnlyList<ApprovedComponent> programs)
    {
        try
        {
            using var alone = new FileStream(_work + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            Clear();
            try
            {
                return programs.ToDictionary(program => program.Id, InstallOne);
            }
            finally
            {
                TryClear();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Another run, or an installer it left behind, still has files there.
            return programs.ToDictionary(program => program.Id, _ => ComponentSetupOutcome.Busy);
        }
    }

    private ComponentSetupOutcome InstallOne(ApprovedComponent program)
    {
        // Before each one: the one before may have taken a while, and installing Sunshine stops a stream.
        if (system.IsStreamOn())
        {
            return ComponentSetupOutcome.StreamOn;
        }

        if (system.IsInUse(program.Id))
        {
            return ComponentSetupOutcome.InUse;
        }

        string folder = Path.Combine(_work, ComponentSetupContract.NameOf(program.Id));
        string temporary = Path.Combine(folder, "temp");
        Directory.CreateDirectory(temporary);
        string setup = Path.Combine(folder, program.Setup.Name);
        return BringIn(program.Setup, setup) ? OutcomeOf(RunInstaller(program.Id, setup, temporary)) : ComponentSetupOutcome.WrongFile;
    }

    /// <summary>Each one without a window, a question or a restart (docs/plano/e21-resultado.md).</summary>
    private int? RunInstaller(ComponentId id, string setup, string temporary) => id switch
    {
        ComponentId.Sunshine => RunPackage(setup, temporary),
        ComponentId.ViGEmBus => system.Run(setup, "/exenoui /extract", temporary) is 0
            ? RunPackage(Path.Combine(Path.GetDirectoryName(setup)!, ViGEmBusPackage), temporary)
            : null,
        // The folder is said, not left to the installer: RTSS runs as administrator, and a folder remembered in the person's part of the
        // registry could be one where any program can change it. No quotes and in the last place: that is how this installer reads it.
        ComponentId.Rtss => system.Run(setup, "/S /D=" + system.RtssFolder, temporary),
        _ => null,
    };

    private int? RunPackage(string package, string temporary)
    {
        string windowsInstaller = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "msiexec.exe");
        return system.Run(windowsInstaller, $"/i \"{package}\" /qn /norestart", temporary);
    }

    /// <summary>The codes of Windows Installer; the installer of RTSS only says 0.</summary>
    private static ComponentSetupOutcome OutcomeOf(int? code) => code switch
    {
        0 => ComponentSetupOutcome.Done,
        3010 or 1641 => ComponentSetupOutcome.RestartNeeded,
        1618 => ComponentSetupOutcome.Busy,
        _ => ComponentSetupOutcome.Failed,
    };

    /// <summary>Copies one downloaded file in and checks the copy. What was read could have been anything.</summary>
    private bool BringIn(ApprovedFile file, string target)
    {
        try
        {
            string source = Path.Combine(downloads, file.Name);
            if (ProtectedFolder.IsLink(downloads) || ProtectedFolder.IsLink(source))
            {
                return false;
            }

            using (var from = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var to = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                if (!CopyExactly(from, to, file.Bytes))
                {
                    return false;
                }
            }

            using var copy = File.OpenRead(target);
            return file.Matches(copy);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Never more than the approved size, whatever the file says about itself.</summary>
    private static bool CopyExactly(FileStream from, FileStream to, long bytes)
    {
        if (from.Length != bytes)
        {
            return false;
        }

        byte[] buffer = new byte[CopyBufferBytes];
        long left = bytes;
        while (left > 0 && from.Read(buffer, 0, (int)Math.Min(left, buffer.Length)) is > 0 and int read)
        {
            to.Write(buffer, 0, read);
            left -= read;
        }

        return left == 0;
    }

    /// <summary>Everything in there is the auxiliary's: it makes the folder and deletes it on each run.</summary>
    private void Clear()
    {
        if (Directory.Exists(_work))
        {
            Directory.Delete(_work, recursive: true);
        }
    }

    private void TryClear()
    {
        try
        {
            Clear();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Something an installer started is still running from there. Only administrators can change it, and the next run deletes it.
        }
    }

    private static void DeleteIfEmpty(string folder)
    {
        try
        {
            if (!Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // An empty folder in Program Files harms nobody.
        }
    }
}
