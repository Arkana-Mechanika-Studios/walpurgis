using System.Diagnostics;
using Darklands.Content;
using Darklands.Core.Rules;
using Darklands.Core.Time;
using Darklands.Presentation;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;
using Darklands.Workshop.CardEditor;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's Try (release 1.3 step 2): ready scenarios that show what a mod changes in the real game, started with the mod.
/// A city's shops (its prices, what it stocks at its qualities), arriving in a city, and (step R3) a battle against an enemy. Each is a scenario file
/// (<see cref="GameScenario"/>) the game opens at, as "Play this card" does on the Cards page, plus <c>--mod</c> with the mod's folder.
/// </summary>
// Not in the original: the Workshop's Records page.
internal static partial class RecordsTry
{
    /// <summary>A city shop the game opens from a card: its number in the city record's shop table, the card of its quarter by day, its name.</summary>
    /// <remarks>Each card's first line visits the shop (the guild cards' "Visit the shop", the soldiers' street's arms outfitter).</remarks>
    public static readonly IReadOnlyList<(int Shop, int Card, string Words)> Shops =
    [
        (0, 0x4B, "the blacksmith"),
        (1, 0x4D, "the merchant (the arms outfitter)"),
        (2, 0x4F, "the swordsmith"),
        (3, 0x51, "the armorer"),
        (5, 0x55, "the bowyer"),
        (6, 0x57, "the tinker (the artificers)"),
    ];

    /// <summary>
    /// The quality of one of a city's shops as <paramref name="game"/> has it (the game's records with the mod's changes): the city
    /// record's quality byte for the shop, a signed byte; 0 when the city has no such shop (RecordCatalogue's "0: no such shop").
    /// </summary>
    public static int ShopQuality(GameData game, int city, int shop) => game.World.LoadCity(city).Shop((Darklands.Core.World.CityShop)(0x62 + shop));

    /// <summary>
    /// The shops of <see cref="Shops"/> that city <paramref name="city"/> has (a quality above 0), as <paramref name="game"/> has them:
    /// the only ones Try offers there (rough spot 6 of the 1.3 dry run: a visit to a shop the city lacks opened a shop that is not there).
    /// </summary>
    public static IReadOnlyList<(int Shop, int Card, string Words)> ShopsOf(GameData game, int city) =>
        [.. Shops.Where(s => ShopQuality(game, city, s.Shop) > 0)];

    /// <summary>
    /// The city Try proposes for a shop visit: the one with the most of the Try's shops (the lowest number of those), so most shops can
    /// be chosen without changing the city.
    /// </summary>
    public static int ShopCity(GameData game)
    {
        var cities = game.World.Cities.Cities.Count;
        return Enumerable.Range(0, cities).OrderByDescending(c => ShopsOf(game, c).Count).ThenBy(c => c).FirstOrDefault();
    }

    /// <summary>
    /// The mask each of <see cref="Shops"/> opens with when the Try visits it: the guild cards' (and the arms outfitter's), the ones the
    /// game gives <c>Trading.Open</c>, so a shop's stock is the one the Try shows.
    /// </summary>
    private static uint TryMask(int shop) => shop switch { 5 => 0x083C0030, 6 => 0x800E, _ => 0x040000FF };

    /// <summary>
    /// The cities where the game's item <paramref name="code"/> (a mod's new item too: its number in <paramref name="game"/>) is on sale in
    /// this Try's game, each with the first of <see cref="Shops"/> (its place in the list) that stocks it there, in city order.
    /// </summary>
    /// <remarks>
    /// The stock is the one the game draws when a shop opens (<c>Trading.Stock</c>: the shop kind's mask, the chance table, the draws
    /// seeded by the party seed and the city, and for a mod's new item the fixed answer of the party seed, city, shop kind and item id),
    /// asked of the very state the Try starts from, so the answer is the Try's: the same party seed, the Quick Start party.
    /// </remarks>
    public static IReadOnlyList<(int City, int Shop)> SoldIn(GameData game, int code)
    {
        var state = StartAt.FromScenario(Shop(0, Shops[0], game, "")).NewState(game.World);
        var sold = new List<(int City, int Shop)>();
        for (var city = 0; city < game.World.Cities.Cities.Count; city++)
        {
            state.CurrentLocation = city;   // the city record follows (GameState.City); the stock draws are seeded again at each opening
            for (var at = 0; at < Shops.Count; at++)
            {
                var open = Trading.Open(state, Shops[at].Shop, null, TryMask(Shops[at].Shop));
                if (open.Quality > 0 && Trading.Stock(state, open).Codes.Contains(code))
                {
                    sold.Add((city, at));
                    break;
                }
            }
        }
        return sold;
    }

