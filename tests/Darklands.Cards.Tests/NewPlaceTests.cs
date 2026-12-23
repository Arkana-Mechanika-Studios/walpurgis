using System.Globalization;
using System.Text;
using Darklands.Content;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Content.Records;
using Darklands.Core;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Cards.Tests;

/// <summary>
/// The new places a mod adds to the travel map (docs/MODS.md "New places"): what mod.json may say; the numbers after the game's 414; the
/// arrival, with the mod's card or the plain one; a place that comes and goes with the story; quests, conditions and map events that name
/// it; and that the game itself never sees one, with fifty of them on the map (every card, search, month and walk of the game goes as
/// without them, to the last random number and the last byte of the .SAV).
/// </summary>
public sealed class NewPlaceTests
{
    private static readonly GameFiles? Files =
        Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is { } folder && GameFiles.IsGameFolder(folder) ? new GameFiles(folder) : null;

    // free squares all over the map, far enough from each other that no two places are in each other's way
    private static readonly Lazy<IReadOnlyList<(int Column, int Row)>> Squares = new(() =>
    {
        var squares = MapSquares.For(GameData.For(Files!));
        return [.. squares.FitSquares(squares.MainLand).Where(s => s.Column % 8 == 3 && s.Row % 20 == 10 && ModNewPlaces.Square(squares, s.Column, s.Row).Problem is null)];
    });

    private static string At(int i) => $"[{Squares.Value[i].Column}, {Squares.Value[i].Row}]";

    private static ModFolder Read((string Id, string Json) mod) => ModFolder.Parse("x", mod.Id, mod.Json);

    private static (string Id, string Json) Mod(string id, string places, string more = "") => (id, $$"""
        { "version": "1.0", "places": { {{places}} }, {{more}}
          "cards": [ { "number": 366, "savesAs": 12, "name": "$Test00", "pages": [ { "id": "p", "text": "At $PlaceName00.", "next": 12 } ] } ] }
        """);

    private static ModSet Play(params (string Id, string Json)[] mods) => ModSet.Load(mods.Select(m => new ModManifest("x", m.Id, m.Json, null)), game: GameData.For(Files!));

    // a game with the mods played, on the road in the middle of the map
    private static (GameState State, CardContext Context, GameData Game) Start(ModSet set, uint seed = 1, int city = 32)
    {
        var game = GameData.With(Files!, set.Records);
        var state = NewGame.Quickstart(game.World, seed);
        (state.SavedCard, state.SavedCard2, state.PreviousCard, state.CurrentLocation) = (6, 6, 6, city);
        state.Data = game.World;
        var context = new CardContext(state, game.World, new ScriptedScreen(-1))
        {
            PersonalNames = CardHarness.PersonalNames, OwnWords = text => OriginalMessageText.OwnWords(text)!,
        };
        return (state, context, game);
    }

    private static int StepOn(OverlandTravel travel, int column, int row) =>
        travel.Step(column * WorldMap.TileWidth + (row % 2 == 1 ? 8 : 0), row * WorldMap.RowHeight - 6).Card;

    // ---- mod.json ------------------------------------------------------------------------------------------------------------

    [Fact]
    public void AModsPlacesAreReadWithTheirKindsIconAndNoNameUnlessAsked()
    {
        var mod = Read(Mod("old-mill", """
            "mill": { "name": "Old Mill", "kind": "village", "at": [152, 410], "card": 366 },
            "den": { "name": "Wolf Den", "kind": "cave", "icon": 9, "at": [150, 400], "notice": 3, "if": { "state": "found" } }
            """, """ "state": { "found": { "kind": "flag" } }, """));
        Assert.Empty(mod.Problems);
        Assert.Equal(["old-mill:mill", "old-mill:den"], mod.Places.Select(p => p.Id));
        Assert.Equal((8, 0, 366), (mod.Places[0].Icon, mod.Places[0].NoticeRange, mod.Places[0].ArrivalCard));
        Assert.Equal((9, 3, ModPlaceEntry.NoCard), (mod.Places[1].Icon, mod.Places[1].NoticeRange, mod.Places[1].ArrivalCard));
        Assert.NotNull(mod.Places[1].If);
        Assert.Equal(("old-mill", "mill", "mod:old-mill/place-mill-name"), (mod.Places[0].Mod, mod.Places[0].Key, mod.Places[0].NameKey));
    }

