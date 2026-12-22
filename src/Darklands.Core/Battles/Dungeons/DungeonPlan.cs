namespace Darklands.Core.Battles.Dungeons;

/// <summary>Which of the game's builders makes a mod's dungeon (docs/MODS.md "Dungeons").</summary>
public enum DungeonKind
{
    /// <summary>A robber knight's castle: two to five floors, entered at the gate.</summary>
    Castle,

    /// <summary>A mine: one gallery, or many joined by ladders, entered at its mouth.</summary>
    Mine,
}

/// <summary>How big a dungeon is, among the sizes its builder makes.</summary>
public enum DungeonSize
{
    Small,
    Medium,
    Large,
}

/// <summary>How many of the places where the builder posts foes are kept.</summary>
public enum DungeonGuard
{
    /// <summary>One in three.</summary>
    Few,

    /// <summary>Two in three.</summary>
    Some,

    /// <summary>All of them.</summary>
    Many,
}

/// <summary>Where the leader of a dungeon waits, among the places where the builder posts foes.</summary>
public enum LeaderPlace
{
    /// <summary>The farthest walk from the way in, on another floor than the way in when anybody is posted there.</summary>
    Deep,

    /// <summary>Any of them, by draw.</summary>
    Anywhere,
}

/// <summary>One sort of foe of a dungeon: its type and quality, and how many stand together (from … to).</summary>
public sealed record DungeonFoe(int Type, int Quality, int CountFrom, int CountTo);

/// <summary>
/// What a mod's card asks of a dungeon, every amount worked out: the builder and the size, who is in it, what is in its chests, and the
/// seed the building starts from. The same plan always gives the same dungeon.
/// </summary>
/// <remarks>New code (no original): the game's own castles and mines are ordered by their battlefield type and never pass here.</remarks>
public sealed record DungeonPlan
{
    public required DungeonKind Kind { get; init; }

    public DungeonSize Size { get; init; }

    /// <summary>The number of the example: the same number builds the same rooms.</summary>
    public required int Seed { get; init; }

    /// <summary>The foes, 1 to <see cref="MaxFoeSorts"/> sorts.</summary>
    public required IReadOnlyList<DungeonFoe> Foes { get; init; }

    public DungeonGuard Guard { get; init; } = DungeonGuard.Some;

    /// <summary>The leader: one foe above the others; null for none.</summary>
    public (int Type, int Quality)? Leader { get; init; }

    public LeaderPlace LeaderWaits { get; init; } = LeaderPlace.Deep;

    /// <summary>Whether the chests keep what the builder puts in them (relics are always taken out).</summary>
    public bool UsualLoot { get; init; } = true;

    /// <summary>The author's own loot, laid in the chests (or left by the leader when they are full).</summary>
    public IReadOnlyList<(int Item, int Count)> Loot { get; init; } = [];

    /// <summary>The quest object: one of the item, in the deepest chest or carried by the leader; null for none.</summary>
    public (int Item, bool OnLeader)? Object { get; init; }

    /// <summary>
    /// The game's card a saved game leads to when the party walks out without the mod: every way out of every level holds it, so the
    /// battle file never names a mod's card.
    /// </summary>
    public int CardWithoutTheMod { get; init; } = 12;

    public const int MaxFoeSorts = 6;

    /// <summary>The most foes standing together, and on the leader's floor in all: the battle's eight places for enemies.</summary>
    public const int MaxTogether = 8;

    public const int MaxLoot = 12;

    /// <summary>
    /// The game's battlefield type that builds it. Castles: 0x7D, the attack through the gate, whose way out is where the party starts.
    /// Mines: 0x69, one gallery; 0x0B, seven levels; 0x0D, eight.
    /// </summary>
    public int BattlefieldType => (Kind, Size) switch
    {
        (DungeonKind.Castle, _) => 0x7D,
        (DungeonKind.Mine, DungeonSize.Small) => 0x69,
        (DungeonKind.Mine, DungeonSize.Medium) => 0x0B,
        _ => 0x0D,
    };

    /// <summary>Whether a built dungeon of so many levels has the size asked for: the castle builder draws its own number of floors.</summary>
    public bool FitsSize(int levels) => Kind != DungeonKind.Castle || Size switch
    {
        DungeonSize.Small => levels <= 3,
        DungeonSize.Medium => levels == 4,
        _ => levels >= 5,
    };

    /// <summary>Whether this dungeon can have chests: the one-gallery mine has none, so its loot and its quest object need a leader.</summary>
    public static bool HasChests(DungeonKind kind, DungeonSize size) => (kind, size) is not (DungeonKind.Mine, DungeonSize.Small);
}
