using System.Globalization;
using System.Text.Json;
using Darklands.Core.Battles;

namespace Darklands.Content.Records;

/// <summary>
/// A new weapon's own combat numbers (KINDS-Q2, KINDS-W1; design note DESIGN-kinds-shops-saints-2026-12-18.md §3.3), in the words of the
/// mod's file: <c>"hands": 2, "blowTime": 75, "damage": 13, "penetration": 3, "leastSkill": 19, "leastStrength": 20, "fullStrength": 30</c>,
/// and for a missile weapon <c>"reload"</c>. They are the weapon tables' fields for one item (<see cref="WeaponNumbers"/>), which the
/// battle reads when a member readies the item; the game's own weapons keep the tables of their type.
/// </summary>
/// <param name="Hands">1: one hand, a shield may be carried; 2: two hands, no shield.</param>
/// <param name="BlowTime">How long a blow takes: higher is slower (the dagger 25 … the pike 140; bows 150 to 210; thrown, crossbows and handguns 0).</param>
/// <param name="Damage">The damage of a blow (the game's weapons 5 to 15).</param>
/// <param name="Penetration">How well it pierces armour, against the armour's protection (the game's 1 to 7).</param>
/// <param name="LeastSkill">The skill below which it fights worse (the game's 7 to 30).</param>
/// <param name="LeastStrength">The Strength below which it is too heavy (the game's 10 to 24).</param>
/// <param name="FullStrength">The Strength above which blows hit harder; 99: never (the game's 27 to 35, and 99).</param>
/// <param name="Reload">A missile weapon's reload: the aim starts reload × 4 ticks after reloading starts (the game's 38 to 195); null for a hand weapon.</param>
/// <remarks>Not in the original: the 1.3 mods' new items.</remarks>
public sealed record NewWeapon(int Hands, int BlowTime, int Damage, int Penetration, int LeastSkill, int LeastStrength, int FullStrength, int? Reload = null)
{
    /// <summary>The fields in a mod's file, in the order the Workshop writes them.</summary>
    public const string HandsField = "hands", BlowTimeField = "blowTime", DamageField = "damage", PenetrationField = "penetration",
        LeastSkillField = "leastSkill", LeastStrengthField = "leastStrength", FullStrengthField = "fullStrength", ReloadField = "reload",
        AnimationField = "animation", ProtectionField = "protection";

    /// <summary>A weapon's number fields (reload: missile weapons only).</summary>
    public static readonly IReadOnlyList<string> Fields =
        [HandsField, BlowTimeField, DamageField, PenetrationField, LeastSkillField, LeastStrengthField, FullStrengthField, ReloadField];

    /// <summary>
    /// The range a number may take on a hand weapon (<paramref name="missile"/> false) or a missile weapon, with the reason the bound
    /// keeps (the check says it). <paramref name="leastStrength"/>: the item's, which full strength may not be below.
    /// </summary>
    public static (int Min, int Max, string Why) Range(string field, bool missile, int leastStrength = 1) => field switch
    {
        HandsField => (1, 2, "1 (one hand, a shield may be carried) or 2 (two hands)"),
        // the attack rate divides by (blow time + 15) × 2 plus skill and Agility: 25, the dagger's, keeps it above zero; 0 is the missile
        //   weapons' own value, read in melee only while one is readied
        BlowTimeField => missile ? (0, 255, "from 0 to 255") : (25, 200, "from 25 (the dagger's, the quickest) to 200"),
        // the damage table has 40 levels, which strength and potions add to
        DamageField => (1, 20, "from 1 to 20 (the game's weapons 5 to 15)"),
        PenetrationField => (1, 9, "from 1 to 9 (the game's weapons and creatures)"),
        LeastSkillField => (0, 99, "from 0 to 99"),
        LeastStrengthField => (1, 99, "from 1 to 99"),
        // bit 7 of the byte holds the missile flag
        FullStrengthField => (Math.Clamp(leastStrength, 1, 99), 99, $"from the least strength, {leastStrength.ToString(CultureInfo.InvariantCulture)}, to 99 (99: blows never hit harder)"),
        ReloadField => (1, 255, "from 1 to 255"),
        ProtectionField => (0, 9, "from 0 to 9 (the game's armour 0 to 5: padded 1, chainmail 4, plate 5)"),
        _ => throw new ArgumentException($"no such number: {field}", nameof(field)),
    };

