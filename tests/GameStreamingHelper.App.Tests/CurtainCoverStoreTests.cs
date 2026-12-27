using System.Windows.Media;
using System.Windows.Media.Imaging;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Transitions;
using GameStreamingHelper.Domain.Transitions;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests;

public sealed class CurtainCoverStoreTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sh-capas-").FullName;
    private readonly string _cache;
    private readonly CurtainCoverStore _store;

    public CurtainCoverStoreTests()
    {
        _cache = Path.Combine(_folder, "cache", "capas");
        _store = new CurtainCoverStore(_cache, new NullDiagnosticLog(), TimeSpan.FromSeconds(30));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("mine.jpg", true)]
    [InlineData("gone.jpg", false)]
    [InlineData(@"..\mine.jpg", false)]
    public void A_card_picture_is_found_only_by_its_name_in_the_cards_folder(string name, bool found)
    {
        string cards = Directory.CreateDirectory(Path.Combine(_folder, "cartoes")).FullName;
        File.WriteAllText(Path.Combine(cards, "mine.jpg"), "picture");
        File.WriteAllText(Path.Combine(_folder, "mine.jpg"), "outside");
        var store = new CurtainCoverStore(_cache, new NullDiagnosticLog(), cards: cards);

        store.CardImage(name).ShouldBe(found ? Path.Combine(cards, "mine.jpg") : null);
    }

    [Fact]
    public void A_cover_is_copied_reduced_and_reused()
    {
        string original = Picture("cover.png", 900, 600);

        CurtainCover first = _store.Pick("Delta", original, 0);
        DateTime written = File.GetLastWriteTimeUtc(first.ImagePath!);
        CurtainCover again = _store.Pick("Delta", original, 0);

        first.Source.ShouldBe(CurtainCoverSource.Playnite);
        using (FileStream stream = File.OpenRead(first.ImagePath!))
        {
            BitmapFrame copy = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            (copy.PixelWidth, copy.PixelHeight).ShouldBe((480, 640));
        }

        again.ShouldBe(first);
        File.GetLastWriteTimeUtc(again.ImagePath!).ShouldBe(written);
        Directory.GetFiles(_cache).Length.ShouldBe(1);
    }

    [Theory]
    [InlineData("")]
    [InlineData(@"Z:\nowhere\cover.png")]
    public void Without_a_cover_or_a_running_game_the_card_is_generated(string path) =>
        _store.Pick("Delta", path, 0).ShouldBe(CurtainCover.Generated);

    [Fact]
    public void A_file_that_is_not_a_picture_is_only_a_missing_picture()
    {
        string broken = Path.Combine(_folder, "broken.png");
        File.WriteAllText(broken, "not a picture");

        _store.Pick("Delta", broken, 0).ShouldBe(CurtainCover.Generated);
    }

    [Fact]
    public void A_running_program_gives_its_icon_which_stays_for_next_time()
    {
        // cmd.exe carries an icon and starts anywhere; it waits for input until the test ends it. Its output stays here: on the
        // shared one it broke the line of another test's result, which was then lost (D-TESTE-RESULTADO-PERDIDO).
        using var program = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"))
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
        })!;
        try
        {
            // For the first milliseconds Windows does not say yet which file a new program came from (CI-CURTAIN-COVER-INSTAVEL).
            SpinWait.SpinUntil(() => HasFile(program.Id), TimeSpan.FromSeconds(10)).ShouldBeTrue();

            CurtainCover running = _store.Pick("Delta", string.Empty, program.Id);
            CurtainCover later = _store.Pick("Delta", string.Empty, 0);

            running.Source.ShouldBe(CurtainCoverSource.Icon);
            later.ShouldBe(running);
        }
        finally
        {
            program.Kill();
        }
    }

    private static bool HasFile(int processId)
    {
        using var program = System.Diagnostics.Process.GetProcessById(processId);
        try
        {
            return program.MainModule?.FileName is not null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private string Picture(string name, int width, int height)
    {
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, new byte[width * height * 4], width * 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        string path = Path.Combine(_folder, name);
        using FileStream stream = File.Create(path);
        encoder.Save(stream);
        return path;
    }
}