    /// <summary>
    /// The city a Try of item <paramref name="code"/> starts in: <paramref name="chosen"/> when one of its shops stocks the item (or when
    /// no city does), else the first city of <paramref name="sold"/>, with the plain sentence that says so (null when nothing changed).
    /// </summary>
    public static (int City, int Shop, string? Said) Suggest(GameData game, IReadOnlyList<(int City, int Shop)> sold, int chosen, int shop)
    {
        if (sold.Count == 0 || sold.Any(c => c.City == chosen))
        {
            return (chosen, shop, null);
        }
        var (city, at) = sold[0];
        return (city, Shops[at].Shop, $"{CityName(game, chosen)}'s shops don't have it in this game; starting in {CityName(game, city)}, where {ShopName(at)} sells it.");
    }

    /// <summary>
    /// Why no city's shops have item <paramref name="code"/> in this game, in words pointing to what the modder can change: the item is
    /// not traded, no Try shop deals in its kind, or its rarity is too high for the chance of every city size.
    /// </summary>
    public static string NoCityWords(GameData game, int code, bool isNew)
    {
        var item = game.World.ItemDefinitions[code];
        if (item.CannotBeTraded)
        {
            return "No city's shops have it: the item is not traded" + (isNew ? " (see Trade, above)." : ".");
        }
        if (!Shops.Any(s => (item.Flags & TryMask(s.Shop)) != 0))
        {
            return "No city's shops have it: none of the shops this Try visits deals in this kind of item.";
        }
        return $"No city's shops have it in this game: its rarity ({(sbyte)item.Rarity}) is too high for every city size to stock it by chance. "
            + "Lower its Rarity field to make it commoner" + (isNew ? ", or check the shop kinds and cities above." : ".");
    }

    /// <summary>The city's name as the game has it ("Augsburg"), or "city n".</summary>
    public static string CityName(GameData game, int city) =>
        game.World.Cities.Find(city) is { } c && c.ShortName.Length > 0 ? c.ShortName : $"city {city}";

    /// <summary>The shop in words, without its note in brackets: "the armorer" for <c>Shops[at]</c>.</summary>
    public static string ShopName(int at) => Shops[at].Words.Split(" (", 2)[0];

    /// <summary>A city by its name and number, as Try's words give it ("Köln (city 3)").</summary>
    public static string CityWords(GameData game, int city) =>
        game.World.Cities.Find(city) is { } c && c.ShortName.Length > 0 ? $"{c.ShortName} (city {city})" : $"city {city}";

    /// <summary>
    /// The scenario of a visit to one of a city's shops, by day: the quarter's card, its first line taken (the shop opens). With
    /// <paramref name="carried"/> (the game item the page shows) the first member carries one, so its price shows in the shop's
    /// selling list even when the shop's stock, drawn by the game's chance, does not offer it (rough spots 7 and A of the 1.3 dry run).
    /// </summary>
    public static GameScenario Shop(int city, (int Shop, int Card, string Words) shop, GameData game, string mod, int? carried = null) => new()
    {
        Title = $"{shop.Words} of {CityWords(game, city)}, with the mod {mod}" + (carried is { } item ? $", carrying item {item}" : ""),
        Card = shop.Card,
        Place = city,
        Hour = 12,
        Steps = [0],
        Watch = true,
        PauseMilliseconds = 600,
        Items = carried is { } code ? [new ScenarioItem { Item = code }] : null,
        Notes = [carried is null ? "Started by the Workshop's Records page (Try): the shop as the mod makes it."
            : "Started by the Workshop's Records page (Try): the shop as the mod makes it; the first member carries the item, to sell if the shop has none."],
    };

    /// <summary>
    /// The scenario of a new game at place <paramref name="place"/> (release 1.3 step R6): the party stands at the place by day, on its
    /// arrival card as <paramref name="game"/> (the layer with the mod) has it, so a moved village is where the mod puts it.
    /// </summary>
    public static GameScenario Place(int place, GameData game, string mod) => new()
    {
        Title = $"a new game at place {place}, with the mod {mod}",
        Card = game.World.CreateLocations()[place].ArrivalCard,
        Place = place,
        Hour = 12,
        Notes = ["Started by the Workshop's Records page (Try): a new game, the place as the mod makes it (places reach new games only)."],
    };

    /// <summary>The scenario of arriving in a city: its arrival card, by day.</summary>
    public static GameScenario Arrive(int city, GameData game, string mod) => new()
    {
        Title = $"arriving in {CityWords(game, city)}, with the mod {mod}",
        Card = game.World.CreateLocations()[city].ArrivalCard,
        Place = city,
        Hour = 12,
        Notes = ["Started by the Workshop's Records page (Try): the city as the mod makes it."],
    };