    /// <summary>A picture of the mod's own by its name (docs/MODS.md "A picture of your own on the map"); the map's cell keeps the kind's icon, which the steps read.</summary>
    [Fact]
    public void APlaceMayHaveAPictureOfTheModsOwn()
    {
        var mod = Read(Mod("old-mill", """
            "mill": { "name": "Old Mill", "kind": "village", "icon": "mod:old-mill/pictures/mill.png", "at": [152, 410] },
            "fort": { "name": "Old Fort", "kind": "town", "at": [150, 400] }
            """));
        Assert.Empty(mod.Problems);
        Assert.Equal((8, "mod:old-mill/pictures/mill.png"), (mod.Places[0].Icon, mod.Places[0].Picture));
        Assert.EndsWith("mill.png", mod.Places[0].PictureFile!.Path, StringComparison.Ordinal);
        Assert.Single(mod.MapPictures);
        // a town made of cards has the clearest of the game's icons for it
        Assert.Equal((22, null), (mod.Places[1].Icon, mod.Places[1].Picture));
    }

    [Theory]
    [InlineData(""" "mill": { "name": "Old Mill", "kind": "village", "icon": "mod:other/mill.png", "at": [152, 410] } """, "uses only its own files")]
    [InlineData(""" "mill": { "name": "Old Mill", "kind": "village", "icon": "mill.png", "at": [152, 410] } """, "\"icon\": \"mill.png\" is not a name")]
    [InlineData(""" "mill": { "name": "Old Mill", "kind": "village", "icon": "mod:m/../mill.png", "at": [152, 410] } """, "\"icon\": ")]
    [InlineData(""" "Mill": { "name": "Old Mill", "kind": "village", "at": [152, 410] } """, "lower-case letter")]
    [InlineData(""" "mill": { "kind": "village", "at": [152, 410] } """, "needs a \"name\"")]
    [InlineData(""" "mill": { "name": "A name far too long to be shown", "kind": "village", "at": [152, 410] } """, "at most 20 letters")]
    [InlineData(""" "mill": { "name": "Old Mill", "kind": "city", "at": [152, 410] } """, "a whole new city cannot be added")]
    [InlineData(""" "mill": { "name": "Old Mill", "kind": "village", "icon": 0, "at": [152, 410] } """, "\"icon\" must be one of")]
    [InlineData(""" "mill": { "name": "Old Mill", "kind": "village" } """, "needs an \"at\"")]
    [InlineData(""" "mill": { "name": "Old Mill", "kind": "village", "at": [152, 410], "notice": 21 } """, "\"notice\" is a whole number")]
    [InlineData(""" "mill": { "name": "Old Mill", "kind": "village", "at": [152, 410], "card": 999 } """, "one of the mod's own cards")]
    [InlineData(""" "mill": { "name": "Old Mill", "kind": "village", "at": [152, 410], "danger": 3 } """, "not \"danger\"")]
    public void APlaceThatCannotBeUsedIsAProblemInPlainWords(string places, string says)
    {
        var problem = Assert.Single(Read(Mod("m", places)).Problems);
        Assert.Contains(says, problem, StringComparison.Ordinal);
    }

