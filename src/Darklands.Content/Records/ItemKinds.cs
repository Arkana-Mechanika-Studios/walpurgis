using System.Globalization;
using Darklands.Content.Formats.World;

namespace Darklands.Content.Records;

/// <summary>
/// What a mod's new item is (STANDIN-1, KINDS-Q5; design note DESIGN-kinds-shops-saints-2026-12-18.md §2.1): one of nine kinds, and
/// for the four fighting kinds its category. The pair fixes the item's type and kind bits (what the game's rules test), and the plain
/// game item a saved game holds in its place.
/// </summary>
/// <param name="Kind">The kind's word: <c>trinket</c>, <c>tool</c>, <c>light</c>, <c>instrument</c>, <c>mount</c>, <c>weapon</c>,
/// <c>ammunition</c>, <c>armour</c> or <c>shield</c>.</param>
/// <param name="Category">The category for a fighting kind, "" for the others: a weapon's skill (<c>edged</c> … <c>handgun</c>), the
/// ammunition's (<c>arrow</c>, <c>quarrel</c>, <c>ball</c>), where an armour is worn and whether it is metal (<c>body</c>,
/// <c>body-metal</c>, <c>limbs</c>, <c>limbs-metal</c>), a shield's size (<c>small</c>, <c>medium</c>, <c>large</c>).</param>
/// <remarks>Not in the original: the 1.3 mods' new items.</remarks>
public sealed record ItemKind(string Kind, string Category = "")
{
    /// <summary>The kind's row of the table: its plain item, its words.</summary>
    public ItemKinds.Row Row => ItemKinds.Find(this) ?? throw new InvalidOperationException($"no such kind: {this}");

    /// <summary>The kind and category as the guide and the Workshop write them: "weapon, edged".</summary>
    public override string ToString() => Category.Length == 0 ? Kind : $"{Kind}, {Category}";
}

/// <summary>
/// The table of kinds and categories (STANDIN-1, KINDS-Q5, KINDS-W2): for each, the plain game item whose record a new item of that kind
/// copies (its type, kind bits, trade byte and the two words only relics use) and which a saved game holds in the new item's place.
/// </summary>
/// <remarks>
/// <para>
/// Why these items: each has exactly its category's type and kind bits, so the item keeps its skill, its slot, its ammunition, metal
/// and size in a saved game loaded without the mod; none is an item the game or its cards test by number
/// (<see cref="NewItems.NumberTested"/>; the hand axe, item 0, is avoided too: the watch's card takes an equipped weapon of number 0
/// for "no weapon"); each is the cheapest of its category, so an item sold without the mod pays little. Two exceptions: metal armour
/// is saved as scale (the cheapest metal armour; brigandine and plate are tested by number), the handgun as the iron handgun.
/// </para>
/// <para>Not in the original: the 1.3 mods' new items.</para>
/// </remarks>
public static class ItemKinds
{
    /// <summary>The kinds' words.</summary>
    public const string Trinket = "trinket", Tool = "tool", Light = "light", Instrument = "instrument", Mount = "mount",
        Weapon = "weapon", Ammunition = "ammunition", Armour = "armour", Shield = "shield";

    /// <summary>
    /// One kind and category: its plain game item, the type and kind bits that item has (asserted against the game's list by the
    /// tests), and its words for the guide and the Workshop.
    /// </summary>
    /// <param name="Kind">The kind and category.</param>
    /// <param name="PlainItem">The game item a saved game holds in the new item's place, whose record the new item copies.</param>
    /// <param name="Type">The plain item's type in the game's list.</param>
    /// <param name="Bits">The plain item's kind bits in the game's list.</param>
    /// <param name="Words">What the kind is, in a few plain words ("an edged weapon, fought with Edged Weapons").</param>
    public sealed record Row(ItemKind Kind, int PlainItem, int Type, uint Bits, string Words);