    /// <summary>
    /// The scenario of a battle against a band of enemy <paramref name="type"/> (step R3): <paramref name="count"/> of them at
    /// <paramref name="quality"/> (the variant of its kind), on the road ambush's battlefield, ordered as a card's battle with a fixed seed,
    /// so the same band comes each time. After it the party is on the map.
    /// </summary>
    public static GameScenario Battle(int type, int quality, int count, string mod) => new()
    {
        Title = $"a battle against enemy {type} (quality {quality}), with the mod {mod}",
        Card = Darklands.Simulation.CardDispatcher.OverlandMap,
        Hour = 12,
        Battle = new ScenarioBattle { Type = type, Quality = quality, Count = count },
        Notes = ["Started by the Workshop's Records page (Try): the enemy as the mod makes it. E in the battle shows the enemy's armour and weapons."],
    };

    /// <summary>
    /// The scenario of a battle against a band of the mod's new enemy type <paramref name="id"/> (release 1.3 step R5a), as
    /// <see cref="Battle(int, int, int, string)"/>: the game numbers the type when it starts with the mod.
    /// </summary>
    public static GameScenario Battle(string id, int quality, int count, string mod) => new()
    {
        Title = $"a battle against the new enemy type {id} (quality {quality}), with the mod {mod}",
        Card = Darklands.Simulation.CardDispatcher.OverlandMap,
        Hour = 12,
        Battle = new ScenarioBattle { NewEnemy = id, Quality = quality, Count = count },
        Notes = ["Started by the Workshop's Records page (Try): the new enemy type as the mod makes it. E in the battle shows its armour and weapons."],
    };

    /// <summary>
    /// The scenario of a mod's card (release 1.3 V5: a card with a battle): the game starts on the card, by day, at city
    /// <paramref name="city"/> (the place the card's texts name), so the card plays as when the party comes to it.
    /// </summary>
    public static GameScenario Card(int card, int city, string mod) => new()
    {
        Title = $"card {card} of the mod {mod}, at city {city}",
        Card = card,
        Place = city,
        Hour = 12,
        Notes = ["Started by the Workshop's Records page (Try): the mod's card, with its battle."],
    };

    /// <summary>
    /// The scenario of a mod's quest (release 1.3 V6): the game starts on one of the mod's cards at city <paramref name="city"/>, by day,
    /// with the quest already where <paramref name="quest"/> says (active with days left, past its deadline, done or failed; or not
    /// started when null) and the mod's values as <paramref name="values"/> sets them, as if earlier cards had set them.
    /// </summary>
    public static GameScenario Quest(int card, int city, string mod, ScenarioQuest? quest, IReadOnlyList<ScenarioValue> values) => new()
    {
        Title = quest is null ? $"card {card} of the mod {mod}, at city {city}, its quests not started"
            : $"card {card} of the mod {mod}, at city {city}, the quest \"{quest.Id}\" {QuestWords(quest)}",
        Card = card,
        Place = city,
        Hour = 12,
        ModQuests = quest is null ? null : [quest],
        ModValues = values.Count == 0 ? null : [.. values],
        Notes = ["Started by the Workshop's Records page (Try): the mod's card with its quest set as chosen; the cards before were skipped."],
    };

    /// <summary>
    /// The scenario of a mod's encounter on the road (release 1.3 V7): the game opens on the encounter's card as if the party had just
    /// met it on the map beside city <paramref name="city"/> (the place nearest, which <c>$PlaceName</c> names), at noon or at ten at
    /// night; leading back to the map, the party is in the open country there.
    /// </summary>
    public static GameScenario Encounter(int card, int city, bool night, string mod) => new()
    {
        Title = $"card {card} of the mod {mod}, met on the road by {(night ? "night" : "day")} near city {city}",
        Card = card,
        PreviousCard = Darklands.Simulation.CardDispatcher.OverlandMap,
        Place = city,
        Hour = night ? 22 : 12,
        ModEncounter = true,
        Notes = ["Started by the Workshop's Records page (Try): the mod's encounter, as if met on the map; the roll before was skipped."],
    };

    /// <summary>
    /// The scenario of a map event (docs/MODS.md "Map events"): the game opens on the travel map with the party in the open country a few
    /// steps outside the circle of the spot, at noon, or at ten at night for one that waits for the night. <paramref name="city"/> is where
    /// the values kept per place were set.
    /// </summary>
    public static GameScenario MapEvent(MapSquares squares, int column, int row, int within, bool night, int city, string mod)
    {
        var (startColumn, startRow) = Beside(squares, column, row, within);
        return new()
        {
            Title = $"the travel map beside column {column}, row {row}, where a card of the mod {mod} comes up, by {(night ? "night" : "day")}",
            Card = Darklands.Simulation.CardDispatcher.OverlandMap,
            Place = city,
            MapSquare = [startColumn, startRow],
            Hour = night ? 22 : 12,
            Notes = ["Started by the Workshop (Try): the party stands a few steps from the spot; walk to it to meet the card."],
        };
    }