    // ---- played ----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void ThePlacesStandAfterTheGamesInTheModsOrderAndAreEnteredOnTheirOwnSquare()
    {
        if (Files is null)
        {
            return;
        }
        var set = Play(
            Mod("a", $$""" "mill": { "name": "Old Mill", "kind": "village", "at": {{At(5)}}, "notice": 3, "card": 366 }, "den": { "name": "Wolf Den", "kind": "cave", "at": {{At(9)}} } """),
            ("b", $$""" { "version": "1", "places": { "keep": { "name": "High Keep", "kind": "castle", "at": {{At(12)}} } } } """));
        Assert.True(set.Played.Count == 2, string.Join("\n", set.Log));
        var (state, context, game) = Start(set);
        Assert.Equal(414 + 3, state.Locations.Count);
        Assert.Equal(["a:mill", "a:den", "b:keep"], state.Locations.Skip(414).Select(l => l.ModPlace!.Id));
        Assert.Equal(414, state.GamePlaceCount);
        var map = new WorldMap(MapSquares.For(game).Map.Data, state.Locations);
        var travel = new OverlandTravel(state, map, _ => false);
        state.CurrentLocation = GameState.Wilderness;
        // the mod's own card; and beside the square nothing (the game's own places are entered from beside)
        Assert.NotEqual(366, StepOn(travel, Squares.Value[5].Column + 1, Squares.Value[5].Row));
        Assert.Equal(366, StepOn(travel, Squares.Value[5].Column, Squares.Value[5].Row));
        Assert.Equal((414, "Old Mill"), (state.CurrentLocation, context.PlaceNameShown(state.CurrentLocation)));
        // a place without a card: the plain one, which names it and leads back to the map
        state.CurrentLocation = GameState.Wilderness;
        var plain = StepOn(travel, Squares.Value[12].Column, Squares.Value[12].Row);
        Assert.IsType<QuietPlaceCard>(set.Cards.Find(plain));
        Assert.Equal(CardDispatcher.OverlandMap, set.Cards.SavedNumberOf(plain));
        Assert.Equal(CardDispatcher.OverlandMap, set.Cards.Find(plain)!.Run(context));
        Assert.Contains(((ScriptedScreen)context.Screen).Log, l => l.Contains("High Keep", StringComparison.Ordinal));
        // its name on the map within the notice range, and no further
        var (column, row) = Squares.Value[5];
        Assert.Equal("Old Mill", ModNewPlaces.NamedAt(state.Locations, column + 3, row)?.Name);
        Assert.Null(ModNewPlaces.NamedAt(state.Locations, column + 4, row));
        // the cave of the same mod asks for no name: not even beside it
        Assert.Null(ModNewPlaces.NamedAt([.. state.Locations.Where(l => l.ModPlace?.Id != "a:mill")], Squares.Value[9].Column, Squares.Value[9].Row));
    }

    [Fact]
    public void APlaceComesAndGoesWithItsCondition()
    {
        if (Files is null)
        {
            return;
        }
        // the mill until it burns, its ruin after, on one square
        var set = Play(Mod("a", $$"""
            "mill": { "name": "Old Mill", "kind": "village", "at": {{At(5)}}, "if": { "not": { "state": "burnt" } } },
            "ruin": { "name": "Burnt Mill", "kind": "ruins", "at": {{At(5)}}, "if": { "state": "burnt" } }
            """, """ "state": { "burnt": { "kind": "flag" } }, """));
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        var (state, context, game) = Start(set);
        var draws = ((MscRandom)state.Random).State;
        Assert.True(ModNewPlaces.Refresh(context));
        Assert.Equal((false, true), (state.Locations[414].ArrivalCard == NewPlace.Closed, state.Locations[415].ArrivalCard == NewPlace.Closed));
        Assert.False(ModNewPlaces.Refresh(context));
        ModStates.Of(state, "a").Game["burnt"] = 1;
        Assert.True(ModNewPlaces.Refresh(context));
        Assert.Equal((true, false), (state.Locations[414].ArrivalCard == NewPlace.Closed, state.Locations[415].ArrivalCard == NewPlace.Closed));
        Assert.Equal(draws, ((MscRandom)state.Random).State);
        // the closed one is not drawn, the open one is
        var map = new WorldMap(MapSquares.For(game).Map.Data, state.Locations);
        Assert.Contains((Squares.Value[5].Column, Squares.Value[5].Row, Terrain.PlaceIconCode(9)), map.Icons);
    }

