using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Items;
using Darklands.Core.Rules;
using Darklands.Persistence;
using Darklands.Presentation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// A mod's new item after a game saved without the mod (docs/MODS.md "Saved games of a modded game"): the stand-ins that are still where
/// they were are the mod's item again; one sold or used is gone, and the party's own iron spikes stay spikes.
/// </summary>
public sealed class AbsentItemTests
{
    private const int Spike = 60, Badge = 200;

    /// <summary>A game with the sample mod's badge, saved games with it and without it.</summary>
    private sealed class Table
    {
        private readonly GameData _game, _layer;
        private readonly SaveFolder _with, _without;

        public Table(GameFiles shared)
        {
            var folder = TempCopies.Create("darklands-absent-items-");
            File.Copy(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV"), Path.Combine(folder, "DKSAVE1.SAV"));
            _game = GameData.For(new GameFiles(shared.Root));
            var set = ModSet.Load([ModFolders.Read(Sample())], game: _game);
            _layer = GameData.With(_game.Files, set.Records);
            _with = new SaveFolder(folder) { Mods = DarklandsGame.SaveModsOf(set, _layer) };
            _without = new SaveFolder(folder);
        }

        public GameState New()
        {
            var state = _with.Load("DKSAVE1.SAV", _layer.World).State;
            state.Behaviour = OriginalBehaviour.Of(RulePreset.Fixed);
            foreach (var member in Enumerable.Range(0, state.Party.Slots.Count).Where(m => state.Party.Slots[m].OccupiesSlot))
            {
                Inventory.RemoveStack(state, member, Spike);
            }
            return state;
        }

        /// <summary>Saved and loaded again, with the mod or without it.</summary>
        public GameState Again(GameState state, bool withMod, bool savedWithMod)
        {
            var name = (savedWithMod ? _with : _without).Save(state, "a game", true, true);
            var back = (withMod ? _with : _without).Load(name, (withMod ? _layer : _game).World).State;
            back.Behaviour = state.Behaviour;
            return back;
        }

        private static string Sample()
        {
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(folder!.FullName, "Darklands.slnx")))
            {
                folder = folder.Parent;
            }
            return Path.Combine(folder.FullName, "docs", "mods", "wayside-shrine");
        }
    }

    private static Table? Open() =>
        GameFolder.Files is { } shared && File.Exists(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV")) ? new Table(shared) : null;

    private static int Held(GameState state, int member, int code) => state.Party.Slots[member].Pack.Where(s => s.Code == code).Sum(s => s.Count);

    private static int Stack(GameState state, int member, int code) => state.Party.Slots[member].Pack.FindIndex(s => s.Code == code);

    /// <summary>Badges in a pack, a store and the last battlefield's loot, through two saves without the mod: all back, and equipped again.</summary>
    [Fact]
    public void WhatWasLeftAloneIsTheModsAgain()
    {
        if (Open() is not { } table)
        {
            return;
        }
        var state = table.New();
        Inventory.AddMany(state, 0, Badge, 3);
        Inventory.AddMany(state, 1, Spike, 4);
        var place = state.Locations[3];
        state.ItemStores.Close(place, [new StoredItem(Spike, 30, 5), new StoredItem(Badge, 25, 2)], state.Behaviour, state.Locations);
        state.BattleFile = new Core.Battles.BattleFile { Loot = [3, 0, 0x10, 20, 1, 5, Badge, 0, 97, 25, 1, 1] };

        var away = table.Again(state, withMod: false, savedWithMod: true);
        Assert.Equal((0, 3), (Held(away, 0, Badge), Held(away, 0, Spike)));
        away = table.Again(away, withMod: false, savedWithMod: false);
        var back = table.Again(away, withMod: true, savedWithMod: false);
        Assert.Equal((3, 0, 0, 4), (Held(back, 0, Badge), Held(back, 0, Spike), Held(back, 1, Badge), Held(back, 1, Spike)));
        Assert.Equal([new StoredItem(Spike, 30, 5), new StoredItem(Badge, 25, 2)], back.ItemStores.All[back.Locations[3].CacheHandle - 1]);
        Assert.Equal(Badge, back.BattleFile!.Loot![6]);
        // nothing is remembered any more once it is back
        Assert.All(back.Roster.Characters, c => Assert.All(c.Pack, s => Assert.Null(s.Absent)));
        // and with the mod the game saves as ever: whole stacks
        var again = table.Again(back, withMod: true, savedWithMod: true);
        Assert.Equal(3, Held(again, 0, Badge));
    }

    /// <summary>Bought beside them, sold, given to another member, put into a store and taken out: the mod's go first, the party's own stay.</summary>
    [Fact]
    public void TheMixedOnesAreCountedAndTheOwnStayTheOwn()
    {
        if (Open() is not { } table)
        {
            return;
        }
        var state = table.New();
        Inventory.AddMany(state, 0, Badge, 5);
        var away = table.Again(state, withMod: false, savedWithMod: true);
        // two sold: three left; four spikes bought: they join the stack; one more sold: it was the mod's, for all anyone can tell
        Inventory.TakeAt(away, 0, Stack(away, 0, Spike));
        Inventory.TakeAt(away, 0, Stack(away, 0, Spike));
        Inventory.AddMany(away, 0, Spike, 4);
        Inventory.TakeAt(away, 0, Stack(away, 0, Spike));
        Assert.Equal(6, Held(away, 0, Spike));
        var back = table.Again(away, withMod: true, savedWithMod: false);
        Assert.Equal((2, 4), (Held(back, 0, Badge), Held(back, 0, Spike)));

        // a stack all the mod's goes from hand to hand, and through a store, as the mod's
        away = table.Again(state, withMod: false, savedWithMod: true);
        PackRules.GiveOne(away, 0, 1, Stack(away, 0, Spike));
        var store = new StoreTable();
        Storing.Put(away, store, 0, Stack(away, 0, Spike));
        Storing.Put(away, store, 0, Stack(away, 0, Spike));
        Storing.Get(away, store, 2, 0);
        away.ItemStores.Close(away.Locations[3], [.. store], away.Behaviour, away.Locations);
        // spikes of the party's own put into the same entry: the store holds one of the mod's and three of its own
        away.ItemStores.Open(away.Locations[3].CacheHandle, store);
        Storing.AddOne(store, Spike, store[0].Quality);
        Storing.AddOne(store, Spike, store[0].Quality);
        Storing.AddOne(store, Spike, store[0].Quality);
        away.ItemStores.Close(away.Locations[3], [.. store], away.Behaviour, away.Locations);
        back = table.Again(away, withMod: true, savedWithMod: false);
        Assert.Equal((2, 1, 1), (Held(back, 0, Badge), Held(back, 1, Badge), Held(back, 2, Badge)));
        Assert.Equal([(Spike, 3), (Badge, 1)], back.ItemStores.All[back.Locations[3].CacheHandle - 1].Select(e => (e.Code, e.Count)));
    }

    /// <summary>A part of a stack needs a place of its own in the pack: in a full one it waits, still remembered, for a load that finds room.</summary>
    [Fact]
    public void InAFullPackAPartOfAStackWaits()
    {
        if (Open() is not { } table)
        {
            return;
        }
        var state = table.New();
        Inventory.AddMany(state, 0, Badge, 2);
        var away = table.Again(state, withMod: false, savedWithMod: true);
        Inventory.AddMany(away, 0, Spike, 3);
        var pack = away.Party.Slots[0].Pack;
        for (var quality = 1; pack.Stacks < Pack.Size; quality++)
        {
            Inventory.AddWithQuality(away, 0, 57, quality);
        }
        var full = table.Again(away, withMod: true, savedWithMod: false);
        Assert.Equal((0, 5), (Held(full, 0, Badge), Held(full, 0, Spike)));
        Inventory.TakeAt(full, 0, Stack(full, 0, 57));
        var back = table.Again(full, withMod: true, savedWithMod: true);
        Assert.Equal((2, 3), (Held(back, 0, Badge), Held(back, 0, Spike)));
    }

    /// <summary>Whatever is done in between, nothing is doubled or lost, no more come back than there were, and none of the party's own turns.</summary>
    [Fact]
    public void NothingIsDoubledOrLostWhateverIsDone()
    {
        if (Open() is not { } table)
        {
            return;
        }
        for (var seed = 1; seed <= 12; seed++)
        {
            var random = new Random(seed);
            var state = table.New();
            Inventory.AddMany(state, 0, Badge, 6);
            Inventory.AddMany(state, 1, Badge, 2);
            Inventory.AddMany(state, 1, Spike, 3);
            var away = table.Again(state, withMod: false, savedWithMod: true);
            var (own, gone) = (3, 0);
            for (var step = 0; step < 40; step++)
            {
                var (from, to) = (random.Next(3), random.Next(3));
                var at = Stack(away, from, Spike);
                switch (random.Next(5))
                {
                    case 0:
                        Inventory.AddMany(away, from, Spike, 1);
                        own++;
                        break;
                    case 1 when at >= 0:
                        Inventory.TakeAt(away, from, at);
                        gone++;
                        break;
                    case 2 when at >= 0:
                        PackRules.GiveOne(away, from, to, at);
                        break;
                    case 3 when at >= 0:
                        PackRules.GiveStack(away, from, to, at);
                        break;
                    default:
                        away = table.Again(away, withMod: false, savedWithMod: false);
                        break;
                }
            }
            var spikes = Enumerable.Range(0, 3).Sum(m => Held(away, m, Spike));
            Assert.Equal(8 + own - gone, spikes);
            var back = table.Again(away, withMod: true, savedWithMod: false);
            var (badges, left) = (Enumerable.Range(0, 3).Sum(m => Held(back, m, Badge)), Enumerable.Range(0, 3).Sum(m => Held(back, m, Spike)));
            Assert.Equal(spikes, badges + left);
            Assert.True(badges <= 8 && left >= Math.Max(0, own - gone), $"seed {seed}: {badges} badges and {left} spikes of {own} bought, {gone} gone");
        }
    }
}
