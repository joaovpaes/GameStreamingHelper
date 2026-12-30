using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Domain;

namespace GameStreamingHelper.Infrastructure.Rescue;

/// <inheritdoc cref="IRescueProgram"/>
/// <remarks>
/// Sunshine keeps what an application opens in a group, and ends the whole group with the stream. The rescue mode has to finish what it began
/// even then, so it is born outside: the group of Sunshine allows it (<c>JOB_OBJECT_LIMIT_BREAKAWAY_OK</c>, <c>process.cpp</c> and
/// <c>misc.cpp</c> of v2026.914). This file is also compiled into GameStreamingHelper.LaunchWait by link, which has no Win32 generator.
/// </remarks>
/// <param name="findApp">The path of the app; null when there is none.</param>
/// <param name="folder">The one of the gate and of the Trigger.</param>
public sealed partial class WindowsRescueProgram(Func<string?> findApp, string folder) : IRescueProgram, IDisposable
{
    private const uint BreakawayFromJob = 0x0100_0000;
    private const int AccessDenied = 5;

    /// <summary>STARTUPINFOW and PROCESS_INFORMATION, in pointer-sized pieces.</summary>
    private const int StartupInfoPieces = 13;
    private const int ProcessInformationPieces = 3;

    /// <summary>A little more than the Trigger itself takes at most (P3).</summary>
    private static readonly TimeSpan _triggerLimit = TimeSpan.FromSeconds(60);

    private Process? _rescue;

    public RescueOpening Open()
    {
        if (findApp() is not { } app)
        {
            return RescueOpening.AppNotFound;
        }

        string command = string.Create(
            CultureInfo.InvariantCulture, $"\"{app}\" {RescueRequest.Flag} {RescueRequest.GateFlag} {Environment.ProcessId}");
        if (Start(app, command, BreakawayFromJob, out int error))
        {
            return RescueOpening.Opened;
        }

        return error == AccessDenied && Start(app, command, 0, out _) ? RescueOpening.OpenedInTheStream : RescueOpening.DidNotOpen;
    }

    public async Task<int> WaitAsync(CancellationToken cancellationToken)
    {
        if (_rescue is null)
        {
            return RescueRequest.ExitFailed;
        }

        await _rescue.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        return _rescue.ExitCode;
    }

    public async Task<bool> TellStreamStartedAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var trigger = Process.Start(new ProcessStartInfo(Path.Combine(folder, ProductName.TriggerProgram + ".exe"), "start")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            })!;
            await trigger.WaitForExitAsync(cancellationToken).WaitAsync(_triggerLimit, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or TimeoutException)
        {
            return false;
        }
    }

    public void Dispose() => _rescue?.Dispose();

    private bool Start(string app, string command, uint flags, out int error)
    {
        nint[] startup = new nint[StartupInfoPieces];
        startup[0] = StartupInfoPieces * nint.Size;
        nint[] started = new nint[ProcessInformationPieces];
        // Windows may write in the command, so it gets a copy that ends in zero.
        if (!CreateProcess(app, [.. command, '\0'], 0, 0, false, flags, 0, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), startup, started))
        {
            error = Marshal.GetLastPInvokeError();
            return false;
        }

        error = 0;
        try
        {
            // Opened while the handle of the creation keeps the number from being used again.
            _rescue = Process.GetProcessById((int)started[2]);
            _ = _rescue.SafeHandle;
        }
        finally
        {
            _ = CloseHandle(started[0]);
            _ = CloseHandle(started[1]);
        }

        return true;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateProcessW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateProcess(
        string application,
        [In, Out] char[] command,
        nint processSecurity,
        nint threadSecurity,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandles,
        uint flags,
        nint environment,
        string folder,
        [In] nint[] startup,
        [In, Out] nint[] started);

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
