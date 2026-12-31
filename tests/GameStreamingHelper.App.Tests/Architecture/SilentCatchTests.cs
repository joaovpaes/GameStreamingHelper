using System.Text.RegularExpressions;
using GameStreamingHelper.App.Tests.Rendering;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Architecture;

/// <summary>An error that is caught and leaves nothing behind cannot be found later, in the log or in the code. In the overlay and
/// in the orchestrator every <c>catch</c> uses the error, throws again, or says in a comment why it needs neither (REF3).</summary>
public sealed partial class SilentCatchTests
{
    private static readonly string _source = Path.Combine(ReferencePictures.RepositoryRoot, "src", "GameStreamingHelper.Application");

    [Fact]
    public void No_catch_of_the_overlay_or_of_the_orchestrator_is_silent()
    {
        string[] files = [.. Directory.GetFiles(Path.Combine(_source, "Overlay"), "*.cs"), .. Directory.GetFiles(Path.Combine(_source, "Session"), "SessionOrchestrator*.cs")];

        var silent =
            from file in files
            let code = File.ReadAllText(file)
            from line in SilentCatches(code)
            select $"{Path.GetFileName(file)}:{line}";

        silent.ShouldBeEmpty();
    }

    /// <summary>A <c>catch</c> of any kind of error also takes the ones nobody thought of, so in every program it leaves a trace or says in a
    /// comment why not (E7, M14). The ones that name what they expect answer for themselves.</summary>
    [Fact]
    public void No_catch_of_any_kind_of_error_is_silent()
    {
        string source = Path.Combine(ReferencePictures.RepositoryRoot, "src");
        var silent =
            from file in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            where !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            let code = File.ReadAllText(file)
            from line in SilentCatches(code, onlyOfAnyKind: true)
            select $"{Path.GetFileName(file)}:{line}";

        silent.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("catch { return null; }", true)]
    [InlineData("catch (Exception) { return null; }", true)]
    [InlineData("catch (System.Exception ex) when (ex is not OperationCanceledException) { return null; }", true)]
    [InlineData("catch (Exception) when (!token.IsCancellationRequested) { return null; }", true)]
    [InlineData("catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }", false)]
    [InlineData("catch (Exception ex) when (ex.HResult == AccessDenied) { return null; }", false)]
    [InlineData("catch (IOException) { return null; }", false)]
    public void Only_a_catch_that_names_nothing_is_of_any_kind(string code, bool found) =>
        SilentCatches(code, onlyOfAnyKind: true).Any().ShouldBe(found);

    [Theory]
    [InlineData("catch { return null; }")]
    [InlineData("catch (IOException) { return null; }")]
    [InlineData("catch (Exception ex) when (ex is IOException { HResult: 32 }) { return null; }")]
    [InlineData("catch (Exception ex) { if (closing) { return; } Example(); }")]
    public void A_catch_that_says_nothing_is_found(string code) => SilentCatches("\n" + code).ShouldBe([2]);

    [Theory]
    [InlineData("catch (Exception ex) { Log(ex.Message); }")]
    [InlineData("catch (IOException) { Close(); throw; }")]
    [InlineData("catch (IOException)\n{\n    // The next look tries again.\n    return null;\n}")]
    [InlineData("// a catch (IOException) { } inside a comment")]
    public void A_catch_that_says_why_is_left_alone(string code) => SilentCatches(code).ShouldBeEmpty();

    /// <summary>The line of each catch whose block has neither the error, nor a <c>throw</c>, nor a comment.</summary>
    private static IEnumerable<int> SilentCatches(string code, bool onlyOfAnyKind = false)
    {
        foreach (Match clause in CatchClause().Matches(code))
        {
            int after = clause.Index + clause.Length;
            int block = clause.Groups["filter"].Success ? EndOfPair(code, '(', ')', after) : after;
            if (onlyOfAnyKind && NamesWhatItExpects(clause.Groups["type"].Value, code[after..block]))
            {
                continue;
            }

            string body = code[block..EndOfPair(code, '{', '}', block)];
            string error = clause.Groups["error"].Value;
            if (!body.Contains("//", StringComparison.Ordinal)
                && !Regex.IsMatch(body, @"\bthrow\b")
                && (error.Length == 0 || !Regex.IsMatch(body, $@"\b{error}\b")))
            {
                yield return code.AsSpan(0, clause.Index).Count('\n') + 1;
            }
        }
    }

    private static bool NamesWhatItExpects(string type, string filter) =>
        type is not ("" or "Exception" or "System.Exception") || Regex.IsMatch(filter, @"\bis\s+(?!not\b)|\bHResult\b");

    /// <summary>Just after the pair that opens at <paramref name="from"/> or later.</summary>
    private static int EndOfPair(string code, char open, char close, int from)
    {
        int at = code.IndexOf(open, from), depth = 0;
        do
        {
            depth += code[at] == open ? 1 : code[at] == close ? -1 : 0;
            at++;
        }
        while (depth > 0);

        return at;
    }

    [GeneratedRegex(@"(?<!//[^\n]*)\bcatch\b(\s*\(\s*(?<type>[\w.]+)(\s+(?<error>\w+))?\s*\))?(?<filter>\s*when\b)?(?=\s*[({])")]
    private static partial Regex CatchClause();
}
