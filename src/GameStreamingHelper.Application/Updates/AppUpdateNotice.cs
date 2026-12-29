namespace GameStreamingHelper.Application.Updates;

/// <summary>What the person is told near the clock about the versions of the app
/// (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 3).</summary>
/// <param name="TextKey">The UI strings <c>&lt;TextKey&gt;.Title</c> and <c>&lt;TextKey&gt;.Text</c>, whose {0} is the version.</param>
/// <param name="Version">The version the text talks about.</param>
/// <param name="Warning">Something did not go as the person asked.</param>
public sealed record AppUpdateNotice(string TextKey, string Version, bool Warning)
{
    /// <summary>A version waits for the person, to be downloaded or, if it is on the PC already, to be installed.</summary>
    public static AppUpdateNotice Waiting(AppUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);
        return new AppUpdateNotice(update.Downloaded ? "Update.Ready" : "Update.Found", update.Version, Warning: false);
    }

    /// <summary>The updater opened the app again: on the new version or, if it did not go in, on the same one.</summary>
    public static AppUpdateNotice Reopened(bool updated, string currentVersion) =>
        new(updated ? "Update.Done" : "Update.NotInstalled", currentVersion, Warning: !updated);
}
