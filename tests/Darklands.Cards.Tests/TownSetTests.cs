using Darklands.Cards.Scripts;
using Darklands.Content;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Content.Maps;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// What a town of a mod's map has by its author's own words (docs/MODS.md "A map of your own": <c>rule</c>, <c>fair</c>, <c>buildings</c>,
/// <c>shops</c>): what the game is given, how a mistake is told, and that a party can go everywhere in a town with the least and in one with
/// all there is, and away again.
/// </summary>
public sealed class TownSetTests
{
    private const string Bare = "\"rule\": \"named\", \"fair\": 0, \"buildings\": [\"fortress\"], \"shops\": {}";

    private const string Full = "\"size\": 8, \"rule\": \"bailiff\", \"fair\": 10, "
        + "\"buildings\": [\"townHall\", \"fortress\", \"cathedral\", \"monastery\", \"university\", \"pawnshop\", \"barracks\", \"slum\", \"mint\"], "
        + "\"shops\": { \"blacksmith\": 99, \"swordsmith\": 99, \"armourer\": 99, \"bowyer\": 99, \"merchant\": 99, \"artificer\": 99, \"clothmaker\": 99 }";

    // the made-up map with these words in place of its Hill Town's "like"
    private static string World(string fields) => MadeUpMap.World().Replace("\"name\": \"Hill Town\", \"like\": 12,", "\"name\": \"Hill Town\", " + (fields.Length > 0 ? fields + "," : ""),
        StringComparison.Ordinal);

    private static CityRecord Hill(string fields) => MadeUpMap.Finished(MadeUpMap.Read(MadeUpMap.Write(World(fields)))).LoadCity(MadeUpMap.Hill);

    private static CityContents Has(CityRecord city) => (CityContents)city.Contents;

    // ---- what the game is given ----

    [Fact]
    public void ATownThatSaysNothingIsASmallOne()
    {
        var city = Hill("");
        Assert.Equal((TownSet.UsualSize, (int)TownRule.Council, (int)TownRule.Bailiff), (city.CitySize, city.CityType, city.OtherCityType));
        Assert.Equal(TownSet.InEveryTown | CityContents.TownHall, Has(city));
        Assert.Equal([0, 25, 0, 0, 0, 0, 25, 25, 25], Enum.GetValues<CityShop>().Select(city.Shop));
        Assert.Equal(TownSet.NoFair, TownSet.FairMonth(city.FestivalDay));
        // (its name, and the plain words for its buildings)
        Assert.Equal("Hill Town", System.Text.Encoding.ASCII.GetString(city.ToArray(), 0, 9));
        Assert.Equal("parish church", System.Text.Encoding.ASCII.GetString(city.ToArray(), 0x6E + 7 * 0x20, 13));
        // and so its size on the map, by which the roads' dangers go
        Assert.Equal(TownSet.UsualSize, MadeUpMap.Finished(MadeUpMap.Read(MadeUpMap.Write(World("")))).CreateLocations()[MadeUpMap.Hill].Size);
    }

    [Fact]
    public void ATownHasWhatItsAuthorSays()
    {
        var city = Hill("\"size\": 7, \"rule\": \"named\", \"fair\": 3, \"buildings\": [\"fortress\", \"university\", \"slum\"], \"shops\": { \"bowyer\": 41, \"merchant\": 17 }");
        Assert.Equal((7, 0, 0, 3), (city.CitySize, city.CityType, city.OtherCityType, TownSet.FairMonth(city.FestivalDay)));
        Assert.Equal(TownSet.InEveryTown | CityContents.Fortress | CityContents.University | CityContents.Slums, Has(city));
        Assert.Equal((41, 17, 25, 25), (city.Shop(CityShop.Bowyer), city.Shop(CityShop.Merchant), city.Shop(CityShop.Tinker), city.Shop(CityShop.Clothier)));
        Assert.Equal((0, 0, 0), (city.Shop(CityShop.Blacksmith), city.Shop(CityShop.Swordsmith), city.Shop(CityShop.Armorer)));
    }

