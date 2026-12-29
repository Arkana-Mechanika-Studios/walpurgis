using System.Globalization;
using Darklands.Cards.Scripts;
using Darklands.Content;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;
using Darklands.Core.Economy;
using Darklands.Core.Lands;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// The passages between the game's own lands and the made-up map (<see cref="MadeUpMap"/>) at the docks of the player's own copy of the game:
/// which line they take, what they cost, where they lead, and that a game without them is as it always was.
/// </summary>
public sealed class CrossingTests
{
    private const int FirstLine = 0, FifthLine = 4, Arrival = 0x5A;

    private static readonly OriginalBehaviour Fixed = OriginalBehaviour.Of(RulePreset.Fixed);

    private static readonly GameFiles? Files =
        Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is { } folder && GameFiles.IsGameFolder(folder) ? new GameFiles(folder) : null;

    // the made-up map as a mod whose ships sail from these cities at home to its harbour
    private static string Folder(string mod, params int[] homeCities)
    {
        var world = MadeUpMap.World().Replace("\"places\": [", "\"crossings\": [" + string.Join(", ", homeCities.Select(c =>
            string.Create(CultureInfo.InvariantCulture, $$"""{ "city": "harbour", "homeCity": {{c}} }"""))) + "], \"places\": [", StringComparison.Ordinal);
        var written = MadeUpMap.Write(world, manifest: MadeUpMap.Manifest("{ }").Replace($"\"id\": \"{MadeUpMap.Mod}\"", $"\"id\": \"{mod}\"", StringComparison.Ordinal));
        if (mod == MadeUpMap.Mod)
        {
            return written;
        }
        var folder = Path.Combine(Path.GetDirectoryName(written)!, mod);
        Directory.Move(written, folder);
        return folder;
    }

    private static (GameData Data, ModSet Set) Sailing(params string[] folders)
    {
        var set = ModSet.Load(folders.Select(f => ModFolders.Read(f)), game: GameData.For(Files!));
        return (GameData.With(Files!, set.Records), set);
    }

    // a game at home in that city by day, begun without any mod
    private static GameState AtHome(int city, OriginalBehaviour? rules = null, int day = 1, uint seed = 5)
    {
        var state = NewGame.Quickstart(GameData.For(Files!).Original.World, seed);
        state.Data = GameData.For(Files!).Original.World;
        state.Behaviour = rules ?? Fixed;
        (state.CurrentLocation, state.PreviousCard, state.CurrentCard) = (city, 6, Docks.CardNumber);
        state.MapPosition = state.Locations[city].Position;
        state.City = state.Data.LoadCity(city);
        state.Date = state.Date with { Hour = 9, Day = (short)day };
        state.Party.Purse = Money.From(50, 0, 0);
        return state;
    }

    private static CardContext Context(GameState state, GameData? data, ICardScreen screen) => new(state, (WorldData)state.Data, screen)
    {
        PersonalNames = CardHarness.PersonalNames, OwnWords = text => OriginalMessageText.OwnWords(text)!,
        Crossings = data is null ? null : () => Crossings.At(state, data),
    };

    // the docks' card with that line chosen
    private static (int Next, ScriptedScreen Screen, CardContext Context) AtTheDocks(GameState state, GameData? data, int line)
    {
        var screen = new ScriptedScreen(line);
        var context = Context(state, data, screen);
        return (new Docks().Run(context), screen, context);
    }

    // the first day of the month on which a ship sails on that line
    private static GameState OnASailingDay(int city, GameData data, int line) => Enumerable.Range(1, 12).Select(day => AtHome(city, day: day))
        .First(s => AtTheDocks(AtHome(city, day: s.Date.Day), data, 6).Screen.FirstOptions![line] == OptionState.Enabled);

    /// <summary>A passage takes the first line no port has; where the four are full, the fifth.</summary>
    [Theory]
    [InlineData(0, FirstLine)]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    [InlineData(13, 2)]
    [InlineData(39, 3)]
    [InlineData(9, FifthLine)]
    [InlineData(12, FifthLine)]
    [InlineData(85, FifthLine)]
    public void APassageTakesTheFirstFreeLine(int city, int line)
    {
        if (Files is null)
        {
            return;
        }
        var (data, set) = Sailing(Folder(MadeUpMap.Mod, city));
        Assert.Equal([], set.Played.SelectMany(m => m.Warnings).Where(w => w.Contains("no line left", StringComparison.Ordinal)));
        var passage = Assert.Single(Crossings.At(AtHome(city), data));
        Assert.Equal((line, MadeUpMap.Harbour, MadeUpMap.FullName), (passage.Line, passage.City, passage.To.Data.Map?.FullName));
        var plain = AtTheDocks(AtHome(city), null, 6);
        var (next, screen, context) = AtTheDocks(AtHome(city), data, 6);
        Assert.Equal("Harbour Town (The Northland)", context.Variables.Named[line]);
        Assert.NotEqual(OptionState.Hidden, screen.FirstOptions![line]);
        // the game's own lines are as without the mod, and so is what follows
        Assert.Equal(plain.Screen.FirstOptions!.Where((_, i) => i != line), screen.FirstOptions!.Where((_, i) => i != line));
        Assert.Equal((plain.Next, plain.Screen.Log), (next, screen.Log), (a, b) => a.Item1 == b.Item1 && a.Item2.SequenceEqual(b.Item2));
    }