    [Fact]
    public void TwoPlacesInEachOthersWayAreRefused()
    {
        if (Files is null)
        {
            return;
        }
        var (column, row) = Squares.Value[5];
        string Place(string key, int c, int r) => $$""" "{{key}}": { "name": "Mill", "kind": "village", "at": [{{c}}, {{r}}] } """;
        var one = Play(Mod("a", Place("x", column, row) + "," + Place("y", column, row)));
        Assert.Empty(one.Played);
        Assert.Contains(one.Log, l => l.Contains("stand on the same square: give each an \"if\"", StringComparison.Ordinal));
        // of two mods the later is left out, and the first is played
        var two = Play(("a", $$""" { "version": "1", "places": { {{Place("x", column, row)}} } } """),
            ("b", $$""" { "version": "1", "places": { {{Place("y", column, row)}} } } """));
        Assert.Equal(["a"], two.Played.Select(m => m.Source.Id));
        Assert.Contains(two.Log, l => l.Contains("stands in the way of \"Mill\"", StringComparison.Ordinal));
        // the sea is no place for a village, nor a city's square
        var sea = Play(Mod("a", Place("x", 2, 60)));
        Assert.Empty(sea.Played);
        var ulm = GameData.For(Files).World.CreateLocations()[64];
        Assert.Empty(Play(Mod("a", Place("x", ulm.X, ulm.Y))).Played);
    }

    // ---- the mod's own story ------------------------------------------------------------------------------------------------------

    [Fact]
    public void ConditionsQuestsAndMapEventsNameAPlaceByItsId()
    {
        if (Files is null)
        {
            return;
        }
        var set = Play(Mod("a", $$"""
            "mill": { "name": "Old Mill", "kind": "village", "at": {{At(5)}} }, "den": { "name": "Wolf Den", "kind": "cave", "at": {{At(9)}}, "if": { "state": "found" } }
            """, """
            "state": { "found": { "kind": "flag" } },
            "quests": { "fixed": { "title": "To $fixedDestination", "destination": { "place": "a:mill" }, "journal": { "x": "x" } },
                        "any": { "title": "y", "destination": { "random": [ "ownPlace" ], "distance": "any" }, "journal": { "x": "x" } } },
            "mapEvents": [ { "id": "smoke", "at": { "place": "a:mill" }, "within": 3, "card": 366 } ],
            """));
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        var (state, context, _) = Start(set);
        ModNewPlaces.Refresh(context);
        var mod = set.Played[0];
        new CardAction.StartQuest(mod.Quests[0], null, "x").Apply(context);
        Assert.Equal(414, Assert.IsType<ModQuestTarget.Place>(ModStates.Of(state, "a").Quests["fixed"].Details!.Destination).Index);
        // a random one of the mod's own places: only the open one
        Assert.Equal([414], QuestDetails.Candidates(state, mod.Quests[1].Destination!, "a"));
        ModStates.Of(state, "a").Game["found"] = 1;
        ModNewPlaces.Refresh(context);
        Assert.Equal([414, 415], QuestDetails.Candidates(state, mod.Quests[1].Destination!, "a"));
        // the event stands on the mill's square
        Assert.Equal(new MapSpot.Square(Squares.Value[5].Column, Squares.Value[5].Row), Assert.Single(mod.MapEvents).At);
    }

    [Fact]
    public void ARandomDestinationTakesTheModsOwnPlacesOfTheKindAndNeverAnothers()
    {
        if (Files is null)
        {
            return;
        }
        const string quest = """ "quests": { "q": { "title": "y", "destination": { "random": [ "village" ], "distance": "any" }, "journal": { "x": "x" } } }, """;
        var set = Play(Mod("a", $$""" "mill": { "name": "Old Mill", "kind": "village", "at": {{At(5)}} } """, quest),
            ("b", $$""" { "version": "1", "places": { "hut": { "name": "Hut", "kind": "village", "at": {{At(9)}} } } } """));
        var (state, _, _) = Start(set);
        var destination = set.Played[0].Quests[0].Destination!;
        var game = QuestDetails.Candidates(state, destination, null);
        Assert.DoesNotContain(game, i => i >= 414);
        Assert.Equal([.. game, 414], QuestDetails.Candidates(state, destination, "a"));
        Assert.Equal([.. game, 415], QuestDetails.Candidates(state, destination, "b"));
    }

