using GameStreamingHelper.Domain;
using Microsoft.Win32;

namespace GameStreamingHelper.Infrastructure.Startup;

/// <summary>
/// Starts the app when the user signs in to Windows. It writes one value under the
/// current user's Run key: no administrator rights, no scheduled task, and Windows
/// Settings (Apps, Startup) shows and can switch it off too. The registry is the single
/// source of truth; nothing about this lives in settings.json.
/// </summary>
public sealed class WindowsStartupRegistration
{
    /// <summary>Added to the Run command so a sign-in start opens straight into the tray.
    /// A start by hand (no argument) still shows the window.</summary>
    public const string MinimizedArgument = "--minimized";

    public const string DefaultKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public const string DefaultValueName = ProductName.Id;

    /// <summary>Where Windows keeps what the person switched off in the Task Manager. Only read.</summary>
    private const string DefaultApprovedKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    private readonly string _keyPath;
    private readonly string _valueName;
    private readonly string _approvedKeyPath;

    public WindowsStartupRegistration()
        : this(DefaultKeyPath, DefaultValueName)
    {
    }

    /// <summary>Takes the location so tests can use a throwaway key instead of the real Run key.</summary>
    public WindowsStartupRegistration(string keyPath, string valueName, string approvedKeyPath = DefaultApprovedKeyPath)
    {
        _keyPath = keyPath;
        _valueName = valueName;
        _approvedKeyPath = approvedKeyPath;
    }

    /// <summary>The path is quoted because "C:\Program Files\..." has spaces.</summary>
    public static string BuildCommand(string exePath) =>
        string.Concat("\"", exePath, "\" ", MinimizedArgument);

    public static bool IsMinimizedLaunch(IEnumerable<string> arguments)
    {
        foreach (string argument in arguments)
        {
            if (string.Equals(argument, MinimizedArgument, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public bool IsEnabled() => ReadCommand() is not null;

    public void Enable(string exePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(_keyPath);
        key.SetValue(_valueName, BuildCommand(exePath), RegistryValueKind.String);
    }

    public void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_keyPath, writable: true);
        key?.DeleteValue(_valueName, throwOnMissingValue: false);
    }

    /// <summary>Turns it off only when the entry is of this program: the one being uninstalled leaves the entry of another copy alone.
    /// Returns true when it did.</summary>
    public bool DisableFor(string exePath)
    {
        if (!string.Equals(ReadCommand(), BuildCommand(exePath), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        Disable();
        return true;
    }

    /// <summary>If it is on but points at an old place (the user moved the folder), points
    /// it at the running copy. Returns true when it rewrote the value. Never turns it on.</summary>
    public bool RefreshIfStale(string exePath)
    {
        string? current = ReadCommand();
        if (current is null || string.Equals(current, BuildCommand(exePath), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        Enable(exePath);
        return true;
    }

    /// <summary>Changes the entry of the app's old name into this one (docs/adr/0071-nome-game-streaming-helper.md, item 5). Without
    /// an old entry nothing is turned on, and one the person switched off in the Task Manager is only removed: it stays off.
    /// Returns true when there was an old entry.</summary>
    public bool TakeOver(string oldValueName, string exePath)
    {
        if (string.Equals(oldValueName, _valueName, StringComparison.OrdinalIgnoreCase) || ReadCommand(oldValueName) is null)
        {
            return false;
        }

        // The new one first: stopped in between, the next start only removes the old one.
        if (!IsEnabled() && !IsSwitchedOff(oldValueName))
        {
            Enable(exePath);
        }

        using var key = Registry.CurrentUser.OpenSubKey(_keyPath, writable: true);
        key?.DeleteValue(oldValueName, throwOnMissingValue: false);
        return true;
    }

    /// <summary>Windows marks an entry switched off with an odd first byte (3 or 7; 2 or 6 is on).</summary>
    private bool IsSwitchedOff(string valueName)
    {
        using var key = Registry.CurrentUser.OpenSubKey(_approvedKeyPath);
        return key?.GetValue(valueName) is byte[] { Length: > 0 } state && (state[0] & 1) == 1;
    }

    private string? ReadCommand() => ReadCommand(_valueName);

    private string? ReadCommand(string valueName)
    {
        using var key = Registry.CurrentUser.OpenSubKey(_keyPath);
        return key?.GetValue(valueName) as string;
    }
}
