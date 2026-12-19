using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Content.Records;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Attribute = Darklands.Core.Characters.Attribute;

namespace Darklands.Workshop.RecordsPage;

/// <summary>A piece of a block's sentence on the form: words, or a field to fill in.</summary>
internal abstract record HelpPiece;

/// <summary>Words of the sentence ("Raise", "by", "for a day").</summary>
internal sealed record HelpWords(string Text) : HelpPiece;

/// <summary>A choice among named values (an attribute, a city, an item): <see cref="HelpOption.Value"/> is the word the file writes.</summary>
internal sealed record HelpChoice(string Field, IReadOnlyList<HelpOption> Options, string Selected) : HelpPiece;

/// <summary>One value of a <see cref="HelpChoice"/>: as the file writes it ("" when the field is left out), and in words.</summary>
internal sealed record HelpOption(string Value, string Words);

/// <summary>A whole number, with its least and most when it has them.</summary>
internal sealed record HelpNumber(string Field, int Value, (int Least, int Most)? Limit) : HelpPiece;

/// <summary>A range "from … to …" (the game draws a number in it), with the least and most of both ends when it has them.</summary>
internal sealed record HelpRange(string Field, int Least, int Most, (int Least, int Most)? Limit) : HelpPiece;

/// <summary>A list of cities by number ("only in these cities").</summary>
internal sealed record HelpCities(string Field, IReadOnlyList<int> Cities) : HelpPiece;

/// <summary>
/// The names the form shows its choices with, read from the player's own game: the game's items, saints and cities, and the mod's own
/// new saints (which a block may teach), by id and name.
/// </summary>
internal sealed record HelpNames(IReadOnlyList<string> Items, IReadOnlyList<string> Saints, IReadOnlyList<string> Cities, IReadOnlyList<(string Id, string Name)> ModSaints);

/// <summary>
/// A block of a new saint's help as a form (decision SAINTS-1; the review's mock-up 04): the block said as a sentence with its numbers
/// and names in boxes ("Raise [Endurance] by [4] to [8] for a day"), never as JSON. The form works on the block as records/saints.json
/// writes it (<see cref="SaintHelpText.Write(SaintHelpBlock, string)"/>): a field changed is put in that object, and the object goes
/// through <see cref="SaintHelpText.ReadOne"/>, the mod check's own reading, so the form takes exactly what the game would take and a
/// refusal is the check's words. The fields whose limits the check knows show them (<see cref="SaintHelpText.Limit"/>).
/// </summary>
/// <remarks>
/// Three fields are the form's own, not the file's (they start with "~"): a standing's way (rises or falls) and its range, which the
/// file writes as the game's pair of numbers, and where a standing counts, which the file writes as one of four fields or none.
/// </remarks>
// Not in the original: the Workshop's Records page.
internal static class SaintHelpForm
{
    /// <summary>The form's own fields of a standing (see the remarks).</summary>
    public const string StandingWay = "~way", StandingRange = "~standing", StandingWhere = "~where";

    // where a standing may count: the file's field for each (none: here, or the nearest city in the open country)
    private static readonly IReadOnlyList<HelpOption> Wheres =
    [
        new("", "here (in the open country: the nearest city)"),
        new("onlyAt", "only in these cities:"),
        new("onlyIn", "only while the party is in"),
        new("ifCarrying", "here, if the member carries"),
        new("atLearning", "here, where there is a monastery or a university"),
    ];

    /// <summary>The kinds of block "Add help" offers, in words, in the guide's order (a condition only in the saint's own list).</summary>
    public static readonly IReadOnlyList<(string Key, string Words)> Kinds =
    [
        ("raise", "Raise an attribute or a skill for a time"),
        ("raiseByVirtue", "Raise a skill by the member's Virtue"),
        ("lower", "Lower an attribute or the weapon skills"),
        ("halve", "Halve an attribute for a day"),
        ("atLeast", "Raise an attribute to at least a value"),
        ("heal", "Heal a share of the wounds"),
        ("healBy", "Heal by a number of points"),
        ("standing", "Standing in a city"),
        ("bankers", "Standing with the bankers"),
        ("travelBlessing", "A day's travel blessing"),
        ("sparedFromAmbush", "Spared from ambush"),
        ("protect", "A protection (fire, missiles, armour, travel)"),
        ("mendArmour", "Mend everyone's armour"),
        ("give", "Give an item"),
        ("alms", "Alms for a penniless party"),
        ("virtueForAll", "Virtue for everyone"),
        ("lose", "A cost: a point lost for good"),
        ("teach", "Teach a saint"),
        ("if", "A condition: if … otherwise …"),
        ("helpOf", "All of a game saint's help"),
    ];

