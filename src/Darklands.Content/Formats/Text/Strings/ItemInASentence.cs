namespace Darklands.Content.Formats.Text.Strings;

/// <summary>
/// An item's English name in the middle of a sentence: the item lists write it as a title ("Hand Axe"), a sentence wants "a hand axe" or
/// "two hand axes". A translation writes its own words (<c>id:rw.quests.word.item</c> and the three beside it).
/// </summary>
/// <remarks>
/// New code (no original). A name the rules below do not fit stays as the lists write it: the saints' relics ("S.Ita's Needle") and the
/// suits of armour ("V:Scale"), which have no article either.
/// </remarks>
public static class ItemInASentence
{
    // words of the game's names that keep their capital
    private static readonly string[] Proper = ["Arabian", "Longinus"];

    // what the game's names have after "of" and write large only as a title does; anything else there is taken as a name ("Sword of Ulm")
    private static readonly string[] Common = ["Boar", "Credit", "Crown", "Death", "Life", "Light", "War"];

    /// <summary>"a lantern", "an arrow", "love letters".</summary>
    public static string One(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var small = Small(name);
        return IsKept(name) || IsPlural(Head(small).Counted) ? small
            : (char.ToLowerInvariant(small[0]) is 'a' or 'e' or 'i' or 'o' or 'u' ? "an " : "a ") + small;
    }

    /// <summary>"lanterns", "throwing knives", "letters of credit".</summary>
    public static string Many(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var (head, rest) = Head(Small(name));
        return (IsKept(name) || IsPlural(head) ? head : Plural(head)) + rest;
    }

    /// <summary>
    /// The name without its title's capitals: every word small when the name is written as a title, as the game's are; of a name with small
    /// words of its own ("Sword of Ulm", a mod's) only the first.
    /// </summary>
    public static string Small(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (IsKept(name))
        {
            return name;
        }
        var words = name.Split(' ');
        var title = words.All(w => char.IsUpper(w[0]) || w is "of" or "a" or "the" or "with") && !words.Contains("of");
        return string.Join(' ', words.Select((w, k) => (k == 0 || title || Common.Contains(w)) && !Proper.Contains(w) ? char.ToLowerInvariant(w[0]) + w[1..] : w));
    }

    // no words to change: a template's own placeable, an empty name, a relic, a suit of armour
    private static bool IsKept(string name) =>
        name.Split(' ').Any(w => w.Length == 0) || !char.IsLetter(name[0]) || name.Contains(':') || name.Contains("S.", StringComparison.Ordinal);

    // what is counted, and what is said of it: "letter" and " of credit"
    private static (string Counted, string After) Head(string name)
    {
        var at = new[] { " of ", " with " }.Select(w => name.IndexOf(w, StringComparison.Ordinal)).Where(i => i > 0).DefaultIfEmpty(name.Length).Min();
        return (name[..at], name[at..]);
    }

    private static bool IsPlural(string head) =>
        head.EndsWith('s') && !head.EndsWith("ss", StringComparison.Ordinal) && !head.EndsWith("us", StringComparison.Ordinal);

    private static string Plural(string head) =>
        head.EndsWith("knife", StringComparison.Ordinal) ? head[..^2] + "ves"
        : head.EndsWith('y') && head.Length > 1 && !"aeiou".Contains(head[^2]) ? head[..^1] + "ies"
        : head.EndsWith('s') || head.EndsWith('x') || head.EndsWith("ch", StringComparison.Ordinal) || head.EndsWith("sh", StringComparison.Ordinal) ? head + "es"
        : head + "s";
}
