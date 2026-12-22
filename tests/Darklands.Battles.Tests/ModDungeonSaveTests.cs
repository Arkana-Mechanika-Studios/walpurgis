using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Dungeons;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Darklands.Persistence;
using Darklands.Presentation;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// Saving inside a mod's dungeon (docs/MODS.md "Dungeons", decision DUNGEON-2): outside a fight in every one, castles too; the game loaded
/// again goes on where it was with everything the party had done, and its card gets the result; loaded without the mod, the party
/// plays on and comes out on the travel map. The game's own castles keep the original's rule.
/// </summary>
public sealed class ModDungeonSaveTests
{
    private const string Bandits = """ "foes": [ { "enemy": "enemy:7", "count": 2 } ] """;

    /// <summary>What a save folder is told of the played mods, as the running game tells it.</summary>
    internal static SaveMods SaveMods(GameFiles files, ModSet set) => DarklandsGame.SaveModsOf(set, GameData.With(files, set.Records))!;

    /// <summary>What the save dialogue does in a battle once the comment is given.</summary>
    internal static string Save(string folder, SaveMods? mods, GameState state, TacticalBattle battle)
    {
        battle.EndPartyModifiersForSave();
        battle.WriteBattleFile(state.BattleFile ??= new BattleFile(), inBattle: true, state.Battlefield.ClearedLevels, state.LastCastleFlags);
        return new SaveFolder(folder) { Mods = mods }.Save(state, "in the dungeon", true, true, battle.Battle);
    }

    /// <summary>The party goes to another floor, as the stairs take it.</summary>
    internal static void GoTo(TacticalBattle battle, int level, MapPoint at)
    {
        battle.Battle.PartyLevel = level;
        for (var i = 0; i < Combatant.PartySlots; i++)
        {
            battle.Battle[i].Level = level;
        }
        battle.SwitchLevel(level);
        ModDungeonPlayTests.Reveal(battle);
        battle.PlaceParty(at.X, at.Y, 0);
    }

    // a floor's chests: how many, the first, the size of each, and where in it its number of things and its place in the loot file are
    internal const int ChestCountAt = 0x300C, ChestsAt = 0x300E, ChestSize = 0x2C, ThingsAt = 0x0B, OffsetAt = 0x0C;

    /// <summary>The floor and number of the chest that holds an item.</summary>
    internal static (int Level, int Chest) ChestWith(TacticalBattle battle, int item) =>
        (from level in Enumerable.Range(0, battle.Levels.Count)
         from chest in Enumerable.Range(0, battle.Levels[level].GetByte(ChestCountAt))
         let at = ChestsAt + ChestSize * chest
         let first = battle.Field.Store.Loot.ChestOffsets[battle.Levels[level].GetByte(at + OffsetAt)] / LootStore.RecordSize
         where first >= 0 && battle.Field.Store.Loot.Records.Skip(first).Take(battle.Levels[level].GetByte(at + ThingsAt)).Any(r => (r.Code & 0xFFF) == item)
         select (level, chest)).First();

    /// <summary>How many things lie in all the chests of a dungeon.</summary>
    private static int InChests(BattleFile field) =>
        field.Levels.Sum(l => Enumerable.Range(0, l.Floor[ChestCountAt]).Sum(chest => l.Floor[ChestsAt + ChestSize * chest + ThingsAt]));