    /// <summary>The conditions in words, as the condition's frame says them ("If [the member prayed for is a woman]").</summary>
    public static readonly IReadOnlyList<(HelpCondition Condition, string Words)> Conditions =
    [
        (HelpCondition.Woman, "the member prayed for is a woman"),
        (HelpCondition.AbleWoman, "an able woman is in the party"),
        (HelpCondition.OpenCountry, "the party is in the open country"),
    ];

    /// <summary>The block as the file writes it, as an object the form changes.</summary>
    public static JsonObject Json(SaintHelpBlock block) => JsonNode.Parse(SaintHelpText.Write(block, ""))!.AsObject();

    /// <summary>The block's kind: the first of its fields that names one (<c>"raise"</c>, <c>"protect"</c> …).</summary>
    public static string KeyOf(JsonObject block) => block.Select(p => p.Key).First(SaintHelpText.Keys.Contains);

    /// <summary>The block back from the form's object through the mod check's reading, or null with the check's words in <paramref name="problem"/>.</summary>
    public static SaintHelpBlock? Read(JsonObject block, string modId, out string? problem) => SaintHelpText.ReadOne(block.ToJsonString(), modId, out problem);

    /// <summary>The sentence of a block: its words and its fields, in the order they read.</summary>
    public static IReadOnlyList<HelpPiece> Pieces(JsonObject block, HelpNames names)
    {
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(names);
        var key = KeyOf(block);
        var what = block[key] is JsonValue v && v.TryGetValue<string>(out var word) ? word : null;
        HelpWords Said(string text) => new(text);
        HelpNumber Number(string field, int fallback = 0) => new(field, block[field] is JsonValue n && n.TryGetValue<int>(out var i) ? i : fallback, SaintHelpText.Limit(key, field, what));
        HelpPiece ByRange(string field) => block[field] is JsonArray a
            ? new HelpRange(field, (int)a[0]!, (int)a[1]!, SaintHelpText.Limit(key, field, what))
            : Number(field);
        HelpChoice Choice(string field, IReadOnlyList<HelpOption> options) =>
            new(field, options, block[field] is JsonValue c && c.TryGetValue<string>(out var s) ? s : options[0].Value);
        return key switch
        {
            "raise" => [Said("Raise"), Choice(key, RaiseTargets), Said("by"), ByRange("by"),
                .. block["by"] is JsonArray ? Array.Empty<HelpPiece>() : [Said("exactly, no draw,")],
                .. what is not null && SaintHelpText.SkillNamed(what) is not null ? [Said("for"), Number("hours", 24), Said("hours")] : new HelpPiece[] { Said("for a day") }],
            "raiseByVirtue" => [Said("Raise"), Choice(key, Skills), Said("by 1 to 4 and a fifth of Virtue, for a day")],
            "lower" => [Said("Lower"), Choice(key, [.. Attributes, new(SaintHelpText.WeaponSkills, "the skills of the weapons held")]), Said("by"), ByRange("by"), Said("for a day")],
            "halve" => [Said("Lower"), Choice(key, Attributes), Said("by half its most, for a day")],
            "atLeast" => [Said("Raise"), Choice(key, Attributes), Said("to at least"), Number("value")],
            "heal" => [Said("Heal"), Number("percent"), Said("% of the"), Choice(key, Wounds), Said("lost")],
            "healBy" => [Said("Heal"), Choice(key, Wounds), Said("by"), ByRange("by"), Said("(Original rules: a day's raise)")],
            "standing" => StandingPieces(block, names),
            "bankers" => [Said("Standing with the Fugger and the Medici raised by"), ByRange(key), Said("each")],
            "travelBlessing" => [Said("A day's travel blessing for the party")],
            "sparedFromAmbush" => [Said("The party spared from ambush here for"), Number(key), Said("hours")],
            "protect" => ProtectionPieces(block, what, Number),
            "mendArmour" => [Said("Everyone's armour better in quality by"), Number(key), Said("for good")],
            "give" => [Said("Give"), Choice(key, [.. names.Items.Take(SaintHelpText.LastGift + 1).Select((n, i) => new HelpOption($"item:{Text(i)}", n.Length > 0 ? n : $"item {Text(i)}"))]),
                Choice("ifNoneOf", [new("", "always"), .. SaintHelpText.ItemKinds.Select(k => new HelpOption(k.Name, "if the member carries no " + KindWords(k.Name)))])],
            "alms" => [Said("Give a party without money"), ByRange(key), Said("groschen")],
            "virtueForAll" => [Said("Raise everyone's Virtue to"), Number(key), Said("for a quarter of the purse")],
            "lose" => [Said("Lose"), Number("points"), Choice(key, [.. Attributes, new(nameof(Skill.Virtue), "Virtue")]), Said("for good")],
            "teach" => [Said("Teach the member"), Choice(key, [.. SaintOptions(names), .. names.ModSaints.Select(s => new HelpOption(s.Id, s.Name + " (this mod)"))])],
            "helpOf" => [Said("All the help of"), Choice(key, SaintOptions(names)), Said("as the game has it")],
            _ => [Said(key)],
        };
    }

