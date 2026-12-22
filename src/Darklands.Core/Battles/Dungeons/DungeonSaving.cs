namespace Darklands.Core.Battles.Dungeons;

/// <summary>Where the game can be saved inside a mod's dungeon. The one setting is <see cref="InsideCastles"/>.</summary>
/// <remarks>
/// New code (no original). The game's own battles never ask it: there a battlefield that persists offers the save outside a fight unless
/// its floor is a castle's (TacticalBattle.OfferSave). During a fight nobody saves, in a mod's dungeon either.
/// </remarks>
public static class DungeonSaving
{
    /// <summary>
    /// Whether the game can be saved inside a mod's castle, outside a fight, as it can in a mine. The user's decision (DUNGEON-2,
    /// 2026-12-22): yes, in every mod dungeon; the game's own castles keep the original's rule.
    /// </summary>
    public const bool InsideCastles = true;

    /// <summary>Whether a mod's dungeon offers the save outside a fight; <paramref name="castle"/>: its floor is a castle's.</summary>
    public static bool Offered(bool castle) => InsideCastles || !castle;
}
