using System.Globalization;
using System.Text;
using Darklands.Content;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Content.Maps;
using Darklands.Core;
using Darklands.Core.Events;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Simulation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Cards.Tests;

/// <summary>
/// The made-up map of <see cref="MadeUpMap"/> played as a mod with the player's own copy of the game: what it takes from the game's cities
/// and places, every card on it, a step into each place; and, the other way round, that a game at home does not know the mod is there.
/// </summary>
public sealed class ModMapGameTests
{
    private static readonly GameFiles? Files =
        Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is { } folder && GameFiles.IsGameFolder(folder) ? new GameFiles(folder) : null;

    // the mod as the program loads it, with every check
    private static ModSet Played()
    {
        var set = ModSet.Load([ModFolders.Read(MadeUpMap.Write())], game: GameData.For(Files!));
        Assert.Single(set.Played);
        return set;
    }

    private static CardContext Context(GameState state, WorldData world, ScriptedScreen screen) => new(state, world, screen)
    {
        PersonalNames = CardHarness.PersonalNames, OwnWords = text => OriginalMessageText.OwnWords(text)!,
    };

    // a new game at home; and one put onto the map
    private static (GameState State, WorldData World) AtHome(ModSet set, uint seed)
    {
        var game = GameData.With(Files!, set.Records);
        var state = NewGame.Quickstart(game.World, seed);
        (state.SavedCard, state.SavedCard2, state.PreviousCard) = (6, 6, 6);
        state.Data = game.World;
        return (state, game.World);
    }

    private static (GameState State, WorldData World) OnTheMap(ModSet set, uint seed, int? city = null)
    {
        var (state, _) = AtHome(set, seed);
        var world = GameData.With(Files!, set.Records).MapWorld(MadeUpMap.FullName)!;
        MapStart.Put(state, world, city);
        return (state, world);
    }

    /// <summary>
    /// Every city of the game may be the model: the town gets its shops, and none of its names. Each name of a building is the author's or the
    /// same plain word whatever the model.
    /// </summary>
    [Fact]
    public void ATownLikeAnyCityOfTheGameHasNoneOfItsNames()
    {
        if (Files is null)
        {
            return;
        }
        var (cities, places) = (Files.Read("DARKLAND.CTY"), Files.Read("DARKLAND.LOC"));
        var words = Enumerable.Range(0, 28).Select(_ => new HashSet<string>()).ToArray();
        for (var like = 0; like < Location.CityCount; like++)
        {
            var map = MadeUpMap.Read(MadeUpMap.Write(MadeUpMap.World().Replace("\"name\": \"Hill Town\", \"like\": 12",
                string.Create(CultureInfo.InvariantCulture, $"\"name\": \"Hill Town\", \"like\": {like}"), StringComparison.Ordinal)));
            Assert.Equal(like, map.Cities[MadeUpMap.Hill].Like);
            var built = ModMapBuilder.Build(map, cities, places).Cities.AsSpan(1 + MadeUpMap.Hill * CityRecord.Size, CityRecord.Size).ToArray();
            Assert.Equal(("Hill Town", "Hill Town"), (Text(built, 0), Text(built, 0x20)));
            for (var field = 0; field < words.Length && 0x6E + 0x20 * (field + 1) <= built.Length; field++)
            {
                words[field].Add(Text(built, 0x6E + 0x20 * field));
            }
        }
        Assert.All(words, seen => Assert.True(seen.Where(w => w.Length > 0).Count() <= 1, string.Join(", ", seen)));
        static string Text(byte[] record, int at) => Encoding.Latin1.GetString(record, at, 0x20).Split('\0')[0];
    }

    /// <summary>A step onto each place's square leads into it, to the card the game has for its kind; the closed kinds take nobody in.</summary>
    [Fact]
    public void EachPlaceOfTheMapIsEntered()
    {
        if (Files is null)
        {
            return;
        }
        var (state, world) = OnTheMap(Played(), 1, MadeUpMap.Harbour);
        _ = Context(state, world, new ScriptedScreen(-1));
        var squares = MapSquares.OfMap(world);
        var entered = 0;
        for (var number = 0; number < state.Locations.Count; number++)
        {
            var place = state.Locations[number];
            if (place.X == ClosedPlace.X)
            {
                continue;
            }
            var travel = new OverlandTravel(state, new WorldMap(squares.Map.Data, state.Locations), _ => false);
            state.CurrentLocation = GameState.Wilderness;
            var (column, row) = (place.X, number < Location.CityCount ? place.Y + 1 : place.Y);
            var card = travel.Step(column * WorldMap.TileWidth + (row % 2 == 1 ? 8 : 0), row * WorldMap.RowHeight - 6).Card;
            if (place.ArrivalCard != NewPlace.Closed)
            {
                Assert.Equal((number, place.ArrivalCard), (state.CurrentLocation, card));
                entered++;
            }
            else
            {
                Assert.NotEqual(number, state.CurrentLocation);
            }
        }
        Assert.InRange(entered, 15, 18);
    }

