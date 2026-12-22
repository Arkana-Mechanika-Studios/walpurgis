using Darklands.Core.Battles.Generation;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Characters;
using Darklands.Core.Rules;

namespace Darklands.Core.Battles.Dungeons;

/// <summary>
/// A party's visit to a mod's dungeon: which page of which card sent it there, and what the card wants to know afterwards. The card orders
/// it and hands over to the main loop, which fights it and runs the card again with <see cref="Result"/> set.
/// </summary>
/// <remarks>New code (no original). Kept beside the game (<see cref="ModStates.Dungeon"/>), in the companion file while the game is saved inside.</remarks>
public sealed class DungeonVisit
{
    /// <summary>The mod the dungeon is of, and the card and page that order it.</summary>
    public required string Mod { get; init; }

    public required int Card { get; init; }

    /// <summary>The card's number in its mod.json, by which a saved game knows it (<see cref="Card"/> is the one of this run); null: the same.</summary>
    public int? LocalCard { get; init; }

    public required string Page { get; init; }

    /// <summary>The card before the ordering card: the loop would name the ordering card itself, and a page that leads "back" would go round.</summary>
    public int PreviousCard { get; init; }

    /// <summary>A short mark of what the author asked for: a dungeon kept from another version of the page is made anew.</summary>
    public string Definition { get; init; } = "";

    /// <summary>Whether the dungeon is made anew at each visit.</summary>
    public bool NewEachTime { get; init; }

    /// <summary>What to build; null in a visit taken up from a saved game, whose battle file holds the dungeon.</summary>
    public DungeonPlan? Plan { get; init; }

    /// <summary>The quest object's item, or null; and how many the party carried when it entered.</summary>
    public int? Object { get; init; }

    public int Carried { get; init; }

    /// <summary>Whether it is a castle (<see cref="DungeonSaving"/> asks), else a mine.</summary>
    public bool IsCastle { get; init; }

    /// <summary>Whether the dungeon has a leader to beat.</summary>
    public bool HasLeader { get; init; }

    /// <summary>Whether the leader's fall ends the visit (<see cref="MadeDungeon.LeaderEndsTheVisit"/>).</summary>
    public bool LeaderEndsTheVisit { get; set; }

    /// <summary>The game's own record of the floors met at this place (GameState.Battlefield), put back afterwards: a mod's dungeon does not count among them.</summary>
    public int ClearedLevels { get; set; }

    /// <summary>How the visit ended, as a battle's result: 0 won, 2 left, 3 beaten, 4 surrendered; null while it lasts.</summary>
    public int? Result { get; set; }

    /// <summary>No dungeon safe to enter could be made: nobody went in, and <see cref="Result"/> says the party turned back.</summary>
    public bool Shut { get; set; }

    /// <summary>The name the mod's state keeps the dungeon under: the card and the page.</summary>
    public string Key => $"{LocalCard ?? Card}/{Page}";
}

/// <summary>A mod's dungeon as the party left it.</summary>
/// <param name="Field">The battlefield: floors, foes still there, chests, doors opened, what lies on the ground.</param>
/// <param name="Definition"><see cref="DungeonVisit.Definition"/> when it was made.</param>
/// <param name="Found">Whether the party has found the quest object.</param>
/// <param name="LeaderEndsTheVisit"><see cref="MadeDungeon.LeaderEndsTheVisit"/>.</param>
public sealed record DungeonMemory(BattleFile Field, string Definition, bool Found, bool LeaderEndsTheVisit);

/// <summary>Opens a mod's dungeon for a visit, and closes it with the result the card asked for.</summary>
/// <remarks>New code (no original); nothing here runs without a mod's dungeon.</remarks>
public static class DungeonVisits
{
    /// <summary>An item's number in a stack: the low 12 bits (the ones above are the game's marks).</summary>
    private const int CodeBits = 0x0FFF;

    /// <summary>
    /// The battlefield of a visit: the dungeon as the party left it, or a new one. Null when none could be made that is safe to enter: the
    /// card then goes on as if the party had turned back.
    /// </summary>
    /// <param name="files">What the builders read (<see cref="DungeonMaker.Make"/>).</param>
    /// <param name="forces">Fresh enemy lists to read a kept dungeon's into.</param>
    public static GeneratedBattlefield? Open(GameState state, DungeonVisit visit, BattlefieldContext files, BattlefieldForces forces)
    {
        visit.ClearedLevels = state.Battlefield.ClearedLevels;
        var dungeons = ModStates.Of(state, visit.Mod).Dungeons;
        if (!visit.NewEachTime && dungeons.GetValueOrDefault(visit.Key) is { } kept && kept.Definition == visit.Definition
            && (visit.Object is not { } item || kept.Found || Holds(kept.Field, item)))
        {
            visit.LeaderEndsTheVisit = kept.LeaderEndsTheVisit;
            return TacticalBattle.FromBattleFile(kept.Field.Clone(), forces);
        }
        if (visit.Plan is not { } plan || DungeonMaker.Make(plan, files) is not { } made)
        {
            return null;
        }
        visit.LeaderEndsTheVisit = made.LeaderEndsTheVisit;
        return made.Field;
    }