    [Fact]
    public void AStoryThatNamesAPlaceNoPlayedModAddsIsNotPlayed()
    {
        if (Files is null)
        {
            return;
        }
        var set = Play(("m", """
            { "version": "1", "quests": { "q": { "title": "y", "destination": { "place": "gone:mill" }, "journal": { "x": "x" } } },
              "cards": [ { "number": 366, "savesAs": 12, "name": "$Test00", "pages": [ { "id": "p", "text": "x", "next": 12 } ] } ] }
            """));
        Assert.Empty(set.Played);
        Assert.Contains(set.Log, l => l.Contains("its story names the place \"gone:mill\", which no played mod adds", StringComparison.Ordinal));
    }

    // a mod with a village, one that comes and goes, and a town, with a state and two events on a date that ask for them
    private static ModSet Joined() => Play(("a", $$"""
        { "version": "1.0",
          "places": { "mill": { "name": "Old Mill", "kind": "village", "at": {{At(5)}}, "card": 366 },
                      "camp": { "name": "Camp", "kind": "town", "at": {{At(9)}}, "card": 366, "if": { "state": "found" } },
                      "den": { "name": "Wolf Den", "kind": "cave", "at": {{At(12)}} } },
          "state": { "found": { "kind": "flag" } },
          "cityStates": { "fair": { "conditions": ["siege", "fair"], "arrival": 367, "prices": { "buy": 200 }, "closedShops": ["blacksmith"] } },
          "events": [ { "id": "word", "card": 368, "if": "at(a:mill)" }, { "id": "herald", "card": 368, "where": "village" }, { "id": "bear", "card": 368, "if": "at(a:den)" } ],
          "cards": [
            { "number": 366, "savesAs": 12, "name": "$Test00", "pages": [ { "id": "p", "text": "x", "next": 12 } ] },
            { "number": 367, "savesAs": 12, "name": "$Test01", "pages": [ { "id": "p", "text": "Flags.", "do": { "endCityState": "fair", "at": "a:mill" }, "next": 12 } ] },
            { "number": 368, "savesAs": 12, "name": "$Test02", "pages": [ { "id": "p", "text": "Word comes.", "do": [
                { "cityState": "fair", "at": ["a:mill", "a:camp"], "for": { "days": 2 } }, { "later": "word", "in": { "days": 1 } },
                { "later": "herald", "in": { "days": 1 } }, { "later": "bear", "in": { "days": 1 } } ], "next": "previous" } ] } ] }
        """));

    // the game as DarklandsGame sets it up: the states' layer and the places opened as the story has them
    private static (GameState State, CardContext Context, GameData Game) StartJoined(ModSet set, uint seed = 1)
    {
        var (state, context, game) = Start(set, seed);
        state.CityStates = ModCityStates.Of(state, set.CityStates, game.World.CreateLocations(), GameData.For(Files!).World.CreateLocations());
        ModNewPlaces.Refresh(context);
        return (state, context, game);
    }

