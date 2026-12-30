using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Lands;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// More than one map and more than one mod at a time (docs/MODS.md "A map of your own"): two maps whose places have the same ids, a mod that
/// changes the game's own lands beside one that brings a map, and what the mod check says of a mod with a mistake in every part.
/// </summary>
public sealed class SeveralMapsTests
{
    private static readonly GameFiles? Files =
        Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is { } folder && GameFiles.IsGameFolder(folder) ? new GameFiles(folder) : null;

    // the made-up map once more, as the map of another mod: the same cities and places under the same ids
    private static string Twin(string more = "")
    {
        var folder = Path.Combine(TempCopies.Create("rw-map-twin-"), "twin-land");
        var map = Directory.CreateDirectory(Path.Combine(folder, "world", MadeUpMap.Id)).FullName;
        File.WriteAllText(Path.Combine(folder, "mod.json"), MadeUpMap.Manifest(more: more).Replace($"\"{MadeUpMap.Mod}\"", "\"twin-land\"", StringComparison.Ordinal));
        File.WriteAllText(Path.Combine(map, "world.json"), MadeUpMap.World().Replace("The Northland", "The Twin", StringComparison.Ordinal));
        File.WriteAllText(Path.Combine(map, "terrain.txt"), string.Join("\n", MadeUpMap.Land()) + "\n");
        return folder;
    }

    private const string Remembers = """ "state": { "met": { "kind": "counter", "scope": "place" } }, """;

    private const string Reads = """
        "cards": [ { "number": 366, "savesAs": 12, "pages": [ { "id": "a", "text": "A.",
          "do": [ { "set": "met", "to": 3, "at": "northland:isle" }, { "set": "met", "to": 5, "at": "twin-land:northland:isle" } ], "next": 12 } ] } ],
        """;

    /// <summary>
    /// Two maps with the same ids for everything, and a third mod that changes a city at home: a place is its mod's, its map's and its own
    /// name's together, in what a card sets, in each land on the way, and home has the change all the while.
    /// </summary>
    [Fact]
    public void TwoMapsWithTheSameNamesAndAModOfHomeKeepApart()
    {
        if (Files is null)
        {
            return;
        }
        var first = MadeUpMap.Write(manifest: MadeUpMap.Manifest(more: """ "requires": { "twin-land": "*" }, """ + Remembers + Reads)
            .Replace("\"kinds\": [\"world\"]", "\"kinds\": [\"cards\", \"world\"]", StringComparison.Ordinal));
        var home = Path.Combine(TempCopies.Create("rw-map-home-"), "home-change");
        Directory.CreateDirectory(Path.Combine(home, "records"));
        File.WriteAllText(Path.Combine(home, "mod.json"), """{ "name": "Home", "version": "1.0.0" }""");
        File.WriteAllText(Path.Combine(home, "records", "cities.json"), """{ "city:3": { "shopMerchant": 40 } }""");
        var set = ModSet.Load([ModFolders.Read(Twin()), ModFolders.Read(first), ModFolders.Read(home)], game: GameData.For(Files));
        Assert.True(set.Played.Count == 3, string.Join("\n", set.Log));
        var data = GameData.With(Files, set.Records);
        var state = NewGame.Quickstart(data.World, 5);
        state.Data = data.World;
        state.Behaviour = OriginalBehaviour.Of(RulePreset.Fixed);
        var size = data.World.LoadCity(3).ToArray();
        Assert.NotEqual(GameData.For(Files).Original.World.LoadCity(3).ToArray(), size);

        var c = new CardContext(state, data.World, new ScriptedScreen(0)) { PersonalNames = CardHarness.PersonalNames };
        Assert.Equal(12, set.Cards.Find(366)!.Run(c));
        foreach (var (map, name, met) in new[] { (MadeUpMap.FullName, "The Northland", 3), ("twin-land:northland", "The Twin", 5) })
        {
            LandChange.Sail(state, MapStart.FilesOf(data.MapWorld(map)!), MadeUpMap.Isle);
            Assert.Equal((map, name), (state.Data.Map!.FullName, state.Data.Map.Name));
            Assert.Equal(met, ModStates.Of(state, MadeUpMap.Mod).Read("met", MadeUpMap.Isle, 0));
            Assert.Equal(0, ModStates.Of(state, MadeUpMap.Mod).Read("met", MadeUpMap.Hill, 0));
            LandChange.Sail(state, MapStart.FilesOf(data.World), 9);
            Assert.Null(state.Data.Map);
            Assert.Equal(size, state.Data.LoadCity(3).ToArray());
        }
    }

    // what the check says of a mod with this map and these parts
    private static IReadOnlyList<string> Said(string world, string map, string parts) => ModFolder.From(ModFolders.Read(MadeUpMap.Write(world,
        manifest: MadeUpMap.Manifest(map, Remembers + parts).Replace("\"kinds\": [\"world\"]", "\"kinds\": [\"cards\", \"world\"]", StringComparison.Ordinal)))).Problems;

    /// <summary>
    /// A mistake in every part that speaks of a map: the check names each at once, and none hides another. Of a map that has a mistake of its
    /// own only the map's name is asked for: its places are not known yet, and a word for one of them is not called wrong too.
    /// </summary>
    [Fact]
    public void EveryMistakeOfAModIsSaidAtOnce()
    {
        const string Parts = """
            "quests": { "far": { "title": "Far", "destination": { "place": "northland:ile" }, "journal": { "a": "A." } } },
            "passages": [ { "to": "southland", "if": "world(northland)" } ],
            "arrivals": [ { "at": "northland:harbor", "card": 368 } ],
            "attachments": [ { "at": "inn", "card": 368, "text": "...x.", "if": "world(nothland)" } ],
            "cityStates": { "fair": { "title": "fair", "conditions": ["fair"], "in": ["northland:hil"], "dates": [ { "from": { "day": 1, "month": 1 }, "days": 3 } ] } },
            "cards": [
              { "number": 366, "savesAs": 12, "pages": [ { "id": "a", "text": "A.", "do": { "set": "met", "to": 1, "at": "northland:islet" }, "next": 12 } ] },
              { "number": 367, "savesAs": 12, "pages": [ { "id": "a", "text": "A.", "do": { "sail": "norland" }, "otherwise": 12 } ] },
              { "number": 368, "savesAs": 12, "pages": [ { "id": "a", "text": "A.", "next": 12 } ] } ],
            """;
        void Holds(IReadOnlyList<string> said, bool all, params string[] wrong)
        {
            foreach (var word in wrong)
            {
                Assert.True(said.Any(p => p.Contains(word, StringComparison.Ordinal)) == all, $"{word}:\n{string.Join("\n", said)}");
            }
        }
        string[] lands = ["southland", "nothland", "norland"], places = ["\"ile\"", "\"harbor\"", "\"hil\"", "\"islet\""];
        Holds(Said(MadeUpMap.World(), "{ }", Parts), true, [.. lands, .. places]);
        var map = Said(MadeUpMap.World().Replace("\"id\": \"hill\"", "\"changesHands\": 1, \"id\": \"hill\"", StringComparison.Ordinal),
            """{ "newGame": "nowhere", "gameQuests": { "sabbath": false } }""", Parts);
        Holds(map, true, [.. lands, "changesHands", "sabbath"]);
        Holds(map, false, places);
    }
}
