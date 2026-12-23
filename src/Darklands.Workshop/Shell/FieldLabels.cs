using Darklands.Content.Records;
using Darklands.Core.Rules;

namespace Darklands.Workshop.Shell;

/// <summary>
/// The plain words of the records' fields on a record's page (WSUI-4; the review's label table, §4.7): each field's label as a
/// modder reads it, the heading it is grouped under, the tab it is on, and whether it is left out of the main view (shown only under
/// "All fields"). The game's raw names ("Unnamed word 1", "Kind bits", "Attribute: Strength") stay in the record catalogue, which is
/// the modding API (docs/modding/RECORDS.md); these words are the Workshop's own, for its pages only. The help on hover is the
/// catalogue's note, with the field's file name, its range and when a change counts.
/// </summary>
// Not in the original: the Workshop's Records page.
internal static class FieldLabels
{
    /// <summary>The main tab of a record's page, the one most fields are on.</summary>
    public const string MainTab = "main";

    /// <summary>An enemy type's second tab: its weapons, armour, shield and missiles.</summary>
    public const string WeaponsTab = "weapons";

    /// <summary>One field's place on the page: its plain label, its group heading, its tab, and whether the main view leaves it out.</summary>
    /// <param name="Hidden">Left out of the main view (a field the game does not use as far as known): only under "All fields".</param>
    internal sealed record Placed(string Label, string Group, string Tab = MainTab, bool Hidden = false);