    /// <summary>
    /// The scenario of a new place of the mod (docs/MODS.md "New places"): the travel map with the party a few steps beside it at noon, the
    /// values and quests its condition asks for set, so that the place is there.
    /// </summary>
    public static GameScenario NewPlace(MapSquares squares, int column, int row, System.Text.Json.Nodes.JsonNode? condition, int city, string mod)
    {
        return Holding(MapEvent(squares, column, row, 1, night: false, city, mod) with
        {
            Title = $"the travel map beside a new place of the mod {mod}, at column {column}, row {row}",
            Notes = ["Started by the Workshop (Try): the party stands a few steps from the new place; walk onto it to arrive."],
        }, condition, mod);
    }

    /// <summary>
    /// <paramref name="scenario"/> with the values and quests <paramref name="condition"/> asks for set, so that it holds as the game starts;
    /// what a Try cannot set (<see cref="CanHold"/>) stays as in a new game.
    /// </summary>
    public static GameScenario Holding(GameScenario scenario, System.Text.Json.Nodes.JsonNode? condition, string mod)
    {
        var clauses = condition is null ? [] : CardPhrases.Clauses(condition);
        return scenario with
        {
            ModValues = [.. clauses.Where(c => CardPhrases.Str(c["kind"]) == "flag" && !Not(c)).Select(c => new ScenarioValue { Mod = mod, Name = CardPhrases.Str(c["name"])!, Value = 1 })],
            ModQuests = [.. clauses.Where(c => CardPhrases.Str(c["kind"]) == "quest" && StatusToSet(c) is not null)
                .Select(c => new ScenarioQuest { Mod = mod, Id = CardPhrases.Str(c["quest"])!, Status = StatusToSet(c)! })],
        };
    }

    /// <summary>The Try of a new place can make its condition hold: it asks only yes-or-no values of the whole game and where quests stand.</summary>
    public static bool CanHold(System.Text.Json.Nodes.JsonNode condition) => CardPhrases.Clauses(condition).All(c => CardPhrases.Str(c["kind"]) switch
    {
        "comment" => true,
        "flag" => !c.ContainsKey("at"),
        "quest" => CardPhrases.Str(c["status"])?[0] == '!' || StatusToSet(c) is not null,
        _ => false,
    });

    private static bool Not(System.Text.Json.Nodes.JsonObject clause) => clause["negate"] is System.Text.Json.Nodes.JsonValue v && v.TryGetValue<bool>(out var not) && not;

    // the status a quest must be given for the clause to hold; null: it holds as a new game is, or no status says it
    private static string? StatusToSet(System.Text.Json.Nodes.JsonObject clause) => CardPhrases.Str(clause["status"]) switch
    {
        "active" or "started" => "active",
        "done" => "done",
        "failed" => "failed",
        "expired" => "expired",
        _ => null,
    };

    /// <summary>
    /// <paramref name="scenario"/> (<see cref="MapEvent"/>, beside a square) with quest <paramref name="quest"/> of the mod under way and leading to that
    /// square: an event "where the quest leads" waits only then. What the Try already says of the quest is kept but its status.
    /// </summary>
    public static GameScenario Leading(GameScenario scenario, string mod, string quest, (int Column, int Row) spot)
    {
        var known = (scenario.ModQuests ?? []).FirstOrDefault(q => q.Id == quest) ?? new ScenarioQuest { Mod = mod, Id = quest };
        return scenario with
        {
            ModQuests = [.. (scenario.ModQuests ?? []).Where(q => q.Id != quest), known with { Status = "active", Destination = null, DestinationAt = null, DestinationSquare = [spot.Column, spot.Row] }],
        };
    }

    /// <summary>
    /// The scenario of an event on a date (docs/MODS.md "Events on a date"): the game opens where the event may start (a city's square, a
    /// village's, or the travel map beside the city), on its day and at its hour, with the event due: at a menu its card starts at once,
    /// on the map after the party's first step. An event of every year is tried in 1400, the year a new game starts in. One that waits for a
    /// new place of the mod (<paramref name="own"/>) opens on the map beside it: the card starts as the party walks in.
    /// </summary>
    public static GameScenario Event(GameData game, EventEntry entry, int city, StoryPlace? own = null)
    {
        var squares = MapSquares.For(game);
        return own?.Square is var (column, row) ? EventBeside(game, entry, NewPlace(squares, column, row, own.Json["if"], city, entry.Mod), own.Name)
            : EventAt(game, game.World, squares, entry, city);
    }

    // when an event is tried: the year, the day of it and the hour
    private static (int? Year, int? DayOfYear, int Hour) DayOf(GameData game, EventEntry entry)
    {
        var on = entry.Trigger as EventTrigger.OnDay;
        var year = on?.Year ?? 1400;
        return (on is null ? null : year, CardEditor.EventWords.DayOfYear(entry.Trigger, year, game), on?.Hour ?? 12);
    }

