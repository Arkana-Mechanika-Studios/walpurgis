using Darklands.Content;
using Darklands.Presentation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// Several games in one process, each with mods of its own, over the same game folder: a game's mods (their places, items and names) are
/// that game's alone, whether the games follow one another or are played at the same time.
/// </summary>
public sealed class GamesSideBySideTests
{
    /// <summary>A mod with one new place and <paramref name="items"/> new items.</summary>
    private static ModManifest Mod(string id, int items)
    {
        var folder = Path.Combine(TempCopies.Create("darklands-side-"), id);
        Directory.CreateDirectory(Path.Combine(folder, "records"));
        File.WriteAllText(Path.Combine(folder, "records", "items.json"), "{ " + string.Join(", ", Enumerable.Range(1, items).Select(n =>
            $$""" "{{id}}:thing-{{n}}": { "kind": "trinket", "name": "{{id}} {{n}}", "shortName": "{{id}}{{n}}" } """)) + " }");
        var manifest = $$"""
            { "spec": 1, "id": "{{id}}", "name": "{{id}}", "version": "1.0.0", "engine": ">=1.3.0 <2.0.0", "kinds": ["cards", "world", "records"],
              "cards": [ { "number": 366, "savesAs": 12, "pages": [ { "id": "a", "text": "A low tower.", "next": 12 } ] } ],
              "places": { "tower": { "name": "{{id}}", "kind": "castle", "at": [109, 787], "card": 366 } } }
            """;
        File.WriteAllText(Path.Combine(folder, "mod.json"), manifest);
        return ModFolders.Read(folder);
    }

    private static DarklandsGame Game(GameFiles files, params ModManifest[] mods)
    {
        var set = ModSet.Load(mods, game: GameData.For(files));
        Assert.True(set.Played.Count == mods.Length, string.Join("\n", set.Log));
        return new DarklandsGame(new BattleScreenTests.SilentHost(), files) { Mods = set };
    }

    /// <summary>What <paramref name="game"/> has beyond the files: the ids of its new items and the names of its new places.</summary>
    private static (string Items, string Places) Added(DarklandsGame game)
    {
        var data = GameData.For(game.Ui.Assets.Files);
        return (string.Join(" ", data.NewItems.Select(n => n.Item.Id)),
            string.Join(" ", data.World.CreateLocations().Skip(data.World.LocationRecords.Locations.Count).Select(p => p.Name)));
    }

    /// <summary>A game made, a second one with other mods, a third without: each keeps its own, and the folder itself is left as its files are.</summary>
    [Fact]
    public void EachGameHasItsOwnModsAlone()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var first = Game(files, Mod("first", 2));
        Assert.Equal(("first:thing-1 first:thing-2", "first"), Added(first));
        var second = Game(files, Mod("second", 1));
        var plain = Game(files);

        Assert.Equal(("first:thing-1 first:thing-2", "first"), Added(first));
        Assert.Equal(("second:thing-1", "second"), Added(second));
        Assert.Equal(("", ""), Added(plain));
        Assert.Empty(GameData.For(files).Mods);
        // the names' text keys too, by which a translation finds them
        Assert.Equal(["mod:first/item-thing-1-name", "mod:second/item-thing-1-name", "lst:item/200.name"],
            new[] { first, second, plain }.Select(g => GameData.For(g.Ui.Assets.Files).Names.Item(200)));

        // the mods of one game changed, as a host may before it plays: the others keep theirs
        first.Mods = ModSet.None();
        Assert.Equal(("", ""), Added(first));
        Assert.Equal(("second:thing-1", "second"), Added(second));
    }
}
