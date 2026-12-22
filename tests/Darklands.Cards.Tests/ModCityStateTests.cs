using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// The mods' city states (docs/MODS.md "City states"): read from mod.json with their problems, started and ended by cards at one place
/// or several, for a time or until ended; and each of the game's menus with a state on: the lines hidden, the shops greyed, the ways out
/// always there, no random draw.
/// </summary>
public sealed class ModCityStateTests
{
    private const string Starts = """{ "cityState": "a" }""";

    private static ModFolder Mod(string state, string effects = Starts, string more = "") => ModFolder.Parse("x", "m", $$"""
        { "cards": [ { "number": 366, "savesAs": 4, "pages": [ { "text": "a", "do": [ {{effects}} ], "next": "previous" } ] } ],
          {{more}} "cityStates": { "a": {{state}} } }
        """);

    private static CityStateEntry Read(string state)
    {
        var mod = Mod(state);
        Assert.Empty(mod.Problems);
        return Assert.Single(mod.CityStates);
    }

    // a game with the mod's states known, and the context its cards run in
    private static (GameState State, CardContext Context) Game(ModFolder mod, int location = 3)
    {
        Assert.Empty(mod.Problems);
        var state = new GameState(new MscRandom(1)) { Party = DefaultParty.Create(7, QuickstartTestNames.All), CurrentLocation = location };
        for (var i = 0; i < CardPlace.PlaceCount; i++)
        {
            state.Locations.Add(new Location { Index = i, ArrivalCard = i < Location.CityCount ? 4 : 0x85 });
        }
        state.CityStates = ModCityStates.Of(state, mod.CityStates, [.. state.Locations.Select(l => new Location { Index = l.Index, ArrivalCard = l.ArrivalCard })], []);
        return (state, new CardContext(state, null!, new ScriptedScreen(0)));
    }

    private static void Do(ModFolder mod, CardContext context)
    {
        foreach (var action in mod.Cards[0].Pages[0].Effects.Actions)
        {
            Assert.True(action.Apply(context));
        }
    }

    private static List<int> On(GameState state) => [.. Enumerable.Range(0, state.Locations.Count).Where(p => state.CityStates!.At(p).Any())];

    [Fact]
    public void AStateIsReadWithEverythingItChanges()
    {
        var read = Read("""
            { "title": "Under siege", "conditions": ["siege", "alert"], "arrival": 366, "prices": { "buy": 250 }, "closedShops": ["merchant", "herbalist"],
              "menus": [ { "at": "citySquare", "hide": ["market"], "text": "The square is empty.", "picture": "xtown" },
                         { "at": "slums", "when": "night", "hide": ["rest"] } ] }
            """);
        Assert.Equal(("m", "a", "Under siege"), (read.Mod, read.Id, read.Title));
        Assert.Equal(CityConditions.Siege | CityConditions.Alert, read.Look.Conditions);
        Assert.Equal((366, new CityPrices(250, 100)), (read.Look.ArrivalCard, read.Look.Prices));
        Assert.Equal(["herbalist", "merchant"], read.Look.ClosedShops.Order());
        // the market's line is on the square's day card only: line 6
        Assert.Equal([(0x12, 1), (0x19, 0), (0x23, 1)], read.Look.Menus.Select(m => (m.Card, m.Hidden.Count)));
        Assert.Equal([6], read.Look.Menus[0].Hidden);
        Assert.Equal(("xtown", "mod:m/city-a-citySquare-1"), (read.Look.Menus[1].Picture, read.Look.Menus[1].OpeningKey));
        Assert.Equal([null, null, false], read.Look.Menus.Select(m => m.ByDay));
    }

