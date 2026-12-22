using Darklands.Core.Battles.Generation;
using Darklands.Core.Characters;
using Darklands.Core.Randomness;

namespace Darklands.Core.Battles.Dungeons;

/// <summary>A dungeon ready to be entered, and what the maker knows of it.</summary>
public sealed record MadeDungeon
{
    public required GeneratedBattlefield Field { get; init; }

    public required int BattlefieldType { get; init; }

    /// <summary>The seed the builder was given in the end.</summary>
    public int BuilderSeed { get; init; }

    /// <summary>The leader's floor and the number of his kind there; −1 without a leader.</summary>
    public int LeaderLevel { get; init; } = -1;

    public int LeaderKind { get; init; } = -1;

    /// <summary>
    /// Whether the leader's fall ends the visit, as a castle's lord's does: not while something of the author's waits in a chest, which the
    /// party must have time to find.
    /// </summary>
    public bool LeaderEndsTheVisit { get; init; }

    /// <summary>How many foes wait in it, the leader included.</summary>
    public int Foes { get; init; }

    /// <summary>How many of its chests the party can come to.</summary>
    public int Chests { get; init; }

    /// <summary>The floor of the quest object's chest, or of the leader who carries it; −1 without one.</summary>
    public int ObjectLevel { get; init; } = -1;

    /// <summary>The number of the quest object's chest on that floor; −1 when the leader carries it, or without one.</summary>
    public int ObjectChest { get; init; } = -1;

    /// <summary>Where the leader's group waits on his floor (map pixels); null without a leader.</summary>
    public MapPoint? LeaderAt { get; init; }
}

/// <summary>
/// Makes a mod's dungeon: lets the game's castle or mine builder build it exactly as it always does, then dresses what came out with the
/// author's foes, leader, loot and quest object. The builders overwrite the foes they are given, so the author's choices can only be
/// put in afterwards; no draw of a builder is changed or added.
/// </summary>
/// <remarks>
/// <para>
/// A dungeon the party could not get out of, or whose leader or quest object lies out of reach (<see cref="DungeonSurvey"/>), is thrown
/// away and the next seed is tried, <see cref="Tries"/> times at most; then <see cref="Make"/> gives null and the card goes on
/// without the fight. So a seed the builder makes badly never traps anybody.
/// </para>
/// <para>
/// The mine builder ties some of its mines to the game's own story: pits, and walls and shelves that end the battle to show a game card.
/// Here the pits are filled and those walls stand open.
/// </para>
/// <para>New code (no original). The game's own castles and mines never pass here.</para>
/// </remarks>
public static class DungeonMaker
{
    /// <summary>How many seeds are tried before the dungeon is given up (a castle of the size asked for comes up about one time in four).</summary>
    public const int Tries = 120;

    // the level's records (TacticalBattle.Dungeon.cs has the same places)
    private const int TriggerCountAt = 0x2184, TriggersAt = 0x2186, TriggerSize = 14;
    private const int ChestCountAt = 0x300C, ChestsAt = 0x300E, ChestSize = 0x2C, ChestLockAt = 8, ChestItemsAt = 0x14, ChestItemCountAt = 0x0B;
    private const int FurnitureRemovalAt = 0x3350, WallRemovalAt = 0x3382, RemovalSize = 10;

    /// <summary>A chest's record has room for four items.</summary>
    private const int ItemsInAChest = 4;

    /// <summary>The type byte of a relic: the game's own stories count on theirs, so a mod's dungeon never gives one away by chance.</summary>
    private const int RelicType = 0x9F;

    /// <summary>Makes the dungeon of <paramref name="plan"/>, or null when no seed tried gives one that is safe to enter.</summary>
    /// <param name="files">
    /// What the builders read: enemies, items, combat tables and prepared maps. Its place, month, party and memory are not used: a mod's
    /// dungeon is the same wherever and whenever it is entered, so the Workshop's preview shows the very rooms the player gets.
    /// </param>
    public static MadeDungeon? Make(DungeonPlan plan, BattlefieldContext files)
    {
        for (var attempt = 0; attempt < Tries; attempt++)
        {
            var seed = SeedOf(plan.Seed, attempt);
            // a generator of its own, and an empty memory: nothing of the game being played is read or changed
            var context = new BattlefieldContext
            {
                Enemies = files.Enemies, Items = files.Items, Tables = files.Tables, Maps = files.Maps, Random = new MscRandom(),
                Location = -1, Month = 6, AbleMembers = 5, LoreLevel = () => 5, Behaviour = files.Behaviour,
            };
            var field = BattlefieldBuilder.Build(context, plan.BattlefieldType, seed, [(-1, 0, 0), (-1, 0, 0), (-1, 0, 0)]);
            if (plan.FitsSize(field.Levels.Count) && new Dresser(plan, field, context).Dress() is { } made)
            {
                return made with { BuilderSeed = seed };
            }
        }
        return null;
    }