    /// <summary>A city state lasts in a mod's own place as in a village: its card on arriving, its conditions, prices and shut shops, for its days only.</summary>
    [Fact]
    public void ACityStateLastsInAModsPlaceToo()
    {
        if (Files is null)
        {
            return;
        }
        var set = Joined();
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        // its arrival card saves as the map: right for a place of the mod, which the .SAV always leaves on the map
        Assert.DoesNotContain(set.Log, l => l.Contains("savesAs", StringComparison.Ordinal));
        var (state, context, game) = StartJoined(set);
        var states = state.CityStates!;
        ModStates.Of(state, "a").Game["found"] = 1;
        Assert.True(ModNewPlaces.Refresh(context));
        set.Cards.Find(368)!.Run(context);
        foreach (var place in new[] { 414, 415 })
        {
            // the camp began the game closed: opened by its story it is still the mod's, not a place the game's story has changed
            Assert.False(states.GameHolds(place));
            Assert.Equal((367, new CityPrices(200, 100)), (states.ArrivalCard(place), states.PricesAt(place)));
            Assert.True(states.ShopClosed("blacksmith", place) && states.FairAt(place));
            Assert.Equal(2, LocationRules.FlagsSeen(state, place));
            Assert.Equal(0, state.Locations[place].Flags);
        }
        Assert.Empty(states.At(416));
        // arriving shows the state's card, and the place's own once it is over; "state.fair" is asked of the place
        var travel = new OverlandTravel(state, new WorldMap(MapSquares.For(game).Map.Data, state.Locations), _ => false);
        state.CurrentLocation = GameState.Wilderness;
        Assert.Equal(367, StepOn(travel, Squares.Value[5].Column, Squares.Value[5].Row));
        set.Cards.Find(367)!.Run(context);
        state.CurrentLocation = GameState.Wilderness;
        Assert.Equal(366, StepOn(travel, Squares.Value[5].Column, Squares.Value[5].Row));
        state.CurrentLocation = GameState.Wilderness;
        Assert.Equal(367, StepOn(travel, Squares.Value[9].Column, Squares.Value[9].Row));
        state.Date = state.Date.AddHours(48);
        Assert.Empty(states.At(415));
    }

    /// <summary>
    /// An event on a date may wait for a mod's own place: it starts before the card the place opens with, and leads back to it as it was; a
    /// village or a town of the mod is a village to it, a cave is not; on the road beside the place it waits.
    /// </summary>
    [Fact]
    public void AnEventOnADateWaitsForAModsPlace()
    {
        if (Files is null)
        {
            return;
        }
        var set = Joined();
        var (state, context, _) = StartJoined(set);
        var events = new ModEvents(set.Events, context);
        set.Cards.Find(368)!.Run(context);
        foreach (var place in new[] { "word", "herald", "bear" })
        {
            Assert.True(ModStates.Of(state, "a").Events.Due.ContainsKey(place));
        }
        ModStates.Of(state, "a").Events.Due.Remove("herald");
        state.Date = state.Date.AddHours(24);
        (state.CurrentLocation, state.MapPosition) = (GameState.Wilderness, new MapPosition(Squares.Value[5].Column + 1, Squares.Value[5].Row));
        Assert.Null(events.OnTheRoad());
        // in a city's menu neither place is here
        state.CurrentLocation = 3;
        Assert.Null(events.AtMenu(0x12));
        // in the mill: before the state's card or the place's own, never before another of the mod's cards
        (state.CurrentLocation, state.CurrentCard, state.PreviousCard) = (414, 366, 12);
        Assert.Null(events.AtMenu(368));
        Assert.Equal(368, events.AtMenu(366));
        Assert.Equal(new InterruptedMenu(366, 12), ModStates.Interrupted(state));
        // while its cards run nothing more starts; back at the place's card, all is as it was
        (state.PreviousCard, state.CurrentCard) = (366, 368);
        Assert.Null(events.AtMenu(366));
        ModEvents.AfterCard(state, 367);
        Assert.NotNull(ModStates.Interrupted(state));
        ModEvents.AfterCard(state, 366);
        Assert.Null(ModStates.Interrupted(state));
        Assert.Equal(12, state.PreviousCard);
        Assert.Null(events.AtMenu(366));
        // the cave opens with the plain card; an event for a village does not come there, nor cut a night short, but in the town it does
        var plain = state.Locations[416].ArrivalCard;
        ModStates.Of(state, "a").Events.Due["herald"] = ModStates.HourNumber(state.Date);
        ModStates.Of(state, "a").Events.Due.Remove("bear");
        state.CurrentLocation = 416;
        Assert.Null(events.AtMenu(plain));
        Assert.Null(events.HoursTo(8, wild: false));
        state.CurrentLocation = 415;
        Assert.Equal(0, events.HoursTo(8, wild: false));
        Assert.Equal(368, events.AtMenu(366));
        ModStates.SetInterrupted(state, null);
        ModStates.Of(state, "a").Events.Due["bear"] = ModStates.HourNumber(state.Date);
        state.CurrentLocation = 416;
        Assert.Equal(368, events.AtMenu(plain));
    }

