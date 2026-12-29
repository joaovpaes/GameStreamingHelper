using System.Text;

namespace GameStreamingHelper.Protocol;

/// <summary>One option of <c>sunshine.conf</c>.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Value">What Sunshine takes from it: without the comment, but with a space left before it or at the end of the line.</param>
/// <param name="Start">Where the value begins in the text.</param>
/// <param name="End">Where it ends, before the spaces and the comment.</param>
public sealed record SunshineOption(string Name, string Value, int Start, int End);

/// <summary>
/// Reads and changes <c>sunshine.conf</c> the way Sunshine reads it (<c>parse_option</c> and <c>parse_config</c> of its <c>config.cpp</c>,
/// v2026.914): <c>name = value</c>, <c>#</c> for a comment, a list between brackets may go on over the next lines, and when a name is there
/// twice the <b>first</b> one counts.
/// </summary>
public static class SunshineOptions
{
    /// <summary>The option that counts; null when it is not there.</summary>
    public static SunshineOption? Find(string conf, string name) =>
        Read(conf).FirstOrDefault(option => string.Equals(option.Name, name, StringComparison.Ordinal));

    /// <summary>Changes the value that counts, or adds the option at the end. Nothing else in the text changes.</summary>
    public static string Set(string conf, string name, string value)
    {
        ArgumentNullException.ThrowIfNull(conf);
        if (Find(conf, name) is { } option)
        {
            return conf[..option.Start] + value + conf[option.End..];
        }

        string newLine = conf.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        return conf + (conf.Length == 0 || IsLineEnd(conf[^1]) ? string.Empty : newLine) + name + " = " + value + newLine;
    }

    /// <summary>Takes the line of the option that counts out of the text; without it, nothing changes.</summary>
    public static string Remove(string conf, string name)
    {
        ArgumentNullException.ThrowIfNull(conf);
        if (Find(conf, name) is not { } option)
        {
            return conf;
        }

        int begin = option.Start;
        while (begin > 0 && !IsLineEnd(conf[begin - 1]))
        {
            begin--;
        }

        int end = Skip(conf, option.End, conf.Length, character => !IsLineEnd(character));
        end += conf.AsSpan(end).StartsWith("\r\n") ? 2 : end < conf.Length ? 1 : 0;
        return conf[..begin] + conf[end..];
    }

    public static IEnumerable<SunshineOption> Read(string conf)
    {
        ArgumentNullException.ThrowIfNull(conf);
        int next = 0;
        while (next < conf.Length)
        {
            int begin = Skip(conf, next, conf.Length, character => IsSpace(character) || IsLineEnd(character));
            int lineEnd = Skip(conf, begin, conf.Length, character => !IsLineEnd(character));
            var option = ReadLine(conf, begin, ref lineEnd);
            next = lineEnd + (lineEnd < conf.Length && conf[lineEnd] == '\r' ? 2 : 1);
            if (option is not null)
            {
                yield return option;
            }
        }
    }

    /// <param name="conf">The text.</param>
    /// <param name="begin">The first character of the line that is not a space.</param>
    /// <param name="end">The end of the line; for a list it becomes the end of the list.</param>
    private static SunshineOption? ReadLine(string conf, int begin, ref int end)
    {
        int written = Skip(conf, begin, end, character => character != '#');
        while (written > begin && IsSpace(conf[written - 1]))
        {
            written--;
        }

        int equals = conf.IndexOf('=', begin, written - begin);
        if (equals <= begin)
        {
            return null;
        }

        int value = Skip(conf, equals + 1, written, IsSpace);
        if (value == end)
        {
            return null;
        }

        if (conf[value] == '[')
        {
            written = end = EndOfList(conf, value);
        }

        return new SunshineOption(conf[begin..equals].TrimEnd(' ', '\t'), WithoutComments(conf[value..end]), value, written);
    }

    private static int EndOfList(string conf, int begin)
    {
        int open = 0;
        for (int at = begin; at < conf.Length; at++)
        {
            open += conf[at] switch { '[' => 1, ']' => -1, _ => 0 };
            if (open == 0)
            {
                return at + 1;
            }
        }

        return conf.Length;
    }

    private static string WithoutComments(string text)
    {
        var kept = new StringBuilder();
        int at = 0;
        while (at < text.Length)
        {
            int comment = Skip(text, at, text.Length, character => character != '#');
            kept.Append(text, at, comment - at);
            at = Skip(text, comment, text.Length, character => !IsLineEnd(character));
        }

        return kept.ToString();
    }

    private static int Skip(string text, int from, int to, Func<char, bool> passes)
    {
        while (from < to && passes(text[from]))
        {
            from++;
        }

        return from;
    }

    private static bool IsSpace(char character) => character is ' ' or '\t';

    private static bool IsLineEnd(char character) => character is '\r' or '\n';
}
