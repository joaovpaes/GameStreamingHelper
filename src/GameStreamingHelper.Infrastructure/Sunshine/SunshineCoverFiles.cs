using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Infrastructure.Sunshine;

/// <inheritdoc cref="ISunshineCovers"/>
/// <param name="programsFolder">The folder of the Trigger and of the gate (ADR 0028, section 2).</param>
public sealed class SunshineCoverFiles(string programsFolder) : ISunshineCovers
{
    private readonly string _folder = Path.Combine(programsFolder, SunshineCovers.Folder);

    /// <summary>One the app comes with, made by <c>tools/gerar_capas.py</c>.</summary>
    public static Stream Open(SunshineParts cover) =>
        typeof(SunshineCoverFiles).Assembly.GetManifestResourceStream("Covers." + SunshineCovers.FileOf(cover))
        ?? throw new ArgumentOutOfRangeException(nameof(cover), cover, "The app has no such cover.");

    public void Put()
    {
        Directory.CreateDirectory(_folder);
        foreach (var cover in SunshineCovers.Each.Where(cover => !SunshineCovers.Own.HasFlag(cover)))
        {
            using var content = new MemoryStream();
            using (var picture = Open(cover))
            {
                picture.CopyTo(content);
            }

            byte[] wanted = content.ToArray();
            string path = Path.Combine(_folder, SunshineCovers.FileOf(cover));
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(wanted))
            {
                // Whole or not at all: Sunshine may be reading it.
                string temp = path + ".new";
                File.WriteAllBytes(temp, wanted);
                File.Move(temp, path, overwrite: true);
            }
        }
    }
}
