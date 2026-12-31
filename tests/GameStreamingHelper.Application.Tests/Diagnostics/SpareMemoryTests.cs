using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Tests.Session;
using GameStreamingHelper.Application.Tests.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Diagnostics;

/// <summary>E7f (ADR 0043, addendum 5): after a stream, the app gives back once the memory it no longer uses.</summary>
public sealed class SpareMemoryTests : IDisposable
{
    private readonly TimerClock _clock = new(new DateTimeOffset(2026, 12, 30, 21, 0, 0, TimeSpan.Zero));
    private readonly ListDiagnosticLog _log = new();
    private readonly SpareMemory _memory;
    private int _given;
    private bool _streamOn;

    public SpareMemoryTests() => _memory = new SpareMemory(
        () => new ProcessReading(TimeSpan.Zero, (_given == 0 ? 268L : 214L) * 1024 * 1024),
        () => _given++,
        () => _streamOn,
        _clock,
        _log);

    public void Dispose() => _memory.Dispose();

    [Fact]
    public void It_waits_for_the_app_to_be_still_and_then_gives_the_memory_back_once()
    {
        _memory.StreamEnded();
        _clock.Advance(SpareMemory.Wait - TimeSpan.FromSeconds(1));
        _given.ShouldBe(0);

        _clock.Advance(TimeSpan.FromSeconds(1));
        _given.ShouldBe(1);

        _clock.Advance(TimeSpan.FromHours(1));
        _given.ShouldBe(1);
    }

    [Fact]
    public void The_log_says_how_much_was_in_use_before_and_after()
    {
        _memory.StreamEnded();
        _clock.Advance(SpareMemory.Wait);

        var line = _log.Entries.ShouldHaveSingleItem();
        line.Area.ShouldBe("perf");
        line.Message.ShouldStartWith("spare memory given back after the stream: mem-mb=268.0 before, 214.0 after");
    }

    [Fact]
    public void Another_stream_in_the_meantime_is_never_disturbed()
    {
        _memory.StreamEnded();
        _streamOn = true;
        _clock.Advance(SpareMemory.Wait);
        _given.ShouldBe(0);

        // It is the end of that one that counts.
        _streamOn = false;
        _memory.StreamEnded();
        _clock.Advance(SpareMemory.Wait);
        _given.ShouldBe(1);
    }

    [Fact]
    public void Two_ends_in_a_row_count_as_one_from_the_last()
    {
        _memory.StreamEnded();
        _clock.Advance(SpareMemory.Wait / 2);
        _memory.StreamEnded();
        _clock.Advance(SpareMemory.Wait / 2);
        _given.ShouldBe(0);

        _clock.Advance(SpareMemory.Wait / 2);
        _given.ShouldBe(1);
    }

    [Fact]
    public void Closing_the_app_leaves_nothing_waiting()
    {
        _memory.StreamEnded();
        _memory.Dispose();
        _clock.Advance(SpareMemory.Wait);

        _given.ShouldBe(0);
    }
}
