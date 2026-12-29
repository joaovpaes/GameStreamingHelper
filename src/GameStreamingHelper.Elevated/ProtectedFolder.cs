namespace GameStreamingHelper.Elevated;

/// <summary>Folders the auxiliary writes in and deletes from as administrator (docs/adr/0017-fechar-jogo-de-administrador.md, sections 5
/// and 10): only administrators may change them, and nothing in them may lead somewhere else.</summary>
internal static class ProtectedFolder
{
    // icacls, applied to the folder and everything in it: first the Administrators group becomes the owner
    // (an owner can always rewrite permissions, so a folder left by someone else must not keep its old
    // owner), then every permission goes back to what Program Files hands down (only administrators and the
    // system write), dropping any extra one found there.
    private static readonly string[] _ownByAdministrators = ["/setowner", "*S-1-5-32-544", "/T"];
    private static readonly string[] _resetToInherited = ["/reset", "/T"];

    /// <summary>Makes a folder found on the PC safe to write in and delete from: no link anywhere in it
    /// (going through one would land somewhere else), and only administrators able to change it. The
    /// links are looked for again once it is locked: until then another program could have made one.</summary>
    public static bool Secure(string folder, Func<string, bool> lockFolder) =>
        !HasLinks(folder) && lockFolder(folder) && !HasLinks(folder);

    public static bool LockToAdministrators(string folder)
    {
        string[] own = [folder, .. _ownByAdministrators];
        string[] reset = [folder, .. _resetToInherited];
        return SystemTool.Run("icacls.exe", own) == 0 && SystemTool.Run("icacls.exe", reset) == 0;
    }

    public static bool HasLinks(string folder) => IsLink(folder) || ContainsLinks(folder);

    public static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    /// <summary>Leaves no empty folder behind. A link stays: it is not one of ours.</summary>
    public static void DeleteIfEmpty(string folder)
    {
        try
        {
            if (Directory.Exists(folder) && !IsLink(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // An empty folder in Program Files harms nobody.
        }
    }

    private static bool ContainsLinks(string folder)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = false };
        foreach (string entry in Directory.EnumerateFileSystemEntries(folder, "*", options))
        {
            if (IsLink(entry))
            {
                return true;
            }
        }

        return false;
    }
}