    /// <summary>
    /// With <c>like</c>, each part said changes that part alone; and <c>like</c> alone gives what it gave before there were any.
    /// </summary>
    [Theory]
    [InlineData("", new int[0])]
    [InlineData(", \"size\": 7", new[] { 0x40 })]
    [InlineData(", \"rule\": \"bailiff\"", new[] { 0x58, 0x5A })]
    [InlineData(", \"fair\": 9", new[] { 0x6C })]
    [InlineData(", \"buildings\": [\"fortress\", \"slum\"]", new[] { 0x5E })]
    [InlineData(", \"shops\": { \"armourer\": 33 }", new[] { 0x65 })]
    public void WhatIsSaidChangesTheTownItIsLike(string said, int[] changed)
    {
        var (plain, city) = (Hill("\"like\": 12").ToArray(), Hill("\"like\": 12" + said).ToArray());
        // (the made-up town 12 has docks; on this map no ship sails there)
        var model = MadeUpMap.Home.LoadCity(12).ToArray();
        Assert.Equal(model[0x58..0x5E], plain[0x58..0x5E]);
        Assert.Equal(model[0x60..0x6E], plain[0x60..0x6E]);
        var differ = Enumerable.Range(0, plain.Length).Where(i => plain[i] != city[i]).Select(i => i < 0x60 ? i & ~1 : i).Distinct().ToList();
        Assert.Subset(changed.Append(0x6D).ToHashSet(), differ.ToHashSet());
        Assert.Equal(changed.Length > 0, differ.Count > 0);
    }

    /// <summary>The docks follow the ships whatever the buildings say, also when the town is like none of the game's.</summary>
    [Fact]
    public void TheDocksFollowTheShips()
    {
        var world = World("\"buildings\": [\"townHall\"], \"docks\": [\"isle\"]");
        Assert.True(Has(MadeUpMap.Finished(MadeUpMap.Read(MadeUpMap.Write(world))).LoadCity(MadeUpMap.Hill)).HasFlag(CityContents.Docks));
        Assert.False(Has(Hill(Full)).HasFlag(CityContents.Docks));
    }

    /// <summary>
    /// A fair is in its month of every year and in no other; and the month told of a town of the game is the one the game holds it in.
    /// </summary>
    [Fact]
    public void TheFairIsInItsMonth()
    {
        List<int> Months(WorldData world, int city)
        {
            var state = MadeUpMap.Game(world, city);
            state.City = world.LoadCity(city);
            return [.. Enumerable.Range(1, 12).Where(m =>
            {
                state.Date = state.Date with { Month = (short)(m - 1) };
                return LocationRules.Query(state, city, Festival) != 0;
            })];
        }
        for (var month = 1; month <= 12; month++)
        {
            var world = MadeUpMap.Finished(MadeUpMap.Read(MadeUpMap.Write(World($"\"fair\": {month}"))));
            Assert.Equal([month], Months(world, MadeUpMap.Hill));
        }
        Assert.Empty(Months(MadeUpMap.Finished(MadeUpMap.Read(MadeUpMap.Write(World("\"fair\": 0")))), MadeUpMap.Hill));
        if (CardHarness.World is { } home)
        {
            for (var city = 0; city < Location.CityCount; city++)
            {
                Assert.Equal(Months(home, city).FirstOrDefault(), TownSet.FairMonth(home.LoadCity(city).FestivalDay));
            }
        }
    }

    /// <summary>Every town of the game keeps the rule a map's town must: its lord has a seat.</summary>
    [Fact]
    public void TheGamesOwnTownsKeepTheRule()
    {
        if (CardHarness.World is { } home)
        {
            Assert.All(Enumerable.Range(0, Location.CityCount), city => Assert.Null(TownSet.WhyNot((CityContents)home.LoadCity(city).Contents)));
        }
    }

    // ---- what is told of a mistake ----

    [Theory]
    [InlineData("\"rule\": \"king\"", "no \"rule\" is called \"king\"; it can be council, bailiff, named")]
    [InlineData("\"rule\": 2", "\"rule\" is missing or is no text")]
    [InlineData("\"fair\": 13", "\"fair\" must be the month of its fair, a whole number from 1 to 12, or 0 for a town without one")]
    [InlineData("\"buildings\": \"square\"", "\"buildings\" must be a list of words, [\"townHall\", \"university\"]")]
    [InlineData("\"buildings\": [\"univercity\"]",
        "no building is called \"univercity\"; it can be townHall, fortress, cathedral, monastery, university, pawnshop, barracks, slum, mint")]
    [InlineData("\"buildings\": []", "it needs a \"townHall\" or a \"fortress\": its lord sits in one of them")]
    [InlineData("\"buildings\": [\"cathedral\"]", "it needs a \"townHall\" or a \"fortress\": its lord sits in one of them")]
    [InlineData("\"shops\": [\"bowyer\"]", "\"shops\" must be an object, { \"blacksmith\": 25 }")]
    [InlineData("\"shops\": { \"baker\": 25 }", "no shop is called \"baker\"; it can be blacksmith, swordsmith, armourer, bowyer, merchant, artificer, clothmaker")]
    [InlineData("\"like\": \"Riga\"", "\"like\" must be a number from 0 to 91, a city of the game")]
    public void AMistakeIsToldInPlainWords(string fields, string says)
    {
        var mod = ModFolder.From(ModFolders.Read(MadeUpMap.Write(World(fields))));
        Assert.Empty(mod.Maps);
        Assert.Equal($"test-land: map \"northland\": city \"hill\": {says}", Assert.Single(mod.Problems));
    }