    /// <summary>The kinds without a category, then the fighting kinds by category, in the order the Workshop lists them.</summary>
    public static readonly IReadOnlyList<Row> All =
    [
        new(new(Trinket), 60, 101, 0x100, "a thing carried, of no use in a battle (saved as an iron spike)"),
        new(new(Tool), 63, 104, 0x200, "a tool (saved as a grappling hook)"),
        new(new(Light), 57, 98, 0x20100, "a light (saved as a torch)"),
        new(new(Instrument), 66, 107, 0x20000300, "a musical instrument (saved as a flute)"),
        new(new(Mount), 71, 108, 0x2000, "a mount the party rides (saved as a mule)"),
        new(new(Weapon, "edged"), 7, 5, 0x1, "an edged weapon, fought with Edged Weapons (saved as a dagger)"),
        new(new(Weapon, "impact"), 14, 14, 0x2, "an impact weapon, fought with Impact Weapons (saved as a mace)"),
        new(new(Weapon, "flail"), 17, 17, 0x8, "a flail, fought with Flails; shields do not stop it (saved as a military flail)"),
        new(new(Weapon, "polearm"), 21, 21, 0x4, "a polearm, fought with Polearms (saved as a short spear)"),
        new(new(Weapon, "thrown"), 24, 24, 0x10, "a thrown weapon, thrown with Thrown Weapons and spent itself (saved as a javelin)"),
        new(new(Weapon, "bow"), 28, 29, 0x20, "a bow, shot with Bows; it shoots arrows (saved as a short bow)"),
        new(new(Weapon, "crossbow"), 30, 31, 0x0800_0000, "a crossbow, shot with Missile Devices; it shoots quarrels (saved as a crossbow)"),
        new(new(Weapon, "handgun"), 31, 32, 0x0800_0000, "a handgun, shot with Missile Devices; it shoots balls (saved as an iron handgun)"),
        new(new(Ammunition, "arrow"), 33, 64, 0x40000, "arrows, which bows shoot (saved as an arrow)"),
        new(new(Ammunition, "quarrel"), 34, 65, 0x100000, "quarrels, which crossbows shoot (saved as a quarrel)"),
        new(new(Ammunition, "ball"), 35, 66, 0x200000, "balls, which handguns shoot (saved as a ball)"),
        new(new(Armour, "body"), 37, 68, 0x0400_0000, "armour worn on the body, not metal (saved as padded body armour)"),
        new(new(Armour, "body-metal"), 41, 72, 0x40, "metal armour worn on the body (saved as scale body armour)"),
        new(new(Armour, "limbs"), 46, 77, 0x0400_0000, "armour worn on the limbs, not metal (saved as padded limb armour)"),
        new(new(Armour, "limbs-metal"), 50, 81, 0x40, "metal armour worn on the limbs (saved as scale limb armour)"),
        new(new(Shield, "small"), 54, 95, 0x80, "a small shield (saved as a small shield)"),
        new(new(Shield, "medium"), 55, 96, 0x80, "a medium shield (saved as a medium shield)"),
        new(new(Shield, "large"), 56, 97, 0x80, "a large shield (saved as a large shield)"),
    ];

    /// <summary>The nine kinds' words, in the table's order.</summary>
    public static readonly IReadOnlyList<string> Kinds = [.. All.Select(r => r.Kind.Kind).Distinct()];

    /// <summary>The categories of kind <paramref name="kind"/> (none for a kind without one).</summary>
    public static IReadOnlyList<string> Categories(string kind) =>
        [.. All.Where(r => r.Kind.Kind == kind && r.Kind.Category.Length > 0).Select(r => r.Kind.Category)];

    /// <summary>The row of a kind and category, or null when there is none.</summary>
    public static Row? Find(ItemKind kind) => All.FirstOrDefault(r => r.Kind == kind);

    /// <summary>The kind whose plain item is game item <paramref name="code"/>, or null.</summary>
    public static Row? OfPlainItem(int code) => All.FirstOrDefault(r => r.PlainItem == code);

    /// <summary>Whether a new item of this kind fights with numbers of its own (weapons and armour: KINDS-Q2, KINDS-W1).</summary>
    public static bool HasNumbers(ItemKind kind) => kind.Kind is Weapon or Armour;