    // the event due, the party on the map beside the place it waits for
    private static GameScenario EventBeside(GameData game, EventEntry entry, GameScenario beside, string place)
    {
        var (year, dayOfYear, hour) = DayOf(game, entry);
        return beside with
        {
            Title = $"the travel map beside {place}, where card {entry.Card} of the mod {entry.Mod} starts by itself (its event \"{entry.Id}\")",
            Hour = hour,
            Year = year,
            DayOfYear = dayOfYear,
            ModEvents = [new ScenarioModEvent(entry.Mod, entry.Id)],
            Notes = [$"Started by the Workshop (Try): the event is due and waits for {place}; walk onto it and its card starts."],
        };
    }

    // the event due in a land: on the menu it comes at, or on its travel map beside the city
    private static GameScenario EventAt(GameData game, WorldData world, MapSquares squares, EventEntry entry, int city)
    {
        var (year, dayOfYear, hour) = DayOf(game, entry);
        var day = TimeOfDay.IsDaylight(hour);
        var road = entry.Where == EventGround.Road;
        var way = Darklands.Simulation.Mods.WayIn.Named(entry.Where == EventGround.Village ? "villageSquare" : "citySquare")!;
        // (a city is where it is; a place chosen on a map has its nearest town)
        var place = CardEditor.MenuPlaces.WhereToTry(CardEditor.MenuPlaces.Of(way.Name)!, city, world);
        var outside = road ? squares.OutsideCity(place) : default;
        return new()
        {
            Title = $"the day card {entry.Card} of the mod {entry.Mod} starts by itself (its event \"{entry.Id}\")",
            Card = road ? Darklands.Simulation.CardDispatcher.OverlandMap : !day && way.NightCard is { } night ? night : way.DayCard,
            Place = place,
            MapSquare = road ? [outside.Column, outside.Row] : null,
            Hour = hour,
            Year = year,
            DayOfYear = dayOfYear,
            ModEvents = [new ScenarioModEvent(entry.Mod, entry.Id)],
            Notes = [road ? "Started by the Workshop (Try): the event is due; the card starts after the party's first step on the map."
                : "Started by the Workshop (Try): the event is due, so its card starts before the place's menu."],
        };
    }

    /// <summary><paramref name="scenario"/> with the quest the event waits for as it is when the event comes: under way, or past its deadline.</summary>
    public static GameScenario QuestOf(GameScenario scenario, EventEntry entry)
    {
        var (quest, status) = entry.Trigger switch
        {
            EventTrigger.AfterQuest after => (after.Quest, "active"),
            EventTrigger.Deadline late => (late.Quest, "expired"),
            _ => (null, ""),
        };
        if (quest is null)
        {
            return scenario;
        }
        var known = (scenario.ModQuests ?? []).FirstOrDefault(q => q.Id == quest) ?? new ScenarioQuest { Mod = entry.Mod, Id = quest };
        return scenario with { ModQuests = [.. (scenario.ModQuests ?? []).Where(q => q.Id != quest), known with { Status = status, DaysLeft = null }] };
    }

    /// <summary>
    /// A square of free land two or three squares outside the circle of <paramref name="within"/> squares round a spot, from which the party can
    /// walk into it: the nearest, one to the west or east first (a straight walk with one key). The spot's own when there is none.
    /// </summary>
    internal static (int Column, int Row) Beside(MapSquares squares, int column, int row, int within)
    {
        // the first square of the circle the party can stand on, and all it can walk to from there
        var into = squares.Circle(column, row, within).Where(s => squares.WayTo(s.Column, s.Row) != SquareWay.None)
            .OrderBy(s => Math.Abs(s.Column - column) * 4 + Math.Abs(s.Row - row)).Cast<(int Column, int Row)?>().FirstOrDefault();
        if (into is not { } goal)
        {
            return (column, row);
        }
        return squares.Circle(column, row, within + 4)
            .Where(s => !MapSquares.Within(column, row, s.Column, s.Row, within + 1) && squares.KindOf(s.Column, s.Row) == SquareKind.Land && squares.CanWalkTo(s.Column, s.Row, goal))
            .OrderBy(s => Math.Abs(s.Row - row)).ThenBy(s => Math.Abs(s.Column - column))
            .Append(goal).First();
    }

    /// <summary>
    /// The scenario of a way in (release 1.3 V8): the game opens on the game's card <paramref name="card"/> (a city gate, square, street,
    /// inn or church) in city <paramref name="city"/>, at noon or at ten at night, where the mod's line is shown with the card's own.
    /// </summary>
    public static GameScenario WayIn(int card, int city, bool night, string mod) => new()
    {
        Title = $"card {card} in city {city} by {(night ? "night" : "day")}, with the lines of the mod {mod}",
        Card = card,
        Place = city,
        Hour = night ? 22 : 12,
        Notes = ["Started by the Workshop's Records page (Try): the game's card with the mod's line; the cards before were skipped."],
    };

