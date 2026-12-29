using System.Text;
using Darklands.Core.Items;

namespace Darklands.Core.Rules;

/// <summary>
/// The played mods' new items a shop offers (SHOPS-1, SHOPS-2; design note DESIGN-kinds-shops-saints-2026-12-18.md §4.2), listed
/// after the game's own stock. Never a draw of the game's generator: whether an item "by chance" is in stock is a fixed answer of the
/// party's seed, the place, the shop's kind and the item's id, as the game's own stock is fixed by the party's seed and the place, so
/// the game's own stock, its listed prices and every later draw stay as without the mod.
/// </summary>
/// <remarks>
/// <para>
/// The answer needs nothing saved: a mod added to a running game stocks its items from the next shop visited as if it had always been
/// there; removed, its items stop appearing. The load order does not matter (the item is hashed by its id, not its number).
/// </para>
/// <para>Not in the original: the 1.3 mods' new items.</para>
/// </remarks>
public static class ModStock
{
    /// <summary>
    /// The new items shop <paramref name="shop"/> offers here, in item-number order: those whose offer names the shop's kind, that the
    /// shop deals in today (its mask against the item's kind bits, and not "not traded", the game's own test), in one of the offer's
    /// cities when the shop is a city's, and in stock: always, or by the game's chance for the city's size and the item's rarity.
    /// Empty (and nothing read) when no played mod sells an item.
    /// </summary>
    public static IReadOnlyList<int> For(GameState s, Shop shop)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(shop);
        var items = s.Data.ItemDefinitions;
        if (items.Count <= Characters.EquippedItem.FirstNewItem || ShopKinds.Of(shop.Number, shop.Categories, s.CurrentCard) is not { } kind)
        {
            return [];
        }
        var codes = new List<int>();
        for (var code = Characters.EquippedItem.FirstNewItem; code < items.Count; code++)
        {
            var d = items[code];
            if (d.NewItem?.Shops is not { } offer || !offer.At.Contains(kind) || (d.Flags & (uint)shop.Categories) == 0 || d.CannotBeTraded)
            {
                continue;
            }
            // the cities of an offer are the game's own, by number: on a mod's map that number is another town
            if (s.InCity && ShopKinds.IsInCity(kind) && offer.Cities.Count > 0 && !(s.Data.Map is null && offer.Cities.Contains(s.CurrentLocation)))
            {
                continue;
            }
            if (offer.Always || InStock(s, shop, kind, code))
            {
                codes.Add(code);
            }
        }
        return codes;
    }

    /// <summary>
    /// Whether a shop of <paramref name="kind"/> here has new item <paramref name="code"/> "by chance": the game's own chance table
    /// (Trading.StockChance, by the city's size and the item's rarity adjusted by the offered quality, as the game adjusts it; row 1
    /// outside cities, as the game's own row for them) against a fixed roll of 0..99 from the item's hash. The game's arrows, quarrels
    /// and balls are in stock wherever they are dealt in; a new ammunition is likewise.
    /// </summary>
    public static bool InStock(GameState s, Shop shop, string kind, int code)
    {
        var d = s.Item(code);
        if (d.Type is 0x40 or 0x41 or 0x42)
        {
            return true;
        }
        var row = s.InCity ? Math.Clamp(s.City.CitySize - 1, 0, 9) : 1;
        return Roll(s, kind, d.NewItem!.Id, "stock") % 100 <= Trading.StockChanceFor(s, shop, code, row);
    }

    /// <summary>
    /// The place-and-item roll: FNV-1a (32 bits) over the party's seed, the place (the city's seed word in a city, as the game seeds
    /// its stock, the place's number elsewhere), the shop's kind, the item's id and what the roll is for (the stock, the price).
    /// </summary>
    public static uint Roll(GameState s, string kind, string id, string what)
    {
        var place = s.InCity ? s.City.Ordinal : s.CurrentLocation;
        var hash = 2166136261u;
        void Add(ReadOnlySpan<byte> bytes)
        {
            foreach (var b in bytes)
            {
                hash = (hash ^ b) * 16777619u;
            }
            hash = (hash ^ 0) * 16777619u;   // a separator, so "ab"+"c" and "a"+"bc" differ
        }
        Add(BitConverter.GetBytes(s.Party.Seed));
        Add(BitConverter.GetBytes(place));
        Add(Encoding.UTF8.GetBytes(kind));
        Add(Encoding.UTF8.GetBytes(id));
        Add(Encoding.UTF8.GetBytes(what));
        return hash;
    }
}
