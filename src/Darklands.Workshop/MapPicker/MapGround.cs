using Darklands.Content;
using Darklands.Core.World;
using Darklands.Simulation.Overland;
using Darklands.Workshop.Maps;
using Location = Darklands.Core.World.Location;

namespace Darklands.Workshop.MapPicker;

/// <summary>
/// A land for the map picker: the game's own, with a mod's places on it, or a map of the mod. The picker, the words for a square and the
/// questions about it need no more than this, so they are the same for every land.
/// </summary>
/// <param name="Squares">Its squares, and where the party can walk.</param>
/// <param name="Places">Its places by their numbers in the land; those the land has none for are far off it.</param>
/// <param name="Shown">Those of them the map shows and names.</param>
// Not in the original: the Workshop's map picker.
internal sealed record MapGround(MapSquares Squares, IReadOnlyList<Location> Places, IReadOnlyList<Location> Shown)
{
    /// <summary>How near a click must be to a place to pick it, in squares.</summary>
    private const int Reach = 4;

    /// <summary>The game's own lands, with the places as <paramref name="game"/> has them.</summary>
    public static MapGround Of(GameData game)
    {
        var places = game.World.CreateLocations();
        return new(SpotWords.Squares(game), places, [.. places.Where(p => p.Index < Location.CityCount || p.ArrivalCard != Simulation.CardDispatcher.EndOfCards)]);
    }

    /// <summary>A map of the mod as it stands on the page of maps, saved or not; null while its land cannot be read.</summary>
    public static MapGround? Of(OwnMap map) => map.Ground is not { } ground ? null
        : new(new MapSquares(ground, map.Places, town => map.Spot(town) is { } spot ? spot.Exit ?? spot.At ?? default : default), map.Places,
            [.. map.Places.Where(p => p.X < ClosedPlace.X)]);

    /// <summary>A square in words: "Woods, about a day north-east of Isleham".</summary>
    public string Words(int column, int row, string? standing = null) => SpotWords.Of(Squares.Map, Places, column, row, standing);

    /// <summary>
    /// The place a click on a square means, of those whose numbers are in <paramref name="among"/>, or null: none is near enough.
    /// </summary>
    public Location? PlaceAt(int column, int row, IReadOnlyCollection<int> among) =>
        Shown.Where(p => among.Contains(p.Index) && MapSquares.Within(p.X, p.Y, column, row, Reach)).OrderBy(p => Math.Abs(p.X - column) * 4 + Math.Abs(p.Y - row)).FirstOrDefault();

    /// <summary>
    /// What is said of a square where a place is to be picked: which one it picks, or that none is there (<paramref name="none"/>).
    /// </summary>
    public SquareCheck PlaceCheck(int column, int row, IReadOnlyCollection<int> among, string none) => PlaceAt(column, row, among) is not { } near ? new(none, null)
        : !Squares.PlacesFrom(Squares.MainLand).Contains(near.Index) ? new(null, $"this picks {near.Name}, which the party cannot walk to")
        : (near.X, near.Y) == (column, row) ? SquareCheck.Good : new(null, $"this picks {near.Name}");
}
