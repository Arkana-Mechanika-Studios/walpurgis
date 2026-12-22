using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Randomness;
using Darklands.Core.Time;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Cards.Tests;

/// <summary>
/// The mods' events on a date (docs/MODS.md "Events on a date"): read from mod.json with their problems; due on a day of the year, a
/// saint's feast, around Easter, after a quest's start or at its deadline, or when a card asked for them; shown once for each date;
/// missed yearly ones for a week; at a menu, between its rounds and on the map; back to the menu as it was; and never a random draw.
/// </summary>
public sealed class ModEventTests
{
    private const string Cards = """
        "quests": { "delivery": { "title": "A letter", "journal": { "start": "Carry it." } } },
        "cards": [ { "number": 366, "savesAs": 2, "pages": [ { "text": "a", "next": "previous" } ] },
                   { "number": 367, "savesAs": 2, "pages": [ { "text": "b", "next": "previous" } ] } ]
        """;

    private static ModFolder Mod(string events) => ModFolder.Parse("x", "m", $$"""{ {{Cards}}, "events": [ {{events}} ] }""");

    private static IReadOnlyList<EventEntry> Entries(string events)
    {
        var mod = Mod(events);
        Assert.Empty(mod.Problems);
        return mod.Events;
    }

    // a game in a city on a day of the year at an hour, with the events
    private static (GameState State, ModEvents Events) Game(string events, int dayOfYear = 100, int hour = 12, int year = 1401, int location = 3)
    {
        var state = new GameState(new MscRandom(1)) { Party = DefaultParty.Create(7, QuickstartTestNames.All), CurrentLocation = location, PreviousCard = 6 };
        GoTo(state, dayOfYear, hour, year);
        return (state, new ModEvents(Entries(events), new CardContext(state, null!, new ScriptedScreen(0))));
    }

    private static void GoTo(GameState state, int dayOfYear, int hour, int year = 1401)
    {
        state.Date = new GameDate((short)hour, 1, 0, (short)year).AddHours((dayOfYear - 1) * GameDate.HoursPerDay);
        Assert.Equal(dayOfYear, state.Date.DayOfYear);
    }

    private const int Square = 0x12;

    [Fact]
    public void EasterIsTheJulianCalendars()
    {
        // Easter Sundays of the time, from the published tables
        foreach (var (year, month, day) in new[] { (1401, 4, 3), (1402, 3, 26), (1403, 4, 15), (1404, 3, 30), (1415, 3, 31), (1453, 4, 1) })
        {
            Assert.Equal(new GameDate(0, (short)day, (short)(month - 1), 0).DayOfYear, EventDay.AroundEaster.EasterOf(year));
        }
    }

    [Fact]
    public void AYearlyEventComesOnItsDayOnceAndAgainTheNextYear()
    {
        // 24 June: day 175
        var (state, events) = Game("""{ "id": "midsummer", "on": { "day": 24, "month": 6 }, "card": 366 }""", dayOfYear: 174);
        Assert.Null(events.AtMenu(Square));
        GoTo(state, 175, 5);
        Assert.Null(events.AtMenu(Square));
        GoTo(state, 175, 6);
        Assert.Equal(366, events.AtMenu(Square));
        // shown: not again that day or that week, and again the next year
        Assert.Null(events.AtMenu(Square));
        GoTo(state, 180, 12);
        Assert.Null(events.AtMenu(Square));
        GoTo(state, 175, 23, 1402);
        Assert.Equal(366, events.AtMenu(Square));
    }

    [Fact]
    public void AMissedYearlyEventComesForAWeekAndAOneOffHoweverLate()
    {
        var (state, events) = Game("""{ "id": "fair", "on": { "day": 31, "month": 12 }, "card": 366 }""", dayOfYear: 360);
        // over the turn of the year: 31 December is day 365; six days later it still comes, seven days later no more
        GoTo(state, 7, 5, 1402);
        Assert.NotNull(events.AtMenu(Square));
        (state, events) = Game("""{ "id": "fair", "on": { "day": 31, "month": 12 }, "card": 366 }""", dayOfYear: 360);
        GoTo(state, 7, 6, 1402);
        Assert.Null(events.AtMenu(Square));

        (state, events) = Game("""{ "id": "comet", "on": { "day": 1, "month": 3, "year": 1402 }, "card": 366 }""");
        GoTo(state, 200, 12);
        Assert.Null(events.AtMenu(Square));
        GoTo(state, 10, 12, 1404);
        Assert.Equal(366, events.AtMenu(Square));
        Assert.Null(events.AtMenu(Square));

        (state, events) = Game("""{ "id": "short", "on": { "day": 1, "month": 3, "year": 1402 }, "within": { "days": 2 }, "card": 366 }""");
        GoTo(state, 62, 12, 1402);
        Assert.Null(events.AtMenu(Square));
    }

