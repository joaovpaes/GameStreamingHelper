using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Infrastructure.Sunshine;

/// <inheritdoc cref="ISunshineCovers"/>
/// <param name="programsFolder">The folder of the Trigger and of the gate (ADR 0028, section 2).</param>
/// <param name="draw">Makes a PNG of the size of a cover out of a picture; null when it is not one. Without it, no picture can be chosen.</param>
public sealed class SunshineCoverFiles(string programsFolder, Func<string, byte[]?>? draw = null) : ISunshineCovers
{
    /// <summary>A larger picture is not a cover.</summary>
    private const long MaxBytes = 16 * 1024 * 1024;

    private static ReadOnlySpan<byte> PngStart => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>One the app comes with, made by <c>tools/gerar_capas.py</c>.</summary>
    public static Stream Open(SunshineParts cover) =>
        typeof(SunshineCoverFiles).Assembly.GetManifestResourceStream("Covers." + SunshineCovers.FileOf(cover))
        ?? throw new ArgumentOutOfRangeException(nameof(cover), cover, "The app has no such cover.");

    public void Put()
    {
        foreach (var cover in SunshineCovers.Each.Where(cover => !SunshineCovers.Own.HasFlag(cover)))
        {
            using var content = new MemoryStream();
            using (var picture = Open(cover))
            {
                picture.CopyTo(content);
            }

            byte[] wanted = content.ToArray();
            string path = PathOf(cover);
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(wanted))
            {
                Write(cover, wanted);
            }
        }
    }

    public SunshineParts FindOwn()
    {
        var files = SunshineCovers.Each.Where(cover => SunshineCovers.Own.HasFlag(cover)).Select(cover => (Cover: cover, File: new FileInfo(PathOf(cover))));
        return files.Where(own => own.File.Exists).OrderByDescending(own => own.File.LastWriteTimeUtc).FirstOrDefault().Cover;
    }

    public SunshineParts Take(string path, SunshineParts current)
    {
        if (draw is null || !IsOfAGoodSize(path) || draw(path) is not { } picture)
        {
            return SunshineParts.None;
        }

        var place = current == SunshineParts.PlayniteOwn ? SunshineParts.PlayniteOwnOther : SunshineParts.PlayniteOwn;
        Write(place, picture);
        return place;
    }

    public void Keep(string path)
    {
        // Sunshine takes a name alone from its own folder: those come with it, and are not of the person.
        if (Path.IsPathFullyQualified(path) && IsOfAGoodSize(path) && File.ReadAllBytes(path) is { } picture && picture.AsSpan().StartsWith(PngStart))
        {
            Write(SunshineParts.PlayniteOwn, picture);
        }
    }

    private static bool IsOfAGoodSize(string path) => new FileInfo(path) is { Exists: true, Length: <= MaxBytes };

    private string PathOf(SunshineParts cover) => SunshineCovers.PathOf(programsFolder, cover);

    /// <summary>Whole or not at all: Sunshine may be reading it.</summary>
    private void Write(SunshineParts cover, byte[] picture)
    {
        string path = PathOf(cover);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + ".new";
        File.WriteAllBytes(temp, picture);
        File.Move(temp, path, overwrite: true);
    }
}