    // ---- the game does not see them -----------------------------------------------------------------------------------------------

    // the fifty places' mod also has a state, on in every one of them, and events that wait for them
    private const string FiftysStory = """
        "cityStates": { "fair": { "conditions": ["siege", "alert", "ban", "fair"], "prices": { "buy": 300, "sell": 50 }, "closedShops": ["merchant", "blacksmith"] } },
        "events": [ { "id": "herald", "on": { "day": 1, "month": 6 }, "card": 366, "if": "at(fifty:p0)" } ],
        "cards": [ { "number": 366, "savesAs": 12, "name": "$Test00", "pages": [ { "id": "p", "text": "x", "do": { "cityState": "fair", "at": "fifty:p1" }, "next": 12 } ] } ],
        """;

    // the state on in all the fifty, as the game sets it up; nothing without them
    private static void StatesOn(ModSet set, GameState state, GameData game)
    {
        if (set.CityStates.Count == 0)
        {
            return;
        }
        state.CityStates = ModCityStates.Of(state, set.CityStates, game.World.CreateLocations(), []);
        for (var place = Location.GameCount; place < state.Locations.Count; place++)
        {
            ModStates.Of(state, "fifty").Write("fair", place, 1, null);
        }
        Assert.True(state.CityStates!.At(Location.GameCount).Any());
    }

    // fifty places all over the map, of every kind in turn
    private static ModSet Fifty()
    {
        var step = Squares.Value.Count / 50;
        var set = Play(("fifty", $$""" { "version": "1", {{FiftysStory}} "places": { {{string.Join(",\n", Enumerable.Range(0, 50).Select(i =>
            $$""" "p{{i}}": { "name": "Place {{i}}", "kind": "{{NewPlaceKind.All[i % NewPlaceKind.All.Count].Word}}", "at": {{At(i * step)}} } """))}} } } """));
        Assert.True(set.NewPlaces.Count == 50, string.Join("\n", set.Log));
        return set;
    }

    // everything the game holds: the .SAV's bytes and the place of the random numbers
    private static string Everything(GameState state)
    {
        var (sav, bsv) = OriginalSaves.Write(state);
        return $"{((MscRandom)state.Random).State:X8} {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData([.. sav, .. bsv]))}";
    }

    /// <summary>The searches the game's quests, errands and prices make, from all over the map, find and draw the same.</summary>
    [Fact]
    public void EverySearchAndQuestOfTheGameGoesAsWithoutThem()
    {
        if (Files is null)
        {
            return;
        }
        string Told(ModSet set)
        {
            var told = new StringBuilder();
            for (var seed = 1u; seed <= 40; seed++)
            {
                var (state, _, game) = Start(set, seed, city: (int)seed * 2);
                StatesOn(set, state, game);
                void Say(object value) => told.Append(CultureInfo.InvariantCulture, $"{value} ");
                foreach (var icon in Enumerable.Range(0, 28))
                {
                    for (var x = 20; x < 320; x += 60)
                    {
                        Say(LocationRules.NearestOfType(state, x, x * 2, icon));
                        Say(LocationRules.FarOfType(state, x, x * 2, icon));
                        Say(LocationRules.NearestCity(state, x, x * 2));
                        Say(PartyStanding.NearestTown(state, x, x * 2));
                    }
                    Say(LocationRules.RandomOfType(state, icon));
                }
                Quests.StartDragon(state);
                Quests.StartMine(state);
                Quests.StartSabbat(state);
                Quests.StartQuest7(state);
                Say(Quests.StartQuest10(state, 1, out var site));
                Say(site);
                Say(Everything(state));
                for (var month = 0; month < 14; month++)
                {
                    TimePassage.AdvanceDays(state, 31);
                    Say(Everything(state));
                }
                told.AppendLine();
            }
            return told.ToString();
        }
        Assert.Equal(Told(Play()), Told(Fifty()));
    }