    /// <summary>
    /// Ends a visit after its battle: keeps the dungeon as the party left it and works out the result. It is won when the leader is beaten
    /// and the object found, by whichever the dungeon has (over several visits too); in a dungeon with neither, when no foe is left. A party
    /// that walks out before that has fled.
    /// </summary>
    /// <param name="battle">The battle's result (battle-outcome).</param>
    public static void Close(GameState state, DungeonVisit visit, int battle)
    {
        state.Battlefield.ClearedLevels = visit.ClearedLevels;
        var field = (state.BattleFile ?? new BattleFile()).Clone();
        var dungeons = ModStates.Of(state, visit.Mod).Dungeons;
        var leaderFell = !visit.HasLeader || MasterFell(field);
        var found = !visit.NewEachTime && dungeons.GetValueOrDefault(visit.Key) is { Found: true };
        if (visit.Object is { } item && !found)
        {
            found = Carried(state, item) > visit.Carried || visit.HasLeader && leaderFell && TakeFromTheFallen(state, field, item);
        }
        if (!visit.NewEachTime)
        {
            dungeons[visit.Key] = new DungeonMemory(field, visit.Definition, found, visit.LeaderEndsTheVisit);
        }
        var won = visit.HasLeader || visit.Object is not null ? leaderFell && (visit.Object is null || found) : !AnyFoeLeft(field);
        visit.Result = battle switch
        {
            3 or 4 => battle,
            _ => won ? 0 : 2,
        };
    }

    /// <summary>How many of an item the members carry; what a dead member had is lost with him.</summary>
    public static int Carried(GameState state, int item) =>
        state.Party.Slots.Where(m => m.OccupiesSlot && m.Status != CharacterStatus.Dead).SelectMany(m => m.Pack).Where(s => (s.Code & CodeBits) == item).Sum(s => s.Count);

    private static IEnumerable<(List<EnemyKind> Kinds, List<EnemyGroup> Groups)> Floors(BattleFile field) =>
        field.Levels.Select(l => (LevelEnemyFile.Read(l.Enemies),
            Enumerable.Range(0, l.Activations[0]).Select(k => EnemyGroup.FromRecord(l.Activations.AsSpan(1 + 30 * k, 30))).ToList()));

    private static bool MasterFell(BattleFile field)
    {
        var floors = Floors(field).ToList();
        return TacticalBattle.MasterHasFallen([.. floors.Select(f => f.Kinds)], [.. floors.Select(f => f.Groups)]);
    }

    private static bool AnyFoeLeft(BattleFile field) => Floors(field).Any(f => f.Groups.Any(g => g.Counts.Any(n => n > 0)));

    /// <summary>Whether an item still waits in the dungeon: in a chest, on the ground, or with a foe who still stands.</summary>
    private static bool Holds(BattleFile field, int item)
    {
        var loot = new LootStore();
        loot.FromFile(field.Loot ?? []);
        return loot.Records.Any(r => (r.Code & CodeBits) == item)
            || Floors(field).Any(f => f.Kinds.Where((k, n) => k.Items.Any(i => (i.Code & CodeBits) == item) && f.Groups.Any(g => Enumerable.Range(0, 3).Any(j => g.Kinds[j] == n && g.Counts[j] > 0))).Any());
    }

    /// <summary>
    /// The quest object left lying after the leader's fall goes with the party: the visit may have ended before anybody could pick it up.
    /// False when it does not lie there, or nobody has room for it (it stays, and can be fetched).
    /// </summary>
    private static bool TakeFromTheFallen(GameState state, BattleFile field, int item)
    {
        var loot = new LootStore();
        loot.FromFile(field.Loot ?? []);
        // on the ground only: the object of a chest is the party's to find
        var piles = field.Variables;
        for (var k = 0; k < piles[BattleVariables.PileCount] && k < BattleVariables.MaxPiles; k++)
        {
            var at = BattleVariables.Piles + BattleVariables.PileSize * k;
            var first = BitConverter.ToInt16(piles, at) / LootStore.RecordSize;
            for (var n = 0; BitConverter.ToInt16(piles, at) >= 0 && n < piles[at + 2] && first + n < loot.Records.Count; n++)
            {
                var stack = loot.Records[first + n];
                if ((stack.Code & CodeBits) != item || stack.Count == 0)
                {
                    continue;
                }
                var taker = Enumerable.Range(0, state.Party.Slots.Count).Where(m => state.Party.Slots[m].OccupiesSlot && Inventory.HasRoom(state, m, stack))
                    .Cast<int?>().FirstOrDefault();
                if (taker is not { } member)
                {
                    return false;
                }
                Inventory.AddStack(state, member, stack);
                // the pile is one record shorter: the object changes places with its last one, which no pile then counts, so the other
                // piles and the chests keep their places in the file
                var last = first + piles[at + 2] - 1;
                loot.Records[first + n] = loot.Records[last];
                loot.Records[last] = stack with { Count = 0 };
                field.Loot = loot.ToFile();
                if (--piles[at + 2] == 0)
                {
                    BitConverter.TryWriteBytes(piles.AsSpan(at, 2), (short)-1);
                }
                return true;
            }
        }
        return false;
    }
}
