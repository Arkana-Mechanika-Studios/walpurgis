using Darklands.Core.Battles;

namespace Darklands.Core.Items;

/// <summary>
/// What the rules know of a mod's new item beyond its record in the item list (release 1.3; KINDS-Q2, SHOPS-1): its id, and the numbers
/// it fights with when it has its own. Null on every game item, so the game's items take exactly the paths they always took.
/// </summary>
/// <param name="Id">The item's id, <c>&lt;mod&gt;:&lt;name&gt;</c>: the shops' fixed chance hashes it (so load order does not matter).</param>
/// <remarks>Not in the original: the 1.3 mods' new items.</remarks>
public sealed record NewItemRules(string Id)
{
    /// <summary>A new weapon's own numbers, or null: it fights with the tables of its type (an older mod's item named after a game item).</summary>
    public WeaponNumbers? Weapon { get; init; }

    /// <summary>A new armour's own protection (the armour table's value), or null: the table's of its type.</summary>
    public sbyte? Protection { get; init; }

    /// <summary>The weapon type whose battle animation a new weapon borrows (KINDS-W5), or null: its own type's.</summary>
    public int? AnimationType { get; init; }

    /// <summary>Where shops sell it (SHOPS-1), or null: no shop sells it (as in 1.3.0-rc1).</summary>
    public ShopOffer? Shops { get; init; }
}

/// <summary>
/// Where shops sell a mod's new item (SHOPS-1, SHOPS-2): <paramref name="Always"/> in stock at every visit, or by the game's chance;
/// at the shops of kinds <paramref name="At"/> (<see cref="Rules.ShopKinds"/>) that deal in it; in a city, only in
/// <paramref name="Cities"/> (empty: every city). Compared by its lists' contents.
/// </summary>
/// <remarks>Not in the original: the 1.3 mods' new items.</remarks>
public sealed record ShopOffer(bool Always, IReadOnlyList<string> At, IReadOnlyList<int> Cities)
{
    public bool Equals(ShopOffer? other) =>
        other is not null && Always == other.Always && At.SequenceEqual(other.At) && Cities.SequenceEqual(other.Cities);

    public override int GetHashCode() => HashCode.Combine(Always, string.Join(",", At), string.Join(",", Cities));
}
