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

    // E13h: only another path is new to Moonlight, and the one in use has to stay whole for "Undo".
    [Fact]
    public void A_imagem_da_pessoa_vai_para_o_lugar_livre()
    {
        var files = new SunshineCoverFiles(_programs, path => Path.GetExtension(path) == ".jpg" ? [1, 2, 3] : null);
        string mine = Path.Combine(_programs, "minha.jpg");
        File.WriteAllText(mine, "x");
        files.FindOwn().ShouldBe(SunshineParts.None);

        files.Take(mine, SunshineParts.None).ShouldBe(SunshineParts.PlayniteOwn);
        File.SetLastWriteTimeUtc(PathOf(SunshineParts.PlayniteOwn), DateTime.UtcNow.AddMinutes(-1));
        files.Take(mine, SunshineParts.PlayniteOwn).ShouldBe(SunshineParts.PlayniteOwnOther);

        files.FindOwn().ShouldBe(SunshineParts.PlayniteOwnOther, "the newest");
        File.ReadAllBytes(PathOf(SunshineParts.PlayniteOwnOther)).ShouldBe([1, 2, 3]);
        files.Take(mine, SunshineParts.PlayniteOwnOther).ShouldBe(SunshineParts.PlayniteOwn);
    }

    [Fact]
    public void O_que_nao_serve_de_capa_nao_entra()
    {
        var files = new SunshineCoverFiles(_programs, path => Path.GetExtension(path) == ".jpg" ? [1] : null);
        string text = Path.Combine(_programs, "nota.txt");
        File.WriteAllText(text, "x");
        string big = Path.Combine(_programs, "grande.jpg");
        using (var file = File.Create(big))
        {
            file.SetLength((16 * 1024 * 1024) + 1);
        }

        files.Take(text, SunshineParts.None).ShouldBe(SunshineParts.None);
        files.Take(big, SunshineParts.None).ShouldBe(SunshineParts.None);
        files.Take(Path.Combine(_programs, "sumiu.jpg"), SunshineParts.None).ShouldBe(SunshineParts.None);
        files.Keep(text);
        files.Keep("desktop.png");
        files.Keep(Path.Combine(_programs, "sumiu.png"));
        files.FindOwn().ShouldBe(SunshineParts.None);
    }

    [Fact]
    public void A_imagem_de_hoje_e_guardada_como_ela_e()
    {
        string mine = Path.Combine(_programs, "minha.png");
        using (var picture = SunshineCoverFiles.Open(SunshineParts.PlayniteGreen))
        using (var file = File.Create(mine))
        {
            picture.CopyTo(file);
        }

        new SunshineCoverFiles(_programs).Keep(mine);

        File.ReadAllBytes(PathOf(SunshineParts.PlayniteOwn)).ShouldBe(File.ReadAllBytes(mine));
    }

    private string PathOf(SunshineParts cover) => SunshineCovers.PathOf(_programs, cover);

    public void Dispose() => Directory.Delete(_programs, recursive: true);
}
