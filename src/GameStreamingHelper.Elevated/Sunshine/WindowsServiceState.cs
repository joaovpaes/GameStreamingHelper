using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace GameStreamingHelper.Elevated.Sunshine;

/// <summary>Where a Windows service stands, by its numbers in Windows.</summary>
internal enum ServiceState
{
    Stopped = 1,
    StartPending = 2,
    StopPending = 3,
    Running = 4,
}

/// <summary>Asks Windows where a service stands. The name of its process would not do: any program can have it.</summary>
internal static partial class WindowsServiceState
{
    private const uint Connect = 0x0001;
    private const uint QueryStatus = 0x0004;

    /// <summary>Null when there is no such service, or it cannot be asked about.</summary>
    public static ServiceState? Of(string service)
    {
        using ServiceHandle manager = OpenSCManager(null, null, Connect);
        if (manager.IsInvalid)
        {
            return null;
        }

        using ServiceHandle handle = OpenService(manager, service, QueryStatus);
        return !handle.IsInvalid && QueryServiceStatus(handle, out var status) != 0 ? (ServiceState)status.CurrentState : null;
    }

    [LibraryImport("advapi32.dll", EntryPoint = "OpenSCManagerW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial ServiceHandle OpenSCManager(string? machine, string? database, uint access);

    [LibraryImport("advapi32.dll", EntryPoint = "OpenServiceW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial ServiceHandle OpenService(ServiceHandle manager, string name, uint access);

    [LibraryImport("advapi32.dll")]
    private static partial int QueryServiceStatus(ServiceHandle service, out ServiceStatus status);

    [LibraryImport("advapi32.dll")]
    private static partial int CloseServiceHandle(nint handle);

    /// <summary>The service manager, or a service: Windows closes both with a call of their own.</summary>
    private sealed class ServiceHandle() : SafeHandleZeroOrMinusOneIsInvalid(ownsHandle: true)
    {
        protected override bool ReleaseHandle() => CloseServiceHandle(handle) != 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatus
    {
        public uint ServiceType;
        public uint CurrentState;
        public uint ControlsAccepted;
        public uint Win32ExitCode;
        public uint ServiceSpecificExitCode;
        public uint CheckPoint;
        public uint WaitHint;
    }
}
