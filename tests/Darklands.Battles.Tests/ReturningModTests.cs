using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Items;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Presentation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// A mod that comes back after a game was played and saved without it (docs/MODS.md "Saved games of a modded game"): what the party left in
/// its places, and who, is there again, once, and nothing the player did meanwhile is undone.
/// </summary>
public sealed class ReturningModTests
{
    private const int Candle = 58, Spike = 60, Badge = 200;
    private const string Mill = "old-mill:mill";

    private const string Json = """
        { "name": "Old Mill", "version": "1",
          "places": { "mill": { "name": "Old Mill", "kind": "village", "at": [152, 410], "card": 366 }, "den": { "name": "Wolf Den", "kind": "cave", "at": [152, 430] } },
          "cards": [ { "number": 366, "savesAs": 12, "name": "$Test00", "pages": [ { "id": "p", "text": "x", "next": 12 } ] } ] }
        """;

    // the mod's own item, whose stand-in in a saved game is the game's iron spike
    private const string Items = """ { "old-mill:badge": { "kind": "trinket", "name": "Miller's badge", "shortName": "Badge", "value": 8 } } """;

    /// <summary>A folder of saved games, read and written with the mod and without it.</summary>
    internal sealed class Table
    {
        private readonly GameData _game, _layer;
        private readonly SaveFolder _with, _without;

        public Table(GameFiles shared, string mod, string items)
        {
            Folder = TempCopies.Create("darklands-returning-");
            File.Copy(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV"), Path.Combine(Folder, "DKSAVE1.SAV"));
            _game = GameData.For(new GameFiles(shared.Root));
            var source = TempCopies.Create("darklands-returning-mod-");
            Directory.CreateDirectory(Path.Combine(source, "old-mill", "records"));
            File.WriteAllText(Path.Combine(source, "old-mill", "mod.json"), mod);
            File.WriteAllText(Path.Combine(source, "old-mill", "records", "items.json"), items);
            var set = ModSet.Load([ModFolders.Read(Path.Combine(source, "old-mill"))], game: _game);
            Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
            _layer = GameData.With(_game.Files, set.Records);
            _with = new SaveFolder(Folder) { Mods = DarklandsGame.SaveModsOf(set, _layer) };
            _without = new SaveFolder(Folder);
        }

        public string Folder { get; }

        public LoadedGame Load(string name, bool withMod)
        {
            var loaded = (withMod ? _with : _without).Load(name, (withMod ? _layer : _game).World);
            loaded.State.Behaviour = OriginalBehaviour.Of(RulePreset.Fixed);
            return loaded;
        }

        public string Save(GameState state, bool withMod) => (withMod ? _with : _without).Save(state, "a game", true, true);

        /// <summary>Saved and loaded again, each with the mod or without it.</summary>
        public GameState Again(GameState state, bool savedWithMod, bool withMod) => Load(Save(state, savedWithMod), withMod).State;

        /// <summary>The companion file of a saved game, changed in place.</summary>
        public void Change(string name, Action<JsonObject> change)
        {
            var path = Path.Combine(Folder, ModdedSaves.CompanionOf(name));
            var file = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            change(file);
            File.WriteAllText(path, file.ToJsonString());
        }
    }