    [Theory]
    [InlineData("3", "must be an object")]
    [InlineData("""{ "colour": "red" }""", "not \"colour\"")]
    [InlineData("""{ "conditions": ["uprising"] }""", "precautions, siege, alert, ban, fair")]
    [InlineData("""{ "conditions": ["siege", "siege"] }""", "each once")]
    [InlineData("""{ "arrival": 4 }""", "the mod's own new cards")]
    [InlineData("""{ "prices": { "buy": 49 } }""", "from 50 to 300")]
    [InlineData("""{ "prices": { "buy": 301 } }""", "from 50 to 300")]
    [InlineData("""{ "prices": { "sell": 151 } }""", "from 50 to 150")]
    [InlineData("""{ "closedShops": ["castle"] }""", "\"closedShops\" is a list of these")]
    [InlineData("""{ "menus": [ { "at": "moon", "hide": [] } ] }""", "needs an \"at\"")]
    [InlineData("""{ "menus": [ { "at": "townHall", "when": "night", "hide": ["audience"] } ] }""", "shut at night")]
    [InlineData("""{ "menus": [ { "at": "citySquare", "hide": ["mainStreet"] } ] }""", "can never be hidden")]
    [InlineData("""{ "menus": [ { "at": "inn", "hide": ["recover"] } ] }""", "can never be hidden")]
    [InlineData("""{ "menus": [ { "at": "citySquare", "hide": ["inn"] } ] }""", "of the citySquare's menu: notices, townHall")]
    [InlineData("""{ "menus": [ { "at": "citySquare" } ] }""", "changes nothing")]
    [InlineData("""{ "menus": [ { "at": "citySquare", "text": " " } ] }""", "\"text\" is the words")]
    [InlineData("""{ "menus": [ { "at": "citySquare", "lightText": true, "hide": ["market"] } ] }""", "go with a \"picture\"")]
    public void WhatCannotBeUsedIsSaid(string state, string problem) => Assert.Contains(problem, Assert.Single(Mod(state).Problems), StringComparison.Ordinal);

    [Theory]
    [InlineData("""{ "cityState": "b" }""", "must name one of the mod's \"cityStates\" (a)")]
    [InlineData("""{ "cityState": "a", "at": [] }""", "a list of places")]
    [InlineData("""{ "cityState": "a", "for": 3 }""", "\"for\" must be")]
    [InlineData("""{ "endCityState": "a", "for": { "days": 3 } }""", "goes with")]
    [InlineData("""{ "set": "a", "to": true }""", "begins with \"cityState\"")]
    public void AnEffectThatCannotBeUsedIsSaid(string effect, string problem) =>
        Assert.Contains(problem, Assert.Single(Mod("{ }", effect).Problems), StringComparison.Ordinal);

    [Fact]
    public void TheAuthorIsWarnedOfWhatWouldSurpriseHim()
    {
        Assert.Contains(Mod("{ }", """{ "endCityState": "a" }""").Warnings, w => w.Contains("never begins", StringComparison.Ordinal));
        Assert.Contains(Mod("""{ "conditions": ["siege", "precautions"] }""").Warnings, w => w.Contains("the siege is what shows", StringComparison.Ordinal));
        Assert.DoesNotContain(Mod("""{ "arrival": 366 }""").Warnings, w => w.Contains("arrival", StringComparison.Ordinal));
        Assert.Contains(Mod("{ }", more: """ "state": { "A": { "kind": "flag" } }, """).Problems, p => p.Contains("already has a value of that name", StringComparison.Ordinal));
    }

    [Fact]
    public void AStateBeginsHereElsewhereOrInAListAndEndsByItselfOrByACard()
    {
        var here = Mod("{ }");
        var (state, context) = Game(here);
        Do(here, context);
        Assert.Equal([3], On(state));

        var list = Mod("{ }", """{ "cityState": "a", "at": ["city:7", "place:200"], "for": { "days": 2 } }""");
        (state, context) = Game(list);
        Do(list, context);
        Assert.Equal([7, 200], On(state));
        state.Date = state.Date.AddHours(47);
        Assert.Equal([7, 200], On(state));
        state.Date = state.Date.AddHours(1);
        Assert.Empty(On(state));

        var ended = Mod("{ }", """{ "cityState": "a", "at": ["city:7", "city:8", "city:9"] }, { "endCityState": "a", "at": "city:8" }""");
        (state, context) = Game(ended);
        Do(ended, context);
        Assert.Equal([7, 9], On(state));
        var all = Mod("{ }", """{ "cityState": "a", "at": ["city:7", "city:8"] }, { "endCityState": "a", "at": "everywhere" }""");
        (state, context) = Game(all);
        Do(all, context);
        Assert.Empty(On(state));
        Assert.Equal(new MscRandom(1).NextRaw(), state.Random.NextRaw());
    }