    /// <summary>The builder's seed of an attempt: the plan's own number spread over the game's 15-bit seeds.</summary>
    private static int SeedOf(int seed, int attempt)
    {
        var mixed = (uint)seed * 2654435761u + (uint)attempt * 40503u;
        return (int)((mixed ^ mixed >> 15) & 0x7FFF);
    }

    /// <summary>The work on one built dungeon.</summary>
    private sealed class Dresser(DungeonPlan plan, GeneratedBattlefield field, BattlefieldContext context)
    {
        private readonly IRandomSource _random = context.Random;

        /// <summary>A group the builder posted: its floor, and how far in it stands.</summary>
        private sealed record Post(int Level, EnemyGroup Group, int Steps);

        /// <summary>The post the leader takes (null without a leader), and the number of his kind on its floor.</summary>
        private Post? _leader;
        private int _leaderKind = -1;

        /// <summary>The leader himself, as his floor lists him.</summary>
        private EnemyKind? Master => _leader is null ? null : @field.Forces.Kinds[_leader.Level][_leaderKind];

        /// <summary>The chests that hold something of the author's.</summary>
        private readonly Dictionary<(int Level, int Chest), int> _laid = [];

        private int _objectLevel = -1, _objectChest = -1;

        public MadeDungeon? Dress()
        {
            var card = plan.CardWithoutTheMod;
            foreach (var level in field.Levels)
            {
                OpenTheStoryWalls(level);
                level.ExitCards = new LevelExitCards(card, card, card, card, card);
            }
            var survey = new DungeonSurvey(field.Levels, field.StartLevel, throughLocks: true);
            var posts = Posts(survey);
            if (!survey.WayOut(field.StartLevel) || posts.Count == 0)
            {
                return null;
            }
            _leader = plan.Leader is null ? null : LeadersPost(posts);
            Thin(posts);
            Man(posts);
            var chests = Enumerable.Range(0, field.Levels.Count)
                .SelectMany(l => survey.Chests(l).Select(c => (Level: l, c.Chest, c.Steps))).OrderBy(c => c.Steps).Select(c => (c.Level, c.Chest)).ToList();
            if (!Fill(chests))
            {
                return null;
            }
            if (Master is { } master)
            {
                // his mark: by it a kept dungeon is asked whether he still stands (TacticalBattle.MasterHasFallen)
                master.EndsBattleWhenKilled = 1;
            }
            if (!Unlock())
            {
                return null;
            }
            return new MadeDungeon
            {
                Field = field, BattlefieldType = plan.BattlefieldType, LeaderLevel = _leader?.Level ?? -1, LeaderKind = _leaderKind,
                Chests = chests.Count, Foes = posts.Sum(p => p.Group.Counts.Sum(n => n)), ObjectLevel = _objectLevel, ObjectChest = _objectChest,
                LeaderAt = _leader is null ? null : new MapPoint(_leader.Group.X, _leader.Group.Y), LeaderEndsTheVisit = _laid.Count == 0,
            };
        }

        /// <summary>
        /// The post the leader takes: any, or the deepest. The castle builder's own lord often stands a few steps from the gate, so his post
        /// has no preference: the last fight would come first.
        /// </summary>
        private Post LeadersPost(List<Post> posts) => plan.LeaderWaits == LeaderPlace.Anywhere
            ? posts[posts.Count == 1 ? 0 : _random.Scaled(posts.Count)]
            : posts.OrderByDescending(p => p.Level != field.StartLevel).ThenByDescending(p => p.Steps).First();

        /// <summary>
        /// The mine's pits are switched off; a wall or a shelf that would end the battle and show a game card stands open instead, the
        /// room behind it uncovered by whoever comes to it. A record switched off gets x 0, not a negative x: other records may turn its
        /// sign round.
        /// </summary>
        private static void OpenTheStoryWalls(BattlefieldLevel level)
        {
            for (var k = 0; k < level.GetByte(TriggerCountAt); k++)
            {
                var at = TriggersAt + TriggerSize * k;
                switch ((Tactics.TriggerHandler)level.GetWord(at + 6))
                {
                    case Tactics.TriggerHandler.Pit:
                        level.SetWord(at, 0);
                        break;
                    case Tactics.TriggerHandler.FurnitureAlarm:
                        TakeFurniture(level, FurnitureRemovalAt + RemovalSize * level.GetByte(at + 10));
                        level.SetWord(at, 0);
                        break;
                    case Tactics.TriggerHandler.WallAlarm:
                        OpenWall(level, at, WallRemovalAt + RemovalSize * level.GetByte(at + 10));
                        break;
                }
            }
        }