    [Theory]
    [InlineData("\"bowyer\": 0", "city \"hill\", \"shops\": \"bowyer\" must be how good it is, a whole number from 1 to 99; for a town without one, leave it out")]
    [InlineData("\"merchant\": 100", "city \"hill\", \"shops\": \"merchant\" must be how good it is, a whole number from 1 to 99")]
    public void AShopHasANumber(string shop, string says) => Assert.Equal($"test-land: map \"northland\": {says}",
        Assert.Single(ModFolder.From(ModFolders.Read(MadeUpMap.Write(World($"\"shops\": {{ {shop} }}")))).Problems));

    [Theory]
    [InlineData("\"buildings\": [\"fortress\", \"inn\"]", "every town has a market, a square, a church and an inn, so \"buildings\" need not say \"inn\"")]
    [InlineData("\"buildings\": [\"fortress\", \"docks\"]", "\"buildings\" says docks, but a town has them by its ships: with a city in its \"docks\", or a crossing from it")]
    [InlineData("\"shops\": { \"gunsmith\": 25 }", "no menu of the game leads to a gunsmith, so \"shops\" need not say it")]
    [InlineData("\"rule\": \"council\", \"changesHands\": true", "with \"changesHands\" the texts call its lord by the names you give, so its \"rule\" has no use")]
    public void WhatHasNoUseIsSaid(string fields, string says)
    {
        List<string> problems = [], warnings = [];
        Assert.NotNull(ModMapReader.Read(MadeUpMap.Write(World(fields)), MadeUpMap.Mod, MadeUpMap.Id, problems, warnings));
        Assert.Empty(problems);
        Assert.Contains($"city \"hill\": {says}", warnings);
    }

    // ---- the party in the town ----

    private static readonly GameFiles? Files =
        Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is { } folder && GameFiles.IsGameFolder(folder) ? new GameFiles(folder) : null;

    private static WorldData? Played(string fields)
    {
        if (Files is null)
        {
            return null;
        }
        var set = ModSet.Load([ModFolders.Read(MadeUpMap.Write(World(fields)))], game: GameData.For(Files));
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        return GameData.With(Files, set.Records).MapWorld(MadeUpMap.FullName);
    }

    // a game in Hill Town at an hour, the party liked and able, or not
    private static CardContext InTown(WorldData world, uint seed, int hour, bool able, ScriptedScreen screen)
    {
        var state = NewGame.Quickstart(GameData.For(Files!).World, seed);
        (state.SavedCard, state.SavedCard2, state.PreviousCard) = (6, 6, 6);
        MapStart.Put(state, world, MadeUpMap.Hill);
        state.Date = state.Date with { Hour = (short)hour };
        state.Here!.Reputation = (short)(able ? 99 : -99);
        foreach (var member in state.Party.Slots)
        {
            Array.Fill(member.Skills, able ? 99 : 5);
        }
        return new CardContext(state, world, screen) { PersonalNames = CardHarness.PersonalNames, OwnWords = text => OriginalMessageText.OwnWords(text)! };
    }

    /// <summary>
    /// From the main street to every card the party can come to in the town, by day and at night, each line of each menu once, by a party
    /// that is liked and by one that is not. Every card goes on, the building's menus are met if the town has it and never if not, and there
    /// is a way out of each place.
    /// </summary>
    [Theory]
    [InlineData(Bare)]
    [InlineData(Full)]
    [InlineData("\"buildings\": [\"townHall\"]")]
    [InlineData("\"buildings\": [\"fortress\", \"university\", \"monastery\"]")]
    public void ThePartyCanGoEverywhereAndAway(string fields)
    {
        if (Played(fields) is not { } world)
        {
            return;
        }
        var leads = Walked(world, [MainStreet, MainStreetAtNight]);
        var has = (CityContents)world.LoadCity(MadeUpMap.Hill).Contents;
        foreach (var (name, building, way) in Ways)
        {
            var from = CameFrom(leads, way);
            Assert.True(from.Count > 0 == has.HasFlag(building), $"{name}: {(has.HasFlag(building) ? "no way there" : "the town has none, and the party came there from " + string.Join(", ", from))}");
        }
        NobodyIsShutIn(leads);
        Assert.Contains(CardContext.MapCard, leads.Values.SelectMany(l => l));
    }

