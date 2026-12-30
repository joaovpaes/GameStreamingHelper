using System.Buffers.Binary;
using GameStreamingHelper.Infrastructure.Sunshine;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Sunshine;

/// <summary>E13g: the pictures the app comes with, and where Sunshine reads them.</summary>
public sealed class SunshineCoverFilesTests : IDisposable
{
    private readonly string _programs = Directory.CreateTempSubdirectory("sh-covers-").FullName;

    private static IEnumerable<SunshineParts> Drawn => SunshineCovers.Each.Where(cover => !SunshineCovers.Own.HasFlag(cover));

    [Fact]
    public void O_app_traz_todas_no_tamanho_das_capas_do_Sunshine()
    {
        foreach (var cover in Drawn)
        {
            using var picture = SunshineCoverFiles.Open(cover);
            byte[] start = new byte[24];
            picture.ReadExactly(start);

            start[..8].ShouldBe([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], $"{cover} is a PNG");
            BinaryPrimitives.ReadInt32BigEndian(start.AsSpan(16)).ShouldBe(600);
            BinaryPrimitives.ReadInt32BigEndian(start.AsSpan(20)).ShouldBe(800);
        }
    }

    [Fact]
    public void Poe_as_que_faltam_ou_mudaram_e_deixa_o_resto()
    {
        var files = new SunshineCoverFiles(_programs);
        files.Put();
        string folder = Path.Combine(_programs, "covers");
        Directory.GetFiles(folder).Select(Path.GetFileName).ShouldBe(Drawn.Select(SunshineCovers.FileOf), ignoreOrder: true);

        string changed = Path.Combine(folder, "rescuebrand.png");
        string right = Path.Combine(folder, "rescuegreen.png");
        string mine = Path.Combine(folder, "playniteown.png");
        File.WriteAllText(changed, "old");
        File.WriteAllText(mine, "mine");
        var written = DateTime.UtcNow.AddDays(-1);
        File.SetLastWriteTimeUtc(right, written);

        files.Put();

        new FileInfo(changed).Length.ShouldBeGreaterThan(1000);
        File.GetLastWriteTimeUtc(right).ShouldBe(written);
        File.ReadAllText(mine).ShouldBe("mine");
    }

    public void Dispose() => Directory.Delete(_programs, recursive: true);
}