        /// <summary>The wall of a wall alarm goes; its spot uncovers the room behind from now on, or does nothing when no room is hidden.</summary>
        private static void OpenWall(BattlefieldLevel level, int trigger, int record)
        {
            var removes = level.GetByte(record) == 1;
            if (removes)
            {
                TakeWall(level, level.GetByte(record + 1), level.GetByte(record + 2));
            }
            int room = removes ? (sbyte)level.GetByte(record + 3) : 0;
            if (room <= 0)
            {
                level.SetWord(trigger, 0);
                return;
            }
            level.SetWord(trigger, Math.Abs((int)level.GetWord(trigger)));
            level.SetWord(trigger + 6, (int)Tactics.TriggerHandler.OpenWalls);
            level.SetWord(trigger + 10, room);
        }

        /// <summary>The furniture of a removal record's two cells goes, as the battle's own alarm takes it.</summary>
        private static void TakeFurniture(BattlefieldLevel level, int record)
        {
            if (level.GetByte(record) != 1)
            {
                return;
            }
            foreach (var k in new[] { 1, 3 })
            {
                int x = level.GetByte(record + k), y = level.GetByte(record + k + 1);
                if (x != 0)
                {
                    level.SetCellByte(x, y, 0, level.CellByte(x, y, 0) & 0x0F);
                }
            }
        }

        /// <summary>The wall between two cells goes, from both sides (the side is in the top bits of the cell's bytes).</summary>
        private static void TakeWall(BattlefieldLevel level, int bx, int by)
        {
            int x = bx & 0x3F, y = by & 0x3F;
            // each cell holds its walls in the low half of byte 0 (east), 1 (west), 2 (north) and 3 (south)
            if ((bx & 0x80) == 0 && (bx & 0x40) != 0)
            {
                Clear(x, y, 0);
                Clear(x + 1, y, 1);
            }
            else if ((bx & 0x80) == 0 && (by & 0x80) != 0)
            {
                Clear(x, y, 3);
                Clear(x, y + 1, 2);
            }
            else if ((bx & 0x80) == 0 && (by & 0x40) != 0)
            {
                Clear(x, y, 1);
                Clear(x - 1, y, 0);
            }
            else
            {
                Clear(x, y, 2);
                Clear(x, y - 1, 3);
            }

            // what hangs on a west or north wall (the high half) goes with it; the high half of the others is the cell's furniture
            void Clear(int cx, int cy, int k) => level.SetCellByte(cx, cy, k, k is 1 or 2 ? 0 : level.CellByte(cx, cy, k) & 0xF0);
        }

        /// <summary>
        /// The groups the party can come to, those the mine builder holds back for its story included; the others leave (a leader behind a
        /// wall nobody can pass could never be beaten).
        /// </summary>
        private List<Post> Posts(DungeonSurvey survey)
        {
            var posts = new List<Post>();
            for (var l = 0; l < field.Levels.Count; l++)
            {
                foreach (var g in field.Forces.Groups[l].ToList())
                {
                    g.X = Math.Abs(g.X);
                    var steps = survey.Steps(l, new MapPoint(g.X, g.Y));
                    if (steps < 0)
                    {
                        field.Forces.Groups[l].Remove(g);
                        continue;
                    }
                    posts.Add(new Post(l, g, steps));
                }
            }
            return posts;
        }

        /// <summary>Keeps as many posts as the guard asks for, chosen by draw; the leader's always stays.</summary>
        private void Thin(List<Post> posts)
        {
            var keep = plan.Guard switch
            {
                DungeonGuard.Few => (posts.Count + 2) / 3,
                DungeonGuard.Some => (2 * posts.Count + 2) / 3,
                _ => posts.Count,
            };
            var others = posts.Where(p => p != _leader).ToList();
            while (posts.Count > keep && others.Count > 0)
            {
                var gone = others[others.Count == 1 ? 0 : _random.Scaled(others.Count)];
                others.Remove(gone);
                posts.Remove(gone);
                field.Forces.Groups[gone.Level].Remove(gone.Group);
            }
        }