    [Theory]
    [InlineData("castle", "medium")]
    [InlineData("mine", "medium")]
    public void AGameSavedInTheMiddleGoesOnWhereItWasAndItsCardGetsTheResult(string kind, string size)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = ModDungeonPlayTests.Mod(files, ModDungeonPlayTests.Pages($$"""
            "kind": "{{kind}}", "size": "{{size}}", "example": 3, {{Bandits}}, "object": { "item": "item:58" }
            """));
        var folder = TempCopies.Create("darklands-mod-dungeon-saves-");
        string? saved = null;
        var (places, floor, carried, foes, chests) = (Array.Empty<MapPoint>(), 0, 0, 0, 0);
        DarklandsGame? running = null;
        var (before, _, _) = ModDungeonPlayTests.Play(files, mods, game => running = game, (battle, frame) =>
        {
            if (frame == 0)
            {
                // on the floor of the quest object the party beats everybody and empties the object's chest
                (floor, var chest) = ChestWith(battle, 58);
                var group = battle.Levels.Activations[floor][0];
                GoTo(battle, floor, new MapPoint(group.X, group.Y));
                battle.Levels.Activations[floor].Clear();
                Inventory.Add(running!.Playing!, 0, 58);
                battle.Battle[0].Items.CopyFrom(running.Playing!.Party.Slots[0].Pack);
                Array.ForEach(battle.Battle.Combatants[Combatant.PartySlots..], c => c.Status = CharacterStatus.Empty);
                battle.Levels.Shown.SetByte(ChestsAt + ChestSize * chest + ThingsAt, 0);
                battle.Levels.Changed = true;
                return;
            }
            if (saved is null && frame > 30)
            {
                Assert.False(battle.Battle.RealCombat);
                Assert.Equal(1, battle.Menus.SaveGame);
                (places, carried) = ([.. battle.Battle.Combatants.Take(4).Select(c => c.Position)], DungeonVisits.Carried(running!.Playing!, 58));
                saved = Save(folder, SaveMods(files, mods), running.Playing!, battle);
                foes = ModDungeonPlayTests.Foes(running.Playing!.BattleFile!);
                chests = InChests(running.Playing!.BattleFile!);
            }
            if (saved is not null)
            {
                ModDungeonPlayTests.WalkOut(battle, frame);
            }
        });
        Assert.Equal(0, Assert.Single(before).Result);
        Assert.True(foes > 0);
        Assert.True(floor > 0);

        // with the mod: the same floor, places, foes and pack; the object found before the save counts, and the card shows its "won" page
        var at = Array.Empty<MapPoint>();
        var (visits, state, _) = ModDungeonPlayTests.Play(files, mods, game => (game.SaveDirectory, game.StartWithSave, game.QuickstartCard) = (folder, saved, null), (battle, frame) =>
        {
            if (frame == 0)
            {
                at = [.. battle.Battle.Combatants.Take(4).Select(c => c.Position)];
                Assert.Equal((floor, floor), (battle.Levels.ShownIndex, battle.Battle.PartyLevel));
            }
            ModDungeonPlayTests.WalkOut(battle, frame);
        });
        var visit = Assert.Single(visits);
        Assert.Equal(carried, DungeonVisits.Carried(state, 58));
        Assert.True(carried > visit.Order!.Carried, $"{carried} carried, {visit.Order.Carried} on the way in");
        Assert.Equal((366, 0), (visit.Order!.Card, visit.Result));
        Assert.Equal(places, at);
        Assert.Equal((foes, chests), (ModDungeonPlayTests.Foes(visit.Before), InChests(visit.Before)));
        Assert.Equal(carried, DungeonVisits.Carried(state, 58));
        Assert.True(ModStates.Of(state, "test-mod").Dungeons["366/in"].Found);
        Assert.Null(ModStates.Dungeon(state));

