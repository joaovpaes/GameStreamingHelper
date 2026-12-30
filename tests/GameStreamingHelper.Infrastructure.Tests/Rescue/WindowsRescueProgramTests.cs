using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Domain;
using GameStreamingHelper.Infrastructure.Rescue;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Rescue;

/// <summary>With a program of Windows in place of the app. That it is born outside the group of the stream is proved on the CI
/// (<c>scripts/ci-smoke-restore.ps1</c>, case 5): a program cannot be put in such a group from the inside.</summary>
public sealed class WindowsRescueProgramTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sh-rescue-gate-").FullName;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task The_answer_of_the_rescue_is_its_exit_code()
    {
        // It does not know these words, and says so with an exit code.
        using var rescue = New(Copy("choice.exe", "app with a space.exe"));

        // The runner of the CI keeps these tests in a group that lets nothing out, and there the gate opens it inside.
        rescue.Open().ShouldBeOneOf(RescueOpening.Opened, RescueOpening.OpenedInTheStream);

        (await rescue.WaitAsync(Token)).ShouldBe(255);
    }

    [Fact]
    public async Task An_app_that_is_not_there_or_does_not_open_is_told_apart()
    {
        using var none = New(null);
        none.Open().ShouldBe(RescueOpening.AppNotFound);

        string broken = Path.Combine(_folder, "broken.exe");
        await File.WriteAllTextAsync(broken, "not a program", Token);
        using var bad = New(broken);
        bad.Open().ShouldBe(RescueOpening.DidNotOpen);
        (await bad.WaitAsync(Token)).ShouldBe(RescueRequest.ExitFailed);
    }

    [Fact]
    public async Task The_stream_is_told_by_the_Trigger_next_to_the_gate()
    {
        using var rescue = New(null);
        (await rescue.TellStreamStartedAsync(Token)).ShouldBeFalse();

        Copy("where.exe", ProductName.TriggerProgram + ".exe");
        (await rescue.TellStreamStartedAsync(Token)).ShouldBeTrue();
    }

    private WindowsRescueProgram New(string? app) => new(() => app, _folder);

    private string Copy(string program, string name)
    {
        string copy = Path.Combine(_folder, name);
        File.Copy(Path.Combine(Environment.SystemDirectory, program), copy);
        return copy;
    }
}