        /// <summary>
        /// The author's foes take the posts. A battle shows two sorts of enemy at a time and has places for eight: so a floor has at most
        /// two sorts, and the leader's floor his own and one other, eight in all, so that he always finds a place.
        /// </summary>
        private void Man(List<Post> posts)
        {
            var forces = field.Forces;
            for (var l = 0; l < BattlefieldForces.MaxLevels; l++)
            {
                forces.Kinds[l].Clear();
                forces.Templates[l].Clear();
            }
            var next = Draw(plan.Foes.Count);
            for (var l = 0; l < field.Levels.Count; l++)
            {
                // the leader's own guard first, so it is never the one that finds no place
                var here = posts.Where(p => p.Level == l).OrderByDescending(p => p == _leader).ThenBy(p => p.Steps).ToList();
                if (here.Count == 0)
                {
                    continue;
                }
                var withLeader = _leader?.Level == l;
                List<DungeonFoe> sorts = [plan.Foes[next++ % plan.Foes.Count]];
                if (!withLeader && plan.Foes.Count > 1)
                {
                    sorts.Add(plan.Foes[next++ % plan.Foes.Count]);
                }
                // how many foes the floor may still take: only the leader's floor is counted
                var room = int.MaxValue;
                if (withLeader)
                {
                    _leaderKind = forces.AddKind(l, plan.Leader!.Value.Type, plan.Leader.Value.Quality);
                    room = DungeonPlan.MaxTogether - 1;
                }
                foreach (var post in here)
                {
                    var foe = sorts[Draw(sorts.Count)];
                    var count = Math.Min(Math.Min(foe.CountFrom + Draw(foe.CountTo - foe.CountFrom + 1), DungeonPlan.MaxTogether), room);
                    room -= count;
                    Fill(post, count > 0 ? KindOf(l, foe, withLeader) : -1, count);
                }
                forces.Groups[l].RemoveAll(g => g.Counts.All(n => n <= 0));
            }
            posts.RemoveAll(p => p.Group.Counts.All(n => n <= 0));
            // the loader's own fix-ups, for the new foes as for any: colours, weapons shared, the leaders' bonuses, the groups' money
            forces.FixKinds(field.Levels.Count, _random.NextRaw());
            forces.FixGroups(field.Levels.Count);
            KeepFollowersFromTheLeader();

            int Draw(int n) => n < 2 ? 0 : _random.Scaled(n);

            void Fill(Post post, int kind, int count)
            {
                var g = post.Group;
                g.HasReinforcements = g.ReinforcementBatch = g.ReinforcementPool = 0;
                g.ReinforcementKind = -1;
                Array.Fill(g.Kinds, (sbyte)-1);
                Array.Clear(g.Counts);
                var at = 0;
                if (post == _leader)
                {
                    g.Kinds[0] = (sbyte)_leaderKind;
                    g.Counts[0] = 1;
                    at = 1;
                }
                if (kind >= 0)
                {
                    g.Kinds[at] = (sbyte)kind;
                    g.Counts[at] = (sbyte)count;
                }
            }
        }

        /// <summary>The number of a foe's kind on a floor. Men of the leader's very sort get a kind of their own, so he stays one alone of his.</summary>
        private int KindOf(int level, DungeonFoe foe, bool withLeader)
        {
            var (kinds, templates) = (field.Forces.Kinds[level], field.Forces.Templates[level]);
            var kind = field.Forces.AddKind(level, foe.Type, foe.Quality);
            if (!withLeader || kind != _leaderKind)
            {
                return kind;
            }
            for (var k = _leaderKind + 1; k < kinds.Count; k++)
            {
                if (templates[k] == templates[_leaderKind])
                {
                    return k;
                }
            }
            kinds.Add(kinds[_leaderKind].Clone());
            templates.Add(templates[_leaderKind]);
            return kinds.Count - 1;
        }

        /// <summary>Foes that run after the party by the stairs never come to the leader's floor, nor leave it: his place in the battle stays free.</summary>
        private void KeepFollowersFromTheLeader()
        {
            for (var l = 0; l < field.Levels.Count && _leader is not null; l++)
            {
                foreach (var kind in field.Forces.Kinds[l])
                {
                    kind.LevelMask = l == _leader.Level ? (ushort)(1 << l) : (ushort)(kind.LevelMask & ~(1 << _leader.Level));
                }
            }
        }