    /// <summary>
    /// The same from each card that comes to the party by itself and not by a menu: the watch, thieves, a stranger with an offer, a rising of
    /// the town. None of them stops, in the town with the least as in the one with all there is; there is a way out of each, and none leads
    /// into a building the town has not.
    /// </summary>
    [Theory]
    [InlineData(Bare)]
    [InlineData(Full)]
    public void WhatComesToThePartyGoesOn(string fields)
    {
        if (Played(fields) is { } world)
        {
            var leads = Walked(world, Events);
            NobodyIsShutIn(leads);
            var has = (CityContents)world.LoadCity(MadeUpMap.Hill).Contents;
            Assert.All(Ways.Where(w => !has.HasFlag(w.Building)), w => Assert.Empty(CameFrom(leads, w.Way)));
        }
    }

    // the cards of the town no menu leads to, or only now and then
    private static readonly int[] Events =
    [
        ChallengedByTheWatch.CardNumber, Footpads.CardNumber, 0x27, 0x28, 0x37, 0x3A, 0x3B, 0x3C, 0x3D, 0x41, 0x53, 0x54, 0x5A, 0x5F, 0x60, 0x61, 0x63, 0x65, 0x66, 0x67, 0x68, 0x69, 0x6A, 0x6B, 0x6C,
        0x6D, 0x6E, 0x6F, 0x70, 0x72, 0x73, 0x74, 0x76, 0x77, 0x78, 0x79, 0x7A, 0x7B, 0x7C, 0x7D, 0x7E, 0x7F, 0x80, 0x81, 0x82, 0x83, 0xB4, 0xB5, 0xB6, 0xB7, 0xB8, 0xB9, 0xBA, 0xBB,
    ];

    // where each card the party can come to from these leads, each line of each once, at noon and at night, by a party that is liked and able
    // and by one that is not
    private static Dictionary<int, HashSet<int>> Walked(WorldData world, IEnumerable<int> from)
    {
        var registry = new CardRegistry();
        var leads = new Dictionary<int, HashSet<int>>();
        var toDo = new Queue<int>(from);
        while (toDo.TryDequeue(out var number))
        {
            if (leads.ContainsKey(number) || registry.Find(number) is not { } card)
            {
                continue;
            }
            var on = leads[number] = [];
            for (var option = 0; option < 20; option++)
            {
                foreach (var (hour, able) in new[] { (12, true), (12, false), (23, true), (23, false) })
                {
                    var screen = new ScriptedScreen(option);
                    var c = InTown(world, (uint)(option + 1), hour, able, screen);
                    c.State.CurrentCard = number;
                    var next = card.Run(c);
                    Assert.True(next is >= -6 and <= -2 or -0x63 or (>= 1 and <= 365), $"card 0x{number:X} option {option} led to {next}");
                    on.Add(next);
                    // (elsewhere than in the town it is another place's tale)
                    if (next > 0 && c.State.CurrentLocation == MadeUpMap.Hill)
                    {
                        toDo.Enqueue(next);
                    }
                }
            }
        }
        return leads;
    }

    // the cards outside a building that led into it
    private static List<string> CameFrom(Dictionary<int, HashSet<int>> leads, string way)
    {
        // (the cathedral takes no line of a mod's, so it is not among the ways in)
        var cards = way.Length == 0 ? [CathedralByDay.CardNumber] : WayIn.All.Single(w => w.Name == way).Cards(AttachmentTime.Any).ToList();
        return [.. leads.Where(l => l.Value.Overlaps(cards) && !cards.Contains(l.Key)).Select(l => $"0x{l.Key:X}")];
    }

    // out of every card that was met, be it over others, one comes to the main street, or out on the map
    private static void NobodyIsShutIn(Dictionary<int, HashSet<int>> leads)
    {
        var out_ = new HashSet<int> { MainStreet, MainStreetAtNight, CardContext.MapCard };
        while (leads.Where(l => !out_.Contains(l.Key) && l.Value.Overlaps(out_)).Select(l => l.Key).ToList() is { Count: > 0 } more)
        {
            out_.UnionWith(more);
        }
        var shut = leads.Keys.Where(c => !out_.Contains(c)).ToList();
        Assert.True(shut.Count == 0, "no way out of " + string.Join(", ", shut.Select(c => $"0x{c:X}")));
    }