    /// <summary>The numbers as the battle reads them (<see cref="WeaponNumbers"/>): blow time the speed, hands and penetration the class.</summary>
    public WeaponNumbers ToTables() => new((byte)BlowTime, (byte)(Hands << 4 | Penetration), (sbyte)Damage, (sbyte)LeastSkill,
        (sbyte)LeastStrength, (sbyte)FullStrength, (sbyte)(Reload ?? 0));

    /// <summary>
    /// A game weapon's numbers in these words (the Workshop's "Start from", and an older mod's weapon written out): the tables' of its
    /// type; the reload only for a missile weapon.
    /// </summary>
    public static NewWeapon FromTables(WeaponNumbers n, bool missile) =>
        new(n.Hands, n.Speed, n.Damage, n.Penetration, n.MinimumSkill, n.MinimumStrength, n.FullStrength, missile ? (byte)n.Range : null);

    /// <summary>The number of <paramref name="field"/>, or null (reload on a hand weapon).</summary>
    public int? Get(string field) => field switch
    {
        HandsField => Hands,
        BlowTimeField => BlowTime,
        DamageField => Damage,
        PenetrationField => Penetration,
        LeastSkillField => LeastSkill,
        LeastStrengthField => LeastStrength,
        FullStrengthField => FullStrength,
        ReloadField => Reload,
        _ => throw new ArgumentException($"no such number: {field}", nameof(field)),
    };

    /// <summary>A copy with <paramref name="field"/> set to <paramref name="value"/>.</summary>
    public NewWeapon With(string field, int? value) => field switch
    {
        HandsField => this with { Hands = value ?? 0 },
        BlowTimeField => this with { BlowTime = value ?? 0 },
        DamageField => this with { Damage = value ?? 0 },
        PenetrationField => this with { Penetration = value ?? 0 },
        LeastSkillField => this with { LeastSkill = value ?? 0 },
        LeastStrengthField => this with { LeastStrength = value ?? 0 },
        FullStrengthField => this with { FullStrength = value ?? 0 },
        ReloadField => this with { Reload = value },
        _ => throw new ArgumentException($"no such number: {field}", nameof(field)),
    };

    /// <summary>The numbers as the file writes them: <c>"hands": 2, "blowTime": 75, …</c>.</summary>
    public IEnumerable<string> Text() =>
        Fields.Where(f => Get(f) is not null).Select(f => $"\"{f}\": {Get(f)!.Value.ToString(CultureInfo.InvariantCulture)}");

