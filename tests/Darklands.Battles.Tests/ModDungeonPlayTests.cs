using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Dungeons;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Characters;
using Darklands.Presentation;
using Darklands.Presentation.Battles;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// A mod's dungeon played through the whole game loop (docs/MODS.md "Dungeons"): the mod's card hands over to the loop, which builds
/// the castle or the mine, opens the game's own battle screen on it and runs the card again with the result. The party's walking and
/// blows are done for it, frame by frame, on the battle the game is running.
/// </summary>
public sealed class ModDungeonPlayTests
{
    /// <summary>What a test does to the running battle: once a frame, with how many frames the visit has lasted.</summary>
    internal delegate void Plays(TacticalBattle battle, int frame);

    private const string Bandits = """ "foes": [ { "enemy": "enemy:7", "count": { "from": 1, "to": 3 } } ] """;

    /// <summary>A mod with a new card whose first page is the dungeon; its results lead to pages whose texts show for a while.</summary>
    internal static string Pages(string dungeon, string then = "previous") => $$"""
        { "id": "in", "dungeon": { {{dungeon}} }, "won": "won", "beaten": "beaten", "fled": "fled", "surrendered": "surrendered" },
        { "id": "won", "text": "$Won", "next": "{{then}}" }, { "id": "beaten", "text": "$Beaten", "next": "{{then}}" },
        { "id": "fled", "text": "$Fled", "next": "{{then}}" }, { "id": "surrendered", "text": "$Surrendered", "next": "{{then}}" }
        """;

    internal static ModSet Mod(GameFiles files, string pages)
    {
        var log = new List<string>();
        var set = ModSet.Load([new ModManifest("x", "test-mod", $$"""
            { "version": "1.0", "cards": [ { "number": 366, "savesAs": 12, "name": "$Test00", "pages": [ {{pages}} ] } ] }
            """, null)], log.Add, game: GameData.For(files));
        Assert.True(set.Cards.HasModCards, string.Join("\n", log));
        return set;
    }

    /// <summary>One visit as it was played: the battlefield's type, the dungeon as it stood then, and how it ended.</summary>
    internal sealed record Visit(int Type, bool Persistent, DungeonVisit? Order, BattleFile Before)
    {
        public int? Result => Order?.Result;
    }

    // ends the played game once every visit has been made
    private sealed class PlayedEnough : Exception;

