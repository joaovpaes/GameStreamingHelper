using System.ComponentModel;
using System.Diagnostics;

namespace GameStreamingHelper.Elevated;

/// <summary>The programs the auxiliary may start: tools of Windows itself.</summary>
internal static class SystemTool
{
    private const int TimeoutMs = 30_000;

    /// <summary>Runs a Windows tool from System32 by its full path (never through PATH), from
    /// System32, without a window; its exit code, or null when it did not start or did not finish.</summary>
    public static int? Run(string tool, string[] arguments)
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

            if (!process.WaitForExit(TimeoutMs))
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
}
