using System.Globalization;
using System.Text;
using System.Text.Json;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Attribute = Darklands.Core.Characters.Attribute;
using Block = Darklands.Core.Rules.SaintHelpBlock;

namespace Darklands.Content.Records;

/// <summary>
/// A new saint's help of its own as records/saints.json writes it (decision SAINTS-1): <c>"help": [ … ]</c>, a list of the game saints'
/// building blocks (<see cref="SaintHelpBlock"/>), each one JSON object, with a condition around any part of it (SAINTS-Q7:
/// <c>{ "if": "woman", "help": [ … ], "else": [ … ] }</c>). Reading checks every block against the limits below (the mod check's
/// refusals); writing gives the same text back; <see cref="Words"/> says what a block does in plain words (the Workshop's list).
/// </summary>
/// <remarks>
/// <para>The limits keep each block within what its boon was written for: the game's own numbers sit inside them (in brackets in
/// docs/modding/SAINT-HELP.md). A range <c>[least, most]</c> needs most above least: the game's random draw (roll-below) counts a
/// range of one as two, so <c>[10, 10]</c> would give 10 or 11.</para>
/// <para>Names of attributes and skills are the game's, as the cards write them (<c>Woodwise</c>, <c>Endurance</c>); the other words are
/// lower case with hyphens, as the mod spec's ids.</para>
/// </remarks>
// Not in the original: the 1.3 mods' new saints with help of their own.
public static class SaintHelpText
{
    /// <summary>The most blocks a saint's help may hold, the blocks inside conditions counted (the game's longest row has 18).</summary>
    public const int MaxBlocks = 24;

    /// <summary>The last game item a saint may give: the potions end at 116 (papers, quest items and relics drive the game's quests).</summary>
    public const int LastGift = 116;

    // the most points of an attribute and of a skill a raise or a fall may give, and the longest a skill's raise lasts (a week)
    private const int MostAttributePoints = 60, MostSkillPoints = 150, MostHours = 168;

    /// <summary>The words a block may raise besides the attributes and skills: the skills of the weapons held, and all seven weapon skills.</summary>
    public const string WeaponSkills = "WeaponSkills", AllWeaponSkills = "AllWeaponSkills";

    /// <summary>The attributes a block may name (Divine Favor is the prayer's, not the help's).</summary>
    public static readonly IReadOnlyList<Attribute> Attributes =
        [Attribute.Endurance, Attribute.Strength, Attribute.Agility, Attribute.Perception, Attribute.Intelligence, Attribute.Charisma];

    /// <summary>The item kinds a block may test (<c>ifCarrying</c>, <c>ifNoneOf</c>), by name, with the kind bits the game's lists set.</summary>
    public static readonly IReadOnlyList<(string Name, uint Bits)> ItemKinds =
    [
        ("edged-weapon", 0x1), ("impact-weapon", 0x2), ("polearm", 0x4), ("flail", 0x8), ("hand-weapon", 0xF),
        ("thrown-weapon", 0x10), ("bow", 0x20), ("crossbow", 0x0800_0000), ("missile-weapon", 0x0800_0030),
        ("metal-armour", 0x40), ("armour", 0x0400_0040), ("shield", 0x80), ("light", 0x2_0000), ("tool", 0x200),
        ("instrument", 0x2000_0000), ("mount", 0x2000),
    ];

    /// <summary>The conditions, by name.</summary>
    public static readonly IReadOnlyList<(string Name, HelpCondition Condition)> Conditions =
        [("woman", HelpCondition.Woman), ("able-woman", HelpCondition.AbleWoman), ("open-country", HelpCondition.OpenCountry)];

    /// <summary>The protections of <c>"protect"</c> that take a value, by name, with their least and most.</summary>
    public static readonly IReadOnlyList<(string Name, ProtectionKind Kind, int Most)> Protections =
        [("missiles", ProtectionKind.Missiles, 3), ("metal-armour", ProtectionKind.MetalArmour, 30), ("animals", ProtectionKind.Animals, 3),
            ("arms-quality", ProtectionKind.ArmsQuality, 30)];

    /// <summary>Every block's key word, in the order the guide lists them.</summary>
    public static readonly IReadOnlyList<string> Keys =
    [
        "raise", "raiseByVirtue", "lower", "halve", "atLeast", "heal", "healBy", "standing", "bankers", "travelBlessing", "sparedFromAmbush",
        "protect", "mendArmour", "give", "alms", "virtueForAll", "lose", "teach", "if", "helpOf",
    ];

    /// <summary>
    /// The least and the most a number of a block may be (the Workshop's form shows them beside its boxes, the guide in its table): field
    /// <paramref name="field"/> of a block of kind <paramref name="key"/>, whose word is <paramref name="what"/> where the limits depend on
    /// it (what <c>"raise"</c> raises, which <c>"protect"</c>). For a range <c>[least, most]</c> both ends lie within them. Null: the
    /// field has no such limits (a name, the standing's pair, whose own rule the check says in words). Reading checks the same limits
    /// (SaintHelpTextLimitsTests holds the two together).
    /// </summary>
    public static (int Least, int Most)? Limit(string key, string field, string? what = null) => (key, field) switch
    {
        ("raise", "hours") => (1, MostHours),
        ("raise", "by") => what is not null && SkillNamed(what) is not null ? (1, MostSkillPoints) : (1, MostAttributePoints),
        ("lower", "by") => (1, MostAttributePoints),
        ("atLeast", "value") => (1, 30),
        ("heal", "percent") => (1, 100),
        ("healBy", "by") => (1, 30),
        ("bankers", "bankers") => (1, 50),
        ("sparedFromAmbush", "sparedFromAmbush") => (24, MostHours),
        ("protect", "prayedFor" or "others") => (1, 99),
        ("protect", "value") => what == "firewall" ? (1, 99) : Protections.FirstOrDefault(p => p.Name == what) is { Name: not null } p ? (1, p.Most) : null,
        ("mendArmour", "mendArmour") => (1, 20),
        ("alms", "alms") => (1, 20),
        ("virtueForAll", "virtueForAll") => (1, 40),
        ("lose", "points") => (1, 5),
        _ => null,
    };

