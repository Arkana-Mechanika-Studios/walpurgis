using System.Globalization;
using System.Text.Json;
using Darklands.Core.Items;
using Darklands.Core.Rules;

namespace Darklands.Content.Records;

/// <summary>
/// A new item's <c>"shops"</c> (SHOPS-1, SHOPS-2, KINDS-Q4; design note DESIGN-kinds-shops-saints-2026-12-18.md §4.1):
/// <c>"shops": { "stock": "chance", "at": [ "swordsmith", "arms-outfitter" ], "cities": [ "city:12" ] }</c>. Without it no shop sells
/// the item (as in 1.3.0-rc1). The shops are named by kind (<see cref="ShopKinds"/>), and only those that deal in the item's kind may
/// sell it: the game's own test of the item's kind bits against the shop's masks.
/// </summary>
/// <remarks>Not in the original: the 1.3 mods' new items.</remarks>
public static class NewShops
{
    /// <summary>The field and its parts in a mod's file.</summary>
    public const string Field = "shops", StockPart = "stock", AtPart = "at", CitiesPart = "cities", Always = "always", Chance = "chance";

    /// <summary>The number of cities (<c>city:0</c> .. <c>city:91</c>).</summary>
    public const int CityCount = 92;

    /// <summary>
    /// Reads a record's <c>"shops"</c>, or null (none, or with a problem). <paramref name="bits"/> are the item's kind bits (its
    /// kind's plain item's, or its stand-in's), which the shops named must deal in; <paramref name="notTraded"/>: the item says shops
    /// trade it not, which no offer goes with.
    /// </summary>
    internal static ShopOffer? Read(JsonElement record, uint? bits, bool notTraded, Action<string, string> problem)
    {
        if (!record.TryGetProperty(Field, out var shops))
        {
            return null;
        }
        if (shops.ValueKind != JsonValueKind.Object)
        {
            problem(Field, $"must be an object: {{ \"{StockPart}\": \"{Chance}\", \"{AtPart}\": [ \"{ShopKinds.Blacksmith}\" ] }}");
            return null;
        }
        var ok = true;
        void Problem(string part, string message)
        {
            problem(part.Length == 0 ? Field : $"{Field} {part}", message);
            ok = false;
        }
        if (notTraded)
        {
            Problem("", "goes not with \"notTraded\": true (shops neither sell nor buy the item): leave one of them out");
        }
        bool? always = null;
        if (!shops.TryGetProperty(StockPart, out var stock))
        {
            Problem(StockPart, $"is missing: \"{Always}\" (in stock at every visit) or \"{Chance}\" (the game's chance by city size and rarity)");
        }
        else if (stock.ValueKind == JsonValueKind.String && stock.GetString() is Always or Chance)
        {
            always = stock.GetString() == Always;
        }
        else
        {
            Problem(StockPart, $"must be \"{Always}\" (in stock at every visit) or \"{Chance}\" (the game's chance by city size and rarity)");
        }
        var dealing = bits is { } b ? ShopKinds.Dealing(b) : ShopKinds.Kinds;
        List<string> at;
        if (!shops.TryGetProperty(AtPart, out var atValue))
        {
            // every kind of shop that deals in it
            at = [.. dealing];
        }
        else if (atValue.ValueKind != JsonValueKind.Array || atValue.GetArrayLength() == 0)
        {
            Problem(AtPart, $"must list one kind of shop or more: {List(dealing)} (leave it out: every one of them)");
            at = [];
        }
        else
        {
            at = [];
            foreach (var entry in atValue.EnumerateArray())
            {
                var word = entry.ValueKind == JsonValueKind.String ? entry.GetString() ?? "" : entry.ToString();
                if (!ShopKinds.Kinds.Contains(word))
                {
                    Problem(AtPart, $"\"{word}\" is not a kind of shop: {List(ShopKinds.Kinds)}");
                }
                else if (bits is { } itemBits && !ShopKinds.DealsIn(word, itemBits))
                {
                    Problem(AtPart, $"a {word} does not deal in this kind of item; the shops that do: {List(dealing)}");
                }
                else if (!at.Contains(word))
                {
                    at.Add(word);
                }
            }
        }
        var cities = new List<int>();
        if (shops.TryGetProperty(CitiesPart, out var citiesValue))
        {
            if (citiesValue.ValueKind != JsonValueKind.Array)
            {
                Problem(CitiesPart, "must list cities by id, as [ \"city:12\" ]");
            }
            else
            {
                foreach (var entry in citiesValue.EnumerateArray())
                {
                    var text = entry.ValueKind == JsonValueKind.String ? entry.GetString() ?? "" : entry.ToString();
                    if (text.StartsWith("city:", StringComparison.Ordinal)
                        && int.TryParse(text.AsSpan(5), NumberStyles.None, CultureInfo.InvariantCulture, out var city) && city < CityCount)
                    {
                        if (!cities.Contains(city))
                        {
                            cities.Add(city);
                        }
                    }
                    else
                    {
                        Problem(CitiesPart, $"\"{text}\" is not a city: city:0 to city:{CityCount - 1}");
                    }
                }
            }
        }
        foreach (var part in shops.EnumerateObject().Where(p => p.Name is not (StockPart or AtPart or CitiesPart)))
        {
            Problem(part.Name, $"\"{Field}\" has no part \"{part.Name}\"; its parts are \"{StockPart}\", \"{AtPart}\" and \"{CitiesPart}\"");
        }
        if (ok && at.Count == 0)
        {
            Problem(AtPart, "no kind of shop deals in this kind of item");
        }
        return ok && always is { } a ? new ShopOffer(a, at, cities) : null;
    }

    /// <summary>The offer as the file writes it.</summary>
    public static string Text(ShopOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        var parts = new List<string>
        {
            $"\"{StockPart}\": \"{(offer.Always ? Always : Chance)}\"",
            $"\"{AtPart}\": [ {string.Join(", ", offer.At.Select(k => $"\"{k}\""))} ]",
        };
        if (offer.Cities.Count > 0)
        {
            parts.Add($"\"{CitiesPart}\": [ {string.Join(", ", offer.Cities.Select(c => $"\"city:{c.ToString(CultureInfo.InvariantCulture)}\""))} ]");
        }
        return $"\"{Field}\": {{ {string.Join(", ", parts)} }}";
    }

    private static string List(IReadOnlyList<string> words) => words.Count == 0 ? "none" : string.Join(", ", words);
}