    /// <summary>
    /// Plays the card in one game, each visit by its own <paramref name="plays"/>; the game ends some frames after the last. Space moves the
    /// cards' texts on and Escape closes the loot, so a result page that leads to "in" goes in again.
    /// </summary>
    internal static (List<Visit> Visits, GameState State, DarklandsGame Game) Play(GameFiles files, ModSet mods, Action<DarklandsGame>? prepare, params Plays[] plays)
    {
        var host = new RcPlayTests.RcHost(["k:q", "w:10", .. Enumerable.Repeat(new[] { "k:space", "w:2", "k:esc", "w:2" }, 20000).SelectMany(s => s)]);
        var game = new DarklandsGame(host, files)
        {
            Seed = () => 27, PartyTicks = () => 27, PlayOpening = false, ShowStartUp = false, SaveDirectory = TempCopies.Create("darklands-mod-dungeon-play-"),
            QuickstartCard = 366, Mods = mods,
        };
        prepare?.Invoke(game);
        var visits = new List<Visit>();
        TacticalBattle? on = null;
        GameState? state = null;
        var (frames, after) = (0, 0);
        host.EveryFrame = _ =>
        {
            state = game.Playing ?? state;
            if (state is null)
            {
                return;
            }
            if (game.Fighting && game.Battles?.Current?.Tactics is { } battle)
            {
                if (battle != on)
                {
                    if (visits.Count == plays.Length)
                    {
                        throw new PlayedEnough();
                    }
                    (on, frames) = (battle, 0);
                    var before = new BattleFile();
                    battle.WriteBattleFile(before, inBattle: false, 0, 0);
                    visits.Add(new Visit(state.BattleOrders.BattlefieldType, battle.Battle.Persistent, ModStates.Dungeon(state), before));
                }
                // the message a battle opens with is up: it is not fought yet
                if ((bool)typeof(BattleScreen).GetField("_messageWaiting", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(game.Battles.Current)!)
                {
                    return;
                }
                battle.PendingOrderMember = -1;
                if (battle.Paused)
                {
                    battle.TogglePause();
                }
                Assert.True(frames < 5000, $"visit {visits.Count} does not end: result {battle.Battle.Result}, floor {battle.Levels.ShownIndex}");
                plays[visits.Count - 1](battle, frames++);
            }
            else if (visits.Count >= plays.Length && ++after > 100)
            {
                throw new PlayedEnough();
            }
        };
        Assert.Throws<PlayedEnough>(game.Run);
        return (visits, state!, game);
    }

    /// <summary>The party walks out: every member who can stand goes through the exit.</summary>
    internal static void WalkOut(TacticalBattle battle, int frame)
    {
        for (var i = 0; i < Combatant.PartySlots; i++)
        {
            if (battle.Battle[i].IsAble)
            {
                battle.Battle[i].Level = BattleEnd.LeftThroughExit;
            }
        }
    }

    /// <summary>Kills the enemies on the field that <paramref name="which"/> names (all by default), as a blow does.</summary>
    internal static void Strike(TacticalBattle battle, Func<Combatant, bool>? which = null)
    {
        for (var i = Combatant.PartySlots; i < Combatant.Count; i++)
        {
            if (battle.Battle[i].IsAble && (which?.Invoke(battle.Battle[i]) ?? true))
            {
                (battle.Battle[i].QueuedEndurance, battle.Battle[i].QueuedStrength) = (40, 100);
                Attacks.ApplyDamage(battle.Battle, i);
            }
        }
    }

    [Theory]
    [InlineData("castle")]
    [InlineData("mine")]
    public void ACardOfAModSendsThePartyIntoADungeonThroughTheMainLoopAndGetsTheResult(string kind)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, Pages($$""" "kind": "{{kind}}", "size": "medium", "example": 3, {{Bandits}} """));
        var (visits, state, _) = Play(files, mods, null, WalkOut);
        var visit = Assert.Single(visits);
        Assert.Equal((kind == "castle" ? 0x7D : 0x0B, 366, true), (visit.Type, visit.Order!.Card, visit.Persistent));
        // the card took its result, forgot the visit and went on from its page
        Assert.Equal(2, visit.Result);
        Assert.Null(ModStates.Dungeon(state));
        Assert.Equal(["366/in"], ModStates.Of(state, "test-mod").Dungeons.Keys);
        Assert.All(state.Party.Slots.Where(m => m.OccupiesSlot), m => Assert.Equal(CharacterStatus.Able, m.Status));
        Assert.NotEqual(366, state.CurrentCard);
    }

    private const string LeaderInASmallMine = """ "kind": "mine", "size": "small", "example": 5, "leader": { "enemy": "enemy:7", "quality": 3 },  """ + Bandits;

    /// <summary>The party goes to the leader, and strikes down who comes.</summary>
    internal static void BeatTheLeader(TacticalBattle battle, int frame)
    {
        var level = battle.Levels.ShownIndex;
        var kinds = battle.Field.Forces.Kinds[level]!;
        if (frame % 100 == 0 && battle.Levels.Activations[level].FirstOrDefault(g => Enumerable.Range(0, 3).Any(j => g.Kinds[j] >= 0 && g.Counts[j] > 0 && kinds[g.Kinds[j]].EndsBattleWhenKilled != 0)) is { } group)
        {
            Reveal(battle);
            // the party first stands in his way: he waits, and comes out when there is room
            var away = frame == 0 ? 0 : 1;
            var spot = new MapPoint(group.X, group.Y);
            var near = new[] { (64, 0), (-64, 0), (0, 40), (0, -40), (48, 24), (-48, -24), (0, 0) }.Select(d => new MapPoint(spot.X + away * d.Item1, spot.Y + away * d.Item2))
                .First(at => battle.Map.LineBlocked(spot, at) == 0 && !battle.Levels.Shown[at.Column, at.Row].IsVoid);
            battle.PlaceParty(near.X, near.Y, 0);
        }
        Strike(battle);
    }

    /// <summary>Shows every hidden room of the floor shown, as opening its door does.</summary>
    internal static void Reveal(TacticalBattle battle)
    {
        var reveal = typeof(TacticalBattle).GetMethod("RevealGroup", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        for (var room = 0; room < battle.Levels.Shown.PartListCount; room++)
        {
            reveal.Invoke(battle, [room]);
        }
    }

    /// <summary>Every group of a dungeon stands where its people find room, by the test the game itself places them with: no foe is lost, and no leader.</summary>
    [Theory]
    [MemberData(nameof(ModDungeonMakerTests.KindsAndSizes), MemberType = typeof(ModDungeonMakerTests))]
    public void EveryGroupStandsWhereThereIsRoomForIt(DungeonKind kind, DungeonSize size)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var context = ModDungeonMakerTests.Files(new Presentation.Battles.BattleAssets(files));
        var bad = new List<string>();
        for (var seed = 0; seed < 25; seed++)
        {
            var plan = ModDungeonMakerTests.Plan(kind, size, seed);
            var made = DungeonMaker.Make(plan, context)!;
            var (_, battle) = BattleScreenTests.Start(files, new Cards.BattleRequest(plan.BattlefieldType, 0, [(-1, 0, 0), (-1, 0, 0), (-1, 0, 0)], Persistent: true)
            {
                Field = made.Field, Dungeon = new ModDungeonRules(made.LeaderEndsTheVisit, true),
            });
            for (var level = 0; level < battle.Levels.Count; level++)
            {
                battle.SwitchLevel(level);
                Reveal(battle);
                foreach (var group in battle.Levels.Activations[level])
                {
                    var spot = new MapPoint(group.X, group.Y);
                    var free = 0;
                    for (var n = 0; n < 1600; n++)
                    {
                        var at = new MapPoint(spot.X - 2 * group.Spread + 4 * group.Spread * (n % 40) / 40, spot.Y - group.Spread + 2 * group.Spread * (n / 40) / 40);
                        free += battle.Map.Collides(Combatant.PartySlots, at.X, at.Y).IsFree && battle.Map.LineBlocked(spot, at) == 0 ? 1 : 0;
                    }
                    if (free < 100)
                    {
                        var cell = battle.Levels.Shown[spot.Column, spot.Row];
                        bad.Add($"seed {seed} floor {level} at {spot.X},{spot.Y} spread {group.Spread}: {free} places, cell {cell.Bits:X8}, leader {level == made.LeaderLevel && group.Kinds.Contains((sbyte)made.LeaderKind)}");
                    }
                }
            }
        }
        Assert.True(bad.Count == 0, $"{bad.Count}:\n" + string.Join("\n", bad.Take(25)));
    }

    [Fact]
    public void TheLeadersFallWinsTheDungeonAndTheObjectHeCarriedGoesWithTheParty()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, Pages($$""" {{LeaderInASmallMine}}, "object": { "item": "item:58", "in": "leader" } """));
        var (visits, state, _) = Play(files, mods, null, BeatTheLeader);
        Assert.Equal(0, Assert.Single(visits).Result);
        Assert.True(ModStates.Of(state, "test-mod").Dungeons["366/in"].Found);
        Assert.True(DungeonVisits.Carried(state, 58) > visits[0].Order!.Carried, "the object is in a pack");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatThePartyDidStaysDoneUnlessTheDungeonIsNewEachTime(bool newEachTime)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var fallen = 0;
        var dungeon = $$""" "kind": "castle", "size": "small", "leader": { "enemy": "enemy:7" }, {{Bandits}}, "newEachTime": {{(newEachTime ? "true" : "false")}} """;
        // the first visit meets no leader: the party strikes whom it sees on the way and turns back; the second finds the castle as it was left
        var (visits, state, _) = Play(files, Mod(files, Pages(dungeon, then: "in")), null, (battle, frame) =>
        {
            foreach (var group in battle.Levels.Activations[battle.Levels.ShownIndex].Where(g => !HoldsTheLeader(battle, g)))
            {
                fallen += group.Counts.Sum(n => n);
                Array.Clear(group.Counts);
                battle.Levels.Changed = true;
            }
            WalkOut(battle, frame);
        }, WalkOut, WalkOut);
        Assert.Equal([2, 2, 2], visits.Select(v => v.Result));
        Assert.True(fallen > 0);
        var foes = visits.Select(v => Foes(v.Before)).ToList();
        if (newEachTime)
        {
            Assert.Empty(ModStates.Of(state, "test-mod").Dungeons);
            Assert.True(foes[1] > foes[0] - fallen, "the second castle is a new one");
        }
        else
        {
            Assert.Equal(foes[0] - fallen, foes[1]);
            Assert.Equal(foes[1], foes[2]);
            Assert.Equal(visits[0].Before.Levels.Select(l => l.Floor.Length), visits[1].Before.Levels.Select(l => l.Floor.Length));
        }
    }

    [Fact]
    public void ABeatenPartyAndOneThatSurrendersComeBackToTheirPages()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var (visits, state, _) = Play(files, Mod(files, Pages($$""" "kind": "mine", "size": "medium", {{Bandits}} """, then: "in")), null,
            (battle, frame) =>
            {
                if (frame > 0)
                {
                    return;
                }
                battle.Battle.RealCombat = true;
                for (var i = 0; i < Combatant.PartySlots; i++)
                {
                    if (battle.Battle[i].IsAble)
                    {
                        battle.Battle[i].Status = i == 0 ? CharacterStatus.Unconscious : CharacterStatus.Dead;
                    }
                }
                battle.Battle[Combatant.PartySlots].Status = CharacterStatus.Able;
            },
            (battle, _) => battle.Battle.Result = BattleResult.Surrendered);
        Assert.Equal([3, 4], visits.Select(v => v.Result));
        Assert.Single(state.Party.Slots, m => m.OccupiesSlot);
    }

    /// <summary>The foes met on a floor and not beaten wait there again, every one of them, when the party takes the stairs.</summary>
    [Fact]
    public void TheFoesOfAFloorThePartyLeavesStayOnIt()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var (met, before, after, standing) = (0, 0, 0, 0);
        Play(files, Mod(files, Pages($$""" "kind": "mine", "size": "medium", "example": 3, "leader": { "enemy": "enemy:12" }, {{Bandits}} """)), null, (battle, frame) =>
        {
            int Able() => battle.Battle.Combatants.Skip(Combatant.PartySlots).Count(c => c.IsAble);
            int All()
            {
                var file = new BattleFile();
                battle.WriteBattleFile(file, inBattle: false, 0, 0);
                return Foes(file);
            }
            if (frame == 0)
            {
                Reveal(battle);
                var group = battle.Levels.Activations[battle.Levels.ShownIndex][0];
                battle.PlaceParty(group.X, group.Y, 0);
            }
            else if (met == 0 && Able() > 0)
            {
                (met, before) = (Able(), All());
                battle.Battle.RealCombat = false;
                // the others have gone up already: the last one's stairs bring the party together, as in the game
                var to = (sbyte)battle.Levels.Shown.GetByte(0x2FB8 + 6);
                foreach (var member in battle.Battle.Combatants.Take(Combatant.PartySlots).Skip(1).Where(m => m.IsAble))
                {
                    member.Level = to;
                }
                typeof(TacticalBattle).GetMethod("TakeStairs", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(battle, [0, 0]);
                Assert.Equal((to, to), (battle.Battle.PartyLevel, battle.Levels.ShownIndex));
                (after, standing) = (All(), Able());
            }
            if (met > 0)
            {
                WalkOut(battle, frame);
            }
        });
        Assert.True(met > 0);
        Assert.Equal((before, 0), (after, standing));
    }

    /// <summary>A dungeon no seed can build never traps the party: nobody goes in, the player is told, and the card goes on at "fled".</summary>
    [Fact]
    public void ADungeonThatCannotBeBuiltTurnsThePartyBack()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var mods = Mod(files, $$"""
            { "id": "in", "dungeon": { "kind": "mine", "size": "small", {{Bandits}} }, "won": 10, "beaten": 10, "fled": "fled" },
            { "id": "fled", "text": "$Fled", "next": 12 }
            """);
        // an object in a chest of a mine without chests: the reader refuses it, so it is put in behind the reader's back
        var pages = Assert.IsAssignableFrom<IList<Simulation.Mods.DataPage>>(((Simulation.Mods.DataCard)mods.Cards.Find(366)!).Pages);
        pages[0] = pages[0] with { Dungeon = pages[0].Dungeon! with { Object = (58, false) } };
        var (visits, state, _) = Play(files, mods, null);
        Assert.Empty(visits);
        Assert.Null(ModStates.Dungeon(state));
        Assert.Equal(12, state.CurrentCard);
    }

    internal static bool HoldsTheLeader(TacticalBattle battle, EnemyGroup group) => Enumerable.Range(0, 3)
        .Any(j => group.Kinds[j] >= 0 && battle.Field.Forces.Kinds[battle.Levels.ShownIndex]![group.Kinds[j]].EndsBattleWhenKilled != 0);

    /// <summary>How many foes a dungeon holds.</summary>
    internal static int Foes(BattleFile field) => field.Levels.Sum(l => Enumerable.Range(0, l.Activations[0])
        .Sum(k => EnemyGroup.FromRecord(l.Activations.AsSpan(1 + 30 * k, 30)).Counts.Sum(n => Math.Max(0, (int)n))));
}
