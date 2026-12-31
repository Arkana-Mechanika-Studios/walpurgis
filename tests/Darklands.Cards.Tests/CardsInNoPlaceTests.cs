using System.Collections.Concurrent;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Events;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// A mod's card met on the road may lead to any card of the game, with the party in no place. None may end the program: a card that needs a
/// place (<see cref="CardsThatNeedAPlace"/>) is not started, and the party goes back to the map. The game's own play never comes to one so.
/// </summary>
public sealed class CardsInNoPlaceTests
{
    private const int Map = CardDispatcher.OverlandMap;

    private const int MainStreet = 0x06, CityRuler = 0x2B;

    /// <summary>What the map leaves behind for a card met on the road (MapLeaveMode).</summary>
    private const int FromTheRoad = 3;

    /// <summary>How often each card is run, each time with other choices, luck, quests and things in the packs.</summary>
    private const int Runs = 300;

    // the player never leaves this menu: a run ends there (a card that comes back to itself until something else is chosen)
    private sealed class AskedTooOften : Exception;

    /// <summary>A player who chooses any line offered, sixty times at most.</summary>
    private sealed class AnyLine(Random random) : QuietScreen
    {
        private int _asked;

        protected override int Choose(IReadOnlyList<OptionState> options)
        {
            var offered = Enumerable.Range(0, options.Count).Where(i => options[i] == OptionState.Enabled).ToList();
            return ++_asked > 60 || offered.Count == 0 ? throw new AskedTooOften() : offered[random.Next(offered.Count)];
        }
    }

    // a game in no place, the city it was in last still in memory (the game keeps a city's record until the next), with whatever may be under
    // way
    private static CardContext InNoPlace(int card, uint seed, bool aDragon = false)
    {
        var r = new Random((int)seed * 1000 + card);
        var s = CardHarness.NewGame(seed);
        if (aDragon || r.Next(2) == 0)
        {
            Quests.StartDragon(s);
            s.Events.Update(-1, -1, EventKinds.LocationFact, 4, r.Next(5), Quests.Dragon, EventUpdate.Add);
            if (!aDragon && r.Next(3) == 0)
            {
                Quests.Resolve(s, Quests.Dragon, -1);
            }
        }
        if (r.Next(2) == 0)
        {
            Quests.StartSabbat(s);
        }
        if (r.Next(2) == 0)
        {
            Quests.StartMine(s);
        }
        s.Date = s.Date with { Hour = (short)r.Next(24), Day = (short)r.Next(1, 29), Month = (short)r.Next(12) };
        s.Party.Fame = r.Next(1000);
        foreach (var member in s.Party.Slots)
        {
            Array.Fill(member.Saints.Bytes, (byte)0xFF);
            member.Attributes[6] = 90;
        }
        // a player's game: the faithful one refuses no card
        s.Behaviour = OriginalBehaviour.Original;
        s.Data = CardHarness.World!;
        s.CurrentLocation = r.Next(Core.World.Location.CityCount);
        _ = s.City;
        s.CurrentLocation = GameState.Wilderness;
        s.CurrentCard = card;
        // the cards before, by which a few tell who speaks: a city's ruler, or any
        s.PreviousCard = r.Next(4) == 0 ? CityRuler : r.Next(CardRegistry.LastOriginalCard);
        var c = new CardContext(s, CardHarness.World!, new AnyLine(r))
        {
            PersonalNames = CardHarness.PersonalNames, Battle = (_, _, _) => r.Next(5), SaintPrayer = (_, _) => r.Next(3) - 1,
            Rolls = (below, drawn) => r.Next(3) == 0 ? 0 : r.Next(3) == 0 ? below - 1 : drawn,
        };
        c.SavedCard = r.Next(CardRegistry.LastOriginalCard);
        c.GuildCode = 1 << r.Next(6);
        for (var item = 0; item < s.Data.ItemDefinitions.Count; item++)
        {
            if (r.Next(4) == 0)
            {
                c.AddItems(0, item, 1);
            }
        }
        return c;
    }

