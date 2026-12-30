using System.Diagnostics;
using GameStreamingHelper.Infrastructure.Startup;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Startup;

public sealed class ProcessEndTests
{
    private static readonly TimeSpan _limit = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task It_waits_for_the_process_to_end_and_not_after()
    {
        // It ends by itself when its input is closed.
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "sort.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        })!;
        int id = process.Id;

        var ended = ProcessEnd.WaitAsync(id, TestContext.Current.CancellationToken);
        await Task.Delay(TimeSpan.FromMilliseconds(200), TestContext.Current.CancellationToken);
        ended.IsCompleted.ShouldBeFalse();

        process.StandardInput.Close();
        await ended.WaitAsync(_limit, TestContext.Current.CancellationToken);
        await ProcessEnd.WaitAsync(id, TestContext.Current.CancellationToken).WaitAsync(_limit, TestContext.Current.CancellationToken);
    }
}
