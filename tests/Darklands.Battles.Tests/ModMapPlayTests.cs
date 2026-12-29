using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Core;
using Darklands.Persistence;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// A new game on a mod's own map (docs/MODS.md "A map of your own"), played through the whole game loop on a host without a window: the
/// question where the adventure begins, when it is asked and when not, that a game at home is the same with and without the mod, and and that
/// a game on a map is saved and goes on there. The map is made up; the player's game folder is only read.
/// </summary>
public sealed class ModMapPlayTests
{
    // two towns on a small land: the least a map may have
    private const string World = """
        { "id": "ID", "number": NUMBER, "name": "NAME", "map": "terrain.txt",
          "cities": [ { "id": "east", "name": "Eastham", "like": 12, "x": 18, "y": 20, "exit": [18, 23] },
                      { "id": "west", "name": "Westham", "like": 50, "x": 12, "y": 40, "exit": [12, 43] } ],
          "crossings": [ { "city": "east", "homeCity": HOME } ],
          "places": [ { "name": "Thornby", "kind": "village", "x": 14, "y": 30 } ] }
        """;

    private static string Land()
    {
        var rows = Enumerable.Range(0, 60).Select(_ => new string('_', 24).ToCharArray()).ToArray();
        foreach (var (column, row) in new[] { (18, 20), (12, 40) })
        {
            for (var y = row - 1; y <= row + 1; y++)
            {
                Array.Fill(rows[y], '*', column - 1, 3);
            }
        }
        return string.Join("\n", rows.Select(r => new string(r)));
    }