    /// <summary>Every card of the game, with its first options, in a city of the map, in its village and on its roads: each goes on to a card.</summary>
    [Fact]
    public void EveryCardOfTheGameRunsOnTheMap()
    {
        if (Files is null)
        {
            return;
        }
        var set = Played();
        var village = Location.CityCount + MadeUpMap.Places.ToList().FindIndex(p => p.Kind.Word == "village");
        var runs = 0;
        foreach (var card in new CardRegistry().Original.Values.OrderBy(c => c.Number))
        {
            foreach (var place in new[] { MadeUpMap.Harbour, MadeUpMap.Isle, village, GameState.Wilderness })
            {
                for (var option = 0; option < 5; option++)
                {
                    // what the card does here, and what it does at home at the same kind of place
                    var onTheMap = OnTheMap(set, (uint)(option + 7), MadeUpMap.Harbour);
                    var here = Outcome(card, onTheMap, place, option);
                    if (here.Failed is { } failed)
                    {
                        // outside the cities a card goes by the record of the city read last (its government chooses a menu): the same one for both
                        var atHome = AtHome(set, (uint)(option + 7));
                        //   and on the road by the square the party stands on (the names of those it meets)
                        atHome.State.City = onTheMap.State.City;
                        atHome.State.MapPosition = onTheMap.State.MapPosition;
                        var home = Outcome(card, atHome, place == village ? 120 : place == MadeUpMap.Isle ? 50 : place, option);
                        Assert.True(home.Failed == failed, $"card 0x{card.Number:X} at {place}, option {option}, on the map: {failed}; at home: {home.Failed ?? "nothing"}");
                    }
                    else
                    {
                        Assert.True(here.Next is >= -6 and <= -2 or -0x63 or (>= 1 and <= 365), $"card 0x{card.Number:X} at {place}, option {option} led to {here.Next}");
                    }
                    Assert.True(here.At is -1 or (>= 0 and < 3) or (>= Location.CityCount and < Location.CityCount + 15), $"card 0x{card.Number:X} at {place}, option {option} left the party at {here.At}");
                    runs++;
                }
            }
        }
        Assert.True(runs > 6000, $"{runs} runs");
    }

    /// <summary>
    /// Runs a card. A card that fails tells what went wrong and how far it had come: the exception and its message, all it had shown until
    /// then, and the random numbers drawn. Not where the stack was: a small method is on it or not as the JIT compiled it by then.
    /// </summary>
    private static (int Next, int At, string? Failed) Outcome(Card card, (GameState State, WorldData World) game, int place, int option)
    {
        var (state, world) = game;
        var screen = new ScriptedScreen(option);
        (state.CurrentLocation, state.CurrentCard) = (place, card.Number);
        Array.Fill(state.OptionFlags, 1);
        try
        {
            return (card.Run(Context(state, world, screen)), state.CurrentLocation, null);
        }
        catch (Exception e) when (e is not Xunit.Sdk.XunitException)
        {
            return (0, state.CurrentLocation, $"{e.GetType().Name}: {e.Message} after [{string.Join(", ", screen.Log)}], random {((MscRandom)state.Random).State:X8}");
        }
    }

    /// <summary>
    /// The comparison above sees a fault that is the map's own: another exception, the same with another message, or the same one earlier, later
    /// or after another random number. The same fault at the same point is the same, however often it has run.
    /// </summary>
    [Fact]
    public void AFaultOfTheMapsOwnIsTold()
    {
        if (Files is null)
        {
            return;
        }
        var set = Played();
        string Fault(bool onTheMap, Action<CardContext> ends) =>
            Outcome(new FailingCard(ends), onTheMap ? OnTheMap(set, 7, MadeUpMap.Harbour) : AtHome(set, 7), MadeUpMap.Harbour, 0).Failed!;
        void Usual(CardContext c)
        {
            c.Screen.Text(1);
            _ = c.Random(6);
            throw new InvalidOperationException("no such place");
        }
        var home = Fault(false, Usual);
        for (var again = 0; again < 100; again++)
        {
            Assert.Equal(home, Fault(true, Usual));
        }
        Action<CardContext>[] others =
        [
            c => { c.Screen.Text(1); _ = c.Random(6); throw new ArgumentException("no such place"); },
            c => { c.Screen.Text(1); _ = c.Random(6); throw new InvalidOperationException("no such city"); },
            c => { _ = c.Random(6); throw new InvalidOperationException("no such place"); },
            c => { c.Screen.Text(1); c.Screen.Text(2); _ = c.Random(6); throw new InvalidOperationException("no such place"); },
            c => { c.Screen.Text(1); throw new InvalidOperationException("no such place"); },
        ];
        Assert.All(others, other => Assert.NotEqual(home, Fault(true, other)));
    }

