using System.Text.RegularExpressions;

namespace Darklands.Localization;

/// <summary>
/// The messages of a Fluent file as written, for the pack's checks (L-7w): each message's id, its line and the variables its value
/// uses (<c>{ $arg0 }</c>, <c>{ $count }</c>), and beside them its terms (<c>-city = Köln</c>, a word the messages share). Not a Fluent
/// parser: the localizer reads the files; this only lists what they define.
/// </summary>
// Not in the original: the 1.1 translation packs (docs/LOCALISATION.md).
public static partial class FtlSource
{
    /// <summary>One message of a file: its id, its line (from 1), and the variables its value names.</summary>
    public sealed record Message(string Id, int Line, IReadOnlySet<string> Variables)
    {
        /// <summary>
        /// The value as written: the first line's text after <c>=</c>, then each further line of the message (its indentation kept)
        /// after a line break; a value that starts on the next line starts with the line break. <c>id =</c> and this give the
        /// message back (<see cref="Write"/>).
        /// </summary>
        public string Value { get; init; } = "";

        /// <summary>A term: its id begins with <c>-</c>, and only other values name it (<c>{ -city }</c>).</summary>
        public bool IsTerm => Id.StartsWith('-');
    }

    /// <summary>A message as a file holds it: <c>id = value</c>, or <c>id =</c> and the value's lines.</summary>
    public static string Write(string id, string value)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(value);
        return id + " =" + (value.StartsWith('\n') ? value : " " + value);
    }

    [GeneratedRegex(@"^(-?[A-Za-z][A-Za-z0-9_-]*)[ \t]*=")]
    private static partial Regex MessageStart();

    [GeneratedRegex(@"\{\s*(-[A-Za-z][A-Za-z0-9_-]*)")]
    private static partial Regex TermNamed();

    [GeneratedRegex(@"\{\s*\$([A-Za-z][A-Za-z0-9_-]*)")]
    private static partial Regex Variable();

    /// <summary>The messages of <paramref name="text"/> (a <c>.ftl</c> file's text), in file order, without its terms.</summary>
    public static IReadOnlyList<Message> Messages(string text) => [.. MessagesAndTerms(text).Where(m => !m.IsTerm)];

    /// <summary>The terms a value names (<c>{ -city }</c> → <c>-city</c>).</summary>
    public static IReadOnlySet<string> TermsIn(string value) =>
        TermNamed().Matches(value ?? "").Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

    // Whether a line goes on with the message above it: it is indented, or it stands inside braces that are open still, where Fluent lets the
    //   closing brace, a choice and what is chosen by begin a line
    private static bool GoesOn(string line, Braces braces) =>
        line[0] is ' ' or '\t' || braces.Open && (line[0] is '}' or '[' or '$' or '"' || line.StartsWith("*[", StringComparison.Ordinal));

    // the braces open at the end of the lines read so far; one between quotation marks inside braces is a letter as any other
    private sealed class Braces
    {
        private int _open;

        public bool Open => _open > 0;

        public void Begin() => _open = 0;

        public void Read(string line)
        {
            var quoted = false;
            for (var i = 0; i < line.Length; i++)
            {
                switch (line[i])
                {
                    case '\\' when quoted:
                        i++;
                        break;
                    case '"' when _open > 0:
                        quoted = !quoted;
                        break;
                    case '{' when !quoted:
                        _open++;
                        break;
                    case '}' when !quoted && _open > 0:
                        _open--;
                        break;
                    // (the words of a choice are words again: a quotation mark in them opens nothing)
                    case ']' when !quoted && _open > 0:
                        i = Math.Max(i, NextBrace(line, i) - 1);
                        break;
                    default:
                        break;
                }
            }
        }

        private static int NextBrace(string line, int at) => line.IndexOfAny(['{', '}'], at) is >= 0 and var next ? next : line.Length;
    }

    /// <summary>The messages of <paramref name="text"/> and its terms, in file order.</summary>
    public static IReadOnlyList<Message> MessagesAndTerms(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var found = new List<Message>();
        string? id = null;
        var line = 0;
        var value = new System.Text.StringBuilder();
        var raw = new System.Text.StringBuilder();
        var blanks = 0;
        var braces = new Braces();
        void End()
        {
            if (id is not null)
            {
                found.Add(new Message(id, line, Variables(value.ToString())) { Value = raw.ToString() });
            }
            id = null;
            value.Clear();
            raw.Clear();
            blanks = 0;
            braces.Begin();
        }
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var l = lines[i];
            if (l.Length > 0 && GoesOn(l, braces))
            {
                braces.Read(l);
                // a continuation of the value (or of an attribute)
                value.Append(' ').Append(l);
                raw.Append('\n', blanks + 1).Append(l);
                blanks = 0;
                continue;
            }
            if (l.Length == 0)
            {
                // a blank line inside a value counts only when the value goes on after it
                blanks += id is null ? 0 : 1;
                continue;
            }
            End();
            if (MessageStart().Match(l) is { Success: true } m)
            {
                id = m.Groups[1].Value;
                line = i + 1;
                value.Append(l, m.Length, l.Length - m.Length);
                raw.Append(l.AsSpan(m.Length).TrimStart(' '));
                braces.Read(l);
            }
        }
        End();
        return found;
    }

    /// <summary>
    /// The first line of <paramref name="text"/> that belongs to no message and is no comment, with its number (from 1): it is lost when the
    /// messages are written anew. Null: every line is read.
    /// </summary>
    public static (int Line, string Words)? Unread(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var inMessage = false;
        var braces = new Braces();
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.Length == 0)
            {
                continue;
            }
            if (inMessage && GoesOn(line, braces))
            {
                braces.Read(line);
                continue;
            }
            inMessage = MessageStart().IsMatch(line);
            braces.Begin();
            braces.Read(inMessage ? line : "");
            if (!inMessage && line[0] != '#' && !string.IsNullOrWhiteSpace(line))
            {
                return (i + 1, line.Trim());
            }
        }
        return null;
    }

    /// <summary>The variables a Fluent value names (<c>{ $arg0 }</c> → <c>arg0</c>).</summary>
    public static IReadOnlySet<string> Variables(string value) =>
        Variable().Matches(value ?? "").Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
}