    /// <summary>Every harbour of the game has a line for one passage; a city without docks is refused by name.</summary>
    [Fact]
    public void EveryHarbourHasALineAndACityWithoutDocksIsRefused()
    {
        if (Files is null)
        {
            return;
        }
        var home = GameData.For(Files).Original.World;
        var without = Enumerable.Range(0, Location.CityCount).Where(c => (home.LoadCity(c).Contents & (int)CityContents.Docks) == 0).ToArray();
        Assert.Equal([14, 17, 20, 24, 27, 28, 33, 45, 47, 55, 61, 63, 75], without);
        var (data, _) = Sailing(Folder(MadeUpMap.Mod, [.. Enumerable.Range(0, Location.CityCount).Except(without).Take(3)]));
        Assert.Single(data.ModMaps);
        var (none, refused) = Sailing(Folder(MadeUpMap.Mod, 14));
        Assert.Empty(none.ModMaps);
        Assert.Contains(refused.Log, l => l.Contains($"a crossing leads to the game's city 14, {home.CreateLocations()[14].Name}, which has no docks", StringComparison.Ordinal));
    }

    /// <summary>Two mods at a harbour with one line: the first played has it, the other is named in the log and the list of mods.</summary>
    [Fact]
    public void TheModPlayedFirstHasTheLastLine()
    {
        if (Files is null)
        {
            return;
        }
        var (data, set) = Sailing(Folder("first-land", 12), Folder("later-land", 12, 0));
        Assert.Equal(2, set.Played.Count);
        Assert.Equal("first-land:northland", Assert.Single(Crossings.At(AtHome(12), data)).To.Data.Map?.FullName);
        Assert.Equal("later-land:northland", Assert.Single(Crossings.At(AtHome(0), data)).To.Data.Map?.FullName);
        var harbour = GameData.For(Files).Original.World.CreateLocations()[12].Name;
        var says = $"later-land: map \"northland\": no ship sails from {harbour} (12) to \"harbour\": the docks there have no line left";
        Assert.Contains(says, set.Log);
        Assert.Contains(says, set.Played.Single(m => m.Source.Id == "later-land").Warnings);
        Assert.DoesNotContain(set.Log, l => l.StartsWith("first-land", StringComparison.Ordinal) && l.Contains("no line left", StringComparison.Ordinal));
    }

    /// <summary>Out and back by ship: the fare and the days are a port's, the card of arrival follows, and home is as it was left.</summary>
    [Theory]
    [InlineData(0, FirstLine)]
    [InlineData(12, FifthLine)]
    public void ThePartySailsThereAndBack(int city, int line)
    {
        if (Files is null)
        {
            return;
        }
        var (data, _) = Sailing(Folder(MadeUpMap.Mod, city));
        var state = OnASailingDay(city, data, line);
        var names = state.Locations.Select(l => l.Name).ToList();
        var (purse, left) = (state.Party.Purse, ModStates.HourNumber(state.Date));
        var (next, screen, context) = AtTheDocks(state, data, line);
        Assert.Equal(Arrival, next);
        Assert.Contains("text 9", screen.Log);
        Assert.Equal((MadeUpMap.FullName, MadeUpMap.Harbour), (state.Data.Map?.FullName, state.CurrentLocation));
        Assert.Equal(purse.Subtract(context.Variables.Money[line]), state.Party.Purse);
        // an hour at the docks, one to three waiting, two to four days at sea
        Assert.InRange(ModStates.HourNumber(state.Date) - left, 1 + 1 + 48, 1 + 3 + 95);
        Assert.Equal(city, state.Lands.Home!.Place);

        // the ship back takes the line after the docks of the map
        var back = Assert.Single(Crossings.At(state, data));
        Assert.Equal((1, city, (string?)null), (back.Line, back.City, back.To.Data.Map?.FullName));
        for (var days = 0; state.Data.Map is not null; days++)
        {
            Assert.InRange(days, 0, 4);
            state.Date = state.Date with { Hour = 9 };
            (state.CurrentCard, state.PreviousCard) = (Docks.CardNumber, 6);
            // (a look at the card first, leaving for the main street: on a day without this ship the line cannot be chosen)
            var (_, look, _) = AtTheDocks(state, data, 6);
            Assert.Equal(OptionState.Hidden, look.FirstOptions![FifthLine]);
            if (look.FirstOptions[back.Line] != OptionState.Enabled)
            {
                Core.Rules.TimePassage.Advance(state, 23);
                continue;
            }
            (next, _, context) = AtTheDocks(state, data, back.Line);
            Assert.Equal($"{names[city]} (Germany)", context.Variables.Named[back.Line]);
        }
        Assert.Equal((Arrival, city), (next, state.CurrentLocation));
        Assert.Equal(names, state.Locations.Select(l => l.Name));
        Assert.Equal(city, state.Lands.Of(MadeUpMap.FullName)!.Harbour);
    }

