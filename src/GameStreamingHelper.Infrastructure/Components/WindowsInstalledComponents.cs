using System.Security;
using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Infrastructure.Diagnostics;
using GameStreamingHelper.Protocol;
using Microsoft.Win32;

namespace GameStreamingHelper.Infrastructure.Components;

/// <summary>
/// Finds Sunshine, Playnite, ViGEmBus and RTSS by what their installers leave in Windows' list of apps, and ViGEmBus by its driver too
/// (docs/adr/0027-instalacao-completa-e-smart-wizard.md). Reads as a normal user and changes nothing.
/// </summary>
/// <param name="user">HKCU, or another root in the tests.</param>
/// <param name="machine">HKLM, or another root in the tests.</param>
/// <param name="portablePlaynite">The Playnite folder the person chose in the app; null when none.</param>
public sealed class WindowsInstalledComponents(RegistryKey user, RegistryKey machine, Func<string?> portablePlaynite) : IInstalledComponents
{
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    // Where 32-bit installers, such as the one of RTSS, write.
    private const string Uninstall32Key = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string ViGEmBusServiceKey = @"SYSTEM\CurrentControlSet\Services\ViGEmBus";

    public WindowsInstalledComponents(Func<string?> portablePlaynite)
        : this(Registry.CurrentUser, Registry.LocalMachine, portablePlaynite)
    {
    }

    public InstalledComponent? Find(ComponentId id) => id switch
    {
        ComponentId.Sunshine => Sunshine(),
        ComponentId.Playnite => Playnite(),
        ComponentId.ViGEmBus => ViGEmBus(),
        _ => Entry(machine, Uninstall32Key, "RTSS") ?? Entry(machine, UninstallKey, "RTSS"),
    };

    /// <summary>The <c>.msi</c> has a product code for a name; the old <c>.exe</c> (up to 2025.924) is just "Sunshine". Over the old one the
    /// new package leaves two entries, and removing the old entry stops the new service: only the person can make that change.</summary>
    private InstalledComponent? Sunshine() =>
        Product("Sunshine") ?? (Entry(machine, UninstallKey, "Sunshine") ?? Entry(machine, Uninstall32Key, "Sunshine")) switch
        {
            { } old => old with { CanUpdate = false },
            null => null,
        };

    private InstalledComponent? Playnite()
    {
        if (Entry(user, UninstallKey, "Playnite_is1") is { } installed)
        {
            return installed;
        }

        // Portable: the program sits with the data, and it updates itself.
        string? program = portablePlaynite() is { Length: > 0 } folder ? Path.Combine(folder, "Playnite.dll") : null;
        return File.Exists(program) ? new InstalledComponent(InstalledVersions.OfFile(program), CanUpdate: false) : null;
    }

    private InstalledComponent? ViGEmBus()
    {
        using var service = Open(machine, ViGEmBusServiceKey);
        return service is null ? null : Product("ViGEm Bus Driver") ?? new InstalledComponent(null);
    }

    /// <summary>What Windows Installer put, found by the name the person sees.</summary>
    private InstalledComponent? Product(string displayName)
    {
        using var list = Open(machine, UninstallKey);
        foreach (string name in list?.GetSubKeyNames().Where(name => name.StartsWith('{')) ?? [])
        {
            using var entry = Open(list!, name);
            if (displayName.Equals(entry?.GetValue("DisplayName") as string, StringComparison.OrdinalIgnoreCase))
            {
                return Read(entry!);
            }
        }

        return null;
    }

    private static InstalledComponent? Entry(RegistryKey root, string list, string name)
    {
        using var entry = Open(root, list + "\\" + name);
        return entry is null ? null : Read(entry);
    }

    private static InstalledComponent Read(RegistryKey entry) =>
        new(entry.GetValue("DisplayVersion") as string, Publisher: entry.GetValue("Publisher") as string);

    private static RegistryKey? Open(RegistryKey root, string path)
    {
        try
        {
            return root.OpenSubKey(path);
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }
}