    // ---- reading ----

    /// <summary>
    /// Reads a new saint's <c>"help"</c> list (of mod <paramref name="modId"/>); every problem goes to <paramref name="problem"/> with
    /// where it is (<c>help[2]</c>). Returns the blocks, or null when any is refused. A block teaching a saint of the mod's own is kept
    /// by id: the caller checks that the mod adds it.
    /// </summary>
    public static IReadOnlyList<SaintHelpBlock>? Read(JsonElement value, string modId, Action<string, string> problem)
    {
        ArgumentNullException.ThrowIfNull(problem);
        var refused = false;
        void Problem(string where, string message)
        {
            refused = true;
            problem(where, message);
        }
        if (value.ValueKind != JsonValueKind.Array)
        {
            Problem("help", "must be a list of blocks: \"help\": [ { \"raise\": \"Woodwise\", \"by\": [10, 20] } ]");
            return null;
        }
        var blocks = ReadList(value, "help", modId, nested: false, Problem);
        if (refused)
        {
            return null;
        }
        var count = Count(blocks);
        if (count > MaxBlocks)
        {
            problem("help", $"holds {Text(count)} blocks (those inside conditions counted): a saint's help holds {Text(MaxBlocks)} at most");
            return null;
        }
        return blocks;
    }

    /// <summary>How many blocks <paramref name="help"/> holds, those inside conditions counted (a condition itself is one).</summary>
    public static int Count(IReadOnlyList<SaintHelpBlock> help) =>
        help.Sum(b => b is Block.Condition c ? 1 + Count(c.Help) + Count(c.Else) : 1);

    private static List<SaintHelpBlock> ReadList(JsonElement list, string where, string modId, bool nested, Action<string, string> problem)
    {
        var blocks = new List<SaintHelpBlock>();
        var i = 0;
        foreach (var item in list.EnumerateArray())
        {
            var at = $"{where}[{Text(i++)}]";
            if (ReadBlock(item, at, modId, nested, problem) is { } block)
            {
                blocks.Add(block);
            }
        }
        return blocks;
    }

