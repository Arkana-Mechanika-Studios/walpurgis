namespace Darklands.Cards;

/// <summary>
/// A mod's option line added to a game card's menu (release 1.3 V8, "attachments"): its words, the text key a translation names
/// them by, the mod card it leads to and its Shift hint. The line is drawn after the card's own option lines, in their colour, and
/// numbered after them (<see cref="CardContext.AttachedFrom"/>); choosing it only moves on to <see cref="Card"/>.
/// </summary>
/// <param name="Text">The line's words in the mod's own language: printable ASCII, as a mod card's text.</param>
/// <param name="Key">The text key of the line (<c>mod:wayside-shrine/attach-cityGate-366</c>) for a translation.</param>
/// <param name="Card">The mod card the line leads to.</param>
/// <param name="Hint">What Shift over the line says ("Success is assured." unless the mod gives its own).</param>
// Not in the original: the 1.3 mods' ways in (docs/MODS.md "Attachments"). No game card file names these lines: the menu adds them.
public sealed record AttachedLine(byte[] Text, string Key, int Card, OptionHint Hint)
{
    /// <summary>The $-words of the line's mod (<see cref="CardContext.ModWord"/> while the line is drawn), or null: it has none.</summary>
    public Func<string, string?>? ModWord { get; init; }

    /// <summary>The line's words with every $-word filled in, its own mod's among them.</summary>
    /// <param name="expand">The filling in, as the card screen does it for the text of the card.</param>
    public T Expand<T>(CardContext c, Func<T> expand)
    {
        ArgumentNullException.ThrowIfNull(c);
        ArgumentNullException.ThrowIfNull(expand);
        var before = c.ModWord;
        c.ModWord = ModWord;
        try
        {
            return expand();
        }
        finally
        {
            c.ModWord = before;
        }
    }
}
