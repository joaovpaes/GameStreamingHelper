namespace GameStreamingHelper.Infrastructure.Startup;

/// <summary>
/// Whether this copy of the app came from the installer (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 1) or from the
/// zip. Velopack keeps the app in <c>current</c>, with its mark inside and its updater one folder above.
/// </summary>
public static class InstalledCopy
{
    private const string Mark = "sq.version";
    private const string Updater = "Update.exe";

    public static bool IsThisOne { get; } = IsAt(AppContext.BaseDirectory);

    public static bool IsAt(string appFolder) =>
        File.Exists(Path.Combine(appFolder, Mark))
        && Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(appFolder)) is { } root
        && File.Exists(Path.Combine(root, Updater));
}
