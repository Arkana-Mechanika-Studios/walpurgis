using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Battles.Dungeons;

namespace Darklands.Simulation.Mods;

/// <summary>
/// A dungeon a data card sends the party into (docs/MODS.md "Dungeons"): one of the game's own builders and a size, the foes, a leader, what
/// the chests hold and a quest object to find. Unlike a <see cref="DataBattle"/> it is not fought inside the card: the card hands
/// over to the game's main loop, as the game's own castles and mines do, and is run again with the result.
/// </summary>
/// <remarks>
/// New code (a mod card, no original). Room is kept for dungeons drawn by hand, a later version's: they would be another <c>kind</c> with a
/// <c>map</c> (<see cref="DrawnKind"/>, <see cref="MapKey"/>), which this version refuses with a plain message.
/// </remarks>
public sealed record DataDungeon(DungeonKind Kind, DungeonSize Size, IReadOnlyList<BattleFoe> Foes)
{
    /// <summary>The words kept for dungeons drawn by hand (a later version).</summary>
    public const string DrawnKind = "drawn", MapKey = "map";

    /// <summary>The highest number of an example.</summary>
    public const int MaxExample = 9999;

    /// <summary>The example the author chose in the Workshop: the same rooms in every game. Null: each game has its own.</summary>
    public int? Example { get; init; }

    public DungeonGuard Guard { get; init; } = DungeonGuard.Some;

    /// <summary>The leader's type and quality; null for none.</summary>
    public (int Type, BattleAmount Quality)? Leader { get; init; }

    public LeaderPlace LeaderWaits { get; init; } = LeaderPlace.Deep;

    public bool UsualLoot { get; init; } = true;

    public IReadOnlyList<(int Item, int Count)> Loot { get; init; } = [];

    /// <summary>The quest object, in the deepest chest or on the leader; null for none.</summary>
    public (int Item, bool OnLeader)? Object { get; init; }

    public bool NewEachTime { get; init; }

    /// <summary>A short mark of the page's <c>dungeon</c> as written: a dungeon kept in a saved game is made anew when its author changed it.</summary>
    public string Definition { get; init; } = "";

    /// <summary>What to build, every amount worked out now.</summary>
    /// <param name="amount">An amount's value (a range of a count is kept: each post rolls its own).</param>
    public DungeonPlan Plan(int seed, int cardWithoutTheMod, Func<BattleAmount, int> amount) => new()
    {
        Kind = Kind, Size = Size, Seed = seed, Guard = Guard, UsualLoot = UsualLoot, Loot = Loot, Object = Object, CardWithoutTheMod = cardWithoutTheMod,
        Foes = [.. Foes.Select(f =>
        {
            var quality = Math.Clamp(amount(f.Quality), 1, DataBattle.MaxQuality);
            var (from, to) = f.Count.IsRange ? (f.Count.From, f.Count.To) : (amount(f.Count), 0);
            from = Math.Clamp(from, 1, DungeonPlan.MaxTogether);
            return new DungeonFoe(f.Type, quality, from, Math.Clamp(to, from, DungeonPlan.MaxTogether));
        })],
        Leader = Leader is { } l ? (l.Type, Math.Clamp(amount(l.Quality), 1, DataBattle.MaxQuality)) : null,
        LeaderWaits = LeaderWaits,
    };

    /// <summary>
    /// Orders the visit: from here the main loop makes the dungeon, fights it and runs the card again (<see cref="DungeonVisit.Result"/>).
    /// Returns what the card returns for it, the game's own code for "fight the battle ordered" (−2).
    /// </summary>
    public int Enter(CardContext c, string mod, (int Number, int Local) card, string page, int cardWithoutTheMod)
    {
        var plan = Plan(Example ?? c.Random(MaxExample + 1), cardWithoutTheMod, a => a.Value(c));
        ModStates.SetDungeon(c.State, new DungeonVisit
        {
            Mod = mod, Card = card.Number, LocalCard = card.Local, Page = page, PreviousCard = c.State.PreviousCard, Definition = Definition, NewEachTime = NewEachTime, Plan = plan,
            Object = Object?.Item, Carried = Object is { } o ? DungeonVisits.Carried(c.State, o.Item) : 0, HasLeader = Leader is not null,
            IsCastle = Kind == DungeonKind.Castle,
        });
        c.BattleMode = 0;
        c.BattlefieldType = plan.BattlefieldType;
        c.BattleSeed = plan.Seed;
        return -2;
    }
}
