using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace GameStreamingHelper.Protocol;

/// <summary>
/// One value of a JSON text and where it is written, in UTF-8 bytes: Sunshine's files are changed value by value, and everything else in them
/// stays as it was, to the last space (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E52).
/// </summary>
/// <param name="Start">Where it begins.</param>
/// <param name="End">Right after it.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Text">A string without the quotes and escapes; a number, true, false or null as written; null for the other two.</param>
/// <param name="Members">What an object has.</param>
/// <param name="Items">What a list has.</param>
internal sealed record JsonSpan(
    int Start, int End, JsonTokenType Kind, string? Text, IReadOnlyDictionary<string, JsonSpan> Members, IReadOnlyList<JsonSpan> Items)
{
    private static readonly Dictionary<string, JsonSpan> _noMembers = [];

    public JsonSpan? this[string name] => Members.GetValueOrDefault(name);

    /// <summary>The text of a string; null for anything else.</summary>
    public string? AsString => Kind == JsonTokenType.String ? Text : null;

    /// <summary>The first value of a text; what comes after it is not looked at. Null when it is not JSON, or when an object has the same
    /// name twice: two readers could then see two different things.</summary>
    public static JsonSpan? Read(ReadOnlySpan<byte> json)
    {
        try
        {
            var reader = new Utf8JsonReader(json);
            return reader.Read() ? ReadValue(ref reader) : null;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            // A string that is not valid text.
            return null;
        }
    }

    /// <summary>A string as it goes in a JSON text, with the quotes. Letters with accents stay as they are, as Sunshine writes them.</summary>
    public static string Quote(string text) => "\"" + JsonEncodedText.Encode(text, JavaScriptEncoder.UnsafeRelaxedJsonEscaping) + "\"";

    /// <summary>Puts each text in its place. The places are of the text as it was, and none is over another.</summary>
    public static string Change(ReadOnlySpan<byte> json, IEnumerable<(int Start, int End, string Text)> edits)
    {
        var changed = new List<byte>(json.Length);
        int from = 0;
        foreach ((int start, int end, string text) in edits.OrderBy(edit => edit.Start))
        {
            changed.AddRange(json[from..start]);
            changed.AddRange(Encoding.UTF8.GetBytes(text));
            from = end;
        }

        changed.AddRange(json[from..]);
        return Encoding.UTF8.GetString([.. changed]);
    }

    private static JsonSpan ReadValue(ref Utf8JsonReader reader)
    {
        int start = (int)reader.TokenStartIndex;
        switch (reader.TokenType)
        {
            case JsonTokenType.StartObject:
                Dictionary<string, JsonSpan> members = new(StringComparer.Ordinal);
                while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                {
                    string name = reader.GetString()!; // the token here is always a name
                    if (!reader.Read() || !members.TryAdd(name, ReadValue(ref reader)))
                    {
                        throw new JsonException();
                    }
                }

                return new JsonSpan(start, (int)reader.BytesConsumed, JsonTokenType.StartObject, null, members, []);

            case JsonTokenType.StartArray:
                List<JsonSpan> items = [];
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    items.Add(ReadValue(ref reader));
                }

                return new JsonSpan(start, (int)reader.BytesConsumed, JsonTokenType.StartArray, null, _noMembers, items);

            case JsonTokenType.String:
                return new JsonSpan(start, (int)reader.BytesConsumed, JsonTokenType.String, reader.GetString(), _noMembers, []);

            default:
                return new JsonSpan(start, (int)reader.BytesConsumed, reader.TokenType, Encoding.UTF8.GetString(reader.ValueSpan), _noMembers, []);
        }
    }
}
