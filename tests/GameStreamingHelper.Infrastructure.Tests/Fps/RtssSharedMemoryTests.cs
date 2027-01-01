using System.IO.MemoryMappedFiles;
using GameStreamingHelper.Application.Overlay;
using GameStreamingHelper.Infrastructure.Fps;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Fps;

/// <summary>The reading of RTSS's shared memory, over a memory of the test's own with the layout of the RTSS SDK.</summary>
public sealed class RtssSharedMemoryTests : IDisposable
{
    private const int EntrySize = 300;
    private const int ListStart = 64;

    private readonly string _name = "gsh-rtss-test-" + Guid.NewGuid().ToString("N");
    private readonly MemoryMappedFile _file;
    private readonly MemoryMappedViewAccessor _memory;

    public RtssSharedMemoryTests()
    {
        _file = MemoryMappedFile.CreateNew(_name, 4096);
        _memory = _file.CreateViewAccessor();
        Header(0x52545353, 0x00020015, EntrySize, ListStart, 3);
    }

    [Fact]
    public void A_game_that_draws_has_its_measure_and_its_age()
    {
        Entry(0, 111, flags: 0x10010007, from: 1_000, to: 2_000, frames: 60);
        Entry(2, 222, flags: 0x00010008, from: 5_000, to: 7_000, frames: 60);

        See(222, now: 7_250).ShouldBe(new RtssGameView(true, 8, 30, TimeSpan.FromMilliseconds(250)));
    }

    [Fact]
    public void A_program_RTSS_is_in_without_drawing_has_no_measure()
    {
        Entry(1, 111, flags: 0x10010000, from: 0, to: 0, frames: 0);

        See(111, now: 9_000).ShouldBe(new RtssGameView(true));
    }

    [Fact]
    public void A_program_that_is_not_on_the_list_is_not_found() => See(333, now: 1).ShouldBe(new RtssGameView(false));

    /// <summary>Windows' tick count starts over after 49 days.</summary>
    [Fact]
    public void The_age_survives_the_count_starting_over()
    {
        Entry(0, 111, flags: 7, from: uint.MaxValue - 1_099, to: uint.MaxValue - 99, frames: 60);

        See(111, now: 100).ShouldBe(new RtssGameView(true, 7, 60, TimeSpan.FromMilliseconds(200)));
    }

    [Theory]
    [InlineData(0xDEADu, 0x00020015u, 300u, 3u)]
    [InlineData(0x52545353u, 0x00010003u, 300u, 3u)]
    [InlineData(0x52545353u, 0x00020015u, 100u, 3u)]
    [InlineData(0x52545353u, 0x00020015u, 300u, 9_999u)]
    public void Another_format_is_not_read(uint signature, uint version, uint entrySize, uint count)
    {
        Header(signature, version, entrySize, ListStart, count);

        See(111, now: 1).ShouldBeNull();
    }

    [Fact]
    public void Without_the_memory_there_is_nothing_to_say() =>
        RtssSharedMemory.See(111, 1, "gsh-rtss-test-none-" + Guid.NewGuid().ToString("N")).ShouldBeNull();

    public void Dispose()
    {
        _memory.Dispose();
        _file.Dispose();
    }

    private RtssGameView? See(int processId, uint now) => RtssSharedMemory.See(processId, now, _name);

    private void Header(uint signature, uint version, uint entrySize, uint start, uint count)
    {
        uint[] header = [signature, version, entrySize, start, count];
        _memory.WriteArray(0, header, 0, header.Length);
    }

    private void Entry(int index, uint processId, uint flags, uint from, uint to, uint frames)
    {
        long at = ListStart + (index * EntrySize);
        _memory.Write(at, processId);
        uint[] rest = [flags, from, to, frames];
        _memory.WriteArray(at + 264, rest, 0, rest.Length);
    }
}
