namespace GameStreamingHelper.Application.Updates;

/// <summary>What the command line says about updates (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 3).</summary>
public static class UpdateArguments
{
    /// <summary>The app was opened by the updater, and this is the version it was before. The same version again means that the new one did
    /// not come in.</summary>
    public const string UpdatedFromFlag = "--updated-from";

    /// <summary>The proof of the CI: finds, downloads and installs by itself, from the address after the flag.</summary>
    public const string TestFlag = "--update-test";

    public static IReadOnlyList<string> UpdatedFrom(string version) => [UpdatedFromFlag, version];

    public static string? ParseUpdatedFrom(IReadOnlyList<string> args) => ValueOf(args, UpdatedFromFlag);

    /// <summary>Only an address of this same PC: nothing on the command line can make the app install something from outside.</summary>
    public static Uri? ParseTest(IReadOnlyList<string> args) =>
        Uri.TryCreate(ValueOf(args, TestFlag), UriKind.Absolute, out var address) && address.Scheme == Uri.UriSchemeHttp && address.IsLoopback
            ? address
            : null;

    private static string? ValueOf(IReadOnlyList<string> args, string flag)
    {
        ArgumentNullException.ThrowIfNull(args);

        for (int i = 0; i < args.Count - 1; i++)
        {
            if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }
}
