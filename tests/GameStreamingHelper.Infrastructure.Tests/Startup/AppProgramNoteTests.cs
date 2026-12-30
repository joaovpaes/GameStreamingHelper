using GameStreamingHelper.Infrastructure.Startup;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Startup;

/// <summary>How the gate finds the app to open the rescue mode (E13).</summary>
public sealed class AppProgramNoteTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("sh-app-note-").FullName;
    private readonly AppProgramNote _note;

    public AppProgramNoteTests() => _note = new AppProgramNote(Path.Combine(_root, "data", "app-path.txt"), Path.Combine(_root, "gate"), _root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Without_the_app_there_is_nothing_to_open() => _note.Find().ShouldBeNull();

    [Fact]
    public void Each_place_counts_only_without_the_one_before()
    {
        string installed = Put("GameStreamingHelperApp", "current");
        _note.Find().ShouldBe(installed);

        string elsewhere = Put("any folder");
        _note.Write(elsewhere);
        _note.Find().ShouldBe(elsewhere);

        string besideTheGate = Put("gate");
        _note.Find().ShouldBe(besideTheGate);
    }

    [Fact]
    public void An_app_that_moved_is_found_at_its_next_start()
    {
        string before = Put("before");
        _note.Write(before);
        File.Delete(before);
        _note.Find().ShouldBeNull();

        string after = Put("after");
        _note.Write(after);
        _note.Find().ShouldBe(after);
    }

    // The file is only a hint; what is not the app is never opened.
    [Theory]
    [InlineData("cmd.exe")]
    [InlineData("")]
    public void A_note_that_is_not_the_app_does_not_count(string program)
    {
        string other = Path.Combine(_root, "other.exe");
        File.WriteAllText(other, "x");
        _note.Write(program.Length == 0 ? other : program);

        _note.Find().ShouldBeNull();
    }

    [Fact]
    public void A_file_in_use_is_left_for_the_next_start()
    {
        string app = Put("app");
        _note.Write(app);
        using (File.Open(Path.Combine(_root, "data", "app-path.txt"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Should.NotThrow(() => _note.Write(Put("other")));
        }

        _note.Find().ShouldBe(app);
    }

    private string Put(params string[] folder)
    {
        string path = Path.Combine([_root, .. folder, "GameStreamingHelper.exe"]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "x");
        return path;
    }
}