    /// <summary>
    /// The scenario of a city state (docs/MODS.md "City states"), on as if a card had just started it: the game opens on the menu of
    /// <paramref name="menu"/>, by day or at night, in city <paramref name="city"/> or the nearest place that has such a menu.
    /// </summary>
    public static GameScenario CityState(GameData game, string mod, string state, CardEditor.MenuPlace menu, int city, bool night)
    {
        var way = Darklands.Simulation.Mods.WayIn.Named(menu.Way)!;
        var place = CardEditor.MenuPlaces.WhereToTry(menu, city, game.World);
        var dark = night && way.Hours != WayHours.DayOnly;
        return new()
        {
            Title = $"{menu.Words} by {(dark ? "night" : "day")}, with the state \"{state}\" of the mod {mod}",
            Card = dark && way.NightCard is { } card ? card : way.DayCard,
            Place = place,
            Hour = dark ? 22 : 12,
            CityStates = [new ScenarioCityState(mod, state, place)],
            Notes = ["Started by the Workshop (Try): the state lasts in this one place, until a card of the mod ends it."],
        };
    }

    /// <summary>The same with the party on the travel map beside the city, by day: it walks in and sees what the state shows on arriving.</summary>
    public static GameScenario CityStateArrival(GameData game, string mod, string state, int city)
    {
        var outside = MapSquares.For(game).OutsideCity(city);
        return new()
        {
            Title = $"the travel map beside a city with the state \"{state}\" of the mod {mod}",
            Card = Darklands.Simulation.CardDispatcher.OverlandMap,
            Place = city,
            MapSquare = [outside.Column, outside.Row],
            Hour = 12,
            CityStates = [new ScenarioCityState(mod, state, city)],
            Notes = ["Started by the Workshop (Try): the state lasts in the city beside the party; walk into it to arrive there."],
        };
    }

    /// <summary>The same beside a new place of the mod, where a card of it begins the state.</summary>
    public static GameScenario CityStateArrival(GameData game, string mod, string state, StoryPlace own, int city)
    {
        var (column, row) = own.Square!.Value;
        return NewPlace(MapSquares.For(game), column, row, own.Json["if"], city, mod) with
        {
            Title = $"the travel map beside {own.Name} with the state \"{state}\" of the mod {mod}",
            CityStates = [new ScenarioCityState(mod, state, -1, NewPlace: own.Id)],
            Notes = [$"Started by the Workshop (Try): the state lasts in {own.Name}, beside the party; walk onto it to arrive there."],
        };
    }

    /// <summary>
    /// The scenario of a formula (release 1.3 step R4): the game opens on the map with the alchemy bench of the first member, who knows
    /// the formula and carries its ingredients for <paramref name="batches"/> batches (<paramref name="ingredients"/>: the formula's
    /// slots as the mod leaves them), so brewing it shows the mod's mystic number, risk and ingredients.
    /// </summary>
    public static GameScenario Alchemy(int formula, IReadOnlyList<Darklands.Core.Items.Ingredient> ingredients, int batches, string mod) => new()
    {
        Title = $"the alchemy bench with formula {formula} and its ingredients, with the mod {mod}",
        Card = Darklands.Simulation.CardDispatcher.OverlandMap,
        Hour = 12,
        Screen = "AlchemyScreen",
        Formulas = [formula],
        Items = [.. ingredients.Where(i => i.Count != 0).GroupBy(i => i.Item).Select(g => new ScenarioItem { Item = g.Key, Count = g.Sum(i => i.Count) * batches })],
        Notes = ["Started by the Workshop's Records page (Try): the first member knows the formula and carries its ingredients."],
    };

    /// <summary>
    /// The scenario of a mod's new potion (release 1.3 step R5c), named by its id: the game opens at the first member's alchemy bench,
    /// the member knowing the potion's three formulae and carrying the ingredients of <paramref name="ingredients"/> (one grade's) for
    /// <paramref name="batches"/> batches.
    /// </summary>
    public static GameScenario NewPotionAlchemy(string id, IReadOnlyList<Darklands.Core.Items.Ingredient> ingredients, int batches, string mod) => new()
    {
        Title = $"the alchemy bench with the new potion {id} and its ingredients, with the mod {mod}",
        Card = Darklands.Simulation.CardDispatcher.OverlandMap,
        Hour = 12,
        Screen = "AlchemyScreen",
        NewPotion = id,
        Items = [.. ingredients.Where(i => i.Count != 0).GroupBy(i => i.Item).Select(g => new ScenarioItem { Item = g.Key, Count = g.Sum(i => i.Count) * batches })],
        Notes = ["Started by the Workshop's Records page (Try): the first member knows the new potion's formulae and carries the ingredients of one of them."],
    };

