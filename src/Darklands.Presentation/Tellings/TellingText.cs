using System.Globalization;
using System.Text;
using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Economy;
using Darklands.Localization;
using Darklands.Presentation.Graphics;

namespace Darklands.Presentation.Tellings;

/// <summary>
/// The words of a telling (docs/QUESTS.md): the part of a card block the party reads (conditional passages as shown, no option lines),
/// the $-words it uses and their values in pieces, and the telling drawn again in the language played now (decision QUESTS-Q12).
/// </summary>
/// <remarks>New code (no original). Pure: it reads the card's variables and the game, and changes nothing of either.</remarks>
public static class TellingText
{
    /// <summary>The language a telling is read in: a translation pack's language code, or "" for the game's own words (a font-only pack too).</summary>
    public static string LanguageOf(LanguagePack? pack) => pack is { FontsOnly: false } p ? p.Language : "";

    /// <summary>
    /// The narrative part of a block's codes as the card window shows it: a conditional passage (0x01 … 0x13) only when its condition
    /// (in order of appearance) is on, nothing from the first option marker on, a line break or a paragraph mark as '\n', colour and
    /// layout codes left out. Trailing breaks are dropped and more than one empty line in a row is made one.
    /// </summary>
    public static string Visible(IReadOnlyList<int> codes, IReadOnlyList<bool> conditions)
    {
        ArgumentNullException.ThrowIfNull(codes);
        ArgumentNullException.ThrowIfNull(conditions);
        var text = new StringBuilder();
        var condition = 0;
        for (var i = 0; i < codes.Count; i++)
        {
            var c = codes[i];
            if (c == 0 || CardTextLayout.IsOptionMarker(c))
            {
                break;
            }
            if (c == CardTextLayout.ConditionStart)
            {
                var shown = condition < conditions.Count && conditions[condition];
                condition++;
                if (!shown)
                {
                    // the passage up to its end marker is skipped (the end marker with it)
                    while (i + 1 < codes.Count && codes[i + 1] != CardTextLayout.ConditionEnd && codes[i + 1] != 0)
                    {
                        i++;
                    }
                    i++;
                }
                continue;
            }
            if (c is '\n' or CardTextLayout.Paragraph)
            {
                text.Append('\n');
                continue;
            }
            if (TextCodes.IsColour(c) || c < 0x20 || c > 0x10FFFF)
            {
                continue;
            }
            text.Append(char.ConvertFromUtf32(c));
        }
        return Tidy(text.ToString());
    }

    // no trailing breaks or spaces; at most one empty line in a row
    private static string Tidy(string text)
    {
        var lines = text.Split('\n').Select(l => l.TrimEnd()).ToList();
        var kept = new List<string>();
        foreach (var line in lines)
        {
            if (line.Length == 0 && kept.Count > 0 && kept[^1].Length == 0)
            {
                continue;
            }
            kept.Add(line);
        }
        return string.Join('\n', kept).Trim('\n', ' ');
    }

    /// <summary>
    /// The $-words a block's codes use, each once, in order: found as the card screen finds them (TextVariables.Expand): a '$' starts a
    /// name, which runs over ASCII letters and digits.
    /// </summary>
    public static IReadOnlyList<string> Names(IReadOnlyList<int> codes)
    {
        var names = new List<string>();
        Substitute(codes, name =>
        {
            if (!names.Contains(name))
            {
                names.Add(name);
            }
            return "";
        });
        return names;
    }

    /// <summary>
    /// The codes with each $-word replaced by <paramref name="value"/>'s words for it, by the same loop as TextVariables.Expand; null when
    /// a $-word has none.
    /// </summary>
    public static int[]? Substitute(IReadOnlyList<int> codes, Func<string, string?> value)
    {
        ArgumentNullException.ThrowIfNull(codes);
        ArgumentNullException.ThrowIfNull(value);
        var result = new List<int>(codes.Count + 64);
        var name = new StringBuilder();
        var inName = false;
        var missing = false;
        void Put()
        {
            if (value(name.ToString()) is { } words)
            {
                result.AddRange(TextCodes.OfText(words));
            }
            else
            {
                missing = true;
            }
        }
        foreach (var b in codes)
        {
            if (b == 0)
            {
                break;
            }
            if (b == '$')
            {
                name.Clear();
                inName = true;
            }
            else if (inName && !(b < 0x80 && char.IsAsciiLetterOrDigit((char)b)))
            {
                inName = false;
                Put();
            }
            if (inName && b != '$')
            {
                name.Append((char)b);
            }
            else if (!inName)
            {
                result.Add(b);
            }
        }
        if (inName)
        {
            Put();
        }
        return missing ? null : [.. result];
    }

    // a marker standing for the words the card asked a translation pack for (its call number between two control characters)
    private const char MarkStart = '\u0001';
    private const char MarkEnd = '\u0002';