        // without it: the party plays on, and comes out on the travel map
        var (without, plain, _) = ModDungeonPlayTests.Play(files, ModSet.Load([]), game => (game.SaveDirectory, game.StartWithSave, game.QuickstartCard) = (folder, saved, null), ModDungeonPlayTests.WalkOut);
        Assert.Null(Assert.Single(without).Order);
        Assert.Equal(foes, ModDungeonPlayTests.Foes(without[0].Before));
        Assert.Equal(CardDispatcher.OverlandMap, plain.CurrentCard);
        Assert.False(plain.ResumeBattle);
        Assert.All(plain.Party.Slots.Where(m => m.OccupiesSlot), m => Assert.Equal(CharacterStatus.Able, m.Status));
    }

    /// <summary>
    /// A game of the game's own, saved in one of its own battles, goes back to that battle when it is loaded, whatever card its header names: the
    /// one that ordered the battle, or the travel map (12), which the original skips for the battle as it skips any card. No battle of the
    /// game's own is ordered from the map itself; a mod's dungeon loaded without the mod is.
    /// </summary>
    [Theory]
    [InlineData(0x2D)]
    [InlineData(CardDispatcher.OverlandMap)]
    public void AGameSavedInABattleOfTheGamesOwnGoesBackToIt(int card)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        const int mine = 0x0A;
        var world = WorldData.Load(files);
        var ui = new GameUi(new BattleScreenTests.SilentHost(), new GameAssets(files));
        var state = Simulation.NewGame.Quickstart(world, 7);
        state.CurrentCard = card;
        var (_, tactics) = BattleSaveTests.StartBattle(ui, files, state, new Darklands.Cards.BattleRequest(mine, 777, [(-1, 0, 0), (-1, 0, 0), (-1, 0, 0)], Persistent: true));
        BattleSaveTests.Run(tactics, 30);
        Assert.Equal(1, tactics.Menus.SaveGame);
        var folder = TempCopies.Create("darklands-own-battle-saves-");
        var saved = Save(folder, null, state, tactics);
        var places = tactics.Battle.Combatants.Take(4).Select(c => c.Position).ToList();

        var at = new List<MapPoint>();
        var (visits, after, _) = ModDungeonPlayTests.Play(files, ModSet.Load([]), game => (game.SaveDirectory, game.StartWithSave, game.QuickstartCard) = (folder, saved, null), (battle, frame) =>
        {
            if (frame == 0)
            {
                at.AddRange(battle.Battle.Combatants.Take(4).Select(c => c.Position));
            }
            ModDungeonPlayTests.WalkOut(battle, frame);
        });
        Assert.True(Assert.Single(visits).Persistent);
        Assert.Equal(places, at);
        Assert.False(after.ResumeBattle);
    }

    [Theory]
    [InlineData("castle")]
    [InlineData("mine")]
    public void TheSaveIsOfferedOutsideAFightOnly(string kind)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = ModDungeonPlayTests.Mod(files, ModDungeonPlayTests.Pages($$""" "kind": "{{kind}}", {{Bandits}} """));
        var seen = new List<(bool Fight, int Offered)>();
        DarklandsGame? running = null;
        ModDungeonPlayTests.Play(files, mods, game => running = game, (battle, frame) =>
        {
            // the first frames as the party came in; then a foe who can stand is among them, and it is a fight
            if (frame is 2 or 6)
            {
                seen.Add((battle.Battle.RealCombat, battle.Menus.SaveGame));
                battle.Battle.RealCombat = true;
                battle.Battle[Combatant.PartySlots].Status = CharacterStatus.Able;
                battle.Battle[Combatant.PartySlots].Level = battle.Levels.ShownIndex;
            }
            if (frame > 6)
            {
                ModDungeonPlayTests.WalkOut(battle, frame);
            }
        });
        Assert.Equal([(false, 1), (true, 2)], seen);
    }

    // a mod folder with records of its own, and cards when it has some
    private static ModManifest Folder(string id, string items, string enemies, string cards = "")
    {
        var folder = Path.Combine(TempCopies.Create("darklands-mod-dungeon-records-"), id);
        Directory.CreateDirectory(Path.Combine(folder, "records"));
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), $$"""{ "name": "{{id}}", "version": "1" {{cards}} }""");
        File.WriteAllText(Path.Combine(folder, "records", "items.json"), items);
        File.WriteAllText(Path.Combine(folder, "records", "enemies.json"), enemies);
        return ModFolders.Read(folder);
    }

    /// <summary>
    /// A dungeon with a mod's own leader and quest object, saved inside: the battle file names only the game's enemies and items, so the game
    /// goes on without the mod; with the mod, and another before it that moves its numbers, the leader and the object are the mod's again.
    /// </summary>
    [Fact]
    public void NewEnemiesAndItemsStandInTheBattleFileAsTheGamesAndComeBackUnderTheirNumbersOfNow()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var game = GameData.For(files);
        ModManifest Mine() => Folder("m", """{ "m:seal": { "standIn": "item:58", "name": "Seal" } }""", """{ "m:captain": { "base": "enemy:7", "name": "Captain" } }""", $$"""
            , "cards": [ { "number": 366, "savesAs": 12, "name": "$Test00", "pages": [ {{ModDungeonPlayTests.Pages("""
                "kind": "mine", "size": "small", "example": 5, "foes": [ { "enemy": "enemy:7", "count": 1 } ], "leader": { "enemy": "m:captain" },
                "object": { "item": "m:seal", "in": "leader" }
                """)}} ] } ]
            """);
        var alone = ModSet.Load([Mine()], game: game);
        Assert.True(alone.Cards.HasModCards, string.Join("\n", alone.Log));
        var both = ModSet.Load([Folder("a", """{ "a:ring": { "standIn": "item:60", "name": "Ring" } }""", """{ "a:robber": { "base": "enemy:12", "name": "Robber" } }"""), Mine()], game: game);
        var (then, now) = (SaveMods(files, alone), SaveMods(files, both));
        Assert.NotEqual(then.NewEnemies.Single().FirstSheet, now.NewEnemies.Single(e => e.Id == "m:captain").FirstSheet);

        var folder = TempCopies.Create("darklands-mod-dungeon-saves-");
        string? saved = null;
        DarklandsGame? running = null;
        ModDungeonPlayTests.Play(files, alone, g => running = g, (battle, frame) =>
        {
            saved ??= Save(folder, then, running!.Playing!, battle);
            ModDungeonPlayTests.WalkOut(battle, frame);
        });
        static List<int> Sheets(BattleFile field) => [.. Kinds(field).Select(k => k.Appearance >> 8).Distinct()];
        static List<int> Carried(BattleFile field) => [.. Kinds(field).SelectMany(k => k.Items).Select(i => i.Code & 0xFFF).Distinct()];
        static IEnumerable<EnemyKind> Kinds(BattleFile field) => field.Levels.SelectMany(l => LevelEnemyFile.Read(l.Enemies));

        // the files the game reads without the mod: only its own sheets (0 to 70) and items (0 to 199)
        var plain = new SaveFolder(folder).Load(saved!, game.World).State;
        Assert.All(Sheets(plain.BattleFile!), s => Assert.InRange(s, 0, 70));
        Assert.All(Carried(plain.BattleFile!), c => Assert.InRange(c, 0, 199));
        Assert.Null(ModStates.Dungeon(plain));

        // with both mods: the numbers of now, in the dungeon under way and, once the party has left it, in the one the game remembers
        var world = GameData.With(files, both.Records).World;
        var state = new SaveFolder(folder) { Mods = now }.Load(saved!, world).State;
        var (captain, seal) = (now.NewEnemies.Single(e => e.Id == "m:captain"), now.NewItems.Single(i => i.Id == "m:seal"));
        Assert.Contains(Sheets(state.BattleFile!), s => s >= captain.FirstSheet && s < captain.FirstSheet + captain.BaseSheets.Count);
        Assert.Contains(seal.Code, Carried(state.BattleFile!));
        Assert.Equal(seal.Code, ModStates.Dungeon(state)!.Object);
        DungeonVisits.Close(state, ModStates.Dungeon(state)!, 2);
        ModStates.SetDungeon(state, null);
        state.ResumeBattle = false;
        var later = new SaveFolder(folder) { Mods = now }.Save(state, "outside", true, true);
        var back = new SaveFolder(folder) { Mods = then }.Load(later, GameData.With(files, alone.Records).World).State;
        var kept = ModStates.Of(back, "m").Dungeons["366/in"].Field;
        Assert.Contains(then.NewItems.Single().Code, Carried(kept));
        Assert.Contains(Sheets(kept), s => s >= then.NewEnemies.Single().FirstSheet);

        // a game played without the mod for a while keeps the dungeon for it
        var without = new SaveFolder(folder);
        var again = without.Save(without.Load(later, game.World).State, "without", true, true);
        Assert.Contains("366/in", ModStates.Of(new SaveFolder(folder) { Mods = then }.Load(again, GameData.With(files, alone.Records).World).State, "m").Dungeons.Keys);
    }
}
