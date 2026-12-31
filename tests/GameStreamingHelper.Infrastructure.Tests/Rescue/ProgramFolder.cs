namespace GameStreamingHelper.Infrastructure.Tests.Rescue;

/// <summary>A temporary folder a program ran from.</summary>
internal static class ProgramFolder
{
    /// <summary>The file of a program that has just ended may still be in use for a moment (CI-RESGATE-LIMPEZA).</summary>
    public static void Delete(string folder) => SpinWait.SpinUntil(() => TryDelete(folder), TimeSpan.FromSeconds(10));

    private static bool TryDelete(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
