using Darklands.Content;
using Darklands.Content.Maps;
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

    /// <summary>The player's game, whose tiles the land is drawn in close up; null: coloured squares at every zoom.</summary>
    public GameFiles? Files { get; init; }

    // the code of the map of the mod and its own tiles; none for the game's lands
    private string Map { get; init; } = "";

    private MapTileFiles? OwnTiles { get; init; }

    /// <summary>
    /// The file of a picture of the mod's own by its name (<see cref="OwnMapPicture.FileOf"/>), or null: none is asked for.
    /// </summary>
    public Func<string, string?>? PictureFile { get; init; }

    /// <summary>The land in tiles, with the pictures the mod gives its own places; null when the player's files cannot be read.</summary>
    public MapTiles? Tiles()
    {
        if (Files is null || MapTiles.Of(Squares.Map, Files) is not { } tiles)
        {
            return null;
        }
        tiles.UseTiles(Map, OwnTiles);
        foreach (var place in Shown)
        {
            if (place.ModPlace is { Picture: { } own } && PictureFile?.Invoke(own) is { } file)
            {
                tiles.Stand(place.X, place.Y, place.Icon, file);
            }
        }
        return tiles;
    }

    /// <summary>
    /// The game's own lands, with the places as <paramref name="game"/> has them; <paramref name="pictureFile"/> finds the pictures a mod
    /// gives its own places.
    /// </summary>
    public static MapGround Of(GameData game, Func<string, string?>? pictureFile = null)
    {
        var places = game.World.CreateLocations();
        return new(SpotWords.Squares(game), places, [.. places.Where(p => p.Index < Location.CityCount || p.ArrivalCard != Simulation.CardDispatcher.EndOfCards)])
        {
            Files = game.Files, PictureFile = pictureFile,
        };
    }

    /// <summary>A map of the mod as it stands on the page of maps, saved or not; null while its land cannot be read.</summary>
    public static MapGround? Of(OwnMap map, GameFiles files) => map.Ground is not { } ground ? null
        : new(new MapSquares(ground, map.Places, town => map.Spot(town) is { } spot ? spot.Exit ?? spot.At ?? default : default), map.Places,
            [.. map.Places.Where(p => p.X < ClosedPlace.X)])
        {
            Files = files, Map = map.Id, OwnTiles = map.Tiles,
        };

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
