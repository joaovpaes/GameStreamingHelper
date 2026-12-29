using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests;

/// <summary>The project file asks for spare threads (CI-APP-ESPERA-5S). Nothing fails when that setting is lost: only the work the
/// tests wait for starts seconds late, now and then, on a busy machine.</summary>
public sealed class SpareThreadsTests
{
    [Fact]
    public void Tests_that_hold_a_thread_leave_others_for_the_work_they_wait_for()
    {
        ThreadPool.GetMinThreads(out int threads, out _);

        // Up to one test for each processor runs at a time, and each may hold a thread.
        threads.ShouldBeGreaterThan(Environment.ProcessorCount);
    }
}