    /// <summary>
    /// The block with field <paramref name="field"/> set to <paramref name="value"/> (a number, a [least, most] pair, a word; null takes
    /// the field out), the fields that hang on it put right: a raise of an attribute has no hours, a protection's numbers follow its
    /// kind, a standing's way and range give the game's pair, a range out of the new limits is brought within them. A copy: the block
    /// given is left as it is. The result still goes through <see cref="Read"/>.
    /// </summary>
    public static JsonObject Change(JsonObject block, string field, JsonNode? value)
    {
        ArgumentNullException.ThrowIfNull(block);
        var changed = JsonNode.Parse(block.ToJsonString())!.AsObject();
        var key = KeyOf(changed);
        switch (field)
        {
            case StandingWay or StandingRange:
                var (way, least, most) = StandingNow(changed);
                if (field == StandingWay)
                {
                    way = (string?)value ?? way;
                }
                else if (value is JsonArray range)
                {
                    (least, most) = ((int)range[0]!, (int)range[1]!);
                }
                // the game's pair: a rise of a to b − 1, or both below 0 a fall of |a| to |b| − 1
                changed["standing"] = way == "falls" ? new JsonArray(-least, -(most + 1)) : new JsonArray(least, most + 1);
                break;
            case StandingWhere:
                foreach (var place in Wheres.Select(w => w.Value).Where(w => w.Length > 0))
                {
                    changed.Remove(place);
                }
                switch ((string?)value)
                {
                    case "onlyAt":
                        changed["onlyAt"] = new JsonArray("city:0");
                        break;
                    case "onlyIn":
                        changed["onlyIn"] = "city:0";
                        break;
                    case "ifCarrying":
                        changed["ifCarrying"] = "instrument";
                        break;
                    case "atLearning":
                        changed["atLearning"] = true;
                        break;
                }
                break;
            case "protect":
                changed.Remove("prayedFor");
                changed.Remove("others");
                changed.Remove("value");
                changed["protect"] = value;
                // the numbers of the protection chosen, from a game saint's own use where there is one
                switch ((string?)value)
                {
                    case "fire":
                        changed["prayedFor"] = 90;
                        changed["others"] = 50;
                        break;
                    case "firewall":
                        changed["value"] = 20;
                        break;
                    case "fast-travel" or "woods-travel" or null:
                        break;
                    default:
                        changed["value"] = SaintHelpText.Protections.FirstOrDefault(p => p.Name == (string?)value).Most is var top and > 3 ? top / 3 : 1;
                        break;
                }
                break;
            default:
                if (value is null || value is JsonValue v && v.TryGetValue<string>(out var word) && word.Length == 0 && field != key)
                {
                    changed.Remove(field);
                }
                else
                {
                    changed[field] = value;
                }
                break;
        }
        if (key is "raise" or "lower" && field == key)
        {
            FitTarget(changed, key);
        }
        return changed;
    }

    // a raise or a fall whose word changed: a raise of anything but a skill lasts a day (no hours); its points brought within the new
    //   limits (the skills of the weapons held may take one exact number, the others a range)
    private static void FitTarget(JsonObject block, string key)
    {
        var what = (string?)block[key];
        if (key == "raise" && (what is null || SaintHelpText.SkillNamed(what) is null))
        {
            block.Remove("hours");
        }
        var (lowest, highest) = SaintHelpText.Limit(key, "by", what) ?? (1, 60);
        if (block["by"] is JsonValue one && one.TryGetValue<int>(out var n))
        {
            if (key == "raise" && what == SaintHelpText.WeaponSkills)
            {
                block["by"] = Math.Clamp(n, lowest, highest);
                return;
            }
            block["by"] = new JsonArray(n, n + 1);
        }
        if (block["by"] is JsonArray range)
        {
            var least = Math.Clamp((int)range[0]!, lowest, highest - 1);
            var most = Math.Clamp((int)range[1]!, least + 1, highest);
            block["by"] = new JsonArray(least, most);
        }
    }