    // one block; null with the problems said
    private static SaintHelpBlock? ReadBlock(JsonElement item, string at, string modId, bool nested, Action<string, string> problem)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            problem(at, "must be a block: an object such as { \"raise\": \"Woodwise\", \"by\": [10, 20] }");
            return null;
        }
        var key = item.EnumerateObject().Select(p => p.Name).FirstOrDefault(Keys.Contains);
        if (key is null)
        {
            problem(at, "names no block: it starts with one of " + string.Join(", ", Keys));
            return null;
        }
        var reader = new BlockReader(item, at, problem);
        SaintHelpBlock? block = key switch
        {
            "raise" => ReadRaise(reader),
            "raiseByVirtue" => reader.Skill("raiseByVirtue") is { } k ? new Block.RaiseByVirtue(k) : null,
            "lower" => ReadLower(reader),
            "halve" => reader.Attribute("halve") is { } a ? new Block.HalveAttribute(a) : null,
            "atLeast" => reader.Attribute("atLeast") is { } a && reader.Number("value", 1, 30) is { } v ? new Block.AtLeast(a, v) : null,
            "heal" => reader.Wounds("heal") is { } a && reader.Number("percent", 1, 100) is { } p ? new Block.Heal(a, p) : null,
            "healBy" => reader.Wounds("healBy") is { } a && reader.Range("by", 1, 30) is { } r ? new Block.HealBy(a, r.Least, r.Most) : null,
            "standing" => ReadStanding(reader),
            "bankers" => reader.Range("bankers", 1, 50) is { } r ? new Block.BankersFavor(r.Least, r.Most) : null,
            "travelBlessing" => reader.True("travelBlessing") ? new Block.TravelBlessing() : null,
            "sparedFromAmbush" => reader.Number("sparedFromAmbush", 24, MostHours) is { } h ? new Block.SparedFromAmbush(h) : null,
            "protect" => ReadProtection(reader),
            "mendArmour" => reader.Number("mendArmour", 1, 20) is { } n ? new Block.MendArmour(n) : null,
            "give" => ReadGift(reader),
            "alms" => reader.Range("alms", 1, 20) is { } r ? new Block.Alms(r.Least, r.Most) : null,
            "virtueForAll" => reader.Number("virtueForAll", 1, 40) is { } n ? new Block.VirtueForAll(n) : null,
            "lose" => ReadLoss(reader),
            "teach" => reader.Saint("teach", modId) is { } s ? new Block.Teach(s) : null,
            "if" => ReadCondition(reader, modId, nested),
            "helpOf" => reader.GameSaint("helpOf") is { } s ? new Block.HelpOf(s) : null,
            _ => null,
        };
        if (!reader.Refused)
        {
            // (a refused block's fields may not all have been read: its first problem is enough)
            reader.NoOtherFields();
        }
        return reader.Refused ? null : block;
    }

    private static SaintHelpBlock? ReadRaise(BlockReader r)
    {
        var what = r.String("raise");
        if (what is null)
        {
            return null;
        }
        if (what == WeaponSkills)
        {
            // a single number: the same points every time, no draw (St.Michael's); a range: a draw
            if (r.Has("by") && r.Field("by").ValueKind == JsonValueKind.Number)
            {
                return r.Number("by", 1, MostAttributePoints) is { } points ? new Block.RaiseWeaponSkillsBy(points) : null;
            }
            return r.Range("by", 1, MostAttributePoints) is { } w ? new Block.RaiseWeaponSkills(w.Least, w.Most) : null;
        }
        if (what == AllWeaponSkills)
        {
            return r.Range("by", 1, MostAttributePoints) is { } all ? new Block.RaiseAllWeaponSkills(all.Least, all.Most) : null;
        }
        if (AttributeNamed(what) is { } a)
        {
            return r.Range("by", 1, MostAttributePoints) is { } ra ? new Block.RaiseAttribute(a, ra.Least, ra.Most) : null;
        }
        if (SkillNamed(what) is { } k)
        {
            var hours = r.Has("hours") ? r.Number("hours", 1, MostHours) : 24;
            return r.Range("by", 1, MostSkillPoints) is { } rs && hours is { } h ? new Block.RaiseSkill(k, rs.Least, rs.Most, h) : null;
        }
        r.Problem($"\"raise\" names an attribute ({string.Join(", ", Attributes)}), a skill ({string.Join(", ", Enum.GetNames<Skill>())}), "
            + $"\"{WeaponSkills}\" (those of the weapons held) or \"{AllWeaponSkills}\"");
        return null;
    }

    private static SaintHelpBlock? ReadLower(BlockReader r)
    {
        var what = r.String("lower");
        if (what == WeaponSkills)
        {
            return r.Range("by", 1, MostAttributePoints) is { } w ? new Block.LowerWeaponSkills(w.Least, w.Most) : null;
        }
        if (what is not null && AttributeNamed(what) is { } a)
        {
            return r.Range("by", 1, MostAttributePoints) is { } ra ? new Block.LowerAttribute(a, ra.Least, ra.Most) : null;
        }
        if (what is not null)
        {
            r.Problem($"\"lower\" names an attribute ({string.Join(", ", Attributes)}) or \"{WeaponSkills}\"");
        }
        return null;
    }

    // standing: the game's two numbers, then at most one of the place tests
    private static SaintHelpBlock? ReadStanding(BlockReader r)
    {
        var numbers = r.Pair("standing");
        if (numbers is not { } n)
        {
            return null;
        }
        var (a, b) = (n.Least, n.Most);
        if (Math.Sign(a) != Math.Sign(b) || a == 0 || Math.Abs(b) > 99 || Math.Abs(b) < Math.Abs(a) + 2)
        {
            r.Problem("\"standing\": [a, b] is the game's pair: a rise of a to b − 1 (as [10, 20]) or, both below 0, a fall of |a| to |b| − 1 "
                + "(as [-1, -5]); |b| at least |a| + 2, at most 99");
            return null;
        }
        var tests = new[] { "onlyAt", "onlyIn", "ifCarrying", "atLearning" }.Where(r.Has).ToList();
        if (tests.Count > 1)
        {
            r.Problem("\"standing\" takes one of \"onlyAt\", \"onlyIn\", \"ifCarrying\" and \"atLearning\" at most");
            return null;
        }
        return tests.FirstOrDefault() switch
        {
            null => new Block.Standing(a, b),
            "onlyAt" => r.Cities("onlyAt") is { } places ? new Block.Standing(a, b, places) : null,
            "onlyIn" => r.City("onlyIn") is { } place ? new Block.StandingOnlyIn(place, a, b) : null,
            "ifCarrying" => r.Kind("ifCarrying") is { } kinds ? new Block.StandingIfCarrying(kinds, a, b) : null,
            _ => r.True("atLearning") ? new Block.StandingAtLearning(a, b) : null,
        };
    }

    private static SaintHelpBlock? ReadProtection(BlockReader r)
    {
        var what = r.String("protect");
        switch (what)
        {
            case null:
                return null;
            case "fire":
                return r.Number("prayedFor", 1, 99) is { } p && r.Number("others", 1, 99) is { } o ? new Block.FireProtection(p, o) : null;
            case "firewall":
                return r.Number("value", 1, 99) is { } v ? new Block.Firewall(v) : null;
            case "fast-travel":
                return new Block.TravelWeek(ThroughWoods: false);
            case "woods-travel":
                return new Block.TravelWeek(ThroughWoods: true);
        }
        if (Protections.FirstOrDefault(p => p.Name == what) is { Name: not null } protection)
        {
            return r.Number("value", 1, protection.Most) is { } v ? new Block.Protection(protection.Kind, v) : null;
        }
        r.Problem("\"protect\" is one of fire, firewall, " + string.Join(", ", Protections.Select(p => p.Name)) + ", fast-travel, woods-travel");
        return null;
    }

    private static SaintHelpBlock? ReadGift(BlockReader r)
    {
        var item = r.Item("give");
        uint none = 0;
        if (r.Has("ifNoneOf"))
        {
            if (r.Kind("ifNoneOf") is not { } kinds)
            {
                return null;
            }
            none = kinds;
        }
        return item is { } code ? new Block.Give(code, none) : null;
    }

    private static SaintHelpBlock? ReadLoss(BlockReader r)
    {
        var what = r.String("lose");
        var points = r.Number("points", 1, 5);
        if (what is null || points is not { } n)
        {
            return null;
        }
        if (what == nameof(Skill.Virtue))
        {
            return new Block.LoseVirtue(n);
        }
        if (AttributeNamed(what) is { } a)
        {
            return new Block.LoseAttribute(a, n);
        }
        r.Problem($"\"lose\" names an attribute ({string.Join(", ", Attributes)}) or Virtue");
        return null;
    }

    private static SaintHelpBlock? ReadCondition(BlockReader r, string modId, bool nested)
    {
        var what = r.String("if");
        if (nested)
        {
            r.Problem("a condition cannot stand inside another: write the inner one beside it");
            return null;
        }
        if (what is null)
        {
            return null;
        }
        if (Conditions.FirstOrDefault(c => c.Name == what) is not { Name: not null } condition)
        {
            r.Problem("\"if\" is one of " + string.Join(", ", Conditions.Select(c => c.Name)));
            return null;
        }
        if (!r.Has("help") || r.Field("help").ValueKind != JsonValueKind.Array)
        {
            r.Problem("a condition gives its help as a list: { \"if\": \"" + what + "\", \"help\": [ … ], \"else\": [ … ] }");
            return null;
        }
        if (r.Has("else") && r.Field("else").ValueKind != JsonValueKind.Array)
        {
            r.Problem("\"else\" is a list of blocks, as \"help\"");
            return null;
        }
        var help = ReadList(r.Field("help"), r.At + ".help", modId, nested: true, r.ProblemAt);
        var otherwise = r.Has("else") ? ReadList(r.Field("else"), r.At + ".else", modId, nested: true, r.ProblemAt) : [];
        return new Block.Condition(condition.Condition, help, otherwise);
    }

    /// <summary>The attribute named <paramref name="name"/> (the game's name, as the cards write it), or null.</summary>
    public static Attribute? AttributeNamed(string name) => Attributes.Cast<Attribute?>().FirstOrDefault(a => a.ToString() == name);

    /// <summary>The skill named <paramref name="name"/> (the game's name, as the cards write it), or null.</summary>
    public static Skill? SkillNamed(string name) => Enum.GetValues<Skill>().Cast<Skill?>().FirstOrDefault(k => k.ToString() == name);

    /// <summary>The name of the item kinds <paramref name="bits"/> (one of <see cref="ItemKinds"/>), or the bits in hexadecimal.</summary>
    public static string KindName(uint bits) => ItemKinds.FirstOrDefault(k => k.Bits == bits).Name ?? "0x" + bits.ToString("X", CultureInfo.InvariantCulture);

    // ---- one block's fields, read with the problems said ----

    private sealed class BlockReader(JsonElement block, string at, Action<string, string> problem)
    {
        private readonly HashSet<string> _read = [];

        public string At => at;

        public bool Refused { get; private set; }

        public void Problem(string message)
        {
            Refused = true;
            problem(at, message);
        }

        // a problem of a block inside this one's lists (a condition's): it refuses this block too
        public void ProblemAt(string where, string message)
        {
            Refused = true;
            problem(where, message);
        }

        public bool Has(string field) => block.TryGetProperty(field, out _);

        public JsonElement Field(string field)
        {
            _read.Add(field);
            return block.GetProperty(field);
        }

        public void NoOtherFields()
        {
            foreach (var field in block.EnumerateObject().Where(f => !_read.Contains(f.Name)))
            {
                Problem($"this block has no field \"{field.Name}\"");
            }
        }

        private JsonElement? Required(string field)
        {
            if (!Has(field))
            {
                Problem($"needs \"{field}\"");
                return null;
            }
            return Field(field);
        }

        public string? String(string field)
        {
            if (Required(field) is not { } value)
            {
                return null;
            }
            if (value.ValueKind != JsonValueKind.String)
            {
                Problem($"\"{field}\" is a word in quotes");
                return null;
            }
            return value.GetString();
        }

        public bool True(string field)
        {
            if (Required(field) is { ValueKind: JsonValueKind.True })
            {
                return true;
            }
            if (!Refused)
            {
                Problem($"\"{field}\" is written true");
            }
            return false;
        }

        public int? Number(string field, int least, int most)
        {
            if (Required(field) is not { } value)
            {
                return null;
            }
            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n) && n >= least && n <= most)
            {
                return n;
            }
            Problem($"\"{field}\" is a whole number from {Text(least)} to {Text(most)}");
            return null;
        }

        // two whole numbers [a, b], as written
        public (int Least, int Most)? Pair(string field)
        {
            if (Required(field) is not { } value)
            {
                return null;
            }
            if (value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 2 && value[0].TryGetInt32(out var a) && value[1].TryGetInt32(out var b)
                && value[0].ValueKind == JsonValueKind.Number && value[1].ValueKind == JsonValueKind.Number)
            {
                return (a, b);
            }
            Problem($"\"{field}\" is two whole numbers: [least, most]");
            return null;
        }

        // [least, most] with least < most, both within least..most
        public (int Least, int Most)? Range(string field, int lowest, int highest)
        {
            if (Pair(field) is not { } p)
            {
                return null;
            }
            if (p.Least < lowest || p.Most > highest || p.Least >= p.Most)
            {
                Problem($"\"{field}\": [least, most], from {Text(lowest)} to {Text(highest)}, most above least (the game draws a range of one as two)");
                return null;
            }
            return p;
        }

        public Attribute? Attribute(string field)
        {
            var name = String(field);
            if (name is not null && AttributeNamed(name) is { } a)
            {
                return a;
            }
            if (name is not null)
            {
                Problem($"\"{field}\" names an attribute: {string.Join(", ", Attributes)}");
            }
            return null;
        }

        // Strength or Endurance: the two a saint heals
        public Attribute? Wounds(string field)
        {
            var name = String(field);
            if (name is nameof(Core.Characters.Attribute.Strength) or nameof(Core.Characters.Attribute.Endurance))
            {
                return AttributeNamed(name);
            }
            if (name is not null)
            {
                Problem($"\"{field}\" is Strength or Endurance");
            }
            return null;
        }

        public Skill? Skill(string field)
        {
            var name = String(field);
            if (name is not null && SkillNamed(name) is { } k)
            {
                return k;
            }
            if (name is not null)
            {
                Problem($"\"{field}\" names a skill: {string.Join(", ", Enum.GetNames<Skill>())}");
            }
            return null;
        }

        public uint? Kind(string field)
        {
            var name = String(field);
            if (name is not null && ItemKinds.FirstOrDefault(k => k.Name == name) is { Name: not null } kind)
            {
                return kind.Bits;
            }
            if (name is not null)
            {
                Problem($"\"{field}\" names a kind of item: {string.Join(", ", ItemKinds.Select(k => k.Name))}");
            }
            return null;
        }

        public int? City(string field) => Field(field) is var value ? CityOf(field, value) : null;

        public IReadOnlyList<int>? Cities(string field)
        {
            var value = Field(field);
            if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() == 0)
            {
                Problem($"\"{field}\" is a list of cities: [\"city:4\", \"city:5\"]");
                return null;
            }
            var cities = value.EnumerateArray().Select(v => CityOf(field, v)).ToList();
            return cities.All(c => c is not null) ? [.. cities.Select(c => c!.Value)] : null;
        }

        private int? CityOf(string field, JsonElement value)
        {
            if (Numbered(value, "city:") is { } city && city < Core.World.Location.CityCount)
            {
                return city;
            }
            Problem($"\"{field}\" names cities by number, \"city:0\" to \"city:{Text(Core.World.Location.CityCount - 1)}\"");
            return null;
        }

        public int? Item(string field)
        {
            if (Required(field) is { } value && Numbered(value, "item:") is { } item && item <= LastGift)
            {
                return item;
            }
            if (!Refused)
            {
                Problem($"\"{field}\" is one of the game's items a saint may give, \"item:0\" to \"item:{Text(LastGift)}\" (weapons, armour, things, "
                    + "mounts, ingredients, potions; not papers, quest items or relics, which drive the game's quests)");
            }
            return null;
        }

        public int? GameSaint(string field)
        {
            if (Required(field) is { } value && Numbered(value, "saint:") is { } saint && saint < NewSaints.FirstNumber)
            {
                return saint;
            }
            if (!Refused)
            {
                Problem($"\"{field}\" is one of the game's saints, \"saint:0\" to \"saint:{Text(NewSaints.FirstNumber - 1)}\"");
            }
            return null;
        }

        // a game saint ("saint:27") or a new saint of the same mod by its id
        public string? Saint(string field, string modId)
        {
            if (Required(field) is not { } value)
            {
                return null;
            }
            if (Numbered(value, "saint:") is { } saint && saint < NewSaints.FirstNumber)
            {
                return "saint:" + Text(saint);
            }
            if (value.ValueKind == JsonValueKind.String && value.GetString() is { } id && id.StartsWith(modId + ":", StringComparison.Ordinal)
                && NewItems.IsPlainName(id[(modId.Length + 1)..]))
            {
                return id;
            }
            Problem($"\"{field}\" is a game saint, \"saint:0\" to \"saint:{Text(NewSaints.FirstNumber - 1)}\", or a new saint of this mod by its id "
                + $"(\"{modId}:…\")");
            return null;
        }
    }

    // "<prefix><n>" as written, or null
    private static int? Numbered(JsonElement value, string prefix)
    {
        if (value.ValueKind == JsonValueKind.String && value.GetString() is { } text && text.StartsWith(prefix, StringComparison.Ordinal)
            && int.TryParse(text.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var n)
            && text.Length - prefix.Length == Text(n).Length)
        {
            return n;
        }
        return null;
    }

    // ---- writing ----

    /// <summary>The help as records/saints.json writes it: a list, one block a line, indented under the saint's record.</summary>
    public static string Write(IReadOnlyList<SaintHelpBlock> help, string indent = "    ")
    {
        ArgumentNullException.ThrowIfNull(help);
        if (help.Count == 0)
        {
            return "[]";
        }
        var text = new StringBuilder("[");
        for (var i = 0; i < help.Count; i++)
        {
            text.Append(i == 0 ? "\n" : ",\n").Append(indent).Append(Write(help[i], indent));
        }
        return text.Append('\n').Append(indent.Length >= 2 ? indent[..^2] : "").Append(']').ToString();
    }

    /// <summary>One block as records/saints.json writes it.</summary>
    public static string Write(SaintHelpBlock block, string indent = "    ") => block switch
    {
        Block.RaiseAttribute b => $"{{ \"raise\": \"{b.Attribute}\", \"by\": {Range(b.Least, b.Most)} }}",
        Block.RaiseSkill b => $"{{ \"raise\": \"{b.Skill}\", \"by\": {Range(b.Least, b.Most)}"
            + (b.Hours != 24 ? $", \"hours\": {Text(b.Hours)}" : "") + " }",
        Block.RaiseWeaponSkills b => $"{{ \"raise\": \"{WeaponSkills}\", \"by\": {Range(b.Least, b.Most)} }}",
        Block.RaiseWeaponSkillsBy b => $"{{ \"raise\": \"{WeaponSkills}\", \"by\": {Text(b.Points)} }}",
        Block.RaiseAllWeaponSkills b => $"{{ \"raise\": \"{AllWeaponSkills}\", \"by\": {Range(b.Least, b.Most)} }}",
        Block.RaiseByVirtue b => $"{{ \"raiseByVirtue\": \"{b.Skill}\" }}",
        Block.LowerAttribute b => $"{{ \"lower\": \"{b.Attribute}\", \"by\": {Range(b.Least, b.Most)} }}",
        Block.LowerWeaponSkills b => $"{{ \"lower\": \"{WeaponSkills}\", \"by\": {Range(b.Least, b.Most)} }}",
        Block.HalveAttribute b => $"{{ \"halve\": \"{b.Attribute}\" }}",
        Block.AtLeast b => $"{{ \"atLeast\": \"{b.Attribute}\", \"value\": {Text(b.Value)} }}",
        Block.Heal b => $"{{ \"heal\": \"{b.Attribute}\", \"percent\": {Text(b.Percent)} }}",
        Block.HealBy b => $"{{ \"healBy\": \"{b.Attribute}\", \"by\": {Range(b.Least, b.Most)} }}",
        Block.Standing { Places.Count: 0 } b => $"{{ \"standing\": {Range(b.A, b.B)} }}",
        Block.Standing b => $"{{ \"standing\": {Range(b.A, b.B)}, \"onlyAt\": [{string.Join(", ", b.Places.Select(p => $"\"city:{Text(p)}\""))}] }}",
        Block.StandingOnlyIn b => $"{{ \"standing\": {Range(b.A, b.B)}, \"onlyIn\": \"city:{Text(b.Place)}\" }}",
        Block.StandingIfCarrying b => $"{{ \"standing\": {Range(b.A, b.B)}, \"ifCarrying\": \"{KindName(b.Kinds)}\" }}",
        Block.StandingAtLearning b => $"{{ \"standing\": {Range(b.A, b.B)}, \"atLearning\": true }}",
        Block.BankersFavor b => $"{{ \"bankers\": {Range(b.Least, b.Most)} }}",
        Block.TravelBlessing => "{ \"travelBlessing\": true }",
        Block.SparedFromAmbush b => $"{{ \"sparedFromAmbush\": {Text(b.Hours)} }}",
        Block.FireProtection b => $"{{ \"protect\": \"fire\", \"prayedFor\": {Text(b.PrayedFor)}, \"others\": {Text(b.Others)} }}",
        Block.Firewall b => $"{{ \"protect\": \"firewall\", \"value\": {Text(b.Strength)} }}",
        Block.Protection b => $"{{ \"protect\": \"{Protections.First(p => p.Kind == b.Kind).Name}\", \"value\": {Text(b.Value)} }}",
        Block.TravelWeek b => $"{{ \"protect\": \"{(b.ThroughWoods ? "woods-travel" : "fast-travel")}\" }}",
        Block.MendArmour b => $"{{ \"mendArmour\": {Text(b.Points)} }}",
        Block.Give { IfNoneOf: 0 } b => $"{{ \"give\": \"item:{Text(b.Item)}\" }}",
        Block.Give b => $"{{ \"give\": \"item:{Text(b.Item)}\", \"ifNoneOf\": \"{KindName(b.IfNoneOf)}\" }}",
        Block.Alms b => $"{{ \"alms\": {Range(b.Least, b.Most)} }}",
        Block.VirtueForAll b => $"{{ \"virtueForAll\": {Text(b.Level)} }}",
        Block.LoseAttribute b => $"{{ \"lose\": \"{b.Attribute}\", \"points\": {Text(b.Points)} }}",
        Block.LoseVirtue b => $"{{ \"lose\": \"{nameof(Skill.Virtue)}\", \"points\": {Text(b.Points)} }}",
        Block.Teach b => $"{{ \"teach\": \"{b.Saint}\" }}",
        Block.Condition b => $"{{ \"if\": \"{Conditions.First(c => c.Condition == b.If).Name}\", \"help\": {Write(b.Help, indent + "  ")}"
            + (b.Else.Count > 0 ? $", \"else\": {Write(b.Else, indent + "  ")}" : "") + " }",
        Block.HelpOf b => $"{{ \"helpOf\": \"saint:{Text(b.Saint)}\" }}",
        _ => throw new ArgumentException($"no such block: {block}", nameof(block)),
    };

    // ---- a new block ----

    /// <summary>
    /// A block of kind <paramref name="key"/> (one of <see cref="Keys"/>) with typical numbers, as the Workshop's Add puts it in a saint's
    /// help before the modder changes it: each the game's own use of the block where there is one.
    /// </summary>
    public static SaintHelpBlock Example(string key) => key switch
    {
        "raise" => new Block.RaiseSkill(Skill.Woodwise, 10, 20),
        "raiseByVirtue" => new Block.RaiseByVirtue(Skill.Religion),
        "lower" => new Block.LowerAttribute(Attribute.Perception, 5, 9),
        "halve" => new Block.HalveAttribute(Attribute.Perception),
        "atLeast" => new Block.AtLeast(Attribute.Strength, 9),
        "heal" => new Block.Heal(Attribute.Endurance, 30),
        "healBy" => new Block.HealBy(Attribute.Endurance, 4, 9),
        "standing" => new Block.Standing(10, 20),
        "bankers" => new Block.BankersFavor(20, 39),
        "travelBlessing" => new Block.TravelBlessing(),
        "sparedFromAmbush" => new Block.SparedFromAmbush(168),
        "protect" => new Block.FireProtection(90, 50),
        "mendArmour" => new Block.MendArmour(10),
        "give" => new Block.Give(3, 0x1),
        "alms" => new Block.Alms(3, 9),
        "virtueForAll" => new Block.VirtueForAll(20),
        "lose" => new Block.LoseAttribute(Attribute.Strength, 1),
        "teach" => new Block.Teach("saint:27"),
        "if" => new Block.Condition(HelpCondition.Woman, [new Block.RaiseAttribute(Attribute.Charisma, 6, 11)], [new Block.RaiseAttribute(Attribute.Endurance, 4, 8)]),
        "helpOf" => new Block.HelpOf(0),
        _ => throw new ArgumentException($"no such block \"{key}\": {string.Join(", ", Keys)}", nameof(key)),
    };

    /// <summary>
    /// Reads one block as typed (the Workshop's box for a line of the help), for mod <paramref name="modId"/>: the block, or null with
    /// the first problem in <paramref name="problem"/>.
    /// </summary>
    public static SaintHelpBlock? ReadOne(string text, string modId, out string? problem)
    {
        string? first = null;
        try
        {
            using var json = JsonDocument.Parse("[" + text + "]", new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
            var blocks = Read(json.RootElement, modId, (where, message) => first ??= message);
            problem = first ?? (blocks is { Count: 1 } ? null : "type one block: { \"raise\": \"Woodwise\", \"by\": [10, 20] }");
            return problem is null ? blocks![0] : null;
        }
        catch (JsonException e)
        {
            problem = "not JSON: " + e.Message;
            return null;
        }
    }

    // ---- in words ----

    /// <summary>What a block does, in plain words (the Workshop's list of a saint's help; the guide's table says the same).</summary>
    public static string Words(SaintHelpBlock block) => block switch
    {
        Block.RaiseAttribute b => $"{Name(b.Attribute)} raised by {Range(b.Least, b.Most, " to ")} for a day",
        Block.RaiseSkill b => $"{Name(b.Skill)} raised by {Range(b.Least, b.Most, " to ")} for " + (b.Hours == 24 ? "a day" : $"{Text(b.Hours)} hours"),
        Block.RaiseWeaponSkills b => $"the skills of the weapons held raised by {Range(b.Least, b.Most, " to ")} for a day",
        Block.RaiseWeaponSkillsBy b => $"the skills of the weapons held raised by {Text(b.Points)} for a day",
        Block.RaiseAllWeaponSkills b => $"all seven weapon skills raised by {Range(b.Least, b.Most, " to ")} for a day",
        Block.RaiseByVirtue b => $"{Name(b.Skill)} raised by 1 to 4 and a fifth of Virtue for a day",
        Block.LowerAttribute b => $"{Name(b.Attribute)} lowered by {Range(b.Least, b.Most, " to ")} for a day",
        Block.LowerWeaponSkills b => $"the skills of the weapons held lowered by {Range(b.Least, b.Most, " to ")} for a day",
        Block.HalveAttribute b => $"{Name(b.Attribute)} lowered by half its most for a day",
        Block.AtLeast b => $"{Name(b.Attribute)} raised to {Text(b.Value)} if it is below",
        Block.Heal b => $"{Text(b.Percent)} % of the {Name(b.Attribute)} lost healed",
        Block.HealBy b => $"{Name(b.Attribute)} healed by {Range(b.Least, b.Most, " to ")} (Original rules: raised for a day)",
        Block.Standing { Places.Count: 0 } b => $"the standing here {Standing(b.A, b.B)}",
        Block.Standing b => $"the standing {Standing(b.A, b.B)} in {string.Join(", ", b.Places.Select(p => "city " + Text(p)))} (here or the nearest city)",
        Block.StandingOnlyIn b => $"the standing {Standing(b.A, b.B)} while in city {Text(b.Place)}",
        Block.StandingIfCarrying b => $"the standing here {Standing(b.A, b.B)} if the member carries a {KindName(b.Kinds).Replace('-', ' ')}",
        Block.StandingAtLearning b => $"the standing here {Standing(b.A, b.B)} where there is a monastery or a university",
        Block.BankersFavor b => $"the standing with the Fugger and the Medici raised by {Range(b.Least, b.Most, " to ")} each",
        Block.TravelBlessing => "a day's travel blessing for the party",
        Block.SparedFromAmbush b => $"the party spared ambushes here for {Text(b.Hours)} hours",
        Block.FireProtection b => $"fire protection {Text(b.PrayedFor)} for the one prayed for, {Text(b.Others)} for the others, a day (Original rules: the game's charm only)",
        Block.Firewall b => $"a firewall of {Text(b.Strength)} for the party (Original rules: for good; Fixed: a day)",
        Block.Protection { Kind: ProtectionKind.Missiles } b => $"+{Text(b.Value)} armour against missiles for a day (Original rules: on the charm byte, for good)",
        Block.Protection { Kind: ProtectionKind.MetalArmour } b => $"metal armour {Text(b.Value)} better for the party for a day (Original rules: one charm point)",
        Block.Protection { Kind: ProtectionKind.Animals } b => $"+{Text(b.Value)} armour against wolves, boars, bears and spiders for a day (not in the Original rules)",
        Block.Protection b => $"weapons and armour {Text(b.Value)} better in battle for a day (not in the Original rules)",
        Block.TravelWeek { ThroughWoods: true } => "a week of faster travel through woods (not in the Original rules)",
        Block.TravelWeek => "a week of faster travel (not in the Original rules)",
        Block.MendArmour b => $"everyone's armour {Text(b.Points)} better in quality, for good",
        Block.Give { IfNoneOf: 0 } b => $"item {Text(b.Item)} given",
        Block.Give b => $"item {Text(b.Item)} given if the member carries no {KindName(b.IfNoneOf).Replace('-', ' ')}",
        Block.Alms b => $"{Range(b.Least, b.Most, " to ")} groschen to a penniless party",
        Block.VirtueForAll b => $"everyone's Virtue raised to {Text(b.Level)}, for a quarter of the purse",
        Block.LoseAttribute b => $"{Text(b.Points)} {Name(b.Attribute)} lost",
        Block.LoseVirtue b => $"{Text(b.Points)} Virtue lost for good",
        Block.Teach b => $"teaches {b.Saint}",
        Block.Condition b => $"if {Conditions.First(c => c.Condition == b.If).Name.Replace('-', ' ')}: {Text(b.Help.Count)} block(s)"
            + (b.Else.Count > 0 ? $", else {Text(b.Else.Count)}" : ""),
        Block.HelpOf b => $"all the help of game saint {Text(b.Saint)}, as the game has it",
        _ => block.ToString()!,
    };

    // ---- notes for the mod's author (not refusals) ----

    /// <summary>
    /// What the check notes on a new saint's own help (not refusals): an empty help, a saint teaching itself, the protections that give
    /// nothing in the Original rules (so a mod knows its Classic players get nothing from them).
    /// </summary>
    public static IReadOnlyList<string> Notes(IReadOnlyList<SaintHelpBlock> help, string saintId)
    {
        ArgumentNullException.ThrowIfNull(help);
        var notes = new List<string>();
        if (help.Count == 0)
        {
            notes.Add("its help is empty: a prayer that is heard does nothing, as St. Januarius's");
        }
        var all = Flatten(help).ToList();
        if (all.OfType<Block.Teach>().Any(t => t.Saint == saintId))
        {
            notes.Add("it teaches itself: a member who prays to it knows it already");
        }
        if (all.Any(b => b is Block.TravelWeek or Block.Protection { Kind: ProtectionKind.Animals or ProtectionKind.ArmsQuality }))
        {
            notes.Add("some of its protections are the Fixed rules' (animals, arms quality, faster travel): in the Original rules they give nothing");
        }
        if (all.Any(b => b is Block.FireProtection or Block.Firewall or Block.Protection { Kind: ProtectionKind.Missiles or ProtectionKind.MetalArmour }))
        {
            notes.Add("in the Original rules its fire, firewall, missile and metal-armour protections are the 1992 game's charm bits, which never wear off");
        }
        return notes;
    }

    // every block, those inside conditions too
    private static IEnumerable<SaintHelpBlock> Flatten(IReadOnlyList<SaintHelpBlock> help) =>
        help.SelectMany(b => b is Block.Condition c ? Flatten(c.Help).Concat(Flatten(c.Else)).Prepend(b) : [b]);

    /// <summary>The saints the help teaches by id (game saints as <c>saint:n</c>), those inside conditions too.</summary>
    public static IEnumerable<string> Taught(IReadOnlyList<SaintHelpBlock> help) => Flatten(help).OfType<Block.Teach>().Select(t => t.Saint);

    // ---- small words ----

    private static string Text(int n) => n.ToString(CultureInfo.InvariantCulture);

    private static string Range(int least, int most, string between = ", ") =>
        between == ", " ? $"[{Text(least)}, {Text(most)}]" : $"{Text(least)}{between}{Text(most)}";

    private static string Standing(int a, int b) => b > 0 ? $"may rise by {Text(a)} to {Text(b - 1)}" : $"may fall by {Text(-a)} to {Text(-b - 1)}";

    // an attribute's or a skill's name in words: "Speak Latin" for SpeakLatin
    private static string Name<T>(T value) where T : struct, Enum =>
        string.Concat(value.ToString().Select((ch, i) => i > 0 && char.IsUpper(ch) ? " " + ch : ch.ToString()));
}