    [Fact]
    public void AConditionReadsAStateAndNoModMeansNoLayer()
    {
        var mod = Mod("{ }", more: """ "encounters": [ { "card": 366, "terrain": ["road"], "if": "state.a(city:7)" } ], """);
        var (state, context) = Game(mod);
        var asked = Assert.Single(mod.Encounters).If!;
        Assert.False(asked.Holds(context));
        ModStates.Of(state, "m").Write("a", 7, 1, null);
        Assert.True(asked.Holds(context));
        Assert.Null(ModCityStates.Of(state, [], [], []));
    }

    [Fact]
    public void AVillageTakesAStateAndTheGamesStoryWinsThere()
    {
        var mod = Mod("""{ "arrival": 366 }""", """{ "cityState": "a", "at": "place:200" }""");
        var (state, context) = Game(mod);
        Do(mod, context);
        Assert.Equal(366, state.CityStates!.ArrivalCard(200));
        state.Locations[200].ArrivalCard = 0xB0;
        Assert.Null(state.CityStates.ArrivalCard(200));
    }

    /// <summary>
    /// The table of the menus' lines against the player's files: every way in is in it, every line it names is an option line of each text
    /// the card shows with its menu, the numbers stay in the block, and each menu keeps a way out.
    /// </summary>
    [Fact]
    public void EveryMenuIsInTheTableAndKeepsAWayOut()
    {
        foreach (var card in WayIn.All.SelectMany(w => w.Cards(AttachmentTime.Any)))
        {
            var lines = CityMenuLines.OfCard[card];
            Assert.Equal(lines.Count, lines.Select(l => l.Name).Distinct().Count());
            Assert.Equal(lines.Sum(l => l.Lines.Length), lines.SelectMany(l => l.Lines).Distinct().Count());
            Assert.Contains(lines, l => l.Kept is not null);
            Assert.All(lines, l => Assert.True(l.Shop is null || ShopKinds.Closable.Contains(l.Shop)));
            Assert.All(lines, l => Assert.True(l.Kept is null || l.Shop is null));
        }
        Assert.Equal(WayIn.All.SelectMany(w => w.Cards(AttachmentTime.Any)).Order(), CityMenuLines.OfCard.Keys.Order());
    }

