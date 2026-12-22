namespace Darklands.Core.Rules;

/// <summary>
/// The kinds of shop the game opens, as a mod names them when it sells a new item there (SHOPS-1; design note
/// DESIGN-kinds-shops-saints-2026-12-18.md §1.2): which kind a barter screen is, and the masks each kind opens with in the game's own
/// cards. A shop "deals in" an item when the item's kind bits meet one of its masks: the game's own test, so a mod may sell an item
/// only where the game would sell an item of its kind (KINDS-Q4).
/// </summary>
/// <remarks>
/// <para>
/// Read from every barter the card scripts open: the guild shops by number, shop 1 by its mask, the pawnshop, and the traders without
/// a shop (−1) by the card that opens them. Not offered: the alchemist, herbalist, physician, university and mine shop deal only in
/// ingredients and potions, which no new item is; the gunsmith (4) and jeweller (7) have a quality in every city but no card opens
/// them.
/// </para>
/// <para>Not in the original: the 1.3 mods' new items.</para>
/// </remarks>
public static class ShopKinds
{
    public const string Blacksmith = "blacksmith", Swordsmith = "swordsmith", Armourer = "armourer", Bowyer = "bowyer",
        Artificer = "artificer", Clothmaker = "clothmaker", Merchant = "merchant", ArmsOutfitter = "arms-outfitter",
        ForeignTrader = "foreign-trader", Pawnshop = "pawnshop", Stable = "stable", Castle = "castle", Monastery = "monastery",
        Caravan = "caravan";

    /// <summary>
    /// Each kind of shop, what it is in words, whether it is a shop of a city (so a mod's <c>"cities"</c> restricts it), and the masks
    /// the game opens it with (any one of them on a given day: the crafts quarter's swordsmith deals in hand weapons only).
    /// </summary>
    public static readonly IReadOnlyList<(string Kind, string Words, bool InCity, uint[] Masks)> All =
    [
        (Blacksmith, "the blacksmiths' guild; the village smithy", true, [0x040000FF]),
        (Swordsmith, "the swordsmiths' guild; the crafts quarter", true, [0x040000FF, 0x0F]),
        (Armourer, "the armourers' guild; the crafts quarter", true, [0x040000FF, 0x040000C0]),
        (Bowyer, "the bowyers' guild, by day and at night", true, [0x083C0030, 0x040000FF]),
        (Artificer, "the artificers' guild", true, [0x800E]),
        (Clothmaker, "the clothmakers' guild", true, [0x04000000]),
        (Merchant, "the marketplace and the city's merchants", true, [0x0002C100]),
        (ArmsOutfitter, "the arms outfitter of Soldiers' street", true, [0x040000FF]),
        (ForeignTrader, "the foreign traders, and the marketplace's", true, [0x003F843F, 0x0003843F]),
        (Pawnshop, "the pawnshop", true, [0x2C3EC3FF]),
        (Stable, "the inn's stablemaster; the village stable", true, [0x2000]),
        (Castle, "a castle lord's armoury, for his guests", false, [0x202D]),
        (Monastery, "a monastery's abbot's clerk", false, [0x0400040C, 0x04002D1E]),
        (Caravan, "a merchant caravan on the road", false, [1, 2, 4, 0x40020, 0x08300000, 0x04000000, 0x40, 0x82, 0x10018000, 0x400]),
    ];

    /// <summary>The kinds' words, in the table's order.</summary>
    public static IReadOnlyList<string> Kinds { get; } = [.. All.Select(k => k.Kind)];

    /// <summary>Whether shops of <paramref name="kind"/> deal in an item of kind bits <paramref name="bits"/> (any of its masks meets them).</summary>
    public static bool DealsIn(string kind, uint bits) => All.FirstOrDefault(k => k.Kind == kind).Masks?.Any(m => (bits & m) != 0) == true;

    /// <summary>The kinds of shop that deal in an item of kind bits <paramref name="bits"/>.</summary>
    public static IReadOnlyList<string> Dealing(uint bits) => [.. All.Where(k => k.Masks.Any(m => (bits & m) != 0)).Select(k => k.Kind)];

    /// <summary>
    /// The kind of the shop a barter screen opened: <paramref name="shop"/> the shop number, <paramref name="categories"/> its mask,
    /// <paramref name="card"/> the card that opened it (the traders without a shop). Null: a shop no new item is sold at.
    /// </summary>
    public static string? Of(int shop, long categories, int card) => shop switch
    {
        0 => Blacksmith,
        1 => categories == 0x0002C100 ? Merchant : ArmsOutfitter,
        2 => Swordsmith,
        3 => Armourer,
        5 => Bowyer,
        6 => Artificer,
        8 => Clothmaker,
        Trading.Pawnshop => Pawnshop,
        -1 => card switch
        {
            0x87 => Blacksmith,                 // the village smithy
            0x89 or 0x1D => Stable,             // the village stable; the inn's stablemaster by day
            0x15 or 0xC2 => ForeignTrader,      // the marketplace's foreign traders; the foreign traders
            243 => Castle,
            246 => Monastery,
            260 => Caravan,
            _ => null,
        },
        _ => null,
    };

    /// <summary>Traders in potions and their ingredients only: no new item is sold there, but a city state may close them.</summary>
    public const string Herbalist = "herbalist", Physician = "physician", Alchemist = "alchemist";

    /// <summary>The shops a city state may close (docs/MODS.md "City states"): every kind a city has, with the traders in potions.</summary>
    // Not in the original: the 1.3 mods' city states.
    public static IReadOnlyList<string> Closable { get; } = [.. All.Where(k => k.InCity).Select(k => k.Kind), Herbalist, Physician, Alchemist];

    /// <summary>The closable kind (<see cref="Closable"/>) of the shop a card opens, or null: one no state closes (as <see cref="Of"/>).</summary>
    public static string? ClosableOf(int shop, long categories, int card) => (shop, card) switch
    {
        (9, _) => Physician,
        (-1, 0x15) when categories == 0x400 => Herbalist,
        (-1, 0x59) => Alchemist,
        _ => Of(shop, categories, card) is { } kind && Closable.Contains(kind) ? kind : null,
    };

    /// <summary>Whether shops of <paramref name="kind"/> stand in a city (so a mod's list of cities restricts them).</summary>
    public static bool IsInCity(string kind) => All.FirstOrDefault(k => k.Kind == kind).InCity;
}