    /// <summary>
    /// The scenario of a saint (release 1.3 step R4): the game opens at the church of city <paramref name="city"/> by day, with the
    /// first member knowing the saint and praying to it; on the saint's feast day when <paramref name="feastDay"/> is given (the day of
    /// the year, as the mod leaves it).
    /// </summary>
    public static GameScenario Prayer(int saint, int city, int? feastDay, string mod) => new()
    {
        Title = $"a prayer to saint {saint} at the church of city {city}{(feastDay is { } d ? $" on day {d} of the year" : "")}, with the mod {mod}",
        Card = ChurchDistrict,
        Place = city,
        Hour = 12,
        DayOfYear = feastDay,
        Screen = "SaintPrayerScreen",
        Saints = [saint],
        Notes = ["Started by the Workshop's Records page (Try): the first member knows the saint and prays to it at the church."],
    };

    /// <summary>
    /// The scenario of a mod's new saint (release 1.3 step R5b), named by its id: as <see cref="Prayer(int, int, int?, string)"/>, the
    /// first member knowing the new saint and praying to it at the church, on its feast day when given.
    /// </summary>
    public static GameScenario Prayer(string id, int city, int? feastDay, string mod) => new()
    {
        Title = $"a prayer to the new saint {id} at the church of city {city}{(feastDay is { } d ? $" on day {d} of the year" : "")}, with the mod {mod}",
        Card = ChurchDistrict,
        Place = city,
        Hour = 12,
        DayOfYear = feastDay,
        Screen = "SaintPrayerScreen",
        NewSaint = id,
        Notes = ["Started by the Workshop's Records page (Try): the first member knows the new saint and prays to it at the church."],
    };

    /// <summary>The city gate by day (card 2), where the new item Try opens by default: the first card a city shows.</summary>
    public const int CityGate = 2;

    /// <summary>
    /// The scenario of a mod's new item (release 1.3 R5): the game starts at <paramref name="card"/> (the city gate, or one of the
    /// mod's cards) of city <paramref name="city"/> by day, the first member carrying the item, named by its id, so its name, value and
    /// weight show in the pack, and the shops buy it unless it is not traded.
    /// </summary>
    public static GameScenario NewItem(string id, int card, int city, string mod) => new()
    {
        Title = $"carrying the new item {id} at card {card} of city {city}, with the mod {mod}",
        Card = card,
        Place = city,
        Hour = 12,
        Items = [new ScenarioItem { NewItem = id }],
        Notes = ["Started by the Workshop's Records page (Try): the first member carries the mod's new item. Save, then load the save with and without the mod."],
    };

    /// <summary>
    /// The scenario of a visit to the shop <paramref name="shop"/> of city <paramref name="city"/> that sells the mod's new item
    /// <paramref name="id"/> (trip 11 of the guide's writer: "Carry it there" started at the gate, not in the shop the chips named): the
    /// shop opens as <see cref="Shop"/> does, and the first member carries the item, named by its id.
    /// </summary>
    public static GameScenario NewItemInShop(string id, int city, (int Shop, int Card, string Words) shop, GameData game, string mod) =>
        Shop(city, shop, game, mod) with
        {
            Title = $"{shop.Words} of {CityWords(game, city)}, carrying the new item {id}, with the mod {mod}",
            Items = [new ScenarioItem { NewItem = id }],
            Notes = ["Started by the Workshop's Records page (Try): the shop that sells the mod's new item; the first member carries one too."],
        };

    /// <summary>
    /// The scenario of the Try's saved games (release 1.3 R5): the game opens at its load screen on the Try folder's saves, with the mod
    /// or without it, so a save that holds a new item can be loaded both ways (without the mod, the stand-in is in its place).
    /// </summary>
    public static GameScenario SavedGames(string mod, bool withMod) => new()
    {
        Title = withMod ? $"the saved games of Try, with the mod {mod}" : $"the saved games of Try, without the mod {mod}",
        Card = Darklands.Simulation.CardDispatcher.OverlandMap,
        Screen = "LoadGameScreen",
        Notes = ["Started by the Workshop's Records page (Try): the load screen on the Try folder's saved games."],
    };

    /// <summary>The church district of a city by day (card 0x13), where the prayer Try opens.</summary>
    public const int ChurchDistrict = 0x13;

    /// <summary>Where a scenario's quest stands, in words: "active, 12 days left", "past its deadline", "done".</summary>
    public static string QuestWords(ScenarioQuest quest) => quest.Status switch
    {
        "active" => quest.DaysLeft is { } days ? $"active, {Counted.Of(days, "day")} left" : "active, with no deadline",
        "expired" => "past its deadline",
        _ => quest.Status,
    };

    /// <summary>
    /// The day of the year a Try opens on when it sets none: 24 May, the first day a new game of the 1992 game may start on (its first
    /// card draws 24 to 29 of May to August: PartyAtTheInn). The scenario's own state has no date of a game (day 0 of January).
    /// </summary>
    public const int FirstDayOfYear = 144;