    /// <summary>
    /// Reads the combat numbers of a new item's record (KINDS-Q2, KINDS-W1, KINDS-W3, KINDS-W4): a weapon's numbers and animation, an
    /// armour's protection. <paramref name="kind"/> is the item's; <paramref name="required"/>: the record names its kind, so a weapon
    /// or armour must give every number (an older mod's record with only a stand-in may give none, and fights as its stand-in).
    /// <paramref name="gameItems"/> are the game's items, which an animation names (null: the animation is not compared with them).
    /// </summary>
    internal static (NewWeapon? Weapon, int? Protection, int? Animation) Read(JsonElement record, ItemKind? kind, bool required,
        Formats.World.DarklandList? gameItems, Action<string, string> problem)
    {
        bool Has(string field) => record.TryGetProperty(field, out _);
        var weaponFields = Fields.Append(AnimationField).Where(Has).ToList();
        var isWeapon = kind?.Kind == ItemKinds.Weapon;
        var isArmour = kind?.Kind == ItemKinds.Armour;
        // numbers on a kind that has none (KINDS-W3: shields by size and quality; KINDS-W4: ammunition none, the weapon's decide)
        foreach (var field in weaponFields.Where(_ => !isWeapon))
        {
            problem(field, kind is null ? "goes with a weapon's kind" : $"a {kind.Kind} has no {field}: only a weapon has its own fighting numbers"
                + (kind.Kind is ItemKinds.Shield ? " (a shield blocks by its size and quality)" : kind.Kind is ItemKinds.Ammunition ? " (the weapon that shoots it decides the damage)" : ""));
        }
        if (Has(ProtectionField) && !isArmour)
        {
            problem(ProtectionField, kind is null ? "goes with an armour's kind" : $"a {kind.Kind} has no protection: only armour has");
        }
        if (isArmour)
        {
            var protection = Number(record, ProtectionField, Range(ProtectionField, false), required, problem);
            return (null, protection, null);
        }
        if (!isWeapon || (!required && !Fields.Any(Has)))
        {
            return (null, null, isWeapon ? Animation(record, kind!, gameItems, problem) : null);
        }
        var missile = ItemKinds.IsMissile(kind!);
        int? Read(string field, int leastStrength = 1) => Number(record, field, Range(field, missile, leastStrength), required: true, problem);
        var hands = Read(HandsField);
        var blowTime = Read(BlowTimeField);
        var damage = Read(DamageField);
        var penetration = Read(PenetrationField);
        var leastSkill = Read(LeastSkillField);
        var leastStrength = Read(LeastStrengthField);
        var fullStrength = Read(FullStrengthField, leastStrength ?? 1);
        int? reload = null;
        if (missile)
        {
            reload = Read(ReloadField);
        }
        else if (Has(ReloadField))
        {
            problem(ReloadField, "only a missile weapon reloads: a hand weapon has no reload");
        }
        if (hands == 2 && kind!.Category == "thrown")
        {
            // no game thrown weapon is two-handed: its hands would keep the shield of a member who throws it from counting
            problem(HandsField, "a thrown weapon is held in one hand (no game thrown weapon takes two)");
            hands = null;
        }
        var animation = Animation(record, kind!, gameItems, problem);
        return hands is null || blowTime is null || damage is null || penetration is null || leastSkill is null || leastStrength is null
            || fullStrength is null || (missile && reload is null)
            ? (null, null, animation)
            : (new NewWeapon(hands.Value, blowTime.Value, damage.Value, penetration.Value, leastSkill.Value, leastStrength.Value, fullStrength.Value, reload), null, animation);
    }

    // a whole number in its range, or null with the problem (a missing one only when required)
    private static int? Number(JsonElement record, string field, (int Min, int Max, string Why) range, bool required, Action<string, string> problem)
    {
        if (!record.TryGetProperty(field, out var value))
        {
            if (required)
            {
                problem(field, $"is missing: a new weapon or armour gives all its fighting numbers ({range.Why}); the Workshop's \"Start from\" fills them from a game item");
            }
            return null;
        }
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n) && n >= range.Min && n <= range.Max)
        {
            return n;
        }
        problem(field, $"must be a whole number {range.Why}");
        return null;
    }

    // the game weapon whose animation a new weapon borrows: "item:<n>", a game weapon of the same category (KINDS-W5)
    private static int? Animation(JsonElement record, ItemKind kind, Formats.World.DarklandList? gameItems, Action<string, string> problem)
    {
        if (!record.TryGetProperty(AnimationField, out var value))
        {
            return null;
        }
        if (value.ValueKind == JsonValueKind.String && value.GetString() is { } text && text.StartsWith("item:", StringComparison.Ordinal)
            && int.TryParse(text.AsSpan(5), NumberStyles.None, CultureInfo.InvariantCulture, out var code) && code is >= 0 and < NewItems.FirstCode)
        {
            if (gameItems is null || (code < gameItems.Items.Count && ItemKinds.OfRecord(gameItems.Items[code]) == kind))
            {
                return code;
            }
            problem(AnimationField, $"must be a game weapon of the same category ({kind}), whose battle animation the item borrows");
            return null;
        }
        problem(AnimationField, "must be a game weapon by its id, as \"item:3\"");
        return null;
    }
}