    /// <summary>Whether a weapon category is a missile weapon (thrown, bows, crossbows, handguns): it has a reload time.</summary>
    public static bool IsMissile(ItemKind kind) => kind.Kind == Weapon && kind.Category is "thrown" or "bow" or "crossbow" or "handgun";

    /// <summary>
    /// The kind an older mod's stand-in makes its new item (KINDS-Q1: a record with <c>"standIn"</c> only): read from the stand-in's
    /// type and kind bits as the game's rules read them (the weapon bits, the armour slots and metal bit, the shield types, the
    /// ammunition, mount, instrument, light and tool bits); a thing for any other item. Null for an item no new item may stand in for
    /// (the potions a new potion is based on).
    /// </summary>
    public static ItemKind? OfStandIn(DarklandItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return NewItems.StandInProblem(item.Code) is null ? OfRecord(item) : null;
    }

    /// <summary>A game item's 32 kind bits (record +0x20), which the shops' masks and the game's tests by kind read.</summary>
    public static uint BitsOf(DarklandItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return (uint)(item.Flags[0] | item.Flags[1] << 8 | item.Flags[2] << 16) | (uint)item.Flags[3] << 24;
    }

    /// <summary>
    /// The kind a game item's record is, read from its type and kind bits as <see cref="OfStandIn"/> reads them, for any item (the club
    /// and the relic weapons too: whose animation a new weapon may borrow).
    /// </summary>
    public static ItemKind OfRecord(DarklandItemDefinition item)
    {
        var bits = BitsOf(item);
        return item.Type switch
        {
            _ when (bits & 0x1) != 0 => new(Weapon, "edged"),
            _ when (bits & 0x2) != 0 => new(Weapon, "impact"),
            _ when (bits & 0x8) != 0 => new(Weapon, "flail"),
            _ when (bits & 0x4) != 0 => new(Weapon, "polearm"),
            _ when (bits & 0x10) != 0 => new(Weapon, "thrown"),
            _ when (bits & 0x20) != 0 => new(Weapon, "bow"),
            // the game's handguns are types 32 and 33 (they shoot balls); its crossbows 30 and 31 (quarrels)
            _ when (bits & 0x0800_0000) != 0 => new(Weapon, item.Type is 32 or 33 ? "handgun" : "crossbow"),
            _ when (bits & 0x40000) != 0 => new(Ammunition, "arrow"),
            _ when (bits & 0x100000) != 0 => new(Ammunition, "quarrel"),
            _ when (bits & 0x200000) != 0 => new(Ammunition, "ball"),
            // the character sheet's slots, by type (PackRules.Equip): 0x43..0x4B on the body, 0x4C..0x5E on the limbs, 0x5F..0x61 shields
            >= 0x43 and < 0x4C => new(Armour, (bits & 0x40) != 0 ? "body-metal" : "body"),
            >= 0x4C and < 0x5F => new(Armour, (bits & 0x40) != 0 ? "limbs-metal" : "limbs"),
            0x5F => new(Shield, "small"),
            0x60 => new(Shield, "medium"),
            0x61 => new(Shield, "large"),
            _ when (bits & 0x2000) != 0 => new(Mount),
            _ when (bits & 0x2000_0000) != 0 => new(Instrument),
            _ when (bits & 0x20000) != 0 => new(Light),
            _ when (bits & 0x200) != 0 => new(Tool),
            _ => new(Trinket),
        };
    }

    /// <summary>The kinds' words in a sentence: "trinket, tool, … or shield".</summary>
    public static string KindList => string.Join(", ", Kinds.SkipLast(1)) + " or " + Kinds[^1];

    /// <summary>A kind's categories in a sentence: "edged, impact, … or handgun".</summary>
    public static string CategoryList(string kind) =>
        Categories(kind) is { Count: > 0 } c ? string.Join(", ", c.SkipLast(1)) + " or " + c[^1] : "";

    /// <summary>The plain item's id, <c>item:7</c>.</summary>
    public static string ItemId(int code) => "item:" + code.ToString(CultureInfo.InvariantCulture);
}