        /// <summary>
        /// The chests' contents: the builder's own when the author keeps them (never a relic), then the quest object in the deepest chest
        /// and the author's loot spread over all. What finds no chest is the leader's; false when it finds no place at all.
        /// </summary>
        /// <param name="chests">The chests within reach, the deepest last.</param>
        private bool Fill(List<(int Level, int Chest)> chests)
        {
            for (var l = 0; l < field.Levels.Count; l++)
            {
                for (var k = 0; k < field.Levels[l].GetByte(ChestCountAt); k++)
                {
                    Rewrite(l, k, plan.UsualLoot ? [.. Contents(l, k).Where(i => (i.Type & 0xFF) != RelicType)] : [], keepMoney: plan.UsualLoot);
                }
            }
            if (plan.Object is { } quest)
            {
                if (quest.OnLeader ? !GiveTheLeader(quest.Item, 1) : chests.Count == 0)
                {
                    return false;
                }
                if (!quest.OnLeader)
                {
                    LayIn(chests[^1], quest.Item, 1);
                    _objectChest = chests[^1].Chest;
                }
                _objectLevel = quest.OnLeader ? _leader!.Level : chests[^1].Level;
            }
            var turn = chests.Count > 1 ? _random.Scaled(chests.Count) : 0;
            foreach (var (item, count) in plan.Loot)
            {
                // the next chest round that has room beside the author's other things
                var free = Enumerable.Range(0, chests.Count).Select(k => (turn + k) % chests.Count)
                    .Where(k => _laid.GetValueOrDefault(chests[k]) < ItemsInAChest).Cast<int?>().FirstOrDefault();
                if (free is { } at)
                {
                    LayIn(chests[at], item, count);
                    turn = at + 1;
                }
                else if (!GiveTheLeader(item, count))
                {
                    return false;
                }
            }
            return true;
        }

        private bool GiveTheLeader(int item, int count)
        {
            if (Master is not { } master || master.Items.Count >= EnemyKind.MaxItems)
            {
                return false;
            }
            master.Items.Add(Stack(item, count));
            return true;
        }

        private ItemStack Stack(int item, int count)
        {
            var definition = context.Items[item];
            return new ItemStack(item, (byte)definition.Type, (byte)definition.Quality, count, (byte)definition.Weight);
        }

        /// <summary>Lays something of the author's first in a chest; the last of the builder's own things goes when there is no room.</summary>
        private void LayIn((int Level, int Chest) chest, int item, int count)
        {
            Rewrite(chest.Level, chest.Chest, [Stack(item, count), .. Contents(chest.Level, chest.Chest)], keepMoney: true);
            _laid[chest] = _laid.GetValueOrDefault(chest) + 1;
        }

        private List<ItemStack> Contents(int level, int chest)
        {
            var l = field.Levels[level];
            var at = ChestsAt + ChestSize * chest;
            return [.. Enumerable.Range(0, Math.Min((int)l.GetByte(at + ChestItemCountAt), ItemsInAChest)).Select(i =>
            {
                var r = at + ChestItemsAt + 6 * i;
                return new ItemStack((ushort)l.GetWord(r), l.GetByte(r + 2), l.GetByte(r + 3), l.GetByte(r + 4), l.GetByte(r + 5));
            })];
        }

        private void Rewrite(int level, int chest, IReadOnlyList<ItemStack> items, bool keepMoney)
        {
            var l = field.Levels[level];
            var at = ChestsAt + ChestSize * chest;
            var n = Math.Min(items.Count, ItemsInAChest);
            for (var i = 0; i < n; i++)
            {
                var r = at + ChestItemsAt + 6 * i;
                l.SetWord(r, items[i].Code);
                l.SetByte(r + 2, items[i].Type);
                l.SetByte(r + 3, items[i].Quality);
                l.SetByte(r + 4, items[i].Count);
                l.SetByte(r + 5, items[i].Weight);
            }
            l.SetByte(at + ChestItemCountAt, n);
            for (var w = 0x0E; w <= 0x12 && !keepMoney; w += 2)
            {
                l.SetWord(at + w, 0);
            }
        }

        /// <summary>
        /// Unlocks the doors on the way to the leader and to the author's chests, and those chests: a party without lock picks must be
        /// able to do what the story asks. Other locks stay. False when the way is shut all the same.
        /// </summary>
        private bool Unlock()
        {
            foreach (var (l, k) in _laid.Keys)
            {
                // the lock only: a trap can be sprung or disarmed by anybody
                field.Levels[l].SetByte(ChestsAt + ChestSize * k + ChestLockAt, 0);
            }
            while (true)
            {
                var open = new DungeonSurvey(field.Levels, field.StartLevel);
                if ((_leader is null || open.Reaches(_leader.Level, new MapPoint(_leader.Group.X, _leader.Group.Y)))
                    && _laid.Keys.All(c => open.Chests(c.Level).Any(o => o.Chest == c.Chest)))
                {
                    return true;
                }
                var locked = open.LockedDoors();
                if (locked.Count == 0)
                {
                    return false;
                }
                foreach (var (l, k) in locked)
                {
                    field.Levels[l].Door(k)[7] = 0;
                }
            }
        }
    }
}
