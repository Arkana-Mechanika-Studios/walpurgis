namespace Darklands.Presentation;

/// <summary>
/// A card block's words in the language being played: a translation pack's text of the block (<c>msg:$CARD#n</c>; a mod card's own
/// keys), as block bytes or, when it needs the Unicode path, as codes; null to keep the original's. The card screen draws with it, and
/// the quest journal reads the same words with it (the telling the party read, and a telling drawn again in another language).
/// </summary>
// Not in the original: the 1.1 translation packs (docs/LOCALISATION.md) and the 1.3 mods' own texts (docs/MODS.md "Translating a mod").
public sealed class CardBlockText(GameUi ui, bool report = true)
{
    private readonly HashSet<string> _reported = new(StringComparer.Ordinal);

    /// <summary>
    /// A translation pack's text of block <paramref name="block"/> of <paramref name="messages"/> (key <c>msg:$CARD#n</c>, written in
    /// <see cref="Content.Formats.Text.CardTextForm"/>), as block bytes, or as codes in <paramref name="codes"/> when it needs the
    /// Unicode path (a letter the game's bytes cannot hold, or the pack's own font for the card window); null to keep the original's:
    /// no pack, no such text, or one that does not keep the original's option lines, passages, $Names and code bytes
    /// (CardTextForm.Check; reported once when this reader reports).
    /// </summary>
    public byte[]? Translated(Content.MessageFile? messages, string card, int block, byte[] original, out int[]? codes)
    {
        codes = null;
        if (ui.Language is not { } pack)
        {
            return null;
        }
        string key;
        string translation;
        if (messages?.Name == card && messages.TextKeys is { } modKeys)
        {
            // a mod's card: its page's and option lines' own keys (ModTranslations)
            if (block >= modKeys.Count || ModBlock(pack, modKeys[block], original) is not { } modText)
            {
                return null;
            }
            key = modKeys[block][0];
            translation = modText;
        }
        else
        {
            key = System.FormattableString.Invariant($"msg:{card}#{block}");
            if (!pack.Localizer.IsTranslated(key))
            {
                return null;
            }
            translation = pack.Localizer.Get(key);
        }
        var problem = Content.Formats.Text.CardTextForm.Check(translation, original, pack.Variables);
        if (problem is null && (ui.CardText.PackFont is not null || !Darklands.Core.TextCodes.FitsBytes(translation)))
        {
            codes = Content.Formats.Text.CardTextForm.ToCodes(translation, out problem);
            return null;
        }
        var bytes = problem is null ? Content.Formats.Text.CardTextForm.ToBytes(translation, out problem) : null;
        if (bytes is null && report && _reported.Add(key))
        {
            ui.LanguageReport?.Invoke(messages?.TextKeys is null ? $"language pack: {key}: {problem}; the original text is shown"
                : $"mod text: {key}: {problem}; the mod's own text is shown");
        }
        return bytes;
    }

    /// <summary>
    /// Puts a city state's words (<see cref="Core.World.CityMenu.Opening"/>, or their translation) in the place of the words before a
    /// block's first option line. The option lines stay the game's, in the language they are shown in.
    /// </summary>
    /// <param name="menu">What the state changes on the menu.</param>
    /// <param name="original">The block's own bytes.</param>
    /// <param name="translated">The translation's bytes, or null; then the block to draw, unless <paramref name="codes"/> is.</param>
    /// <param name="codes">The translation's codes, or null; then the block to draw in codes when its letters need them.</param>
    public void WithOpening(Core.World.CityMenu menu, byte[] original, ref byte[]? translated, ref int[]? codes)
    {
        ArgumentNullException.ThrowIfNull(menu);
        ArgumentNullException.ThrowIfNull(original);
        var ownWords = ui.Language is { } pack ? ui.ModTexts.Get(pack, menu.OpeningKey)?.Trim() : null;
        var bytes = translated ?? original;
        // each byte is one code, so the opening ends at the same place in either
        var block = codes ?? Darklands.Core.TextCodes.OfBytes(bytes);
        var end = OpeningEnd(block);
        if (codes is null && ownWords is null)
        {
            translated = [.. menu.Opening!, .. bytes[end..]];
            return;
        }
        int[] opening = ownWords is not null ? Darklands.Core.TextCodes.OfText(ownWords) : Darklands.Core.TextCodes.OfBytes(menu.Opening!);
        codes = [.. opening, .. block[end..]];
    }

    /// <summary>
    /// Where the words before a block's option lines end: at the first option marker, or before the line and paragraph breaks that lead to
    /// it (they stay, so the lines keep their places). The whole block when it has no option line.
    /// </summary>
    public static int OpeningEnd(ReadOnlySpan<int> block)
    {
        for (var i = 0; i < block.Length; i++)
        {
            if (Graphics.CardTextLayout.IsOptionMarker(block[i]))
            {
                while (i > 0 && block[i - 1] is > 0 and < ' ')
                {
                    i--;
                }
                return i;
            }
        }
        return block.Length;
    }

    /// <summary>
    /// The block's words as codes in the language being played (the translation's, else the original's bytes), before its $-words are
    /// filled in.
    /// </summary>
    public int[] Codes(Content.MessageFile messages, int block)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var original = messages.Blocks[block].Text;
        var translated = Translated(messages, messages.Name, block, original, out var codes);
        return codes ?? Darklands.Core.TextCodes.OfBytes(translated ?? original);
    }

    /// <summary>
    /// A mod card's block in the pack's language, in the written form of a card text: the page's translation, then each option line's
    /// (a line not translated keeps the mod's own words), put together as the mod's block is (CardTextForm.Check then holds it to the
    /// same option lines and $Names). Null when the page's text is not translated: the whole block stays the mod's.
    /// </summary>
    private string? ModBlock(Darklands.Localization.LanguagePack pack, IReadOnlyList<string> keys, byte[] original)
    {
        if (ui.ModTexts.Get(pack, keys[0]) is not { } page)
        {
            return null;
        }
        // the mod's own option lines, as ModFolder joins them: a line break, the option marker, the line
        var lines = SplitOptionLines(original);
        var written = new System.Text.StringBuilder(page.Trim());
        for (var i = 1; i < keys.Count && i < lines.Count; i++)
        {
            written.Append(OptionJoint).Append(ui.ModTexts.Get(pack, keys[i])?.Trim() ?? Content.Formats.Text.CardTextForm.ToWritten(lines[i]));
        }
        return written.ToString();
    }

    /// <summary>The written form of what joins a mod's option line to the text before it (a line break, then the option marker 0x15).</summary>
    private static readonly string OptionJoint = Content.Formats.Text.CardTextForm.ToWritten([0x0A, 0x15]);

    /// <summary>A mod block's parts: the page's text, then each option line (split at each line break followed by the marker 0x15).</summary>
    private static List<byte[]> SplitOptionLines(byte[] block)
    {
        var parts = new List<byte[]>();
        var start = 0;
        for (var i = 0; i + 1 < block.Length; i++)
        {
            if (block[i] == 0x0A && block[i + 1] == 0x15)
            {
                parts.Add(block[start..i]);
                start = i + 2;
                i++;
            }
        }
        parts.Add(block[start..]);
        return parts;
    }
}