    // the group headings of each kind, in the order the page shows them
    private static readonly IReadOnlyDictionary<string, string[]> GroupOrder = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["item"] = ["What it is", "Price and weight", "Its words"],
        ["city"] = ["The city", "Gate on the map", "Shops", "Its words"],
        ["place"] = ["On the map", "Cards", "At the start of a game"],
        ["formula"] = ["The formula", "Ingredients"],
        ["saint"] = ["Feast day", "Who can pray", "The prayer screen", "Its words"],
        ["enemy"] = ["Body", "Weapon skills", "Other skills", "How it fights", "Hand weapons", "Armour and shield", "Missiles"],
        ["enemy-template"] = ["The template", "Body", "Weapon skills", "Other skills"],
    };

    // the weapon skills, apart from the other skills (an enemy's page shows them under their own heading)
    private static readonly HashSet<string> WeaponSkills = new(StringComparer.Ordinal)
    {
        "EdgedWeapons", "ImpactWeapons", "FlailWeapons", "Polearms", "ThrownWeapons", "Bows", "MissileDevices",
    };

    // the labels that differ from the catalogue's, by kind and field (the review's table, §4.7)
    private static readonly IReadOnlyDictionary<(string Kind, string Field), string> Plain = new Dictionary<(string, string), string>
    {
        [("item", "type")] = "Equipment type",
        [("item", "kinds")] = "What it is (kinds)",
        [("item", "tradeBits")] = "Traded",
        [("item", "value")] = "Price (pfennigs)",
        [("item", "rarity")] = "How rare in shops",
        [("item", "quality")] = "Usual quality",
        [("item", "unnamed1")] = "Unknown 1",
        [("item", "unnamed2")] = "Unknown 2",
        [("city", "cityType")] = "City kind",
        [("city", "entryX")] = "Gate in: column",
        [("city", "entryY")] = "Gate in: row",
        [("city", "exitX")] = "Gate out: column",
        [("city", "exitY")] = "Gate out: row",
        [("place", "noticeRange")] = "Seen from (map squares)",
        [("place", "danger")] = "Danger of the area",
        [("place", "arrivalCard")] = "Card on arrival",
        [("place", "encounterCard")] = "Card met nearby",
        [("place", "size")] = "Size",
        [("place", "reputation")] = "Standing at the start",
        [("saint", "minFavor")] = "Divine Favor needed",
        [("saint", "maxFavor")] = "Divine Favor for the best chance",
        [("saint", "minVirtue")] = "Virtue needed",
        [("saint", "baseChance")] = "Chance",
        [("saint", "background")] = "Prayer screen picture",
        [("saint", "use")] = "Prayed for from",
        [("enemy", "template")] = "Fights with the sheet of",
        [("enemy", "armour1")] = "Armour (first piece)",
        [("enemy", "armour2")] = "Armour (second piece)",
        [("enemy", "ammunitionCount")] = "Shots",
        [("enemy", "missileQuality")] = "Missile weapon quality",
        [("enemy", "weaponQuality")] = "Hand weapons' quality",
    };

    /// <summary>Where a field of <paramref name="kind"/> goes on its record's page, and its plain label.</summary>
    public static Placed Of(RecordKind kind, RecordField field)
    {
        var label = Plain.TryGetValue((kind.Word, field.Name), out var plain) ? plain : Unprefixed(field.Label);
        var hidden = field.Effect == FieldEffect.Unknown && field.Name.StartsWith("unnamed", StringComparison.Ordinal);
        return kind.Word switch
        {
            "item" => new Placed(label, field.Effect == FieldEffect.Text ? "Its words" : field.Name is "type" or "kinds" or "tradeBits" ? "What it is" : "Price and weight", Hidden: hidden),
            "city" => new Placed(label, field.Effect == FieldEffect.Text ? "Its words" : field.Name.StartsWith("shop", StringComparison.Ordinal) ? "Shops"
                : field.Name is "entryX" or "entryY" or "exitX" or "exitY" or "docks" ? "Gate on the map" : "The city"),
            "place" => new Placed(label, field.Name is "arrivalCard" or "encounterCard" ? "Cards" : field.Name is "size" or "reputation" or "flags" ? "At the start of a game" : "On the map",
                Hidden: field.Name == "flags"),
            "formula" => new Placed(label, field.Name.StartsWith("ingredient", StringComparison.Ordinal) ? "Ingredients" : "The formula"),
            "saint" => new Placed(label, field.Effect == FieldEffect.Text ? "Its words" : field.Name == "feastDay" ? "Feast day"
                : field.Name is "background" or "use" ? "The prayer screen" : "Who can pray"),
            "enemy" => Enemy(field, label),
            "enemy-template" => new Placed(label, field.Name.StartsWith("attribute", StringComparison.Ordinal) ? "Body"
                : field.Name.StartsWith("skill", StringComparison.Ordinal) ? WeaponSkills.Contains(field.Name[5..]) ? "Weapon skills" : "Other skills" : "The template"),
            _ => new Placed(label, kind.Title),
        };
    }

    // an enemy type: its fighting numbers on the main tab (body, weapon skills, other skills, how it fights), its weapons and
    //   armour on their own tab
    private static Placed Enemy(RecordField field, string label)
    {
        if (field.Name.StartsWith("attribute", StringComparison.Ordinal))
        {
            return new Placed(label, "Body");
        }
        if (field.Name.StartsWith("skill", StringComparison.Ordinal))
        {
            return new Placed(label, WeaponSkills.Contains(field.Name[5..]) ? "Weapon skills" : "Other skills");
        }
        if (field.Name.StartsWith("weapon", StringComparison.Ordinal) && field.Name != "weapons")
        {
            return new Placed(label, "Hand weapons", WeaponsTab);
        }
        if (field.Name.StartsWith("armour", StringComparison.Ordinal) || field.Name.StartsWith("shield", StringComparison.Ordinal))
        {
            return new Placed(label, "Armour and shield", WeaponsTab);
        }
        if (field.Name.StartsWith("missile", StringComparison.Ordinal) || field.Name.StartsWith("ammunition", StringComparison.Ordinal))
        {
            return new Placed(label, "Missiles", WeaponsTab);
        }
        return new Placed(label, "How it fights");
    }

    // "Attribute: Strength" as "Strength", "Skill: Edged weapons" as "Edged weapons", "Shop quality: Blacksmith" as "Blacksmith"; the
    //   two skills the enum names spell awkwardly ("Speak latin", "Read write": rough spot 17 of the 1.3 dry run) in plain English
    //   words
    private static string Unprefixed(string label)
    {
        var colon = label.IndexOf(": ", StringComparison.Ordinal);
        var plain = colon > 0 && label[..colon] is "Attribute" or "Skill" or "Shop quality" ? label[(colon + 2)..] : label;
        return plain switch
        {
            "Speak latin" => "Speak Latin",
            "Read write" => "Read and write",
            _ => plain,
        };
    }

    /// <summary>The kind's groups in the page's order, each with its fields (hidden ones left out), on <paramref name="tab"/>.</summary>
    public static IReadOnlyList<(string Group, IReadOnlyList<RecordField> Fields)> Groups(RecordKind kind, string tab)
    {
        var placed = kind.Fields.Select(f => (Field: f, Place: Of(kind, f))).Where(p => p.Place.Tab == tab && !p.Place.Hidden).ToList();
        var order = GroupOrder.TryGetValue(kind.Word, out var o) ? o : [];
        return [.. placed.GroupBy(p => p.Place.Group)
            .OrderBy(g => Array.IndexOf(order, g.Key) is var at and >= 0 ? at : order.Length)
            .Select(g => (g.Key, (IReadOnlyList<RecordField>)[.. g.Select(p => p.Field)]))];
    }

    /// <summary>The kind has fields on <paramref name="tab"/>.</summary>
    public static bool HasTab(RecordKind kind, string tab) => kind.Fields.Any(f => Of(kind, f).Tab == tab);

    /// <summary>
    /// What an item's quality and rarity mean, said beside their boxes (a game item's and a new item's); empty for every other field.
    /// The numbers are those of the game's own item list, and the chances come from its shop table: a city's size runs from 3 to 8,
    /// and an item of the usual quality is neither rarer nor commoner for it.
    /// </summary>
    public static string ItemHint(string field)
    {
        const int example = 4, smallCity = 3, largestCity = 8;
        static int Chance(int citySize) => Trading.StockChanceOf(citySize - 1, example, UsualQuality);
        return field switch
        {
            "quality" => $"most items have {UsualQuality}, relics and quest items up to 99",
            "rarity" => $"0 is common, 12 a relic; a {example} is on sale {Chance(smallCity)} % of the time in a small city, {Chance(largestCity)} % in the largest",
            _ => "",
        };
    }

    /// <summary>The quality most of the game's own items have.</summary>
    private const int UsualQuality = 25;

    /// <summary>
    /// The help a field's "?" shows on hover: what the game does with it (the catalogue's note), then in a quieter line its file name,
    /// its range and when a change counts.
    /// </summary>
    public static (string Help, string Details) Help(RecordKind kind, RecordField field)
    {
        var help = field.Note.Length > 0 ? char.ToUpperInvariant(field.Note[0]) + field.Note[1..] + "." : Of(kind, field).Label + ".";
        // the two skills the battle's E screen grades (ROUGH-3): said where they are changed
        if (kind.Word is "enemy" or "enemy-template" && field.Name is "skillEdgedWeapons" or "skillBows")
        {
            help += $" The word after the enemy's {(field.Name == "skillBows" ? "missile" : "hand")} weapon on the battle's E screen grades it, one step for every 20 points.";
        }
        var details = $"{field.Name} · {field.Range}" + (When(field.Effect) is { Length: > 0 } when ? " · " + when : "");
        return (help, details);
    }

    /// <summary>
    /// When a change to a field counts, in the words a page says it once (the review: shown only where it is not "at once"): "from the
    /// next battle", "in new games only", "words: a language pack changes them"; empty for at once.
    /// </summary>
    public static string When(FieldEffect effect) => effect switch
    {
        FieldEffect.NextBattle => "from the next battle",
        FieldEffect.NewGamesOnly => "in new games only",
        FieldEffect.SavedCopy => "at once; a saved game's packs keep a copy",
        FieldEffect.Text => "words: a language pack changes them",
        FieldEffect.Unknown => "not known yet: no mod changes it",
        _ => "",
    };
}