    /// <summary>A mod added to a game under way does not bring up what fell due before it was there.</summary>
    [Fact]
    public void WhatFellDueBeforeTheGameKnewTheEventIsPast()
    {
        var (state, events) = Game("""{ "id": "fair", "on": { "day": 24, "month": 6 }, "card": 366 }""", dayOfYear: 176);
        Assert.Null(events.AtMenu(Square));
        GoTo(state, 175, 6, 1402);
        Assert.Equal(366, events.AtMenu(Square));
        // an update of the mod drops the event: what was remembered of it goes
        _ = new ModEvents(Entries("""{ "id": "other", "card": 366 }"""), new CardContext(state, null!, new ScriptedScreen(0)));
        Assert.True(ModStates.Of(state, "m").Events.IsEmpty);
    }

    [Fact]
    public void AFeastFollowsTheSaintsTableAndEasterItsYear()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var feast = CardHarness.World!.Saint(22).FeastDay;
        var state = CardHarness.NewGame(location: 3);
        GoTo(state, 1, 7);
        var entries = Entries("""{ "id": "feast", "on": { "feast": "saint:22", "hour": 9 }, "card": 366 }, { "id": "friday", "on": { "easter": -2 }, "card": 367 }""");
        var events = new ModEvents(entries, new CardContext(state, CardHarness.World!, new ScriptedScreen(0)));
        GoTo(state, feast, 8);
        Assert.NotEqual(366, events.AtMenu(Square));
        GoTo(state, feast, 9);
        Assert.Equal(366, events.AtMenu(Square));
        GoTo(state, EventDay.AroundEaster.EasterOf(1403) - 2, 6, 1403);
        Assert.Equal(367, events.AtMenu(Square));
    }

    [Fact]
    public void AfterAQuestAndAtItsDeadline()
    {
        var (state, events) = Game("""
            { "id": "word", "after": { "quest": "delivery", "days": 5 }, "card": 366 }, { "id": "late", "deadline": "delivery", "card": 367 }
            """);
        Assert.Null(events.AtMenu(Square));
        var now = ModStates.HourNumber(state.Date);
        var quest = new ModQuest { StartHour = now, DeadlineHour = now + 240 };
        ModStates.Of(state, "m").Quests["delivery"] = quest;
        GoTo(state, 105, 11);
        Assert.Null(events.AtMenu(Square));
        GoTo(state, 105, 12);
        Assert.Equal(366, events.AtMenu(Square));
        Assert.Null(events.AtMenu(Square));
        // the deadline: from its hour, once; a quest done before it has none
        GoTo(state, 111, 12);
        Assert.Equal(367, events.AtMenu(Square));
        Assert.Null(events.AtMenu(Square));
        // forgotten and started again: both come again
        now = ModStates.HourNumber(state.Date);
        ModStates.Of(state, "m").Quests["delivery"] = new ModQuest { StartHour = now, DeadlineHour = now + 24, Status = QuestStatus.Done };
        GoTo(state, 120, 12);
        Assert.Equal(366, events.AtMenu(Square));
        Assert.Null(events.AtMenu(Square));
    }

    [Fact]
    public void ACardAsksForAnEventMovesItAndCallsItOff()
    {
        var mod = ModFolder.Parse("x", "m", """
            { "cards": [ { "number": 366, "savesAs": 2, "pages": [ { "text": "a", "options": [
                { "text": "b", "next": 2, "do": { "later": "thieves", "in": { "days": 5 } } },
                { "text": "c", "next": 2, "do": { "later": "thieves", "in": { "hours": 3 } } },
                { "text": "d", "next": 2, "do": { "cancelLater": "thieves" } } ] } ] } ],
              "events": [ { "id": "thieves", "card": 366 } ] }
            """);
        Assert.Empty(mod.Problems);
        var state = new GameState(new MscRandom(1)) { CurrentLocation = 3 };
        GoTo(state, 100, 12);
        var context = new CardContext(state, null!, new ScriptedScreen(0));
        var events = new ModEvents(mod.Events, context);
        void Choose(int option) => mod.Cards[0].Pages[0].Options[option].Effects.Actions[0].Apply(context);
        // nothing asked for: nothing comes, and nothing is kept for a saved game
        Assert.Null(events.AtMenu(Square));
        Assert.True(ModStates.Of(state, "m").IsEmpty);
        Choose(0);
        GoTo(state, 105, 11);
        Assert.Null(events.AtMenu(Square));
        Choose(1);
        GoTo(state, 105, 13);
        Assert.Null(events.AtMenu(Square));
        GoTo(state, 105, 14);
        Assert.Equal(366, events.AtMenu(Square));
        Assert.Null(events.AtMenu(Square));
        // asked for again, and called off
        Choose(1);
        Choose(2);
        GoTo(state, 200, 12);
        Assert.Null(events.AtMenu(Square));
        Assert.True(ModStates.Of(state, "m").IsEmpty);
    }

    [Fact]
    public void ItWaitsForItsPlaceItsConditionAndTheOneDueBeforeIt()
    {
        var (state, events) = Game("""
            { "id": "late", "on": { "day": 12, "month": 4 }, "card": 366, "where": "city" },
            { "id": "early", "on": { "day": 11, "month": 4 }, "card": 367, "where": "city" },
            { "id": "rich", "on": { "day": 9, "month": 4 }, "card": 366, "if": "day >= 20", "within": { "days": 30 } }
            """, dayOfYear: 98);
        GoTo(state, 102, 12);
        // a village and the road are not a city, a card in the middle of a story no menu, and an encounter under way none
        state.CurrentLocation = 128;
        Assert.Null(events.AtMenu(0x85));
        Assert.Null(events.OnTheRoad());
        state.CurrentLocation = 3;
        Assert.Null(events.AtMenu(0x50));
        ModStates.SetEncounterUnderWay(state, true);
        Assert.Null(events.AtMenu(Square));
        ModStates.SetEncounterUnderWay(state, false);
        Assert.Equal((367, 366), (events.AtMenu(Square), events.AtMenu(Square)));
        Assert.Null(events.AtMenu(Square));
        GoTo(state, 110, 12);
        Assert.Equal(366, events.AtMenu(Square));
    }

    [Fact]
    public void BackAtTheMenuTheCardBeforeItIsTheOneItHad()
    {
        var (state, events) = Game("""{ "id": "a", "card": 366 }""");
        void Come()
        {
            ModStates.Of(state, "m").Events.Due["a"] = ModStates.HourNumber(state.Date);
            (state.CurrentCard, state.PreviousCard) = (Square, 6);
            Assert.Equal(366, events.AtMenu(Square));
            CardDispatcher.FinishPass(state, 366);
        }
        Come();
        Assert.Equal(new InterruptedMenu(Square, 6), ModStates.Interrupted(state));
        // on to another card of the mod: still under way; then back
        CardDispatcher.FinishPass(state, 367);
        ModEvents.AfterCard(state, 367);
        Assert.NotNull(ModStates.Interrupted(state));
        CardDispatcher.FinishPass(state, Square);
        ModEvents.AfterCard(state, Square);
        Assert.Null(ModStates.Interrupted(state));
        Assert.Equal((Square, 6), (state.CurrentCard, state.PreviousCard));
        // night has fallen meanwhile: the square's night card
        Come();
        state.Date = state.Date with { Hour = 23 };
        CardDispatcher.FinishPass(state, Square);
        ModEvents.AfterCard(state, Square);
        Assert.Equal((0x19, 6), (state.CurrentCard, state.PreviousCard));
        // on to another place: the event is over, and that place's card before is the event's
        Come();
        CardDispatcher.FinishPass(state, 0x15);
        ModEvents.AfterCard(state, 0x15);
        Assert.Equal((0x15, 366), (state.CurrentCard, state.PreviousCard));
        Assert.Null(ModStates.Interrupted(state));
    }

    [Fact]
    public void AStayIsToldTheHoursToItAtTheHourItsConditionHolds()
    {
        var (state, events) = Game("""{ "id": "a", "on": { "day": 11, "month": 4, "hour": 23 }, "card": 366, "where": "city", "if": "night" }""");
        // day 100 noon to day 101 at 23:00
        Assert.Null(events.HoursTo(34, wild: false));
        Assert.Equal(35, events.HoursTo(35, wild: false));
        Assert.Null(events.HoursTo(35, wild: true));
        GoTo(state, 101, 23);
        Assert.Equal(0, events.HoursTo(0, wild: false));
        // looking ahead changes nothing
        Assert.Equal(23, state.Date.Hour);
        Assert.Equal(366, events.AtMenu(Square));
        Assert.Null(events.HoursTo(24, wild: false));
    }

    /// <summary>Between two rounds of each way in's own menu: the event starts there, and an event not due leaves the card as without a mod, with the same draws.</summary>
    [Fact]
    public void EachMenuAsksBetweenItsRoundsAndDrawsNothing()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        foreach (var card in WayIn.All.SelectMany(w => w.Cards(AttachmentTime.Any)))
        {
            (int Next, int Draw, List<string> Log, int Asked) Run(string? events, int rounds)
            {
                var country = CardHarness.World!.CreateLocations().FirstOrDefault(l => l.Index >= Darklands.Core.World.Location.CityCount && l.ArrivalCard == card);
                var state = CardHarness.NewGame(7, location: country?.Index ?? 3);
                state.Date = state.Date with { Hour = (short)(WayIn.OfCard(card)!.NightCard == card ? 23 : 12) };
                state.CurrentCard = card;
                var screen = new ScriptedScreen(-1);
                var context = new CardContext(state, CardHarness.World!, screen) { PersonalNames = CardHarness.PersonalNames };
                var asked = 0;
                if (events is not null)
                {
                    var due = new ModEvents(Entries(events), context);
                    context.DueEvent = c =>
                    {
                        Assert.Equal(card, c);
                        if (++asked == rounds)
                        {
                            ModStates.Of(state, "m").Events.Due["a"] = ModStates.HourNumber(state.Date);
                        }
                        return due.AtMenu(c);
                    };
                }
                var next = new CardRegistry().Find(card)!.Run(context);
                return (next, state.Random.Below(1000), screen.Log, asked);
            }
            var plain = Run(null, 0);
            var waiting = Run("""{ "id": "a", "card": 366, "where": "road" }, { "id": "b", "on": { "day": 1, "month": 1 }, "if": "fame < 0", "card": 367 }""", 1);
            Assert.Equal((plain.Next, plain.Draw), (waiting.Next, waiting.Draw));
            Assert.Equal(plain.Log, waiting.Log);
            var comes = Run("""{ "id": "a", "card": 366 }""", 1);
            Assert.Equal(waiting.Asked > 0 ? 366 : plain.Next, comes.Next);
        }
    }

    [Fact]
    public void OnTheMapItComesAfterAStepWithoutADrawAndLeadsBackToTheOpenCountry()
    {
        var state = new GameState(new MscRandom(1)) { Party = DefaultParty.Create(7, QuickstartTestNames.All) };
        GoTo(state, 100, 12);
        state.Locations.Add(new Darklands.Core.World.Location { Index = 0, X = 45, Y = 100, Icon = 0, ArrivalCard = 100 });
        state.CurrentLocation = GameState.Wilderness;
        state.MapPosition = new Darklands.Core.World.MapPosition(8, 100);
        var travel = new OverlandTravel(state, OverlandTests.MapOf(60, 200, (_, _) => Terrain.Plains), _ => false);
        var (x, y) = (30 * WorldMap.TileWidth, 100 * WorldMap.RowHeight - 6);
        Assert.Null(travel.DueEvent(x, y));
        travel.ModEvents = new ModEvents(Entries("""{ "id": "town", "card": 366, "where": "city" }, { "id": "a", "card": 367, "where": "road", "if": "at(city:0)" }"""),
            new CardContext(state, null!, new ScriptedScreen(0)));
        ModStates.Of(state, "m").Events.Due["town"] = 0;
        Assert.Null(travel.DueEvent(x, y));
        Assert.Equal((8, 100), (state.MapPosition.X, state.MapPosition.Y));
        ModStates.Of(state, "m").Events.Due["a"] = 0;
        Assert.Equal(367, travel.DueEvent(x, y));
        Assert.Equal((30, 100), (state.MapPosition.X, state.MapPosition.Y));
        Assert.True(ModStates.EncounterUnderWay(state));
        Assert.Equal(new MscRandom(1).NextRaw(), state.Random.NextRaw());
        ModEncounters.AfterCard(state, CardDispatcher.OverlandMap);
        Assert.Equal(GameState.Wilderness, state.CurrentLocation);
    }

    [Theory]
    [InlineData("""{ "on": { "day": 1, "month": 1 }, "card": 366 }""", "needs an \"id\"")]
    [InlineData("""{ "id": "a", "on": { "day": 29, "month": 2 }, "card": 366 }""", "February always has 28")]
    [InlineData("""{ "id": "a", "on": { "day": 1, "month": 0 }, "card": 366 }""", "\"month\" is 1 (January) to 12 (December)")]
    [InlineData("""{ "id": "a", "on": { "feast": "saint:300" }, "card": 366 }""", "\"feast\"")]
    [InlineData("""{ "id": "a", "on": { "easter": 71 }, "card": 366 }""", "from -70 to 70")]
    [InlineData("""{ "id": "a", "on": { "day": 1 }, "card": 366 }""", "\"on\" is {")]
    [InlineData("""{ "id": "a", "on": { "day": 1, "month": 1, "hour": 24 }, "card": 366 }""", "\"hour\" is a whole number from 0 to 23")]
    [InlineData("""{ "id": "a", "on": { "day": 1, "month": 1, "year": 14 }, "card": 366 }""", "\"year\" is the one year")]
    [InlineData("""{ "id": "a", "on": { "day": 1, "month": 1 }, "deadline": "delivery", "card": 366 }""", "one of them")]
    [InlineData("""{ "id": "a", "after": { "quest": "nothing", "days": 1 }, "card": 366 }""", "not in the mod's \"quests\"")]
    [InlineData("""{ "id": "a", "after": { "quest": "delivery" }, "card": 366 }""", "\"after\" is {")]
    [InlineData("""{ "id": "a", "deadline": "nothing", "card": 366 }""", "\"deadline\" must name a quest")]
    [InlineData("""{ "id": "a", "card": 2 }""", "needs a \"card\"")]
    [InlineData("""{ "id": "a", "card": 366, "where": "sea" }""", "\"where\" is \"anywhere\"")]
    [InlineData("""{ "id": "a", "card": 366, "within": 3 }""", "\"within\" must be { \"days\": N }")]
    [InlineData("""{ "id": "a", "card": 366, "chance": 3 }""", "not \"chance\"")]
    [InlineData("""{ "id": "a", "card": 366 }, { "id": "a", "card": 366 }""", "written twice")]
    public void WhatCannotBeUsedIsSaid(string events, string problem) =>
        Assert.Contains(Mod(events).Problems, p => p.Contains(problem, StringComparison.Ordinal));

    [Fact]
    public void AnEventNobodyAsksForAndARoadCardThatWakesElsewhereAreWarnings()
    {
        var mod = Mod("""{ "id": "a", "card": 366 }, { "id": "b", "on": { "day": 1, "month": 1 }, "where": "road", "card": 367 }""");
        Assert.Empty(mod.Problems);
        Assert.Contains(mod.Warnings, w => w.Contains("event \"a\" never comes", StringComparison.Ordinal));
        Assert.Contains(mod.Warnings, w => w.Contains("event \"b\": card 367 saves as card 2", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("""{ "later": "fair", "in": { "days": 1 } }""", "that has no \"on\", \"after\" or \"deadline\" (asked)")]
    [InlineData("""{ "later": "asked" }""", "\"later\" needs \"in\"")]
    [InlineData("""{ "later": "asked", "in": { "days": 400 } }""", "\"in\" must be")]
    [InlineData("""{ "cancelLater": "asked", "in": { "days": 4 } }""", "\"in\" goes with \"later\"")]
    public void WhatACardCannotAskForIsSaid(string action, string problem)
    {
        var mod = ModFolder.Parse("x", "m", $$"""
            { "cards": [ { "number": 366, "savesAs": 2, "pages": [ { "text": "a", "next": 2, "do": {{action}} } ] } ],
              "events": [ { "id": "fair", "on": { "day": 1, "month": 1 }, "card": 366 }, { "id": "asked", "card": 366 } ] }
            """);
        Assert.Contains(mod.Problems, p => p.Contains(problem, StringComparison.Ordinal));
    }
}