    private sealed class FailingCard(Action<CardContext> ends) : Card
    {
        public override int Number => 6;

        public override int Run(CardContext c)
        {
            ends(c);
            return Number;
        }
    }

    /// <summary>
    /// The mod is played and the player stays at home: every card, every quest and fourteen months go as without it, to the last random number
    /// and the last byte of the saved game.
    /// </summary>
    [Fact]
    public void AtHomeNothingKnowsOfTheMap()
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
                    for (var option = 0; option < 3; option++)
                    {
                        var game = AtHome(set, (uint)(option + 7));
                        var (next, _, failed) = Outcome(card, game, place, option);
                        told.Add($"card {card.Number} at {place}, option {option}: {next} {failed} {Everything(game.State)}");
                    }
                }
            }
            for (var seed = 1u; seed <= 10; seed++)
            {
                var (state, world) = AtHome(set, seed);
                _ = Context(state, world, new ScriptedScreen(-1));
                Quests.StartDragon(state);
                Quests.StartMine(state);
                Quests.StartSabbat(state);
                for (var month = 0; month < 14; month++)
                {
                    TimePassage.AdvanceDays(state, 31);
                    told.Add($"seed {seed}, month {month}: {Everything(state)}");
                }
            }
            return [.. told];
        }
        var (without, with) = (Told(ModSet.None()), Told(Played()));
        Assert.True(without.Length > 3000, $"{without.Length} runs");
        Assert.Equal(without, with);
    }

    private static string Everything(GameState state)
    {
        var (sav, bsv) = OriginalSaves.Write(state);
        return $"{((MscRandom)state.Random).State:X8} {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData([.. sav, .. bsv]))}";
    }

    /// <summary>A saved game of home, loaded while the party is on a map, is the game that was saved: nothing of the map comes with it.</summary>
    [Fact]
    public void AGameOfHomeLoadedFromAMapIsTheGameThatWasSaved()
    {
        if (Files is null)
        {
            return;
        }
        var set = Played();
        var (home, world) = AtHome(set, 5);
        var (sav, bsv) = OriginalSaves.Write(home);
        // read with a game at home running, and with one on the map
        var expected = OriginalSaves.Read(sav, bsv, "HOME.SAV", world, AtHome(set, 9).State).State;
        var (away, _) = OnTheMap(set, 9, MadeUpMap.Isle);
        _ = away.City;
        var loaded = OriginalSaves.Read(sav, bsv, "HOME.SAV", world, away).State;
        Assert.Null(loaded.Data.Map);
        Assert.Equal((expected.CurrentLocation, expected.Here?.Name), (loaded.CurrentLocation, loaded.Here?.Name));
        Assert.Equal(expected.City.ToArray(), loaded.City.ToArray());
        Assert.Equal(expected.Locations.Select(p => (p.Name, p.X, p.Y, p.Icon)), loaded.Locations.Select(p => (p.Name, p.X, p.Y, p.Icon)));
    }

    /// <summary>A year and two months on the map with the player's own copy of the game: quests start only at places it has.</summary>
    [Fact]
    public void FourteenMonthsPassOnTheMap()
    {
        if (Files is null)
        {
            return;
        }
        var set = Played();
        var quests = 0;
        for (var seed = 1u; seed <= 10; seed++)
        {
            var (state, world) = OnTheMap(set, seed);
            _ = Context(state, world, new ScriptedScreen(-1));
            for (var month = 0; month < 14; month++)
            {
                TimePassage.AdvanceDays(state, 31);
                foreach (var quest in state.Events.All().Select(e => e.Event).Where(e => e.Kind == EventKinds.Quest && e.Location >= 0))
                {
                    quests++;
                    Assert.NotEqual(ClosedPlace.Icon, state.Locations[quest.Location].Icon);
                }
            }
        }
        Assert.True(quests > 0);
    }
}