    /// <summary>Without the money no one sails; nor from a besieged city, whose texts have no words for it; the Original rules know no crossing.</summary>
    [Fact]
    public void WhoDoesNotSail()
    {
        if (Files is null)
        {
            return;
        }
        var (data, _) = Sailing(Folder(MadeUpMap.Mod, 12));
        var poor = OnASailingDay(12, data, FifthLine);
        var day = poor.Date.Day;
        poor.Party.Purse = default;
        var (next, _, _) = AtTheDocks(poor, data, FifthLine);
        Assert.Equal((6, 12, (MapInfo?)null), (next, poor.CurrentLocation, poor.Data.Map));

        var besieged = AtHome(12, day: day);
        besieged.Here!.Flags |= 2;
        Assert.Equal(OptionState.Hidden, AtTheDocks(besieged, data, 6).Screen.FirstOptions![FifthLine]);

        foreach (var rules in new[] { OriginalBehaviour.Original, OriginalBehaviour.Of(RulePreset.Faithful) })
        {
            Assert.Empty(Crossings.At(AtHome(12, rules, day), data));
        }
        Assert.Single(Crossings.At(AtHome(12, OriginalBehaviour.Of(RulePreset.Restored), day), data));
        // a harbour no ship of the mod sails from, and a game without a map
        Assert.Empty(Crossings.At(AtHome(0), data));
        Assert.Empty(Crossings.At(AtHome(12), GameData.For(Files).Original));
    }

    /// <summary>
    /// A map that cannot be made: the party keeps its money, no day passes, nothing is drawn, the card says that no ship sails and the log
    /// says why.
    /// </summary>
    [Fact]
    public void WhereNoShipCanGoThePartyStaysAndPaysNothing()
    {
        if (Files is null)
        {
            return;
        }
        var (data, _) = Sailing(Folder(MadeUpMap.Mod, 12));
        var state = OnASailingDay(12, data, FifthLine);
        var good = Assert.Single(Crossings.At(state, data));
        var (purse, hour) = (state.Party.Purse, ModStates.HourNumber(state.Date));
        var screen = new ScriptedScreen(FifthLine);
        var why = new List<string>();
        var context = Context(state, data, screen);
        context.Crossings = () => [good with { To = good.To with { Places = () => throw new InvalidDataException("no such file") } }];
        context.NotSailed = e => why.Add(e.Message);
        // the docks offer their lines again, and the party goes to the main street
        Assert.Equal(6, new Docks().Run(context));
        Assert.Equal((null, 12, purse), (state.Data.Map, state.CurrentLocation, state.Party.Purse));
        // (the hour the look at the docks takes)
        Assert.Equal(hour + 1, ModStates.HourNumber(state.Date));
        Assert.Single(screen.Log, "tell No ship sails to Harbour Town (The Northland).");
        Assert.DoesNotContain("text 9", screen.Log);
        Assert.Equal(["no such file"], why);
        Assert.Empty(state.Lands.All);
    }

    /// <summary>A fault that shows only on arrival: the days at sea are gone, the money is given back, and the party is at the quay it left.</summary>
    [Fact]
    public void AFaultOnArrivalGivesTheFareBack()
    {
        if (Files is null)
        {
            return;
        }
        var (data, _) = Sailing(Folder(MadeUpMap.Mod, 12));
        var state = OnASailingDay(12, data, FifthLine);
        var good = Assert.Single(Crossings.At(state, data));
        var purse = state.Party.Purse;
        var read = 0;
        var context = Context(state, data, new ScriptedScreen(FifthLine));
        context.Crossings = () => [good with { To = good.To with { Places = () => read++ == 0 ? good.To.Places() : throw new InvalidDataException("gone since") } }];
        Assert.Contains(new Docks().Run(context), new[] { Docks.CardNumber, 0x20 });
        Assert.Equal((2, null, 12, purse), (read, state.Data.Map, state.CurrentLocation, state.Party.Purse));
        Assert.Empty(state.Lands.All);
    }

    /// <summary>In a city that hunts the party the watch waits at the quay, for this ship as for any.</summary>
    [Fact]
    public void AHostileHarbourMayStopTheParty()
    {
        if (Files is null)
        {
            return;
        }
        var (data, _) = Sailing(Folder(MadeUpMap.Mod, 0));
        var ends = new HashSet<(int, bool)>();
        var day = OnASailingDay(0, data, FirstLine).Date.Day;
        for (var seed = 1u; seed <= 40; seed++)
        {
            var state = AtHome(0, day: day, seed: seed);
            state.Events.CreateHere(Core.Events.EventKinds.Hostile, 500);
            var (next, screen, _) = AtTheDocks(state, data, FirstLine);
            if (screen.FirstOptions![FirstLine] != OptionState.Enabled)
            {
                continue;
            }
            ends.Add((next, state.Data.Map is not null));
        }
        Assert.Equal([(1, false), (Arrival, true)], ends.Order());
    }
}