    internal static Table? Open() =>
        GameFolder.Files is { } shared && File.Exists(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV")) ? new Table(shared, Json, Items) : null;

    private static Location Place(GameState state, string id) => state.Locations[NewPlaces.Find(state.Locations, id)!.Value];

    private static void Leave(GameState state, Location place, params StoredItem[] items) => state.ItemStores.Close(place, items, state.Behaviour, state.Locations);

    private static IReadOnlyList<StoredItem> Left(GameState state, Location place) => place.CacheHandle < 1 ? [] : state.ItemStores.All[place.CacheHandle - 1];

    // no two places hold the same store, so nothing can be taken twice
    private static void NothingIsShared(GameState state)
    {
        var handles = state.Locations.Where(l => l.CacheHandle != -1).Select(l => l.CacheHandle).ToList();
        Assert.Equal(handles.Count, handles.Distinct().Count());
    }

    /// <summary>Things left in the mod's town, then another store closed without the mod, which drops the stores no place names.</summary>
    [Fact]
    public void WhatIsLeftInAModsPlaceIsThereAgainAndNoOtherPlaceHasIt()
    {
        if (Open() is not { } table)
        {
            return;
        }
        var state = table.Load("DKSAVE1.SAV", withMod: true).State;
        StoredItem[] things = [new(Candle, 20, 7), new(Badge, 25, 2)];
        Leave(state, Place(state, Mill), things);
        Leave(state, state.Locations[3], new StoredItem(Spike, 30, 1));

        var away = table.Again(state, savedWithMod: true, withMod: false);
        // the things stay hidden: no place of the game's shows them
        Assert.DoesNotContain(away.Locations, l => Left(away, l).Any(i => i.Code == Candle && i.Count == 7));
        Leave(away, away.Locations[3], new StoredItem(Spike, 30, 2));
        Leave(away, away.Locations[5], new StoredItem(Candle, 10, 9));
        away = table.Again(away, savedWithMod: false, withMod: false);
        Leave(away, away.Locations[7], new StoredItem(Candle, 11, 4));

        var back = table.Again(away, savedWithMod: false, withMod: true);
        for (var round = 0; round < 3; round++)
        {
            Assert.Equal(things, Left(back, Place(back, Mill)));
            Assert.Equal([new StoredItem(Spike, 30, 2)], Left(back, back.Locations[3]));
            Assert.Equal([new StoredItem(Candle, 10, 9)], Left(back, back.Locations[5]));
            Assert.Equal([new StoredItem(Candle, 11, 4)], Left(back, back.Locations[7]));
            NothingIsShared(back);
            // saved and loaded again and again, the stores do not multiply
            Assert.True(back.ItemStores.All.Count <= 8, $"{back.ItemStores.All.Count} stores");
            back = table.Again(back, savedWithMod: true, withMod: true);
        }
        // taken out, they are gone for good, with the mod and after a time without it
        Leave(back, Place(back, Mill));
        var empty = table.Again(table.Again(back, savedWithMod: true, withMod: false), savedWithMod: false, withMod: true);
        Assert.Empty(Left(empty, Place(empty, Mill)));
    }

    /// <summary>A file written before the things themselves were kept: a store number that is not there, or is another place's, is not used.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOldFilesStoreNumberIsUsedOnlyWhenItIsStillThePlaces(bool taken)
    {
        if (Open() is not { } table)
        {
            return;
        }
        var state = table.Load("DKSAVE1.SAV", withMod: true).State;
        Leave(state, state.Locations[3], new StoredItem(Spike, 30, 1));
        Leave(state, Place(state, Mill), new StoredItem(Candle, 20, 7));
        var name = table.Save(state, withMod: true);
        void Old(int? number) => table.Change(name, f =>
        {
            var mill = f["newPlaces"]!["places"]![Mill]!.AsObject();
            mill.Remove("store");
            mill["cacheHandle"] = number ?? mill["cacheHandle"]!.DeepClone();
        });
        Old(null);
        var same = table.Load(name, withMod: true).State;
        Assert.Equal([new StoredItem(Candle, 20, 7)], Left(same, Place(same, Mill)));
        Old(taken ? state.Locations[3].CacheHandle : 90);
        var other = table.Load(name, withMod: true).State;
        Assert.Equal(-1, Place(other, Mill).CacheHandle);
        Assert.Equal([new StoredItem(Spike, 30, 1)], Left(other, other.Locations[3]));
    }

    /// <summary>Two stores, each with some of the mod's items among the party's own, behind a store its place gave up.</summary>
    [Fact]
    public void PartsOfStacksComeBackInTheirOwnStores()
    {
        if (Open() is not { } table)
        {
            return;
        }
        var state = table.Load("DKSAVE1.SAV", withMod: true).State;
        Leave(state, state.Locations[2], new StoredItem(Candle, 10, 1));
        Leave(state, state.Locations[3], new StoredItem(Badge, 25, 2));
        Leave(state, state.Locations[4], new StoredItem(Badge, 25, 1));
        var away = table.Again(state, savedWithMod: true, withMod: false);
        foreach (var (place, more) in new[] { (away.Locations[3], 3), (away.Locations[4], 5) })
        {
            var held = Left(away, place)[0];
            Leave(away, place, held with { Count = held.Count + more });
        }
        // the first store is given up, so the stores after it get other numbers when the file is laid out again
        Leave(away, away.Locations[2]);
        var back = table.Again(away, savedWithMod: false, withMod: true);
        Assert.Equal([new StoredItem(Spike, 25, 3), new StoredItem(Badge, 25, 2)], Left(back, back.Locations[3]));
        Assert.Equal([new StoredItem(Spike, 25, 5), new StoredItem(Badge, 25, 1)], Left(back, back.Locations[4]));
        NothingIsShared(back);
    }

    /// <summary>A character left in the mod's town goes back there only when nobody moved him and he is still that person.</summary>
    [Theory]
    [InlineData("waits")]
    [InlineData("waits, in an older file")]
    [InlineData("elsewhere")]
    [InlineData("in the party")]
    [InlineData("another person")]
    public void ACharacterGoesBackOnlyWhenHeIsStillWhereTheSaveLeftHim(string meanwhile)
    {
        if (Open() is not { } table)
        {
            return;
        }
        var state = table.Load("DKSAVE1.SAV", withMod: true).State;
        var party = Enumerable.Range(0, state.Party.Slots.Count).Where(m => state.Party.Slots[m].OccupiesSlot).ToList();
        // the last member leaves the party in the town, as the inn's roster does it
        var who = party[^1];
        var number = state.Roster.Characters.IndexOf(state.Party.Slots[who]);
        Assert.True(number >= 0);
        var leaver = state.Party.Slots[who];
        state.CurrentLocation = NewPlaces.Find(state.Locations, Mill)!.Value;
        PartyRules.RemoveFromParty(state, who);
        leaver = state.Roster.Characters[number];
        Assert.Equal(state.CurrentLocation, leaver.RosterLocation);

        var away = table.Again(state, savedWithMod: true, withMod: false);
        var he = away.Roster.Characters[number];
        var city = he.RosterLocation;
        switch (meanwhile)
        {
            case "elsewhere":
                he.RosterLocation = city == 3 ? 5 : 3;
                break;
            case "in the party":
                Assert.True(PartyRules.AddFromRoster(away, number) >= 0);
                break;
            case "another person":
                (he.Name, he.ShortName) = ("Someone Else", "Else");
                break;
        }
        var expected = he.RosterLocation;
        var name = table.Save(away, withMod: false);
        if (meanwhile == "waits, in an older file")
        {
            // which has the roster's number only
            table.Change(name, f => f["newPlaces"]!["places"]![Mill]!["characters"] = new JsonArray(number));
        }
        var back = table.Load(name, withMod: true).State;
        Assert.Equal(meanwhile.StartsWith("waits", StringComparison.Ordinal) ? NewPlaces.Find(back.Locations, Mill)!.Value : expected, back.Roster.Characters[number].RosterLocation);
    }
}
