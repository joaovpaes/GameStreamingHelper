using System.Text.RegularExpressions;
using GameStreamingHelper.App.Tests.Rendering;

namespace GameStreamingHelper.App.Tests.Architecture;

/// <summary>The code of every program of the repository as text, for the rules that the compiler does not check.</summary>
internal static class SourceCode
{
    /// <summary>The name of the file of each place that makes a <typeparamref name="T"/>, by hand or through the list of the pieces
    /// of the app, in order.</summary>
    public static string[] FilesThatMake<T>() => FilesThatMake(typeof(T));

    /// <inheritdoc cref="FilesThatMake{T}"/>
    public static string[] FilesThatMake(Type type) =>
        FilesWith(new Regex($@"\bnew\s+([\w.:]+\.)?{type.Name}\(|\b{type.Name}\??\s+\w+\s*=\s*new\(|\bAdd\w+<(\w+,\s*)?{type.Name}>\("));

    /// <summary>The name of the file of each match, in order.</summary>
    public static string[] FilesWith(Regex what) =>
    [
        .. Directory.EnumerateFiles(Path.Combine(ReferencePictures.RepositoryRoot, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(path => what.Matches(File.ReadAllText(path)).Select(_ => Path.GetFileName(path)))
            .Order(StringComparer.Ordinal),
    ];
}
