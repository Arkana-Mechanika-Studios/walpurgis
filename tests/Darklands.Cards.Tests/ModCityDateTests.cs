using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Rules;
using Darklands.Core.Time;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// The mods' city states by the calendar (docs/MODS.md "City states", <c>dates</c> and <c>in</c>), and the condition <c>otherLord</c> with its
/// <c>lord</c>: from the first hour to the last, over New Year and around Easter, ended by a card, saved; and the lord of each of the 92 cities.
/// </summary>
public sealed class ModCityDateTests
{
    private const string May = """{ "from": { "day": 1, "month": 5 }, "until": { "day": 10, "month": 5 } }""";

    private static string Json(string state, string effects = """{ "endCityState": "a", "at": "everywhere" }""") => $$"""
        { "cards": [ { "number": 366, "savesAs": 4, "pages": [ { "text": "a", "do": [ {{effects}} ], "next": 2 } ] } ],
          "cityStates": { "a": {{state}} } }
        """;

    private static ModFolder Mod(string state, string effects = """{ "endCityState": "a", "at": "everywhere" }""") => ModFolder.Parse("x", "m", Json(state, effects));

    private static ModFolder Dated(string dates, string more = "") => Mod($$"""{ {{more}} "dates": [ {{dates}} ], "in": ["city:3", "city:12"] }""");

    // a game with the mod's states known
    private static GameState Game(ModFolder mod, int location = 3)
    {
        Assert.Empty(mod.Problems);
        var state = CardHarness.NewGame(location: location);
        state.Data = CardHarness.World!;
        state.CityStates = ModCityStates.Of(state, mod.CityStates, CardHarness.World!.CreateLocations(), []);
        return state;
    }

    private static bool On(GameState state, int place, int year, int month, int day, int hour)
    {
        state.Date = new GameDate((short)hour, (short)day, (short)(month - 1), (short)year);
        return state.CityStates!.At(place).Any();
    }