    /// <summary>The table of docs/MODS.md "City states" says what the program does: each menu's lines, those that stay, and why.</summary>
    [Fact]
    public void TheDocumentsTableIsTheProgramsOwn()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Darklands.slnx")))
        {
            root = root.Parent;
        }
        var document = File.ReadAllLines(Path.Combine(root!.FullName, "docs", "MODS.md"));
        static string Row(string menu, IReadOnlyList<CityMenuLine> lines) =>
            $"| {menu} | {string.Join(", ", lines.Where(l => l.Kept is null).Select(l => $"`{l.Name}`{(l.Shop is null ? "" : " ($)")}"))}"
            + $" | {string.Join("; ", lines.Where(l => l.Kept is not null).Select(l => $"{l.Words}: {l.Kept}"))} |";
        foreach (var way in WayIn.All)
        {
            var day = CityMenuLines.OfCard[way.DayCard];
            var night = CityMenuLines.OfCard[way.NightCard ?? way.DayCard];
            // one row for both cards when their lines have the same names
            if (day.Select(l => l.Name).Order().SequenceEqual(night.Select(l => l.Name).Order()))
            {
                Assert.Contains(Row($"`{way.Name}`", day), document);
                continue;
            }
            Assert.Contains(Row($"`{way.Name}`, by day", day), document);
            Assert.Contains(Row($"`{way.Name}`, at night", night), document);
        }
    }

    /// <summary>
    /// Each menu with a state that hides all that can be hidden and closes every shop: the card goes on by one of the lines kept, the kept
    /// lines are as without the state, and the generator stands where it stood when the state changes nothing.
    /// </summary>
    [Fact]
    public void WithEverythingHiddenEachMenuStillLeadsAwayAndAnEmptyStateChangesNothing()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        foreach (var way in WayIn.All)
        {
            foreach (var card in way.Cards(AttachmentTime.Any))
            {
                foreach (var hour in new[] { 12, 23 })
                {
                    var named = CityMenuLines.OfCard[card];
                    (int Next, int Draw, List<string> Log, IReadOnlyList<OptionState> First) Run(CityState? on)
                    {
                        var country = CardHarness.World!.CreateLocations().FirstOrDefault(l => l.Index >= Location.CityCount && l.ArrivalCard == card);
                        var state = CardHarness.NewGame(7, location: country?.Index ?? 3);
                        state.Date = state.Date with { Hour = (short)hour };
                        state.CurrentCard = card;
                        state.CityStates = on is null ? null : new CityStates(state, [on], (_, _) => true, _ => true);
                        var screen = new ScriptedScreen(-1);
                        var next = new CardRegistry().Find(card)!.Run(new CardContext(state, CardHarness.World!, screen) { PersonalNames = CardHarness.PersonalNames });
                        return (next, state.Random.Below(1000), screen.Log, screen.FirstOptions ?? []);
                    }
                    var plain = Run(null);
                    var empty = Run(new CityState("m", "a") { Menus = [new CityMenu(card, null)] });
                    Assert.Equal((plain.Next, plain.Draw), (empty.Next, empty.Draw));
                    Assert.Equal(plain.Log, empty.Log);

                    var bare = Run(new CityState("m", "a")
                    {
                        ClosedShops = ShopKinds.Closable.ToHashSet(),
                        // the kept lines asked for too: the engine leaves them whatever a state says
                        Menus = [new CityMenu(card, null) { Hidden = named.SelectMany(l => l.Lines).ToHashSet() }],
                    });
                    foreach (var line in named)
                    {
                        foreach (var k in line.Lines.Where(k => k < plain.First.Count))
                        {
                            Assert.Equal(line.Kept is not null ? plain.First[k] : OptionState.Hidden, bare.First[k]);
                        }
                    }
                    Assert.True(plain.First.Count == 0 || named.Any(l => l.Kept is not null && l.Lines.Any(k => k < bare.First.Count && bare.First[k] == OptionState.Enabled)),
                        $"card {card} at {hour}: no way out");

                    var shut = Run(new CityState("m", "a") { ClosedShops = ShopKinds.Closable.ToHashSet() });
                    foreach (var line in named)
                    {
                        foreach (var k in line.Lines.Where(k => k < plain.First.Count))
                        {
                            Assert.Equal(line.Shop is not null && plain.First[k] == OptionState.Enabled ? OptionState.Shown : plain.First[k], shut.First[k]);
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void AShopReachedAnotherWayIsClosedToo()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = CardHarness.NewGame(7, location: 3);
        state.CurrentCard = 0x15;
        state.CityStates = new CityStates(state, [new CityState("m", "a") { ClosedShops = new HashSet<string> { ShopKinds.Merchant } }], (_, _) => true, _ => true);
        var screen = new ScriptedScreen(-1);
        var context = new CardContext(state, CardHarness.World!, screen);
        context.Barter(1, 0x2C100);
        Assert.StartsWith("tell ", Assert.Single(screen.Log), StringComparison.Ordinal);
        Assert.Contains("closed", screen.Log[0], StringComparison.Ordinal);
    }
}