    // a standing's pieces: rises or falls, by how much, and where it counts
    private static IReadOnlyList<HelpPiece> StandingPieces(JsonObject block, HelpNames names)
    {
        var (way, least, most) = StandingNow(block);
        var where = Wheres.Skip(1).FirstOrDefault(w => block.ContainsKey(w.Value))?.Value ?? "";
        var pieces = new List<HelpPiece>
        {
            new HelpWords("Standing"),
            new HelpChoice(StandingWay, [new("rises", "rises"), new("falls", "falls")], way),
            new HelpWords("by"),
            new HelpRange(StandingRange, least, most, (1, 98)),
            new HelpChoice(StandingWhere, Wheres, where),
        };
        var cities = names.Cities.Select((n, i) => new HelpOption($"city:{Text(i)}", n.Length > 0 ? n : $"city {Text(i)}")).ToList();
        switch (where)
        {
            case "onlyAt":
                pieces.Add(new HelpCities("onlyAt", [.. ((JsonArray)block["onlyAt"]!).Select(c => int.Parse(((string)c!)[5..], CultureInfo.InvariantCulture))]));
                break;
            case "onlyIn":
                pieces.Add(new HelpChoice("onlyIn", cities, (string)block["onlyIn"]!));
                break;
            case "ifCarrying":
                pieces.Add(new HelpChoice("ifCarrying", [.. SaintHelpText.ItemKinds.Select(k => new HelpOption(k.Name, KindWords(k.Name)))], (string)block["ifCarrying"]!));
                break;
        }
        return pieces;
    }

    // a standing's way and range as the form shows them, from the game's pair
    private static (string Way, int Least, int Most) StandingNow(JsonObject block)
    {
        var pair = (JsonArray)block["standing"]!;
        var (a, b) = ((int)pair[0]!, (int)pair[1]!);
        return (b > 0 ? "rises" : "falls", Math.Abs(a), Math.Abs(b) - 1);
    }

    // a protection's pieces: its kind, then the numbers that kind takes
    private static IReadOnlyList<HelpPiece> ProtectionPieces(JsonObject block, string? kind, Func<string, int, HelpNumber> number)
    {
        var kinds = new HelpChoice("protect",
        [
            new("fire", "fire"), new("firewall", "a firewall"), new("missiles", "armour against missiles"), new("metal-armour", "better metal armour"),
            new("animals", "armour against wild beasts"), new("arms-quality", "better weapons and armour"),
            new("fast-travel", "faster travel"), new("woods-travel", "faster travel through woods"),
        ], kind ?? "fire");
        return kind switch
        {
            "fire" => [new HelpWords("Protection:"), kinds, new HelpWords("for the one prayed for"), number("prayedFor", 0), new HelpWords("for the others"),
                number("others", 0), new HelpWords("for a day")],
            "firewall" => [new HelpWords("Protection:"), kinds, new HelpWords("of"), number("value", 0), new HelpWords("for the party")],
            "fast-travel" or "woods-travel" => [new HelpWords("Protection:"), kinds, new HelpWords("for a week")],
            _ => [new HelpWords("Protection:"), kinds, new HelpWords("of"), number("value", 0), new HelpWords("for a day")],
        };
    }

    // what "raise" may raise: the attributes, the skills, the skills of the weapons held, all seven weapon skills
    private static readonly IReadOnlyList<HelpOption> RaiseTargets =
    [
        .. Attributes, .. Skills,
        new(SaintHelpText.WeaponSkills, "the skills of the weapons held"), new(SaintHelpText.AllWeaponSkills, "all seven weapon skills"),
    ];

    private static IReadOnlyList<HelpOption> Attributes => [.. SaintHelpText.Attributes.Select(a => new HelpOption(a.ToString(), Spaced(a.ToString())))];

    private static IReadOnlyList<HelpOption> Skills => [.. Enum.GetValues<Skill>().Select(k => new HelpOption(k.ToString(), Spaced(k.ToString())))];

    private static IReadOnlyList<HelpOption> Wounds => [new(nameof(Attribute.Strength), "Strength"), new(nameof(Attribute.Endurance), "Endurance")];

    private static IReadOnlyList<HelpOption> SaintOptions(HelpNames names) =>
        [.. names.Saints.Take(NewSaints.FirstNumber).Select((n, i) => new HelpOption($"saint:{Text(i)}", n.Length > 0 ? n : $"saint {Text(i)}"))];

    /// <summary>A kind of item in words: "an edged weapon" for <c>edged-weapon</c>.</summary>
    public static string KindWords(string kind)
    {
        var words = kind.Replace('-', ' ');
        return (words[0] is 'a' or 'e' or 'i' or 'o' or 'u' ? "an " : "a ") + words;
    }

    /// <summary>An attribute's or a skill's name in words: "Speak Latin" for <c>SpeakLatin</c>.</summary>
    public static string Spaced(string name) =>
        string.Concat(name.Select((ch, i) => i > 0 && char.IsUpper(ch) ? " " + ch : ch.ToString()));

    private static string Text(int n) => n.ToString(CultureInfo.InvariantCulture);
}