    // a mod with two maps, and what its mod.json says of each
    private static ModSet Mod(GameFiles files, string north, string south = "{ }")
    {
        var folder = Path.Combine(Path.GetTempPath(), "rw-map-play-" + Guid.NewGuid().ToString("N")[..8], "far-lands");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "mod.json"), $$"""
                { "spec": 1, "id": "far-lands", "name": "Far Lands", "description": "Made up.", "version": "1.0.0", "authors": ["a tester"], "licence": "CC0-1.0",
                  "engine": ">=1.3", "kinds": ["world"], "maps": { "north": {{north}}, "south": {{south}} } }
                """);
            // the north's ships sail from a harbour whose four lines are full, the south's from one with free lines
            foreach (var (id, number, name, home) in new[] { ("north", "1", "The North", "12"), ("south", "2", "The South", "0") })
            {
                var map = Directory.CreateDirectory(Path.Combine(folder, "world", id)).FullName;
                File.WriteAllText(Path.Combine(map, "terrain.txt"), Land());
                File.WriteAllText(Path.Combine(map, "world.json"), World.Replace("ID", id, StringComparison.Ordinal)
                    .Replace("NUMBER", number, StringComparison.Ordinal).Replace("NAME", name, StringComparison.Ordinal)
                    .Replace("HOME", home, StringComparison.Ordinal));
            }
            var set = ModSet.Load([ModFolders.Read(folder)], game: GameData.For(files));
            Assert.Single(set.Played);
            return set;
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(folder)!, recursive: true);
        }
    }

    private static readonly OriginalBehaviour Fixed = OriginalBehaviour.Of(RulePreset.Fixed);

    /// <summary>What a run left: the game at its last step, what the steps saw, the notes of the program, the frames it ran, and the maps played in them.</summary>
    private sealed record Run(GameState? State, List<string> Seen, List<string> Log, string Saves)
    {
        public int Frames { get; init; }

        /// <summary>Where the game was, each change of it from the first frame to the last: "none" (no game played), "home" or a map.</summary>
        public List<string> Where { get; } = [];
    }

    // plays the script, then random keys and clicks for some frames; at each step x:<name> the named thing is written down
    private static Run Play(GameFiles files, ModSet? mods, OriginalBehaviour rules, IEnumerable<string> script, MapStartPlace? tester = null,
        int randomFrames = 0, int seed = 0, int? card = null, int runs = 1, string? saves = null, Presentation.StartAt? begin = null)
    {
        saves ??= Path.Combine(Path.GetTempPath(), "rw-map-play-saves-" + Guid.NewGuid().ToString("N")[..8]);
        var host = new RcPlayTests.RcHost(script, randomFrames, seed);
        var game = new DarklandsGame(host, files)
        {
            Seed = () => 27, PartyTicks = () => 27, PlayOpening = false, ShowStartUp = false, SaveDirectory = saves, Behaviour = rules, NewGameOnMap = tester,
            // as the player's program has it: each game keeps the rules it began with
            QuickstartCard = card, RecordedRules = true, StartAt = begin,
        };
        var run = new Run(null, [], [], saves);
        game.Log = run.Log.Add;
        game.Ui.KeyboardCardMenus = true;
        if (mods is not null)
        {
            game.Mods = mods;
        }
        host.EveryFrame = _ =>
        {
            var where = game.Playing is { } now ? now.Data.Map?.FullName ?? "home" : "none";
            if (run.Where.LastOrDefault() != where)
            {
                run.Where.Add(where);
            }
        };
        host.Reached = what =>
        {
            // the player's choice of rules for new games, as the settings screen hands it to the program at once
            if (what == "choose-original")
            {
                game.Behaviour = OriginalBehaviour.Original;
                return;
            }
            run = run with { State = game.Playing ?? run.State };
            run.Seen.Add(what switch
            {
                "playing" => game.Playing is null ? "no" : "yes",
                "map" => game.Playing?.Data.Map?.FullName ?? "home",
                "town" => game.Playing?.Here?.Name ?? "",
                "rules" => game.Playing?.Behaviour.Preset.ToString() ?? "",
                "party" => string.Join(", ", game.Playing?.Party.Slots.Select(m => m.ShortName) ?? []),
                // errands given here that the quest journal has not heard of, told again when the quest screen opens (QuestRecovery)
                "quests" => ToldAgain(game),
                "refusal" => game.RulesOfThisGame.Refusal() ?? "none",
                "screen" => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(host.Shown!.Value.Pixels)),
                _ => Bytes(game.Playing!),
            });
        };
        for (var i = 0; i < runs; i++)
        {
            game.Run();
        }
        return run with { Frames = host.Frames };
    }

    private static string ToldAgain(DarklandsGame game)
    {
        for (var region = 0; region < 11; region++)
        {
            Core.Rules.Quests.StartQuest10(game.Playing!, region, out _);
        }
        Assert.NotNull(game.QuestsView());
        return string.Join("\n", QuestJournals.Find(game.Playing!)!.Entries.SelectMany(e => e.Tellings).Select(t => t.Text));
    }

    private static string Bytes(GameState state)
    {
        var (sav, bsv) = OriginalSaves.Write(state, "test", true, true, staysInMemory: true);
        return $"{((Core.Randomness.MscRandom)state.Random).State:X8} {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData([.. sav, .. bsv]))}";
    }

    private static readonly string[] Begin = ["k:q", "w:60", "x:playing", "x:screen"];

    /// <summary>
    /// Nothing is asked without a mod, with a map its author keeps to himself, and with the Original rules: the game begins at once, and
    /// it is the game without the mod to the last byte and the last random number.
    /// </summary>
    [Fact]
    public void WithoutAMapToChooseTheGameBeginsAsItAlwaysDid()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        string[] script = [.. Begin, "x:bytes", "k:space", "w:30", "k:space", "w:30", "x:screen", "x:bytes"];
        var original = OriginalBehaviour.Original;
        var plain = Play(files, null, Fixed, script).Seen;
        Assert.Equal("yes", plain[0]);
        Assert.Equal(plain, Play(files, Mod(files, "{ }"), Fixed, script).Seen);
        Assert.Equal(Play(files, null, original, script).Seen, Play(files, Mod(files, "{ \"newGame\": true }"), original, script).Seen);
    }

    /// <summary>The first line is the game's own lands: chosen, the game is the one without the mod.</summary>
    [Fact]
    public void TheGamesOwnLandsComeFirstAndLeaveTheGameAsItIs()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, "{ \"newGame\": \"west\" }");
        var asked = Play(files, mods, Fixed, [.. Begin, "k:space", "w:60", "k:1", "w:60", "x:playing", "x:map", "x:bytes", "x:refusal"]).Seen;
        var plain = Play(files, null, Fixed, [.. Begin, "x:map", "x:bytes"]).Seen;
        Assert.Equal(("no", "yes", "home"), (asked[0], asked[2], asked[3]));
        Assert.NotEqual(plain[1], asked[1]);
        Assert.Equal(plain[3], asked[4]);
        Assert.Equal("none", asked[5]);
    }

    [Theory]
    [InlineData("k:2", "far-lands:north")]
    [InlineData("k:3", "far-lands:south")]
    public void EachMapThatAllowsItHasItsLine(string key, string map)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var run = Play(files, Mod(files, "{ \"newGame\": \"west\" }", "{ \"newGame\": \"east\" }"), Fixed,
            [.. Begin, "k:space", "w:60", key, "w:60", "x:map", "x:town", "x:refusal"]);
        Assert.Equal(["no", map, map.EndsWith("north", StringComparison.Ordinal) ? "Westham" : "Eastham"], [run.Seen[0], run.Seen[2], run.Seen[3]]);
        Assert.Contains(run.Log, line => line.StartsWith($"the game is on the map {map}:", StringComparison.Ordinal));
        // the rules of a game on a map stay as they are: the Original rules never come to one
        Assert.Equal(Presentation.Views.SettingsTexts.RulesRefusedMap, run.Seen[4]);
    }

    /// <summary>The party made on the creation screen is asked too, and goes to the map as it was made.</summary>
    [Fact]
    public void AfterCreatingCharactersTheSameIsAsked()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        // two of the ready characters added (A), then Begin the Adventure (B)
        var run = Play(files, Mod(files, "{ \"newGame\": \"west\" }"), Fixed,
            ["k:c", "w:60", "k:a", "w:20", "k:down", "w:20", "k:a", "w:20", "k:b", "w:60", "x:playing", "k:space", "w:60", "k:2", "w:60", "x:playing", "x:map", "x:town"]);
        Assert.Equal(["no", "yes", "far-lands:north", "Westham"], run.Seen);
        Assert.Equal(2, run.State!.Party.Slots.Count);
    }

    /// <summary>A map without <c>newGame</c> has no line; a tester names it and is not asked; with the Original rules not even he comes there.</summary>
    [Fact]
    public void ATesterComesToAMapThatIsNotOffered()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, "{ }");
        var place = MapStartPlace.Of("far-lands:north:east", GameData.With(files, mods.Records).ModMaps, out _);
        Assert.NotNull(place);
        Assert.Equal(["yes", "far-lands:north", "Eastham"], Play(files, mods, Fixed, ["k:q", "w:60", "x:playing", "x:map", "x:town"], place).Seen);
        Assert.Equal(MapStart.NotWithTheseRules, Assert.Throws<InvalidOperationException>(() => Play(files, mods, OriginalBehaviour.Original, ["k:q", "w:60"], place)).Message);
    }

    /// <summary>Random keys and clicks for some minutes of play, from the inn and from the road: nothing the player may press ends the program.</summary>
    [Theory]
    [InlineData(1, null)]
    [InlineData(2, null)]
    [InlineData(3, 0x0C)]
    [InlineData(4, 0x0C)]
    [InlineData(5, 0x0C)]
    public void RandomPlayOnAMapGoesOn(int seed, int? card)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, "{ }");
        var place = MapStartPlace.Of("far-lands:north:west", GameData.With(files, mods.Records).ModMaps, out _);
        var run = Play(files, mods, Fixed, ["k:q", "w:60", "x:map"], place, randomFrames: 20000, seed, card);
        Assert.Equal(["far-lands:north"], run.Seen);
        // to the last frame: the program did not end early; and wherever its ships took the party, it was one of the two lands
        Assert.True(run.Frames > 20000, $"{run.Frames} frames");
        Assert.Equal(["none", "far-lands:north"], run.Where.Take(2));
        Assert.All(run.Where, where => Assert.Contains(where, new[] { "none", "far-lands:north", "home" }));
    }

    // the docks of a harbour on that day of the year, at home or on a map, a party with money, as the Workshop's scenarios begin
    private static Presentation.StartAt Docks(int city, int day, string? map = null) => Presentation.StartAt.FromScenario(new Simulation.GameScenario
    {
        Card = 0x1F, PreviousCard = 6, Place = city, Hour = 9, DayOfYear = day, Map = map, Title = "docks",
    });

    /// <summary>
    /// Played in the program itself: from a harbour at home to the map, a saved game there, loaded again and home by the next ship. A game
    /// that was begun without a thought of the map.
    /// </summary>
    [Fact]
    public void ThePartySailsToTheMapAndHomeAgain()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, "{ }", "{ }");
        // Groningen, whose four lines are free: the south's ship has the first, and sails on the second day of June
        string[] sail = ["w:60", "k:space", "w:60", "k:space", "w:60", "x:map", "k:1", "w:200", "k:space", "w:200", "k:space", "w:200"];
        var there = Play(files, mods, Fixed, [.. sail, "x:map", "x:town", "x:party", "c:1F00", "w:30", "k:enter", "w:100", "x:map"], begin: Docks(0, 153));
        Assert.Equal(["home", "far-lands:south", "Eastham", there.Seen[3], "far-lands:south"], there.Seen);
        Assert.Equal(["home", "far-lands:south"], there.Where);
        Assert.Contains("the party comes to Eastham, The South", there.Log);

        // loaded in a new program
        var loaded = Play(files, mods, Fixed, ["k:t", "w:40", "k:l", "w:60", "x:map", "x:town", "x:party"], saves: there.Saves);
        Assert.Equal(["far-lands:south", "Eastham", there.Seen[3]], loaded.Seen);
        // and from the map's docks home, where the arrival at the city is the game's own
        var home = Play(files, mods, Fixed, [.. sail, "x:map", "x:town"], begin: Docks(0, 153, "far-lands:south"));
        Assert.Equal(["far-lands:south", "home", GameData.For(files).World.CreateLocations()[0].Name], home.Seen);
        Assert.Equal(["far-lands:south", "home"], home.Where.TakeLast(2));
    }

    /// <summary>Random keys and clicks from the docks of either land: ships, streets, battles and roads, and the program goes on.</summary>
    [Theory]
    [InlineData(11, 0, 153)]
    [InlineData(12, 0, 153)]
    [InlineData(13, 12, 151)]
    [InlineData(14, 12, 151)]
    public void RandomPlayFromTheDocksGoesOn(int seed, int city, int day)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var run = Play(files, Mod(files, "{ }", "{ }"), Fixed, ["w:60"], randomFrames: 20000, seed: seed, begin: Docks(city, day));
        Assert.True(run.Frames > 20000, $"{run.Frames} frames");
        Assert.All(run.Where, where => Assert.Contains(where, new[] { "none", "far-lands:north", "far-lands:south", "home" }));
    }

    /// <summary>
    /// The settings open over the question too. A player who turns new games to the Original rules there and then chooses a map is told why
    /// it cannot be, and the game goes on at home with the party he has: the game he would have had without the mod.
    /// </summary>
    [Fact]
    public void TheOriginalRulesChosenAtTheQuestionLeaveTheGameAtHome()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, "{ \"newGame\": \"west\" }");
        var run = Play(files, mods, Fixed, [.. Begin, "k:space", "w:60", "x:choose-original", "x:screen", "k:2", "w:60", "x:playing", "x:screen",
            "k:space", "w:60", "x:playing", "x:map", "x:rules", "x:bytes"]);
        // (the notice is on the screen, and no game goes on behind it)
        Assert.Equal(("no", "no"), (run.Seen[0], run.Seen[3]));
        Assert.NotEqual(run.Seen[2], run.Seen[4]);
        Assert.Equal(["yes", "home", "Original"], run.Seen[5..8]);
        Assert.Equal(Play(files, null, OriginalBehaviour.Original, [.. Begin, "x:bytes"]).Seen[2], run.Seen[8]);
        // the party made on the creation screen is not lost
        var made = Play(files, mods, Fixed, ["k:c", "w:60", "k:a", "w:20", "k:down", "w:20", "k:a", "w:20", "k:b", "w:60", "k:space", "w:60",
            "x:choose-original", "k:2", "w:60", "k:space", "w:60", "x:playing", "x:map", "x:rules"]);
        Assert.Equal(["yes", "home", "Original"], made.Seen);
        Assert.Equal(2, made.State!.Party.Slots.Count);
    }

    /// <summary>
    /// A game on a map keeps the rules it began with. The rules chosen for new games do not come to it, also not when it is taken up again
    /// after the load screen was left with Esc.
    /// </summary>
    [Fact]
    public void AGameOnAMapKeepsItsRulesWhenTheLoadScreenIsLeft()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        // Alt-L, Y to the question, Esc on the load screen
        var run = Play(files, Mod(files, "{ \"newGame\": \"west\" }"), Fixed, [.. Begin, "k:space", "w:60", "k:2", "w:60", "k:space", "w:60", "x:rules", "x:party",
            "x:choose-original", "x:rules", "c:2600", "w:30", "k:y", "w:60", "x:screen", "k:esc", "w:60", "x:rules", "x:map", "x:party"]);
        Assert.Equal(("Fixed", "Fixed", "Fixed", "far-lands:north"), (run.Seen[2], run.Seen[4], run.Seen[6], run.Seen[7]));
        Assert.NotEqual("", run.Seen[3]);
        Assert.Equal(run.Seen[3], run.Seen[8]);
        // the load screen was there: one of its frames is unlike the game's before it
        Assert.NotEqual(run.Seen[1], run.Seen[5]);
    }

    /// <summary>The same program object plays a game at home, one on the map, and one at home again, the same as the first: it keeps nothing of the map.</summary>
    [Fact]
    public void AGameAtHomeAfterOneOnAMapIsTheGameItWasBefore()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        // Alt-Q and Y leave the program; it is run again
        string[] again = ["c:1000", "w:30", "k:y", "w:30"];
        string[] Game(string line) => ["k:q", "w:60", "k:space", "w:60", line, "w:60", "x:map", "x:town", "k:space", "w:30", "k:space", "w:30"];
        var run = Play(files, Mod(files, "{ \"newGame\": \"west\" }"), Fixed, [.. Game("k:1"), "x:bytes", .. again, .. Game("k:2"), .. again, .. Game("k:1"), "x:bytes"], runs: 3);
        Assert.Equal(8, run.Seen.Count);
        Assert.Equal(("home", "far-lands:north", "Westham", "home"), (run.Seen[0], run.Seen[3], run.Seen[4], run.Seen[5]));
        Assert.Equal(run.Seen[..3], run.Seen[5..]);
    }

    /// <summary>The quest screen on a map tells its errands with the map's towns, and with none of the game's own.</summary>
    [Fact]
    public void TheQuestScreenNamesTheTownsOfTheMap()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var told = Play(files, Mod(files, "{ \"newGame\": \"west\" }"), Fixed, [.. Begin, "k:space", "w:60", "k:2", "w:60", "x:quests"]).Seen[2];
        Assert.Contains("Eastham", told, StringComparison.Ordinal);
        Assert.All(GameData.For(files).World.CreateLocations().Take(Core.World.Location.CityCount), city => Assert.DoesNotContain(city.Name, told, StringComparison.Ordinal));
    }

    /// <summary>
    /// A game saved on a map goes on there, in the same town with the same party. Without the mod the party is at home: the player is told
    /// why, and reads of the mod in that one notice only.
    /// </summary>
    [Fact]
    public void AGameSavedOnAMapGoesOnThere()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, "{ \"newGame\": \"west\" }");
        // Alt-S, and the comment as it is offered
        var saved = Play(files, mods, Fixed, [.. Begin, "k:space", "w:60", "k:2", "w:60", "k:space", "w:60", "c:1F00", "w:30", "k:enter", "w:60", "x:map", "x:party", "x:bytes"]);
        Assert.Equal("far-lands:north", saved.Seen[2]);
        Assert.Equal(["DKSAVE0.BSV", "DKSAVE0.MODS.JSON", "DKSAVE0.SAV"], Directory.GetFiles(saved.Saves).Select(f => Path.GetFileName(f).ToUpperInvariant()).Order());

        string[] load = ["k:t", "w:40", "k:l", "w:60"];
        var there = Play(files, mods, Fixed, [.. load, "x:map", "x:town", "x:party", "x:rules", "x:refusal", "w:200", "x:map"], saves: saved.Saves);
        Assert.Equal(["far-lands:north", "Westham", saved.Seen[3], "Fixed", Presentation.Views.SettingsTexts.RulesRefusedMap, "far-lands:north"], there.Seen);

        var without = Play(files, null, Fixed, [.. load, "x:playing", "k:space", "w:40", "x:playing", "x:map", "x:party"], saves: saved.Saves);
        Assert.Equal(["no", "yes", "home", saved.Seen[3]], without.Seen);
        Assert.Contains("DKSAVE0.SAV: saved on the map far-lands:north; not taken up there: ModNotPlayed", without.Log);
    }
}
