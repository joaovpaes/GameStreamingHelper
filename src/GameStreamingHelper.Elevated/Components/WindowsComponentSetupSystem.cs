using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Security;
using GameStreamingHelper.Protocol;
using Microsoft.Win32;

namespace GameStreamingHelper.Elevated.Components;

/// <summary><see cref="IComponentSetupSystem"/> over Windows.</summary>
internal sealed class WindowsComponentSetupSystem : IComponentSetupSystem
{
    /// <summary>The slowest one took two minutes on a clean machine (docs/plano/e21-resultado.md).</summary>
    private const int InstallerTimeoutMs = 15 * 60_000;

    private const string RtssKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\RTSS";
    private const int InUseTries = 3;
    private const int InUseWaitMs = 700;

    public bool IsStreamOn()
    {
        Process[] gates = Process.GetProcessesByName(ComponentSetupContract.GateProcessName);
        foreach (Process gate in gates)
        {
            gate.Dispose();
        }

        return gates.Length > 0;
    }

    public string RtssFolder => InstalledRtssFolder() ?? Path.Combine(Folder(Environment.SpecialFolder.ProgramFilesX86), "RivaTuner Statistics Server");

    /// <summary>Only RTSS: Windows Installer deals with the others by itself, and says when a restart is needed.</summary>
    public bool IsInUse(ComponentId id) => id == ComponentId.Rtss && InstalledRtssFolder() is { } folder && IsFolderInUse(folder);

    public int? Run(string program, string arguments, string temporary)
    {
        var info = new ProcessStartInfo(program, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System),
        };
        info.Environment.Clear();
        foreach ((string name, string value) in CleanEnvironment(temporary))
        {
            info.Environment[name] = value;
        }

        try
        {
            using var process = Process.Start(info);
            // One that takes too long is left alone: stopped halfway, it could leave the PC with half a driver.
            return process is not null && process.WaitForExit(InstallerTimeoutMs) ? process.ExitCode : null;
        }
        catch (Exception ex) when (ex is Win32Exception or IOException)
        {
            return null;
        }
    }

    /// <summary>What Windows itself sets, from Windows itself. The variables of the person are not passed on: some make a program load a
    /// library, and installers run what they unpack to TEMP.</summary>
    internal static Dictionary<string, string> CleanEnvironment(string temporary)
    {
        string windows = Folder(Environment.SpecialFolder.Windows);
        string system = Folder(Environment.SpecialFolder.System);
        string programFiles = Folder(Environment.SpecialFolder.ProgramFiles);
        string common = Folder(Environment.SpecialFolder.CommonProgramFiles);
        string programData = Folder(Environment.SpecialFolder.CommonApplicationData);
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["SystemRoot"] = windows,
            ["windir"] = windows,
            ["SystemDrive"] = Path.GetPathRoot(windows)!.TrimEnd('\\'),
            ["ComSpec"] = Path.Combine(system, "cmd.exe"),
            ["PATH"] = string.Join(';', system, windows, Path.Combine(system, "Wbem"), Path.Combine(system, @"WindowsPowerShell\v1.0")),
            ["PATHEXT"] = ".COM;.EXE;.BAT;.CMD",
            ["OS"] = "Windows_NT",
            ["PROCESSOR_ARCHITECTURE"] = "AMD64",
            ["NUMBER_OF_PROCESSORS"] = Environment.ProcessorCount.ToString(CultureInfo.InvariantCulture),
            ["ProgramFiles"] = programFiles,
            ["ProgramW6432"] = programFiles,
            ["ProgramFiles(x86)"] = Folder(Environment.SpecialFolder.ProgramFilesX86),
            ["CommonProgramFiles"] = common,
            ["CommonProgramW6432"] = common,
            ["CommonProgramFiles(x86)"] = Folder(Environment.SpecialFolder.CommonProgramFilesX86),
            ["ProgramData"] = programData,
            ["ALLUSERSPROFILE"] = programData,
            ["PUBLIC"] = Path.GetDirectoryName(Folder(Environment.SpecialFolder.CommonDocuments)) ?? string.Empty,
            ["USERPROFILE"] = Folder(Environment.SpecialFolder.UserProfile),
            ["APPDATA"] = Folder(Environment.SpecialFolder.ApplicationData),
            ["LOCALAPPDATA"] = Folder(Environment.SpecialFolder.LocalApplicationData),
            ["USERNAME"] = Environment.UserName,
            ["USERDOMAIN"] = Environment.UserDomainName,
            ["COMPUTERNAME"] = Environment.MachineName,
            ["TEMP"] = temporary,
            ["TMP"] = temporary,
        };
    }

    /// <summary>Asks to write in each program and library of a folder, without writing: Windows says no while one is loaded, also after the
    /// program that loaded it was closed (RTSS leaves its library in the games).</summary>
    internal static bool IsFolderInUse(string folder)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (string file in Directory.EnumerateFiles(folder, "*", options))
        {
            if (Path.GetExtension(file).ToLowerInvariant() is ".exe" or ".dll" && IsFileInUse(file))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsFileInUse(string file)
    {
        for (int tried = 1; ; tried++)
        {
            try
            {
                using var _ = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
                return false;
            }
            catch (IOException) when (tried < InUseTries)
            {
                // An antivirus reads a file for a moment; a loaded library stays.
                Thread.Sleep(InUseWaitMs);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return true;
            }
        }
    }

    /// <summary>Where its installer says it is, in the part of the registry only administrators can write.</summary>
    private static string? InstalledRtssFolder()
    {
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            using var entry = machine.OpenSubKey(RtssKey);
            string? folder = Path.GetDirectoryName((entry?.GetValue("UninstallString") as string)?.Trim('"'));
            return Directory.Exists(folder) ? folder : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }

    private static string Folder(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);
}