    /// <summary>Every card of the game, with each of its first options, in a city, at a village and on the road, shows, draws and leaves the same.</summary>
    [Fact]
    public void EveryCardOfTheGameRunsAsWithoutThem()
    {
        if (Files is null)
        {
            return;
        }
        string[] Told(ModSet set)
        {
            var told = new List<string>();
            foreach (var card in new CardRegistry().Original.Values.OrderBy(c => c.Number))
            {
                foreach (var place in new[] { 3, 120, GameState.Wilderness })
                {
                    for (var option = 0; option < 5; option++)
                    {
                        var (state, _, game) = Start(set, (uint)(option + 7), 3);
                        StatesOn(set, state, game);
                        state.CurrentLocation = place;
                        state.CurrentCard = card.Number;
                        Array.Fill(state.OptionFlags, 1);
                        var screen = new ScriptedScreen(option);
                        string next;
                        try
                        {
                            next = card.Run(new CardContext(state, game.World, screen) { PersonalNames = CardHarness.PersonalNames }).ToString(CultureInfo.InvariantCulture);
                        }
                        catch (Exception e) when (place == GameState.Wilderness && e is ArgumentException or IndexOutOfRangeException)
                        {
                            // a town's card on the road, where the game never shows it
                            next = e.GetType().Name;
                        }
                        told.Add($"card {card.Number} at {place}, option {option}: {next} {Everything(state)} {string.Join("|", screen.Log)}");
                    }
                }
            }
            return [.. told];
        }
        var (without, with) = (Told(Play()), Told(Fifty()));
        Assert.True(without.Length > 5000, $"{without.Length} runs");
        Assert.Equal(without, with);
    }

    /// <summary>A long walk over the game's map: the same land, arrivals, encounters and random numbers; the map drawn the same but for the fifty icons.</summary>
    [Fact]
    public void AWalkOverTheMapGoesAsWithoutThemButOnTheirOwnSquares()
    {
        if (Files is null)
        {
            return;
        }
        var fifty = Fifty();
        var taken = fifty.NewPlaces.Select(p => (p.X, p.Y)).ToHashSet();
        (List<string> Told, WorldMap Map) Walk(ModSet set)
        {
            var (state, context, game) = Start(set, 5);
            StatesOn(set, state, game);
            ModNewPlaces.Refresh(context);
            state.CurrentLocation = GameState.Wilderness;
            var map = new WorldMap(MapSquares.For(game).Map.Data, state.Locations);
            var events = set.Events.Count > 0 ? new ModEvents(set.Events, context) : null;
            var travel = new OverlandTravel(state, map, _ => false) { HourPassed = () => TimePassage.Advance(state, 1), ModEvents = events };
            var told = new List<string>();
            var squares = MapSquares.For(GameData.For(Files!));
            foreach (var (column, row) in squares.FitSquares(squares.MainLand).Where((s, i) => i % 7 == 0 && !taken.Contains(s)))
            {
                told.Add($"{column},{row}: {StepOn(travel, column, row)} {state.CurrentLocation} {((MscRandom)state.Random).State:X8}");
                state.CurrentLocation = GameState.Wilderness;
            }
            told.Add(Everything(state));
            return (told, map);
        }
        var (without, with) = (Walk(Play()), Walk(fifty));
        Assert.True(without.Told.Count > 1000);
        Assert.Equal(without.Told, with.Told);
        Assert.Equal(without.Map.Icons.Order(), with.Map.Icons.Where(i => !taken.Contains((i.Column, i.Row))).Order());
        Assert.Equal(without.Map.Icons.Count() + 50, with.Map.Icons.Count());
    }

    /// <summary>Without a new place the played mods install nothing: the same 414 places, and no card of ours.</summary>
    [Fact]
    public void AModWithoutPlacesAddsNothing()
    {
        if (Files is null)
        {
            return;
        }
        var set = Play(Mod("a", ""));
        Assert.Single(set.Played);
        Assert.Empty(set.NewPlaces);
        Assert.DoesNotContain(set.Cards.ModCards.Values, r => r.Card is QuietPlaceCard);
        Assert.Equal(414, Start(set).State.Locations.Count);
    }
}