    /// <summary>
    /// Every card of the game, started in no place by the main loop: none fails, and one that needs a place does nothing at all.
    /// </summary>
    [Fact]
    public void NoCardFailsInNoPlace()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var cards = new CardRegistry();
        var failed = new ConcurrentDictionary<string, int>();
        Parallel.ForEach(cards.Original.Keys, new ParallelOptions { MaxDegreeOfParallelism = 4 }, number =>
        {
            for (var seed = 1u; seed <= Runs; seed++)
            {
                var c = InNoPlace(number, seed);
                var refused = new List<int>();
                c.CardRefused = refused.Add;
                // the same game with nothing but the step to the map
                var toTheMap = InNoPlace(number, seed).State;
                CardDispatcher.FinishPass(toTheMap, Map);
                try
                {
                    var next = new CardDispatcher(cards).RunCard(c);
                    if (CardsThatNeedAPlace.Contains(number)
                        && (next != Map || c.State.CurrentCard != Map || c.State.CurrentLocation != GameState.Wilderness || c.State.Date != toTheMap.Date
                            || ((MscRandom)c.State.Random).State != ((MscRandom)toTheMap.Random).State || !refused.SequenceEqual([number])
                            || ((QuietScreen)c.Screen).Blocks.Count > 0))
                    {
                        failed.TryAdd($"card 0x{number:X} was not refused as it should", 1);
                    }
                    else if (!CardsThatNeedAPlace.Contains(number) && refused.Count > 0)
                    {
                        failed.TryAdd($"card 0x{number:X} was refused", 1);
                    }
                }
                catch (AskedTooOften)
                {
                    // the menu came back for ever, which is no fault of the place
                }
                catch (Exception e) when (e is ArgumentException or IndexOutOfRangeException or NullReferenceException or InvalidOperationException)
                {
                    failed.TryAdd($"card 0x{number:X} {cards.Original[number].GetType().Name}: {e.GetType().Name} {e.StackTrace?.Split('\n')[0].Trim()}", 1);
                }
            }
        });
        Assert.True(failed.IsEmpty, string.Join("\n", failed.Keys.Order(StringComparer.Ordinal)));
    }

    /// <summary>The list holds no card in vain: each of them, run without the refusal, fails in no place.</summary>
    [Fact]
    public void EveryCardOfTheListNeedsAPlace()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var cards = new CardRegistry().Original;
        var inVain = CardsThatNeedAPlace.All.AsParallel().WithDegreeOfParallelism(4)
            .Where(number => !Enumerable.Range(1, Runs).Any(seed => Fails(cards[number], InNoPlace(number, (uint)seed)))).ToList();
        Assert.True(inVain.Count == 0, string.Join(", ", inVain.Order().Select(n => $"0x{n:X} {cards[n].GetType().Name}")));
    }

    private static bool Fails(Card card, CardContext c)
    {
        try
        {
            card.Run(c);
            return false;
        }
        catch (AskedTooOften)
        {
            return false;
        }
        catch (ArgumentOutOfRangeException)
        {
            return true;
        }
    }

    /// <summary>
    /// The game's own play stays as it is: from every card it can start in the open country, through every card these lead to with the party
    /// still in no place, none is a card of the list. So the refusal is never asked for without a mod.
    /// </summary>
    [Fact]
    public void TheGamesOwnWaysNeverComeToOne()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var cards = new CardRegistry().Original;
        var toDo = new Queue<int>(CardsThatNeedAPlace.MetOnTheRoad);
        var seen = new HashSet<int>();
        while (toDo.TryDequeue(out var number))
        {
            if (!cards.TryGetValue(number, out var card) || !seen.Add(number))
            {
                continue;
            }
            Assert.False(CardsThatNeedAPlace.Contains(number), $"the game itself comes to card 0x{number:X} {card.GetType().Name} from the open country");
            for (var seed = 1u; seed <= Runs; seed++)
            {
                // on the road the cards that remember another remember the map, and the dragon's cards are met while there is one
                var c = InNoPlace(number, seed, aDragon: true);
                c.State.MapLeaveMode = FromTheRoad;
                c.State.PreviousCard = c.State.SavedCard = c.State.SavedCard2 = Map;
                try
                {
                    var next = card.Run(c);
                    if (c.State.Here is null)
                    {
                        toDo.Enqueue(next);
                    }
                }
                catch (AskedTooOften)
                {
                    // the menu came back for ever: it leads nowhere
                }
            }
        }
        Assert.Contains(0x88, seen);
    }

    /// <summary>
    /// A mod's card met on the road that leads to the city's main street, and one laid over the main street that hands on to the game's: with
    /// no place near, the party is back on the map, the encounter over; in a city the street opens.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AModsCardLeadsToTheMainStreet(bool laidOver)
    {
        const string onTheRoad = """{ "number": 366, "savesAs": 12, "pages": [ { "id": "a", "text": "A.", "next": 6 } ] }""";
        const string street = """, { "number": 6, "overrides": true, "pages": [ { "id": "b", "text": "B.", "next": "original" } ] }""";
        if (!CardHarness.Available)
        {
            return;
        }
        foreach (var inACity in new[] { false, true })
        {
            var folder = Folder($"\"cards\": [ {onTheRoad}{(laidOver ? street : "")} ]");
            Assert.Empty(folder.Problems);
            var cards = new CardRegistry();
            foreach (var card in folder.Cards)
            {
                cards.Register(new DataCard(card.Number, card.Name, card.Picture, card.Pages, card.Texts, card.Overrides ? cards.Find(card.Number) : null), folder.Source,
                    card.Overrides, card.SavedCard ?? Map);
            }
            var c = InNoPlace(366, 1);
            var refused = new List<int>();
            c.CardRefused = refused.Add;
            c.State.CurrentLocation = inACity ? 3 : GameState.Wilderness;
            ModStates.SetEncounterUnderWay(c.State, true);
            var dispatcher = new CardDispatcher(cards);
            Assert.Equal(MainStreet, dispatcher.RunCard(c));
            if (inACity)
            {
                c.State.City.CitySize = 4;
                dispatcher.RunCard(c);
                Assert.Empty(refused);
                Assert.Equal(3, c.State.CurrentLocation);
            }
            else
            {
                Assert.Equal(Map, dispatcher.RunCard(c));
                Assert.Equal([MainStreet], refused);
                Assert.Equal((Map, GameState.Wilderness, false), (c.State.CurrentCard, c.State.CurrentLocation, ModStates.EncounterUnderWay(c.State)));
            }
        }
    }

    /// <summary>
    /// The refusal is our program's safety, not the original's: every rule set a player can choose has it, with a mod's card on the way and
    /// without one, and the faithful game of the testers and oracles does not. There the card runs, and fails for want of the place.
    /// </summary>
    [Theory]
    [InlineData(RulePreset.Faithful, false)]
    [InlineData(RulePreset.Original, true)]
    [InlineData(RulePreset.Fixed, true)]
    [InlineData(RulePreset.Restored, true)]
    public void OnlyTheFaithfulGameStartsSuchACard(RulePreset rules, bool refuses)
    {
        Assert.Equal(refuses, RulePresets.Offered.Contains(rules));
        if (!CardHarness.Available)
        {
            return;
        }
        foreach (var byAMod in new[] { false, true })
        {
            var cards = new CardRegistry();
            if (byAMod)
            {
                // laid over the street, and handing on to the game's own card
                var mod = Folder(""" "cards": [ { "number": 6, "overrides": true, "pages": [ { "id": "b", "text": "B.", "next": "original" } ] } ]""");
                Assert.Empty(mod.Problems);
                var card = Assert.Single(mod.Cards);
                cards.Register(new DataCard(card.Number, card.Name, card.Picture, card.Pages, card.Texts, cards.Find(card.Number)), mod.Source, card.Overrides, Map);
            }
            var c = InNoPlace(MainStreet, 1);
            c.State.Behaviour = OriginalBehaviour.Of(rules);
            var refused = new List<int>();
            c.CardRefused = refused.Add;
            var dispatcher = new CardDispatcher(cards);
            if (refuses)
            {
                Assert.Equal(Map, dispatcher.RunCard(c));
                Assert.Equal([MainStreet], refused);
            }
            else
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => dispatcher.RunCard(c));
                Assert.Empty(refused);
            }
        }
    }

    /// <summary>
    /// The check (the game's and the Workshop's) warns of a way from the open country to such a card, where it can know it.
    /// </summary>
    [Theory]
    [InlineData("""{ "text": "...go.", "next": 6 }""", true)]
    [InlineData("""{ "text": "...go.", "next": 367 }""", true)]
    [InlineData("""{ "text": "...go.", "next": 12 }""", false)]
    [InlineData("""{ "text": "...go.", "next": 260 }""", false)]
    [InlineData("""{ "text": "...go.", "if": "inCity", "next": 6 }""", false)]
    [InlineData("""{ "text": "...go.", "if": "fame > 3", "next": 6 }""", true)]
    public void TheCheckWarnsOfAWayFromTheRoad(string option, bool told)
    {
        var cards = $$"""
            "cards": [
              { "number": 366, "savesAs": 12, "pages": [ { "id": "a", "text": "A.", "options": [ {{option}}, { "text": "...stay.", "next": 12 } ] } ] },
              { "number": 367, "savesAs": 12, "pages": [ { "id": "b", "text": "B.", "next": 133 } ] } ]
            """;
        foreach (var (way, onTheRoad) in new[]
        {
            ("""  "encounters": [ { "card": 366, "terrain": ["woods"] } ],""", true),
            ("""  "encounters": [ { "card": 366, "terrain": ["woods"], "if": "inCity" } ],""", false),
            ("""  "mapEvents": [ { "id": "hermit", "at": [152, 410], "card": 366 } ],""", true),
            ("""  "events": [ { "id": "feast", "on": { "day": 24, "month": 6 }, "card": 366, "where": "road" } ],""", true),
            ("""  "events": [ { "id": "feast", "on": { "day": 24, "month": 6 }, "card": 366, "where": "city" } ],""", false),
            ("""  "attachments": [ { "at": "church", "card": 366, "text": "...look." } ],""", false),
        })
        {
            var mod = Folder(way + cards);
            Assert.True(mod.Problems.Count == 0, string.Join("\n", mod.Problems));
            Assert.True((told && onTheRoad) == Warned(mod), $"{way}\n{string.Join("\n", mod.Warnings)}");
        }
    }

    /// <summary>
    /// A question for the place, on a page or an option, is answered as the open country answers it: the check follows the way taken there
    /// and no other, also through a page; where more than the place decides, it follows both.
    /// </summary>
    [Theory]
    [InlineData("\"inCity\"", 12, 6, true)]
    [InlineData("\"inCity\"", 6, 12, false)]
    [InlineData("\"not inCity\"", 6, 12, true)]
    [InlineData("\"not inCity\"", 12, 6, false)]
    [InlineData("\"citySize >= 5\"", 12, 6, true)]
    [InlineData("\"citySize >= 5\"", 6, 12, false)]
    [InlineData("\"max(citySize, 1) < 2\"", 12, 6, false)]
    [InlineData("\"hasBuilding(Cathedral)\"", 6, 12, false)]
    [InlineData("\"at(city:3)\"", 6, 12, false)]
    [InlineData("\"at(city:3)\"", 12, 6, true)]
    [InlineData("\"inCity and fame > 5\"", 6, 12, false)]
    [InlineData("\"inCity and fame > 5\"", 12, 6, true)]
    [InlineData("\"inCity or fame > 5\"", 6, 12, true)]
    [InlineData("\"inCity or fame > 5\"", 12, 6, true)]
    [InlineData("\"fame > 5\"", 12, 6, true)]
    public void TheCheckAnswersAQuestionForThePlace(string condition, int next, int otherwise, bool told)
    {
        // straight from the card's first page, and through a page of text
        var branch = $$"""{ "id": "a", "if": {{condition}}, "next": {{next}}, "otherwise": {{otherwise}} }""";
        var through = $$"""
            { "id": "a", "if": {{condition}}, "next": "yes", "otherwise": "no" },
            { "id": "yes", "text": "Yes.", "next": {{next}} }, { "id": "no", "text": "No.", "next": {{otherwise}} }
            """;
        foreach (var pages in new[] { branch, through })
        {
            Assert.Equal(told, WarnedOnTheRoad($$"""{ "number": 366, "savesAs": 12, "pages": [ {{pages}} ] }"""));
        }
        // an option has no other way: it is not shown
        var option = $$"""{ "text": "...go.", "if": {{condition}}, "next": {{next}} }, { "text": "...stay.", "next": 12 }""";
        Assert.Equal(told && next == MainStreet, WarnedOnTheRoad($$"""{ "number": 366, "savesAs": 12, "pages": [ { "id": "a", "text": "A.", "options": [ {{option}} ] } ] }"""));
    }

    /// <summary>The advice fits the page: one that asks for the city already is told of its other way, not to ask.</summary>
    [Theory]
    [InlineData("""{ "id": "a", "if": "inCity", "next": 12, "otherwise": 6 }""", "lead it back to the map (12)")]
    [InlineData("""{ "id": "a", "text": "A.", "next": 6 }""", "ask for it: \"if\": \"inCity\"")]
    public void TheCheckAdvisesWhatThePageLacks(string page, string advice)
    {
        var mod = Folder($$""" "encounters": [ { "card": 366, "terrain": ["woods"] } ], "cards": [ { "number": 366, "savesAs": 12, "pages": [ {{page}} ] } ]""");
        Assert.Contains(advice, Assert.Single(mod.Warnings, w => w.Contains("can come up in the open country", StringComparison.Ordinal)), StringComparison.Ordinal);
    }

    /// <summary>
    /// A mod's card laid over one of the game's road cards is met on the road without an encounter of the mod; one over a street is not.
    /// </summary>
    [Theory]
    [InlineData(260, "6", true)]
    [InlineData(260, "\"original\"", false)]
    [InlineData(6, "133", false)]
    public void TheCheckStartsFromTheGamesRoadCardsLaidOver(int laidOver, string next, bool told)
    {
        var mod = Folder($$""" "cards": [ { "number": {{laidOver}}, "overrides": true, "pages": [ { "id": "a", "text": "A.", "next": {{next}} } ] } ]""");
        Assert.True(mod.Problems.Count == 0, string.Join("\n", mod.Problems));
        Assert.Equal(told, Warned(mod));
    }

    /// <summary>The log names a refused card by its number, and by its name where it has one.</summary>
    [Fact]
    public void TheLogNamesARefusedCard()
    {
        Assert.StartsWith("card 6 ($MainS01) needs a place", CardsThatNeedAPlace.RefusalForTheLog(MainStreet), StringComparison.Ordinal);
        foreach (var number in CardsThatNeedAPlace.All)
        {
            Assert.DoesNotContain("()", CardsThatNeedAPlace.RefusalForTheLog(number), StringComparison.Ordinal);
        }
        Assert.StartsWith("card 89 needs a place", CardsThatNeedAPlace.RefusalForTheLog(89), StringComparison.Ordinal);
    }

    /// <summary>
    /// No card divides by a city's size of 0, which a mod's cities.json can give (the game's cities are 3 to 8): each card runs there, over
    /// and over, and the alchemist asks what he would in a city of size 1.
    /// </summary>
    [Fact]
    public void NoCardDividesByACityOfSizeNothing()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var cards = new CardRegistry().Original;
        var failed = new ConcurrentDictionary<string, int>();
        Parallel.ForEach(cards.Keys, new ParallelOptions { MaxDegreeOfParallelism = 4 }, number =>
        {
            for (var seed = 1u; seed <= Runs; seed++)
            {
                try
                {
                    cards[number].Run(InACity(number, seed, size: 0));
                }
                catch (AskedTooOften)
                {
                    // the menu came back for ever, which is no fault of the size
                }
                catch (DivideByZeroException e)
                {
                    failed.TryAdd($"card 0x{number:X} {cards[number].GetType().Name}: {e.StackTrace?.Split('\n')[0].Trim()}", 1);
                }
            }
        });
        Assert.True(failed.IsEmpty, string.Join("\n", failed.Keys.Order(StringComparer.Ordinal)));

        const int alchemist = 0x53;
        var (none, one) = (InACity(alchemist, 1, size: 0), InACity(alchemist, 1, size: 1));
        cards[alchemist].Run(none);
        cards[alchemist].Run(one);
        Assert.Equal(one.Variables.Money, none.Variables.Money);
        Assert.Equal(((MscRandom)one.State.Random).State, ((MscRandom)none.State.Random).State);
    }

    // the game of InNoPlace, but in a city, and one of this size
    private static CardContext InACity(int card, uint seed, int size)
    {
        var c = InNoPlace(card, seed);
        c.State.Data = new CitiesOfASize(CardHarness.World!, size);
        c.State.CurrentLocation = (int)seed % Core.World.Location.CityCount;
        c.State.City = c.State.Data.LoadCity(c.State.CurrentLocation);
        return c;
    }

    /// <summary>The game's data with every city of one size, as a mod's cities.json may have it: a battle reads the record again.</summary>
    private sealed class CitiesOfASize(Core.World.IGameData game, int size) : Core.World.IGameData
    {
        public IReadOnlyList<Core.Items.ItemDefinition> ItemDefinitions => game.ItemDefinitions;

        public byte[]? WorldMapFile() => game.WorldMapFile();

        public Core.World.CityRecord LoadCity(int city)
        {
            var record = game.LoadCity(city);
            record.CitySize = size;
            return record;
        }
    }

    // whether the check warns when this card is met in the woods
    private static bool WarnedOnTheRoad(string card)
    {
        var mod = Folder($$""" "encounters": [ { "card": 366, "terrain": ["woods"] } ], "cards": [ {{card}} ]""");
        Assert.True(mod.Problems.Count == 0, string.Join("\n", mod.Problems));
        return Warned(mod);
    }

    private static bool Warned(ModFolder mod) => mod.Warnings.Any(w => w.Contains("can come up in the open country", StringComparison.Ordinal));

    // a mod of these parts of a mod.json, read from a folder of its own
    private static ModFolder Folder(string parts)
    {
        var folder = Path.Combine(TempCopies.Create("rw-no-place-"), "on-the-road");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "mod.json"), $$"""{ "id": "on-the-road", "name": "On the road", "version": "1.0.0", {{parts}} }""");
        return ModFolder.From(ModFolders.Read(folder));
    }
}