    // the game's number for the question whether the fair is held now (place-query 35)
    private const int Festival = 35;

    /// <summary>
    /// A lord of each kind, and the other one while a city state of a story has the town (docs/MODS.md "otherLord"): the texts always have a
    /// name for him, and another than before. So it is with what a story calls him by himself.
    /// </summary>
    [Theory]
    [InlineData("\"rule\": \"council\"")]
    [InlineData("\"rule\": \"bailiff\"")]
    [InlineData("\"rule\": \"named\", \"names\": { \"leader\": \"Old Duke\", \"ruler\": \"Young Duke\" }")]
    [InlineData("\"rule\": \"council\", \"changesHands\": true, \"names\": { \"leader\": \"Old Duke\", \"ruler\": \"Young Duke\" }")]
    public void TheTextsHaveANameForItsLord(string fields)
    {
        if (Played(fields) is not { } world)
        {
            return;
        }
        var c = InTown(world, 1, 12, able: true, new ScriptedScreen(-1));
        c.LoadCity(MadeUpMap.Hill);
        string Lord(CityState? on)
        {
            c.State.CityStates = on is null ? null : new CityStates(c.State, [on], (_, _) => true, _ => true);
            return TextVariables.Value("CityLordTitle", c)!;
        }
        var taken = new CityState("m", "taken") { Conditions = CityConditions.OtherLord };
        var (before, after) = (Lord(null), Lord(taken));
        Assert.DoesNotContain("CityLordTitle", before + after, StringComparison.Ordinal);
        Assert.NotEqual(before, after);
        Assert.Equal("Bishop of Riga", Lord(taken with { Lord = "Bishop of Riga" }));
        if (fields.Contains("Duke", StringComparison.Ordinal))
        {
            Assert.Equal(("Old Duke", "Young Duke"), (before, after));
        }
    }

    /// <summary>
    /// The worst and the best shop, in the smallest and the greatest town, sell what they have at a price; a better one asks more.
    /// </summary>
    [Fact]
    public void TheWorstAndTheBestShopsSell()
    {
        long Asked(int quality, int size)
        {
            var shops = string.Join(", ", TownSet.ShopWords.Select(s => $"\"{s.Word}\": {quality}"));
            var world = Played($"\"size\": {size}, \"shops\": {{ {shops} }}")!;
            var c = InTown(world, 3, 12, able: true, new ScriptedScreen(-1));
            c.LoadCity(MadeUpMap.Hill);
            var all = 0L;
            foreach (var (number, masks) in new[] { (0, 0x040000FFL), (1, 0x0002C100L), (2, 0x040000FFL), (3, 0x040000FFL), (5, 0x083C0030L), (6, 0x800EL), (8, 0x04000000L) })
            {
                var shop = Trading.Open(c.State, number, null, masks);
                Assert.Equal(quality, shop.Quality);
                var stock = Trading.Stock(c.State, shop);
                Assert.All(stock.Codes, code => Assert.InRange(Trading.BuyPrice(c.State, shop, code), 1, short.MaxValue));
                // the same goods in both
                all += Enumerable.Range(0, CardHarness.World!.Items.Items.Count).Where(i => (c.State.Item(i).Flags & masks) != 0).Sum(i => (long)Trading.BuyPrice(c.State, shop, i));
            }
            return all;
        }
        if (Files is not null)
        {
            Assert.True(Asked(TownSet.BestShop, 8) > Asked(TownSet.WorstShop, 8));
            Assert.True(Asked(TownSet.BestShop, 3) > Asked(TownSet.WorstShop, 3));
        }
    }

    private const int MainStreet = 0x06, MainStreetAtNight = 0x08;

    private static readonly (string Name, CityContents Building, string Way)[] Ways =
    [
        ("square", CityContents.Square, "citySquare"), ("town hall", CityContents.TownHall, "townHall"), ("fortress", CityContents.Fortress, "fortress"), ("cathedral", CityContents.Cathedral, ""),
        ("monastery", CityContents.Monastery, "cityMonastery"), ("university", CityContents.University, "university"), ("slum", CityContents.Slums, "slums"),
    ];
}
