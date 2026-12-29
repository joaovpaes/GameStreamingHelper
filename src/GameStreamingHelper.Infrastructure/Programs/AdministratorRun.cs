using System.ComponentModel;
using System.Diagnostics;

namespace GameStreamingHelper.Infrastructure.Programs;

/// <summary>Starts a program through UAC and waits for it. The app itself never runs elevated (P4).</summary>
internal static class AdministratorRun
{
    private const int UacCanceled = 1223;

    /// <summary>The exit code; null when the person, or Windows, said no to the prompt. Any other reason not to start is an exception.</summary>
    public static async Task<int?> RunAsync(string program, string arguments, CancellationToken cancellationToken)
    {
        var info = new ProcessStartInfo(program)
        {
            Arguments = arguments,
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        };

        try
        {
            using var process = Process.Start(info) ?? throw new InvalidOperationException("Windows started nothing.");
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            return process.ExitCode;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == UacCanceled)
        {
            return null;
        }
    }
}