    [Fact]
    public void AStateLastsFromTheFirstHourToTheLastEveryYear()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game(Dated(May));
        foreach (var year in new[] { 1400, 1403, 1499 })
        {
            Assert.False(On(state, 3, year, 4, 30, 23));
            Assert.True(On(state, 3, year, 5, 1, 0));
            Assert.True(On(state, 12, year, 5, 9, 23));
            // the day "until" names is no longer part of it
            Assert.False(On(state, 3, year, 5, 10, 0));
            Assert.False(On(state, 4, year, 5, 5, 12));
        }
        // nothing is remembered, whatever is asked
        Assert.Empty(ModStates.All(state));
        // in another land the same number is another town
        Assert.True(On(state, 3, 1403, 5, 5, 12));
    }

    [Fact]
    public void ASpanMayPassNewYearAndHangOnEasterOrAFeast()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var winter = Game(Dated("""{ "from": { "day": 24, "month": 12 }, "until": { "day": 7, "month": 1 } }"""));
        Assert.False(On(winter, 3, 1402, 12, 23, 23));
        Assert.True(On(winter, 3, 1402, 12, 24, 0));
        Assert.True(On(winter, 3, 1402, 12, 31, 23));
        Assert.True(On(winter, 3, 1403, 1, 1, 0));
        Assert.True(On(winter, 3, 1403, 1, 6, 23));
        Assert.False(On(winter, 3, 1403, 1, 7, 0));

        // Easter Sunday of 1400 was on 18 April, that of 1401 on 3 April
        var easter = Game(Dated("""{ "from": { "easter": -2 }, "days": 4 }"""));
        Assert.True(On(easter, 3, 1400, 4, 16, 0) && On(easter, 3, 1400, 4, 19, 23));
        Assert.False(On(easter, 3, 1400, 4, 15, 23) || On(easter, 3, 1400, 4, 20, 0));
        Assert.True(On(easter, 3, 1401, 4, 1, 0) && !On(easter, 3, 1401, 4, 16, 0));

        // a feast by the game's own table
        var feast = CardHarness.World!.Saint(22).FeastDay;
        var date = new GameDate(0, 1, 0, 1400).AddHours((feast - 1) * 24);
        var holy = Game(Dated("""{ "from": { "feast": "saint:22" }, "days": 1 }"""));
        Assert.True(On(holy, 3, 1400, date.Month + 1, date.Day, 0) && On(holy, 3, 1400, date.Month + 1, date.Day, 23));
        var next = date.AddHours(24);
        Assert.False(On(holy, 3, 1400, next.Month + 1, next.Day, 0));
    }

    [Fact]
    public void ASpanWithAYearComesOnce()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game(Dated("""{ "from": { "day": 1, "month": 12, "year": 1410 }, "until": { "day": 1, "month": 3, "year": 1411 } }"""));
        Assert.True(On(state, 3, 1410, 12, 1, 0) && On(state, 3, 1411, 2, 28, 23));
        Assert.False(On(state, 3, 1411, 3, 1, 0) || On(state, 3, 1411, 12, 5, 0) || On(state, 3, 1410, 1, 5, 0));
    }

    /// <summary>
    /// Only the table of the saints tells on which day a feast is: when both years are given with one, the check of the whole mod says that
    /// the state ends before it begins. Without a feast the reader itself refuses it. Many years are as good as one.
    /// </summary>
    [Fact]
    public void BothYearsWithAFeastAreLookedAtWithTheTableOfTheSaints()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var date = new GameDate(0, 1, 0, 1400).AddHours((CardHarness.World!.Saint(22).FeastDay - 1) * 24);
        string Day(int daysOn, int year) => date.AddHours(daysOn * 24) is var d ? $$"""{ "day": {{d.Day}}, "month": {{d.Month + 1}}, "year": {{year}} }""" : "";
        string Feast(int year) => $$"""{ "feast": "saint:22", "year": {{year}} }""";
        List<string> Said(string from, string until)
        {
            var json = Json($$"""{ "dates": [ {{May}}, { "from": {{from}}, "until": {{until}} } ], "in": "city:3" }""");
            var (results, _) = ModCheck.Run([new ModManifest("x", "m", json, null)], CardHarness.Assets!.Files);
            Assert.True(Assert.Single(results).Played);
            return [.. results[0].Mod.Warnings.Where(w => w.Contains("\"dates\" 2", StringComparison.Ordinal))];
        }
        Assert.EndsWith("ends before it begins", Assert.Single(Said(Feast(1410), Day(-1, 1410))), StringComparison.Ordinal);
        Assert.EndsWith("ends before it begins", Assert.Single(Said(Day(1, 1410), Feast(1410))), StringComparison.Ordinal);
        Assert.Empty(Said(Feast(1410), Day(1, 1411)));
        Assert.Empty(Said(Feast(1409), Feast(1600)));
        Assert.Empty(Said(Feast(1410), Day(1, 1410)));
        Assert.Empty(Said(Feast(1410), Day(0, 1411)));
        Assert.Contains("ends before it begins", Assert.Single(Dated($$"""{ "from": {{Day(1, 1410)}}, "until": {{Day(0, 1410)}} }""").Problems), StringComparison.Ordinal);
    }

    /// <summary>A card asks for a dated state as for any other; one that ends it ends it for this span, and it comes back with the next; also when the game was saved between.</summary>
    [Fact]
    public void ACardEndsItUntilTheNextSpanAlsoInASavedGame()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var mod = Dated(May);
        var state = Game(mod);
        Assert.True(On(state, 3, 1403, 5, 5, 12));
        var context = new CardContext(state, CardHarness.World!, new ScriptedScreen(0));
        var asked = new StateValue("m", "a", StateKind.Flag, PerPlace: true) { Dates = mod.CityStates[0].Dates };
        Assert.Equal((1, 1, 0), (asked.Read(context, null), asked.Read(context, new CardPlace(12)), asked.Read(context, new CardPlace(4))));

        new CardAction.EndCityState("m", "a", [CardPlace.Here]) { Dates = mod.CityStates[0].Dates }.Apply(context);
        Assert.False(state.CityStates!.At(3).Any());
        Assert.Equal(0, asked.Read(context, null));
        Assert.True(On(state, 12, 1403, 5, 5, 12));
        var folder = new SaveFolder(TempCopies.Create("darklands-city-dates-"))
        {
            Mods = new SaveMods { Active = [new ModMark("m", "m", "1.0")], SavedCardOf = _ => null, HasCard = _ => true },
        };
        var name = folder.Save(state, "ended early", true, true);
        var back = folder.Load(name, CardHarness.World!).State;
        back.CityStates = ModCityStates.Of(back, mod.CityStates, CardHarness.World!.CreateLocations(), []);
        Assert.False(On(back, 3, 1403, 5, 9, 23));
        Assert.True(On(back, 12, 1403, 5, 9, 23));
        Assert.True(On(back, 3, 1404, 5, 1, 0));
        // everywhere: both places
        Assert.True(On(back, 3, 1404, 5, 2, 0));
        foreach (var action in mod.Cards[0].Pages[0].Effects.Actions)
        {
            action.Apply(new CardContext(back, CardHarness.World!, new ScriptedScreen(0)));
        }
        Assert.False(On(back, 3, 1404, 5, 2, 1) || On(back, 12, 1404, 5, 2, 1));
        Assert.True(On(back, 12, 1405, 5, 2, 1));
    }

    /// <summary>Two spans that overlap: ending the state in the first leaves the second, which begins later, as it was; one that has begun ends with it.</summary>
    [Fact]
    public void EndingOneSpanLeavesOneThatBeginsLater()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var mod = Dated(May + """, { "from": { "day": 5, "month": 5 }, "until": { "day": 20, "month": 5 } }""");
        void End(GameState state) => new CardAction.EndCityState("m", "a", null) { Dates = mod.CityStates[0].Dates }.Apply(new CardContext(state, CardHarness.World!, new ScriptedScreen(0)));
        var state = Game(mod);
        Assert.True(On(state, 3, 1403, 5, 3, 12));
        End(state);
        Assert.False(On(state, 3, 1403, 5, 3, 12) || On(state, 3, 1403, 5, 4, 23));
        Assert.True(On(state, 3, 1403, 5, 5, 0) && On(state, 3, 1403, 5, 19, 23));
        On(state, 3, 1403, 5, 7, 0);
        End(state);
        Assert.False(On(state, 3, 1403, 5, 7, 1) || On(state, 3, 1403, 5, 15, 0));
        Assert.True(On(state, 3, 1404, 5, 1, 0));
    }

    // ---- spans of many years ----

    private const string Long = """{ "from": { "day": 1, "month": 9, "year": 1401 }, "until": { "day": 26, "month": 6, "year": 1404 } }""";

    private static void Do(CardAction action, GameState state) => action.Apply(new CardContext(state, CardHarness.World!, new ScriptedScreen(0)));

    // saved, as the game does it, and loaded in a program started anew with the same mod
    private static GameState SavedAndLoaded(GameState state, ModFolder mod)
    {
        var folder = new SaveFolder(TempCopies.Create("darklands-city-years-"))
        {
            Mods = new SaveMods { Active = [new ModMark("m", "m", "1.0")], SavedCardOf = _ => null, HasCard = _ => true },
        };
        var back = folder.Load(folder.Save(state, "years", true, true), CardHarness.World!).State;
        back.CityStates = ModCityStates.Of(back, mod.CityStates, CardHarness.World!.CreateLocations(), []);
        return back;
    }

    /// <summary>
    /// With a year at both ends a state is on from the first hour to the last, through every year between, also at a place first come to
    /// years after it began and in a game loaded in the middle; it does not come back afterwards.
    /// </summary>
    [Fact]
    public void ASpanWithBothYearsLastsAsManyAsTheySay()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var mod = Dated(Long);
        var state = Game(mod);
        Assert.False(On(state, 3, 1401, 8, 31, 23));
        Assert.True(On(state, 3, 1401, 9, 1, 0));
        foreach (var (year, month, day) in new[] { (1401, 12, 31), (1402, 1, 1), (1402, 7, 15), (1402, 12, 31), (1403, 1, 1), (1403, 8, 20), (1404, 1, 1) })
        {
            Assert.True(On(state, 3, year, month, day, 12), $"{day}.{month}.{year}");
        }
        // (the other place, not asked about before)
        Assert.True(On(state, 12, 1403, 2, 28, 23));
        state = SavedAndLoaded(state, mod);
        Assert.True(state.CityStates!.At(3).Any() && On(state, 12, 1403, 11, 3, 5));
        Assert.True(On(state, 3, 1404, 6, 25, 23));
        Assert.False(On(state, 3, 1404, 6, 26, 0) || On(state, 3, 1404, 9, 1, 0) || On(state, 3, 1405, 1, 1, 0) || On(state, 3, 1400, 12, 1, 0));

        // the longest: to the last year that can be written
        var ages = Game(Dated(Long.Replace("1401", "1409", StringComparison.Ordinal).Replace("1404", "1600", StringComparison.Ordinal)));
        Assert.True(On(ages, 3, 1409, 9, 1, 0) && On(ages, 3, 1500, 1, 1, 0) && On(ages, 3, 1600, 6, 25, 23));
        Assert.False(On(ages, 3, 1409, 8, 31, 23) || On(ages, 3, 1600, 6, 26, 0));
    }

    /// <summary>
    /// The last day may be a saint's or hang on Easter: it is that of the last year. There is no 29 February in the game's calendar.
    /// </summary>
    [Fact]
    public void TheLastDayIsThatOfTheLastYear()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        string Until(string day) => $$"""{ "from": { "day": 1, "month": 2, "year": 1401 }, "until": { {{day}}, "year": 1404 } }""";

        void EndsOn(string day, int dayOfYear)
        {
            var state = Game(Dated(Until(day)));
            var over = new GameDate(0, 1, 0, 1404).AddHours((dayOfYear - 1) * 24);
            var before = over.AddHours(-1);
            Assert.True(On(state, 3, 1403, 12, 31, 23) && On(state, 3, before.Year, before.Month + 1, before.Day, before.Hour));
            Assert.False(On(state, 3, over.Year, over.Month + 1, over.Day, over.Hour));
        }
        EndsOn("\"feast\": \"saint:22\"", CardHarness.World!.Saint(22).FeastDay);
        EndsOn("\"easter\": -2", EventDay.AroundEaster.EasterOf(1404) - 2);
        Assert.Contains(Dated(Until("\"day\": 29, \"month\": 2")).Problems, p => p.Contains("\"until\": \"month\" is 1 (January)", StringComparison.Ordinal));
    }

    /// <summary>
    /// A card that ends the state ends it for all the years left, there and nowhere else, however often the game is saved and loaded
    /// meanwhile.
    /// </summary>
    [Fact]
    public void ACardEndsItForAllItsYears()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var ages = Long.Replace("1404", "1414", StringComparison.Ordinal);
        var mod = Dated(ages + ", " + Long.Replace("1401", "1420", StringComparison.Ordinal).Replace("1404", "1423", StringComparison.Ordinal));
        var state = Game(mod);
        Assert.True(On(state, 3, 1401, 10, 5, 12));
        Do(new CardAction.EndCityState("m", "a", [CardPlace.Here]) { Dates = mod.CityStates[0].Dates }, state);
        foreach (var year in new[] { 1402, 1403, 1404, 1409, 1414 })
        {
            Assert.False(On(state, 3, year, 1, 1, 0) || On(state, 3, year, 5, 1, 0), $"{year}");
            Assert.True(On(state, 12, year, 5, 1, 0), $"{year}");
            state = SavedAndLoaded(state, mod);
        }
        // the next span is another
        Assert.True(On(state, 3, 1420, 9, 1, 0) && On(state, 3, 1422, 3, 1, 0));
    }

    /// <summary>A card may begin it during the years: for its own time where it was ended, and no longer or shorter where it is on.</summary>
    [Fact]
    public void ACardBeginsItDuringItsYears()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var mod = Dated(Long);
        var dates = mod.CityStates[0].Dates!;
        var state = Game(mod);
        var begin = new CardAction.StartCityState("m", "a", [CardPlace.Here], 48);
        // on already: when the card's two days are over the years go on
        Assert.True(On(state, 3, 1402, 3, 1, 0));
        Do(begin, state);
        Assert.True(On(state, 3, 1402, 3, 3, 1) && On(state, 3, 1403, 3, 3, 1));
        // ended, then begun again for two days
        Do(new CardAction.EndCityState("m", "a", [CardPlace.Here]) { Dates = dates }, state);
        Assert.False(On(state, 3, 1403, 3, 3, 2));
        Assert.True(On(state, 3, 1403, 4, 1, 0) is false);
        Do(begin, state);
        Assert.True(On(state, 3, 1403, 4, 2, 23));
        Assert.False(On(state, 3, 1403, 4, 3, 0) || On(state, 3, 1404, 1, 1, 0));
        // one that a card began and ends in the years is over at once, both ways
        On(state, 12, 1403, 5, 1, 0);
        Do(new CardAction.StartCityState("m", "a", [new CardPlace(12)], null), state);
        Do(new CardAction.EndCityState("m", "a", [new CardPlace(12)]) { Dates = dates }, state);
        Assert.False(On(state, 12, 1403, 5, 1, 0) || On(state, 12, 1404, 1, 1, 0));
    }

    /// <summary>
    /// The author is told of another state in any of the years, one that comes every year or once, and of none outside them.
    /// </summary>
    [Theory]
    [InlineData("""{ "from": { "day": 1, "month": 7 }, "days": 3 }""", true)]
    [InlineData("""{ "from": { "easter": 0 }, "days": 1 }""", true)]
    [InlineData("""{ "from": { "day": 1, "month": 7, "year": 1403 }, "days": 3 }""", true)]
    [InlineData("""{ "from": { "day": 25, "month": 6, "year": 1404 }, "until": { "day": 1, "month": 1, "year": 1420 } }""", true)]
    [InlineData("""{ "from": { "day": 26, "month": 6, "year": 1404 }, "until": { "day": 1, "month": 1, "year": 1420 } }""", false)]
    [InlineData("""{ "from": { "day": 1, "month": 7, "year": 1404 }, "days": 3 }""", false)]
    public void TheAuthorIsWarnedOfAnotherStateInAnyOfTheYears(string other, bool meets)
    {
        foreach (var (a, b) in new[] { (Long, other), (other, Long) })
        {
            var mod = ModFolder.Parse("x", "m", $$"""
                { "cards": [], "cityStates": { "a": { "dates": [ {{a}} ], "in": ["city:3"] }, "b": { "dates": [ {{b}} ], "in": ["city:3"] } } }
                """);

            Assert.Empty(mod.Problems);
            Assert.Equal(meets, mod.Warnings.Any(w => w.Contains("is on at the same time and place as \"a\"", StringComparison.Ordinal)));
        }
    }

    /// <summary>Easter moves: a span until Easter that is some days long in most years goes round to the next Easter in others, and the author is told in which.</summary>
    [Theory]
    [InlineData("""{ "from": { "day": 1, "month": 4 }, "until": { "easter": 0 } }""", "1402 the first")]
    [InlineData("""{ "from": { "day": 1, "month": 4, "year": 1402 }, "until": { "easter": 0 } }""", "in 1402 the day it ends")]
    [InlineData("""{ "from": { "day": 1, "month": 4, "year": 1400 }, "until": { "easter": 0 } }""", null)]
    [InlineData("""{ "from": { "easter": -3 }, "until": { "easter": 5 } }""", null)]
    [InlineData("""{ "from": { "day": 24, "month": 12 }, "until": { "easter": 0 } }""", null)]
    [InlineData("""{ "from": { "day": 1, "month": 2 }, "until": { "easter": 0 } }""", null)]
    public void ASpanThatEasterMakesAYearLongIsSaid(string span, string? years)
    {
        var mod = Dated(span);
        Assert.Empty(mod.Problems);
        var told = mod.Warnings.Where(w => w.Contains("Easter moves", StringComparison.Ordinal)).ToList();
        Assert.True(years is null ? told.Count == 0 : Assert.Single(told).Contains(years, StringComparison.Ordinal), string.Join("\n", told));
    }

    /// <summary>A state a card begins on top of the days: on outside them too, for its time.</summary>
    [Fact]
    public void ACardMayBeginItOutsideItsDays()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game(Dated(May));
        Assert.False(On(state, 3, 1403, 7, 1, 0));
        ModStates.Of(state, "m").Write("a", 3, 1, ModStates.HourNumber(state.Date) + 48);
        Assert.True(On(state, 3, 1403, 7, 2, 23));
        Assert.False(On(state, 3, 1403, 7, 3, 0));
    }

    [Theory]
    [InlineData("""{ "dates": [] , "in": ["city:3"] }""", "a list of 1 to 16 spans")]
    [InlineData("""{ "dates": [ MAY ] }""", "\"dates\" needs \"in\"")]
    [InlineData("""{ "in": ["city:3"] }""", "\"in\" goes with \"dates\"")]
    [InlineData("""{ "dates": [ MAY ], "in": ["here"] }""", "names places, not \"here\"")]
    [InlineData("""{ "dates": [ MAY ], "in": ["city:92"] }""", "\"in\" must be one of the game")]
    [InlineData("""{ "dates": [ { "from": { "day": 1, "month": 5 } } ], "in": ["city:3"] }""", "has a \"from\", the first day, and an \"until\"")]
    [InlineData("""{ "dates": [ { "from": { "day": 1, "month": 5 }, "to": { "day": 9, "month": 5 } } ], "in": ["city:3"] }""", "has a \"from\", the first day, and an \"until\"")]
    [InlineData("""{ "dates": [ { "from": { "day": 1, "month": 5 }, "until": { "day": 1, "month": 5 } } ], "in": ["city:3"] }""", "begins and ends on the same day")]
    [InlineData("""{ "dates": [ { "from": { "day": 1, "month": 5 }, "until": { "day": 1, "month": 6, "year": 1410 } } ], "in": ["city:3"] }""", "\"until\" has a \"year\" and \"from\" has none")]
    [InlineData("""{ "dates": [ { "from": { "day": 1, "month": 5, "year": 1410 }, "until": { "day": 1, "month": 4, "year": 1410 } } ], "in": ["city:3"] }""", "ends before it begins")]
    [InlineData("""{ "dates": [ { "from": { "day": 1, "month": 5, "year": 1410 }, "until": { "day": 1, "month": 7, "year": 1409 } } ], "in": ["city:3"] }""", "ends before it begins")]
    [InlineData("""{ "dates": [ { "from": { "day": 1, "month": 5, "year": 1410 }, "until": { "day": 1, "month": 7, "year": 1601 } } ], "in": ["city:3"] }""", "from 1400 to 1600")]
    [InlineData("""{ "dates": [ { "from": { "day": 1, "month": 5, "year": 1399 }, "until": { "day": 1, "month": 7, "year": 1401 } } ], "in": ["city:3"] }""", "the one year the state begins in")]
    [InlineData("""{ "dates": [ { "from": { "day": 1, "month": 5 }, "days": 366 } ], "in": ["city:3"] }""", "from 1 to 365")]
    [InlineData("""{ "dates": [ { "from": { "day": 31, "month": 4 }, "days": 3 } ], "in": ["city:3"] }""", "\"from\": \"month\" is 1 (January)")]
    [InlineData("""{ "dates": [ { "from": { "day": 1, "month": 5, "hour": 3 }, "days": 3 } ], "in": ["city:3"] }""", "with a \"year\" if it comes only once")]
    [InlineData("""{ "lord": "Duke Otto" }""", "add it to \"conditions\"")]
    [InlineData("""{ "conditions": ["otherLord"], "lord": "A lord of so many names that no line holds him" }""", "holds 31 at most")]
    public void WhatCannotBeUsedIsSaid(string state, string problem) =>
        Assert.Contains(Mod(state.Replace("MAY", May, StringComparison.Ordinal)).Problems, p => p.Contains(problem, StringComparison.Ordinal));

    [Fact]
    public void TheAuthorIsWarnedOfTwoStatesAtOnceAndNotOfADatedOneThatNoCardBegins()
    {
        ModFolder Two(string other) => ModFolder.Parse("x", "m", $$"""
            { "cards": [], "cityStates": { "a": { "dates": [ {{May}} ], "in": ["city:3"] }, "b": { "dates": [ {{other}} ], "in": ["city:3", "city:4"] } } }
            """);
        var both = Two("""{ "from": { "day": 9, "month": 5 }, "days": 3 }""");
        Assert.Empty(both.Problems);
        Assert.Contains(both.Warnings, w => w.Contains("is on at the same time and place as \"a\"", StringComparison.Ordinal));
        var apart = Two("""{ "from": { "day": 10, "month": 5 }, "days": 3 }""");
        Assert.DoesNotContain(apart.Warnings, w => w.Contains("same time", StringComparison.Ordinal) || w.Contains("never begins", StringComparison.Ordinal));
    }

    // ---- the other lord ----

    private static string Title(GameState state) => TextVariables.ValueShown("CityLordTitle", new CardContext(state, CardHarness.World!, new ScriptedScreen(0)));

    /// <summary>
    /// Every one of the 92 cities with its other lord: the title the texts give after a rising, never the word of the game's text itself; the mark of a rising
    /// in the place is as it was, and the city's own texts are back when the state ends.
    /// </summary>
    [Fact]
    public void EachCityIsHeldByItsOtherLordWithATitleAndNothingIsWritten()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var mod = Mod("""{ "conditions": ["otherLord"] }""", """{ "cityState": "a" }""");
        var titled = 0;
        var records = GameData.For(new GameFiles(Platform.LocalPaths.Get("game", "DARKLANDS_DIR")!)).Original.World.Cities.Cities;
        for (var city = 0; city < Location.CityCount; city++)
        {
            var state = Game(mod, city);
            var (before, flags) = (Title(state), state.Locations[city].Flags);
            Assert.DoesNotContain("CityLordTitle", before, StringComparison.Ordinal);
            state.Locations[city].Flags |= Location.UprisingFlag;
            var risen = Title(state);
            state.Locations[city].Flags = flags;
            ModStates.Of(state, "m").Write("a", city, 1, null);
            var now = Title(state);
            Assert.DoesNotContain("CityLordTitle", now, StringComparison.Ordinal);
            Assert.Equal(risen.Contains("CityLordTitle", StringComparison.Ordinal) ? before : risen, now);
            // what the mod check tells the author is what the texts show
            Assert.Equal(risen.Contains("CityLordTitle", StringComparison.Ordinal) ? ModCityStates.LordShown.Nothing
                : risen == before ? ModCityStates.LordShown.TheSame : ModCityStates.LordShown.Another, ModCityStates.LordChange(records[city]));
            titled += risen.Contains("CityLordTitle", StringComparison.Ordinal) ? 0 : 1;
            // the cards that ask what kind of lord the city has are told of the other one; nothing is written
            Assert.Equal((state.City.OtherCityType, state.City.CityType), (LocationRules.Query(state, city, 40), LocationRules.Query(state, city, 41)));
            Assert.Equal(flags, state.Locations[city].Flags);
            ModStates.Of(state, "m").Write("a", city, 0, null);
            Assert.Equal(before, Title(state));
        }
        // ten cities have no title for a second lord: the mod check asks for a "lord" there
        Assert.Equal(82, titled);
    }

    [Fact]
    public void ALordsOwnNameIsShownEverywhere()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var mod = Mod("""{ "conditions": ["otherLord"], "lord": "Duke Otto" }""", """{ "cityState": "a" }""");
        var state = Game(mod);
        ModStates.Of(state, "m").Write("a", 3, 1, null);
        Assert.Equal("Duke Otto", Title(state));
        // a language pack's words for it, by its key
        var translated = new CardContext(state, CardHarness.World!, new ScriptedScreen(0)) { ModText = key => key == "mod:m/city-a-lord" ? "Herzog Otto" : null };
        Assert.Equal("Herzog Otto", TextVariables.ValueShown("CityLordTitle", translated));
    }

    /// <summary>In a real uprising the lord is the game's: the state's name for him waits until it is over.</summary>
    [Fact]
    public void ARealUprisingStaysTheGames()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var mod = Mod("""{ "conditions": ["otherLord"], "lord": "Duke Otto" }""", """{ "cityState": "a" }""");
        var state = Game(mod);
        state.Locations[3].Flags |= Location.UprisingFlag;
        var risen = Title(state);
        ModStates.Of(state, "m").Write("a", 3, 1, null);
        Assert.Equal(risen, Title(state));
        state.Locations[3].Flags &= ~Location.UprisingFlag;
        Assert.Equal("Duke Otto", Title(state));
    }

    // ---- what goes with the new words ----

    [Theory]
    [InlineData(256, null)]
    [InlineData(257, "at most 256")]
    public void AModDeclaresUpTo256Values(int count, string? problem)
    {
        var values = string.Join(", ", Enumerable.Range(0, count).Select(i => $$"""{{'"'}}v{{i}}": { "kind": "counter" }"""));
        var mod = ModFolder.Parse("x", "m", $$"""{ "state": { {{values}} }, "cards": [] }""");
        if (problem is null)
        {
            Assert.Empty(mod.Problems);
            Assert.Equal(256, mod.State.Count);
        }
        else
        {
            Assert.Contains(mod.Problems, p => p.Contains(problem, StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("home")]
    [InlineData("city")]
    [InlineData("place")]
    public void AMapIsNotCalledAsAPlaceIs(string id) =>
        Assert.Contains(ModFolder.Parse("x", "m", $$"""{ "maps": { "{{id}}": { } }, "cards": [] }""").Problems, p => p.Contains("a map cannot be called", StringComparison.Ordinal));

    [Theory]
    [InlineData(">=1.3.0 <2.0.0", false)]
    [InlineData(">=1.4.0", false)]
    [InlineData(">=1.2.0 <2.0.0", true)]
    [InlineData("*", true)]
    [InlineData(">=1.3.0-rc1 <2.0.0", true)]
    [InlineData(">=1.3.0-rc2 <2.0.0", true)]
    public void AModWithTheNewWordsNamesTheProgramThatKnowsThem(string engine, bool warned)
    {
        ModFolder Read(string cards) => ModFolder.Parse("x", "m", $$"""
            { "spec": 1, "id": "m", "name": "M", "version": "1.0.0", "engine": "{{engine}}", "kinds": ["cards"], "cards": [ {{cards}} ] }
            """);
        string Card(string effect) => $$"""{ "number": 366, "savesAs": 4, "pages": [ { "text": "a", "do": {{effect}}, "next": 2 } ] }""";
        bool Said(ModFolder mod) => mod.Warnings.Any(w => w.Contains("lets older programs try the mod; they do not know saintHelps", StringComparison.Ordinal));
        Assert.Equal(warned, Said(Read(Card("""{ "saintHelps": "saint:41" }"""))));
        Assert.False(Said(Read(Card("""{ "hours": 1 }"""))));
    }
}