    /// <summary>
    /// The file a Try's scenario is written to, in the Try folder: named by what the Try does and where (rough spot S6 of the tutorial:
    /// a quest's Try and an encounter's Try of one card wrote the same file, the later replacing the earlier). Each kind of Try keeps
    /// its own file, so the file the log names is the scenario that was played.
    /// </summary>
    public static string FileName(GameScenario scenario)
    {
        static string N(int n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        // a map of the mod's own: which one, the square on it or the town, and what is tried there, as at home
        if (scenario.Map is { } map)
        {
            var home = FileName(scenario with { Map = null, MapSquare = null });
            var night = scenario.Hour is >= 21 or < 6 ? "night-" : "";
            return $"try-map-{map[(map.IndexOf(':', StringComparison.Ordinal) + 1)..]}-"
                + (scenario.MapSquare is [var x, var y] ? $"{N(x)}-{N(y)}" : $"town-{N(scenario.Place ?? 0)}") + "-" + night + home["try-".Length..];
        }
        if (scenario.Battle is { } battle)
        {
            return $"try-battle-{battle.NewEnemy?[(battle.NewEnemy.IndexOf(':') + 1)..] ?? N(battle.Type)}.json";
        }
        if (scenario.ModEvents is [var dated, ..])
        {
            return $"try-date-{dated.Id}.json";
        }
        if (scenario.CityStates is [var state, ..])
        {
            return $"try-state-{state.State}{(scenario.MapSquare is null ? $"-{scenario.Card:X2}" : "-arriving")}.json";
        }
        if (scenario.MapSquare is [var column, var row])
        {
            return $"try-map-{N(column)}-{N(row)}.json";
        }
        var kind = scenario.Screen switch
        {
            "LoadGameScreen" => "saved-games",
            "AlchemyScreen" => "alchemy",
            "SaintPrayerScreen" => "prayer",
            _ when scenario.ModQuests is { Count: > 0 } || scenario.ModValues is { Count: > 0 } => "quest",
            _ when scenario.ModEncounter is true => "encounter",
            _ when scenario.Items is { Count: > 0 } => "item",
            _ => "card",
        };
        return kind == "saved-games" ? "try-saved-games.json" : $"try-{kind}-{scenario.Card:X2}-{N(scenario.Place ?? 0)}.json";
    }

    /// <summary>The folder the Try scenarios and their saved games are kept in (the Workshop's own, never the game folder).</summary>
    public static string Folder => Path.Combine(WorkshopSettings.Folder, "try");

    /// <summary>The tests' stand-in for starting the game (null: the game is started).</summary>
    internal static Func<ProcessStartInfo, bool>? StartProcessForTests { get; set; }

    /// <summary>
    /// Starts the game beside the Workshop at <paramref name="scenario"/> with the mod in <paramref name="modFolder"/> (its saves in the
    /// Try folder, so the player's own saved games are untouched); <paramref name="withMod"/> false: with no mod at all (a saved game
    /// loaded without its mod). Returns what happened, in words.
    /// </summary>
    public static string Start(GameScenario scenario, string modFolder, string? gameFolder, bool withMod = true)
    {
        var program = WorkshopApp.GameProgram;
        if (StartProcessForTests is null && !File.Exists(program))
        {
            return $"The game's program was looked for at {program} and is not there: it belongs in the game's folder, the one the Workshop folder is in.";
        }
        if (StartProcessForTests is null && WorkshopApp.OlderGame() is { } older)
        {
            return older;
        }
        try
        {
            Directory.CreateDirectory(Path.Combine(Folder, "saves"));
            // a real day of the year unless the Try sets one (rough spot S7 of the tutorial: the bare state's day 0 showed in the
            //   saved games as "0 January 1400")
            scenario = scenario.DayOfYear is null ? scenario with { DayOfYear = FirstDayOfYear } : scenario;
            // a mod's card goes by its number in the mod (a mod's id is its folder's name)
            scenario = withMod ? scenario with { CardMod = Path.GetFileName(Path.TrimEndingDirectorySeparator(modFolder)) } : scenario;
            var file = Path.Combine(Folder, FileName(scenario));
            File.WriteAllText(file, scenario.ToJson());
            var start = new ProcessStartInfo(program) { UseShellExecute = false };
            foreach (var argument in Arguments(file, withMod ? modFolder : null, gameFolder))
            {
                start.ArgumentList.Add(argument);
            }
            var started = StartProcessForTests is { } stand ? stand(start) : Process.Start(start) is not null;
            return started ? $"The game starts: {scenario.Title}." : "The game could not be started.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            return "The game could not be started: " + e.Message;
        }
    }

    /// <summary>
    /// The game's command line for a Try: the scenario, the Try folder's saves, the mod (null: <c>--no-mods</c>, the game without any
    /// mod, whatever its settings file lists), the game folder.
    /// </summary>
    public static IReadOnlyList<string> Arguments(string scenarioFile, string? modFolder, string? gameFolder) =>
        ["--scenario", scenarioFile, "--saves", Path.Combine(Folder, "saves"), .. modFolder is null ? ["--no-mods"] : new[] { "--mod", modFolder },
            .. gameFolder is null ? Array.Empty<string>() : [gameFolder]];
}
