namespace Darklands.Core.Items;

/// <summary>
/// How many items of a stack are a mod's new item whose mod is not played now: the stack holds the game's item they were saved as, and the
/// saved game's companion file remembers them, so they come back with the mod.
/// </summary>
/// <param name="Id">The new item's id, <c>&lt;mod&gt;:&lt;name&gt;</c>.</param>
/// <param name="Count">How many of the stack's items are that item; the others are the party's own.</param>
/// <remarks>
/// Not in the original: only a game once saved with a mod's new item holds one, and no rule of the game reads it. When some of a mixed
/// stack leave it, the mod's are counted as gone first, so an item of the party's own can never turn into the mod's.
/// </remarks>
public sealed record AbsentItems(string Id, int Count)
{
    /// <summary>What is left of <paramref name="items"/> when a stack goes from <paramref name="before"/> to <paramref name="now"/> items; null for none.</summary>
    public static AbsentItems? After(AbsentItems? items, int before, int now) =>
        items is null || now >= before ? items
        : items.Count - (before - now) is > 0 and var left ? items with { Count = left }
        : null;

    /// <summary>What a stack holds of them when <paramref name="added"/> joins it (one stack remembers one item: another's are the game's from then on).</summary>
    public static AbsentItems? Joined(AbsentItems? items, AbsentItems? added) =>
        items is null ? added
        : added is not null && added.Id == items.Id ? items with { Count = items.Count + added.Count }
        : items;
}
