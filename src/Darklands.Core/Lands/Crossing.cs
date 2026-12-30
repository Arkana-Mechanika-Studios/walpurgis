namespace Darklands.Core.Lands;

/// <summary>A passage to another land, as the docks of one harbour offer it: from home to a mod's map, or back.</summary>
/// <param name="Line">Which of the docks' five passage lines it takes, 0 to 4.</param>
/// <param name="To">The other land.</param>
/// <param name="City">The number of the city there.</param>
/// <param name="CityName">That city's name as its land has it.</param>
// Not in the original: the 1.3 mods' second map.
public sealed record Crossing(int Line, LandFiles To, int City, string CityName)
{
    /// <summary>The line of a voyage no docks offer (a card's <c>sail</c>).</summary>
    public const int NoLine = -1;

    /// <summary>
    /// For a voyage from home that need not start in a harbour: the city at home where the party counts as having left, and where a saved
    /// game loaded without the mod has it. Null: the city it is in.
    /// </summary>
    public int? HomeHarbour { get; init; }
}
