using Darklands.Core.Characters;

namespace Darklands.Core.Battles.Tactics;

/// <summary>What is different in a battle fought in a mod's dungeon (docs/MODS.md "Dungeons").</summary>
/// <param name="LeaderEndsTheVisit">Whether the leader's fall ends the battle, as a castle's lord's does; false while something of the author's still lies in a chest.</param>
/// <param name="CanBeSaved">Whether the game can be saved on it outside a fight (<see cref="Dungeons.DungeonSaving"/>).</param>
public sealed record ModDungeonRules(bool LeaderEndsTheVisit, bool CanBeSaved);

/// <summary>The few things a mod's dungeon does in battle that the game's own battlefields do not. None of it runs without one.</summary>
/// <remarks>
/// New code (no original). The original forgets the foes standing on the field when a battle is saved or left: only the groups not met yet
/// are kept. A mod's dungeon is taken up again as the party left it, so its foes still standing are kept as groups where they stood: a
/// leader who was met and not beaten is there the next time.
/// </remarks>
public sealed partial class TacticalBattle
{
    /// <summary>The mod's dungeon this battle is fought in; null in every battle of the game's own.</summary>
    public ModDungeonRules? ModDungeon { get; init; }

    /// <summary>The floor each enemy record was placed on, and its kind there.</summary>
    private readonly (int Level, int Kind)[] _placedAs = new (int, int)[Combatant.Count];

    /// <summary>Whether the game can be saved here outside a fight: not on a keep's floor, but for a mod's dungeon that says so.</summary>
    private bool CanBeSaved => ModDungeon?.CanBeSaved ?? !IsKeep;

    /// <summary>
    /// The groups the able enemies make as they stand: one for each kind on a floor, where the first of them is (the leader is a kind of
    /// his own). Those that followed the party off their own floor are not among them: their floor's lists do not know them there.
    /// </summary>
    /// <param name="leftBehindOnly">Only those on the floors the party has left.</param>
    private List<(int Level, EnemyGroup Group)> StandingFoes(bool leftBehindOnly = false)
    {
        var standing = new List<(int Level, EnemyGroup Group)>();
        for (var i = Combatant.PartySlots; i < Combatant.Count; i++)
        {
            var c = Battle[i];
            var (level, kind) = _placedAs[i];
            if (!c.IsAble || c.Level != level || leftBehindOnly && level == Battle.PartyLevel)
            {
                continue;
            }
            var group = standing.FirstOrDefault(s => s.Level == level && s.Group.Kinds[0] == kind).Group;
            if (group is null)
            {
                group = new EnemyGroup { X = (short)c.Position.X, Y = (short)c.Position.Y, Spread = 0x10 };
                group.Kinds[0] = (sbyte)kind;
                standing.Add((level, group));
            }
            group.Counts[0]++;
        }
        return standing;
    }

    /// <summary>
    /// Whether a mod dungeon's leader found no place when his group came out (somebody stood in the way, or the field was full). The original
    /// drops whoever finds none; a leader dropped could never be beaten, so his group stays, with him alone, and is tried again.
    /// </summary>
    private bool LeaderStillWaits(EnemyGroup group)
    {
        if (ModDungeon is null)
        {
            return false;
        }
        var kinds = Field.Forces.Kinds[Levels.ShownIndex];
        var slot = Enumerable.Range(0, 3).FirstOrDefault(j => group.Kinds[j] >= 0 && group.Kinds[j] < kinds.Count && group.Counts[j] > 0
            && kinds[group.Kinds[j]].EndsBattleWhenKilled != 0, -1);
        if (slot < 0 || Enumerable.Range(Combatant.PartySlots, Combatant.Count - Combatant.PartySlots).Any(i =>
            Battle[i].Status != CharacterStatus.Empty && _placedAs[i] == (Levels.ShownIndex, group.Kinds[slot])))
        {
            return false;
        }
        for (var j = 0; j < 3; j++)
        {
            if (j != slot)
            {
                group.Counts[j] = 0;
            }
        }
        return true;
    }

    /// <summary>
    /// The party has left a floor of a mod's dungeon: its foes go back to waiting there, all of them and each as what he is. (The original
    /// drops the wounded and makes one group of two kinds, which could make a leader one of his men.)
    /// </summary>
    private void FoesStayBehind()
    {
        foreach (var (level, group) in StandingFoes(leftBehindOnly: true))
        {
            AddGroup(Levels.Activations[level], group);
        }
        Levels.Changed = true;
        WavesEnabled = false;
        var stay = false;
        for (var i = Combatant.PartySlots; i < Combatant.Count; i++)
        {
            if (Battle[i].Level != Battle.PartyLevel)
            {
                Battle[i].Status = CharacterStatus.Empty;
            }
            stay |= Battle[i].IsAble;
        }
        if (!stay)
        {
            FreeEnemySlots();
        }
    }

    /// <summary>
    /// Adds a group to a floor's, which has room for <see cref="BattlefieldForces.MaxGroups"/>: a group nobody is left of gives up its place,
    /// and on a full floor the new one joins a group with a place free for another kind.
    /// </summary>
    private static void AddGroup(List<EnemyGroup> groups, EnemyGroup added)
    {
        groups.RemoveAll(g => g.Counts.All(n => n <= 0) && g.ReinforcementPool <= 0);
        if (groups.Count >= BattlefieldForces.MaxGroups)
        {
            foreach (var group in groups)
            {
                var free = Array.FindIndex(group.Counts, n => n <= 0);
                if (free >= 0)
                {
                    (group.Kinds[free], group.Counts[free]) = (added.Kinds[0], added.Counts[0]);
                    return;
                }
            }
        }
        groups.Add(added);
    }

    /// <summary>The battle file of a mod's dungeon also keeps the foes on the field, among the groups of their floors.</summary>
    private void KeepStandingFoes(BattleFile file)
    {
        foreach (var floor in StandingFoes().GroupBy(s => s.Level))
        {
            var atv = file.Levels[floor.Key].Activations;
            var groups = Enumerable.Range(0, atv[0]).Select(k => EnemyGroup.FromRecord(atv.AsSpan(1 + 30 * k, 30))).ToList();
            foreach (var (_, group) in floor)
            {
                AddGroup(groups, group);
            }
            file.Levels[floor.Key] = file.Levels[floor.Key] with { Activations = [(byte)groups.Count, .. groups.SelectMany(g => g.ToRecord())] };
        }
    }
}
