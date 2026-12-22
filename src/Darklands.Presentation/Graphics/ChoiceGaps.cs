using Darklands.Cards;

namespace Darklands.Presentation.Graphics;

/// <summary>
/// The room between a card's text and its choices, and between one choice and the next, for the choices a mod writes. The game's own card
/// files hold it as paragraph marks (0x14, two pixels each) before the option markers: two before the first choice and one before each
/// other, in most of its cards. A mod.json holds only the words, so the marks are put in as the card is drawn, while the card still fits its window.
/// </summary>
/// <remarks>Not in the original: the 1.3 mods' cards. The game's own cards are drawn from their files' bytes, untouched.</remarks>
public static class ChoiceGaps
{
    /// <summary>
    /// A mod card's text with the game's usual room before its first choice and between its choices. A choice that
    /// <paramref name="states"/> hides takes no room.
    /// </summary>
    public static byte[] Of(byte[] text, IReadOnlyList<OptionState> states) => Put(text, b => b, first: 2, from: 0, states);

    /// <summary>The same for a text laid out by codes (a translation).</summary>
    public static int[] Of(int[] text, IReadOnlyList<OptionState> states) => Put(text, c => c, first: 2, from: 0, states);

    /// <summary>
    /// A game card's text with <paramref name="added"/> mods' lines at its end: they stand apart as the card's own choices do. Null when
    /// those stand close, or there are none: nothing to add.
    /// </summary>
    public static byte[]? Between(byte[] text, int added) => First(text, b => b, added) is { } from ? Put(text, b => b, first: 1, from, []) : null;

    /// <summary>The same for a text laid out by codes.</summary>
    public static int[]? Between(int[] text, int added) => First(text, c => c, added) is { } from ? Put(text, c => c, first: 1, from, []) : null;

    // which choice of the text is the first added one, when the choice before it has a paragraph mark before it; else null
    private static int? First<T>(T[] text, Func<T, int> code, int added)
    {
        var markers = Enumerable.Range(0, text.Length).Where(i => CardTextLayout.IsOptionMarker(code(text[i]))).ToList();
        var from = markers.Count - added;
        return from > 0 && markers[from - 1] > 0 && code(text[markers[from - 1] - 1]) == CardTextLayout.Paragraph ? from : null;
    }

    // paragraph marks before the choices from number `from` on that show: `first` before the first of them, one before each other
    private static T[] Put<T>(T[] text, Func<T, int> code, int first, int from, IReadOnlyList<OptionState> states)
        where T : struct, IConvertible
    {
        var paragraph = (T)Convert.ChangeType(CardTextLayout.Paragraph, typeof(T), System.Globalization.CultureInfo.InvariantCulture);
        var spaced = new List<T>(text.Length + 8);
        var choice = 0;
        var marks = first;
        foreach (var one in text)
        {
            if (CardTextLayout.IsOptionMarker(code(one)) && choice++ is var at && at >= from && (at >= states.Count || states[at] != OptionState.Hidden))
            {
                spaced.AddRange(Enumerable.Repeat(paragraph, marks));
                marks = 1;
            }
            spaced.Add(one);
        }
        return [.. spaced];
    }
}