    /// <summary>
    /// A $-word's value as the card shows it now, and in pieces (decision QUESTS-Q12): the value is asked again with the card's
    /// translation hooks answering markers, which shows which words a pack may translate (a place's name, a direction, a month, the money
    /// words, a pronoun) and which are plain (a made-up name, a number, " of "); each marked piece's original words are found by asking
    /// once more with that one piece unanswered. The hooks are put back after; nothing else of the card or the game changes.
    /// </summary>
    public static TellingValue Capture(string name, CardContext c)
    {
        ArgumentNullException.ThrowIfNull(c);
        var shown = TextVariables.ValueShown(name, c);
        var (translation, variable, money) = (c.Translation, c.PackVariable, c.PackMoney);
        try
        {
            var keys = new List<string>();
            string Ask(int unanswered)
            {
                var calls = 0;
                keys.Clear();
                string? Mark(string key)
                {
                    var call = calls++;
                    keys.Add(key);
                    return call == unanswered ? null : MarkStart + call.ToString(CultureInfo.InvariantCulture) + MarkEnd;
                }
                c.Translation = key => Mark(key);
                c.PackVariable = (n, female) => Mark("var:" + n + ":" + (female ? "f" : "m"));
                c.PackMoney = m => Mark(MoneyKey(m));
                return TextVariables.ValueShown(name, c);
            }
            var template = Ask(-1);
            var asked = keys.ToList();
            var parts = Pieces(template, asked, Ask);
            return new TellingValue(shown, parts ?? [new TellingPart(shown)]);
        }
        finally
        {
            (c.Translation, c.PackVariable, c.PackMoney) = (translation, variable, money);
        }
    }

    // the template's literal pieces and marked pieces (each with its original words); null when the pieces cannot be told apart
    private static List<TellingPart>? Pieces(string template, List<string> keys, Func<int, string> ask)
    {
        var parts = new List<TellingPart>();
        var at = 0;
        while (at < template.Length)
        {
            var start = template.IndexOf(MarkStart, at);
            if (start < 0)
            {
                parts.Add(new TellingPart(template[at..]));
                break;
            }
            if (start > at)
            {
                parts.Add(new TellingPart(template[at..start]));
            }
            var end = template.IndexOf(MarkEnd, start);
            if (end < 0 || !int.TryParse(template.AsSpan(start + 1, end - start - 1), NumberStyles.None, CultureInfo.InvariantCulture, out var call) || call >= keys.Count)
            {
                return null;
            }
            // the original's words: the value asked with this one piece unanswered, less what stands before and after the marker
            var (before, after) = (template[..start], template[(end + 1)..]);
            var unanswered = ask(call);
            if (unanswered.Length < before.Length + after.Length || !unanswered.StartsWith(before, StringComparison.Ordinal)
                || !unanswered.EndsWith(after, StringComparison.Ordinal))
            {
                return null;
            }
            parts.Add(new TellingPart(unanswered[before.Length..^after.Length], keys[call]));
            at = end + 1;
        }
        return parts;
    }

    /// <summary>The key a money value is kept under: <c>money:florins,groschen,pfennigs</c>.</summary>
    private static string MoneyKey(Money m) =>
        string.Create(CultureInfo.InvariantCulture, $"money:{m.Florins},{m.Groschen},{m.Pfennigs}");

    /// <summary>A value's words in the language of <paramref name="pack"/> (null: the game's own): each marked piece as the pack gives it, else its original words.</summary>
    public static string Resolve(TellingValue value, LanguagePack? pack)
    {
        ArgumentNullException.ThrowIfNull(value);
        var words = new StringBuilder();
        foreach (var part in value.Parts)
        {
            words.Append(part.Key is { } key ? Translated(key, pack) ?? part.Text : part.Text);
        }
        return words.ToString();
    }

    // a marked piece's words in the pack's language (null: the pack has none), asked as the card's hooks ask (CardPackWords)
    private static string? Translated(string key, LanguagePack? pack)
    {
        if (key.StartsWith("var:", StringComparison.Ordinal) && key.LastIndexOf(':') is var colon and > 4)
        {
            return CardPackWords.Variable(pack, key[4..colon], key[(colon + 1)..] == "f");
        }
        if (key.StartsWith("money:", StringComparison.Ordinal))
        {
            var coins = key[6..].Split(',');
            return coins.Length == 3 && short.TryParse(coins[0], CultureInfo.InvariantCulture, out var f) && short.TryParse(coins[1], CultureInfo.InvariantCulture, out var g)
                && short.TryParse(coins[2], CultureInfo.InvariantCulture, out var p)
                ? CardPackWords.Money(pack, new Money(f, g, p))
                : null;
        }
        return CardPackWords.Translation(pack, key);
    }
}
