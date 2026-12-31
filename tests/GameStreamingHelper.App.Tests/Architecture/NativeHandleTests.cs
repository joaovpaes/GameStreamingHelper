using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Architecture;

/// <summary>What Windows opens for a program is closed by a <see cref="System.Runtime.InteropServices.SafeHandle"/>, never by hand: a way out
/// that forgets it leaves it open, and a number used after it was given back may already be another program (E7, M28).</summary>
public sealed partial class NativeHandleTests
{
    [Fact]
    public void Nothing_is_closed_by_hand() => SourceCode.FilesWith(ClosedByHand()).ShouldBeEmpty();

    [Fact]
    public void What_Windows_opens_never_comes_as_a_bare_number() => SourceCode.FilesWith(OpenedAsNumber()).ShouldBeEmpty();

    [Theory]
    [InlineData("_ = CloseHandle(handle);", true)]
    [InlineData("CloseServiceHandle(handle)", false)]
    public void Closing_by_hand_is_found(string code, bool found) => ClosedByHand().IsMatch(code).ShouldBe(found);

    [Theory]
    [InlineData("private static partial nint OpenProcess(uint access)", true)]
    [InlineData("public static extern IntPtr CreateToolhelp32Snapshot(uint flags)", true)]
    [InlineData("public static partial SafeProcessHandle OpenProcess(uint access)", false)]
    [InlineData("private static partial nint GetForegroundWindow()", false)]
    [InlineData("private static partial nint CreateCursor(nint instance)", false)]
    public void A_bare_number_is_found(string code, bool found) => OpenedAsNumber().IsMatch(code).ShouldBe(found);

    [GeneratedRegex(@"\bCloseHandle\(")]
    private static partial Regex ClosedByHand();

    // A pointer of the mouse is given away to Windows, which then owns it.
    [GeneratedRegex(@"\b(partial|extern)\s+(nint|IntPtr)\s+(Open|Create)(?!Cursor\()\w*\(")]
    private static partial Regex OpenedAsNumber();
}
