using System.Text.Json.Nodes;
using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Workshop.CardEditor;

namespace Darklands.Workshop.Maps;

/// <summary>
/// What a town of a map has as the game will make it: what its file says and, where it is silent, what the game's town has that it is like,
/// or the usual small town (<see cref="TownSet.Usual"/>). For the panel, which shows it in ticks and choices whatever the file leaves out.
/// </summary>
/// <param name="Size">The game's number for its size.</param>
/// <param name="Rule">Who rules it.</param>
/// <param name="Fair">The month of its fair, or <see cref="TownSet.NoFair"/>.</param>
/// <param name="Buildings">The buildings it has of those a town may lack (<see cref="TownSet.BuildingWords"/>).</param>
/// <param name="Shops">How good each shop is that it has (<see cref="TownSet.ShopWords"/>).</param>
// Not in the original: the Workshop's page of maps.
internal sealed record TownLook(int Size, TownRule Rule, int Fair, CityContents Buildings, IReadOnlyDictionary<CityShop, int> Shops)
{
    /// <summary>The town written as <paramref name="json"/>; <paramref name="home"/> gives the record of a town of the game.</summary>
    public static TownLook Of(JsonObject json, Func<int, CityRecord?> home)
    {
        var like = CardPhrases.Int(json["like"]) is int city and >= 0 and < Location.CityCount && home(city) is { } record ? Of(record) : Usual;
        var rule = TownSet.RuleWords.Where(r => r.Word == CardPhrases.Str(json["rule"])).Select(r => (TownRule?)r.Rule).FirstOrDefault() ?? like.Rule;
        return new(
            CardPhrases.Int(json["size"]) ?? like.Size,
            json["changesHands"]?.ToString() == "true" ? TownRule.Named : rule,
            CardPhrases.Int(json["fair"]) is int month and >= TownSet.NoFair and <= 12 ? month : like.Fair,
            BuildingsIn(json["buildings"]) ?? like.Buildings,
            json["shops"] is JsonObject shops ? ShopsIn(shops, like.Shops) : like.Shops);
    }

    /// <summary>The town that says nothing and is like none of the game's.</summary>
    private static TownLook Usual => new(TownSet.UsualSize, TownSet.Usual.Rule!.Value, TownSet.Usual.Fair!.Value, TownSet.Usual.Buildings!.Value,
        ShopsIn([], new Dictionary<CityShop, int>()));

    /// <summary>A town of the game.</summary>
    public static TownLook Of(CityRecord city) => new(city.CitySize, city.CityType is >= 0 and <= 2 ? (TownRule)city.CityType : TownRule.Named,
        TownSet.FairMonth(city.FestivalDay), (CityContents)city.Contents & TownSet.BuildingWords.Aggregate(default(CityContents), (all, b) => all | b.Building),
        TownSet.ShopWords.Where(s => city.Shop(s.Shop) > 0).ToDictionary(s => s.Shop, s => city.Shop(s.Shop)));

    private static CityContents? BuildingsIn(JsonNode? list) => list is JsonArray words
        ? words.Select(CardPhrases.Str).Aggregate(default(CityContents), (has, word) => has | TownSet.BuildingWords.FirstOrDefault(b => b.Word == word).Building) : null;

    // the shops the file names, and of those every town has the ones it does not
    private static Dictionary<CityShop, int> ShopsIn(JsonObject named, IReadOnlyDictionary<CityShop, int> like) => TownSet.ShopWords
        .Select(s => (s.Shop, Quality: CardPhrases.Int(named[s.Word]) ?? (s.Always ? like.GetValueOrDefault(s.Shop, TownSet.UsualQuality) : 0)))
        .Where(s => s.Quality > 0).ToDictionary(s => s.Shop, s => s.Quality);

    /// <summary>The buildings as the map's file lists them.</summary>
    public static JsonArray Written(CityContents buildings) =>
        [.. TownSet.BuildingWords.Where(b => buildings.HasFlag(b.Building)).Select(b => (JsonNode)JsonValue.Create(b.Word))];

    /// <summary>The shops as the map's file lists them.</summary>
    public static JsonObject Written(IReadOnlyDictionary<CityShop, int> shops) =>
        new(TownSet.ShopWords.Where(s => shops.ContainsKey(s.Shop)).Select(s => KeyValuePair.Create(s.Word, (JsonNode?)JsonValue.Create(shops[s.Shop]))));

    /// <summary>
    /// What a new town of a map begins with: the few things nearly every town of the game has, all of it written out, so that the file tells
    /// the whole town. <paramref name="number"/> is its number on the map: the fairs of a map's towns are in different months by it.
    /// </summary>
    public static TownLook New(int number, bool harbour) => new(harbour ? TownSet.UsualSize + 1 : TownSet.UsualSize, TownRule.Council,
        1 + (4 + 5 * number) % 12, CityContents.TownHall | CityContents.Monastery | (harbour ? CityContents.Slums : 0),
        TownSet.ShopWords.Where(s => s.Always || s.Shop == CityShop.Blacksmith).ToDictionary(s => s.Shop, _ => TownSet.UsualQuality));

    /// <summary>Writes all of it into a town's words in the file.</summary>
    public void WriteInto(JsonObject town)
    {
        town["size"] = Size;
        town["rule"] = TownSet.RuleWords.First(r => r.Rule == Rule).Word;
        town["fair"] = Fair;
        town["buildings"] = Written(Buildings);
        town["shops"] = Written(Shops);
    }
}
