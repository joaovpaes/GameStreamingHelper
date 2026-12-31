using GameStreamingHelper.Application.Overlay;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Overlay;

/// <summary>D-OVERLAY-ATALHOS-SEM-ROLAGEM: what a list longer than the panel shows.</summary>
public sealed class VisibleRowsTests
{
    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(0, 1, 0, 1)]
    [InlineData(6, 7, 0, 7)]
    [InlineData(0, 17, 0, 7)]
    [InlineData(3, 17, 0, 7)]
    [InlineData(4, 17, 1, 8)]
    [InlineData(8, 17, 5, 12)]
    [InlineData(16, 17, 10, 17)]
    public void The_list_moves_around_the_selected_row(int selected, int count, int first, int end)
    {
        VisibleRows.Around(selected, count).ShouldBe(new VisibleRows(first, end, count));
    }

    [Theory]
    [InlineData(7, 6, false, false)]
    [InlineData(17, 0, false, true)]
    [InlineData(17, 8, true, true)]
    [InlineData(17, 16, true, false)]
    public void The_arrows_say_where_there_is_more(int count, int selected, bool above, bool below)
    {
        VisibleRows rows = VisibleRows.Around(selected, count);

        rows.MoreAbove.ShouldBe(above);
        rows.MoreBelow.ShouldBe(below);
    }

    [Fact]
    public void The_selected_row_is_always_on_show()
    {
        for (int count = 1; count <= 30; count++)
        {
            for (int selected = 0; selected < count; selected++)
            {
                VisibleRows rows = VisibleRows.Around(selected, count);
                selected.ShouldBeInRange(rows.First, rows.End - 1);
                (rows.End - rows.First).ShouldBe(Math.Min(count, VisibleRows.Fit));
            }
        }
    }
}
