using System.Globalization;
using System.Text;
using Darklands.Core.Characters.Creation;

namespace Darklands.Core.Characters;

/// <summary>
/// The Latin stand-in of a name the player typed with letters the game's records cannot hold (a Cyrillic name typed with a translation
/// pack, GitHub issue 20). The record (and so the 1992 save) holds the stand-in; the name as typed is kept beside the save, in its
/// companion file, and shown while the record still holds its stand-in (<see cref="Character.TypedName"/>).
/// <para>
/// The stand-in is a readable transliteration, not the game's <c>?</c> for a letter it cannot show: "Иван Петров" is saved as
/// "Ivan Petrov", so the 1992 game, an older Walpurgis and a game played without the pack show a name the player can read and tell apart
/// from the others. Each letter the game's bytes hold (ASCII and the seven German letters, <see cref="GameTextCodec"/>) stays as it is; a
/// Cyrillic letter becomes its Latin spelling (<see cref="Cyrillic"/>, a simple English-style scheme: ж zh, х kh, ц ts, ч ch, ш sh,
/// щ shch, ю yu, я ya; the hard and soft signs are left out); a Latin letter with an accent the game lacks loses the accent (é e, ł l);
/// anything else becomes the game's <c>?</c>. The stand-in is cut to the length the original's own name box allows (23 letters, 9 for
/// the short name), so it fits the record's field (25 and 11 bytes with the ending zero) as a name typed in the 1992 game does.
/// </para>
/// </summary>
// Not in the original: the 1.3 translations' typed names (design note DESIGN-unicode-names-2026-12-21).
public static class TypedNames
{
    /// <summary>The Latin spelling of each Cyrillic letter (lower case; a capital's spelling is this with its first letter a capital).</summary>
    // Russian, then the letters of Ukrainian, Belarusian, Serbian and Macedonian; ъ and ь (the hard and soft signs) are left out.
    private static readonly Dictionary<char, string> Cyrillic = new()
    {
        ['а'] = "a", ['б'] = "b", ['в'] = "v", ['г'] = "g", ['д'] = "d", ['е'] = "e", ['ё'] = "yo", ['ж'] = "zh", ['з'] = "z",
        ['и'] = "i", ['й'] = "y", ['к'] = "k", ['л'] = "l", ['м'] = "m", ['н'] = "n", ['о'] = "o", ['п'] = "p", ['р'] = "r",
        ['с'] = "s", ['т'] = "t", ['у'] = "u", ['ф'] = "f", ['х'] = "kh", ['ц'] = "ts", ['ч'] = "ch", ['ш'] = "sh", ['щ'] = "shch",
        ['ъ'] = "", ['ы'] = "y", ['ь'] = "", ['э'] = "e", ['ю'] = "yu", ['я'] = "ya",
        ['і'] = "i", ['ї'] = "yi", ['є'] = "ye", ['ґ'] = "g", ['ў'] = "u",
        ['ђ'] = "dj", ['ј'] = "j", ['љ'] = "lj", ['њ'] = "nj", ['ћ'] = "c", ['џ'] = "dz", ['ѓ'] = "gj", ['ќ'] = "kj", ['ѕ'] = "dz",
    };

    /// <summary>The longest stand-in of a full name: the letters the original's name box takes (CharacterCreation.MaxNameLength).</summary>
    public const int NameLength = CharacterCreation.MaxNameLength;

    /// <summary>The longest stand-in of a short name (CharacterCreation.MaxNicknameLength).</summary>
    public const int ShortNameLength = CharacterCreation.MaxNicknameLength;

    /// <summary>The stand-in of a typed full name (<paramref name="shortName"/>: of a short name), cut to its field.</summary>
    public static string StandIn(string typed, bool shortName) => StandIn(typed, shortName ? ShortNameLength : NameLength);

    /// <summary>The stand-in of <paramref name="typed"/>, at most <paramref name="maxLength"/> letters.</summary>
    public static string StandIn(string typed, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(typed);
        var latin = new StringBuilder(typed.Length);
        foreach (var c in typed)
        {
            latin.Append(Letter(c));
        }
        var cut = latin.Length > maxLength ? latin.ToString(0, maxLength) : latin.ToString();
        // as the record reads it back (the font's lost ASCII characters [ \ ] _ { | read as the German letters on their bytes)
        return GameTextCodec.Decode(GameTextCodec.Encode(cut));
    }

    /// <summary>Whether <paramref name="stored"/> (a record's name) is still the one the player typed: the typed name or its stand-in.</summary>
    public static bool StillTyped(string typed, string stored, bool shortName) =>
        stored == typed || stored == StandIn(typed, shortName);

    /// <summary>Whether <paramref name="typed"/> has a letter outside the ASCII the game's name box takes (' '..'~').</summary>
    public static bool NeedsStandIn(string typed) => typed.Any(c => c is < ' ' or > '~');

    /// <summary>
    /// Keeps the names the player typed for a new character beside its record (<see cref="Character.TypedName"/>,
    /// <see cref="Character.TypedShortName"/>), each only while the record still holds it or its stand-in (a random name drawn
    /// since replaces it); null typed names keep nothing.
    /// </summary>
    public static void Keep(Character made, string? typedName, string? typedShortName)
    {
        ArgumentNullException.ThrowIfNull(made);
        made.TypedName = typedName is { } name && StillTyped(name, made.Name, shortName: false) ? name : null;
        made.TypedShortName = typedShortName is { } nickname && StillTyped(nickname, made.ShortName, shortName: true) ? nickname : null;
    }

    // one letter's Latin spelling
    private static string Letter(char c)
    {
        // a letter the game's bytes hold (ASCII's printable characters and the seven German letters) stays itself
        if (c is >= ' ' and <= '~' || "äöüÄÖÜß".Contains(c, StringComparison.Ordinal))
        {
            return c.ToString();
        }
        var lower = char.ToLowerInvariant(c);
        if (Cyrillic.TryGetValue(lower, out var spelled))
        {
            return lower == c || spelled.Length == 0 ? spelled : char.ToUpperInvariant(spelled[0]) + spelled[1..];
        }
        // a Latin letter with an accent: its base letter (é e, ñ n); ł and đ have none in Unicode's decomposition
        var special = lower switch { 'ł' => "l", 'đ' => "d", 'ø' => "o", 'æ' => "ae", 'œ' => "oe", _ => null };
        if (special is not null)
        {
            return lower == c ? special : char.ToUpperInvariant(special[0]) + special[1..];
        }
        var decomposed = c.ToString().Normalize(NormalizationForm.FormD);
        if (decomposed.Length > 0 && decomposed[0] is >= 'A' and <= 'Z' or >= 'a' and <= 'z'
            && decomposed.Skip(1).All(m => CharUnicodeInfo.GetUnicodeCategory(m) == UnicodeCategory.NonSpacingMark))
        {
            return decomposed[0].ToString();
        }
        return ((char)GameTextCodec.Unshowable).ToString();
    }
}
