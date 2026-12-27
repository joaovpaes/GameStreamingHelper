using GameStreamingHelper.Infrastructure.Startup;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Startup;

// ADR 0071, item 4: the app with the old name and the one with the new name never run together.
public sealed class InstanceLockTests
{
    private readonly string _name = "sh-test-" + Guid.NewGuid().ToString("N");

    private string OldName => _name + "-old";

    [Fact]
    public void The_first_one_takes_both_names()
    {
        using var first = InstanceLock.TryTake([_name, OldName], out string? takenBy);

        first.ShouldNotBeNull();
        takenBy.ShouldBeNull();
        InstanceLock.TryTake([_name], out _).ShouldBeNull();
        InstanceLock.TryTake([OldName], out _).ShouldBeNull();
    }

    [Fact]
    public void With_the_old_app_open_it_says_which_one_and_holds_nothing()
    {
        using (InstanceLock.TryTake([OldName], out _))
        {
            InstanceLock.TryTake([_name, OldName], out string? takenBy).ShouldBeNull();
            takenBy.ShouldBe(OldName);

            // The name taken on the way was given back.
            using var other = InstanceLock.TryTake([_name], out _);
            other.ShouldNotBeNull();
        }
    }

    [Fact]
    public void Closing_the_app_frees_the_names()
    {
        InstanceLock.TryTake([_name, OldName], out _)!.Dispose();

        using var next = InstanceLock.TryTake([_name, OldName], out _);
        next.ShouldNotBeNull();
    }

    [Fact]
    public void While_the_name_is_the_same_it_counts_once()
    {
        using var only = InstanceLock.TryTake([_name, _name], out string? takenBy);

        only.ShouldNotBeNull();
        takenBy.ShouldBeNull();
    }
}
