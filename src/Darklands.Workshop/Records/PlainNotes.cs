using System.Globalization;
using System.Text.RegularExpressions;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The game's own check notes about a mod (the lines <c>Walpurgis --check-mod</c> prints) put in plain words for the Check list:
/// the game's wording names the file's keys ("savesAs", "kinds", "attachment #1"), which a newcomer has not met. The check itself
/// is the game's and unchanged; only what the Workshop shows is reworded, and a note it does not know is shown as it came.
/// </summary>
internal static partial class PlainNotes
{
    // "attachment #1: card 366 saves as card 12; a game saved in it and loaded without the mod wakes there, away from the cityGate:
    //   "savesAs": 2 wakes it where the party was" (a line on a menu), and the same for an encounter on the road
    [GeneratedRegex("""^(?:[^:]+: )+card (\d+) saves as card (\d+); a game saved in it and loaded without the mod wakes there, away from the (.+?): "savesAs": (\d+)(?: \(the map\))? wakes it where the party (?:was|stood)$""")]
    private static partial Regex SavesElsewhere();

    // "attachment #1: card 366 names no "savesAs"; a game saved in it cannot be loaded without the mod: "savesAs": 2 wakes it ..."
    [GeneratedRegex("""^(?:[^:]+: )+card (\d+) names no "savesAs"; a game saved in it cannot be loaded without the mod: "savesAs": (\d+)(?: \(the map\))? wakes it where the party (?:was|stood)$""")]
    private static partial Regex SavesNowhere();

    // "\"kinds\" names \"records\" but the mod holds none (record changes (records/))"
    [GeneratedRegex("""^"kinds" names "(\w+)" but the mod holds none \((.+)\)$""")]
    private static partial Regex KindWithoutContent();

    /// <summary>The note <paramref name="note"/> in plain words, or as it is when it is not one the Workshop rewords.</summary>
    public static string Of(string note)
    {
        if (SavesElsewhere().Match(note) is { Success: true } elsewhere)
        {
            var (card, saved, way, advised) = (elsewhere.Groups[1].Value, elsewhere.Groups[2].Value, Spoken(elsewhere.Groups[3].Value), elsewhere.Groups[4].Value);
            return $"Card {card} is reached from the {way} but saves the game as card {saved}: a game saved there and loaded without the mod wakes up "
                + $"away from the {way}. Saving it as card {advised} (the place a player expects) fixes that; Card settings › Saved games sets it.";
        }
        if (SavesNowhere().Match(note) is { Success: true } nowhere)
        {
            return $"Card {nowhere.Groups[1].Value} is reached from a menu but has no place to save the game as: a game saved there cannot be loaded without the mod. "
                + $"Card settings › Saved games can set card {nowhere.Groups[2].Value}.";
        }
        if (KindWithoutContent().Match(note) is { Success: true } none)
        {
            var kind = none.Groups[1].Value;
            return $"The mod's list of what it holds names {(kind == "records" ? "record changes" : kind)}, but it has none yet ({none.Groups[2].Value}). "
                + "Make one, or the game simply has nothing to read there.";
        }
        return note;
    }

    // a menu's name in words: "cityGate" -> "city gate"
    private static string Spoken(string name) =>
        string.Concat(name.Select(c => char.IsUpper(c) ? " " + char.ToLower(c, CultureInfo.InvariantCulture) : c.ToString()));
}
