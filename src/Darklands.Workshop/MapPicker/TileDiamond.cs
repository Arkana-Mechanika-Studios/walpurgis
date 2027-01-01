using Darklands.Simulation.Overland;

namespace Darklands.Workshop.MapPicker;

/// <summary>
/// The shape of a map's square close up. The ground of the game's tiles is a diamond, a square wide and two rows high, at the foot of the
/// tile's picture: what stands on the ground, woods and roofs, reaches up out of it. The diamonds lie in rows that reach into each other,
/// each row half a square to the side of the next, and cover the land without a gap: every point is in one and only one. Whatever is marked,
/// shaded or clicked on the tiles goes by this one rule.
/// </summary>
// Not in the original: the Workshop's maps.
internal static class TileDiamond
{
    /// <summary>Half the diamond's width and height, in the game's pixels.</summary>
    public const double HalfWidth = WorldMap.TileWidth / 2.0, HalfHeight = WorldMap.RowHeight;

    /// <summary>How far below the top of its row the middle of a square's diamond is, in the game's pixels.</summary>
    public const double Down = WorldMap.RowHeight + 0.5;

    /// <summary>
    /// How far below the top of the tile's picture the middle of its diamond is, in the game's pixels: the picture, twelve high, begins a row
    /// above its square. The ground is in its lower part; the room above is for what stands on it.
    /// </summary>
    public const double DownInPicture = WorldMap.RowHeight + Down;

    /// <summary>
    /// The square whose diamond a point of the land is in, in the game's pixels from the land's corner; it may lie off the land.
    /// </summary>
    public static (int Column, int Row) SquareAt(double x, double y)
    {
        // counted in half widths and half heights from the middle of square (0, 0), the middles of the diamonds are the whole points whose
        // two numbers are both even or both odd. Turned by an eighth, those are all the whole points, and the diamonds are the unit squares
        // round them
        var (across, down) = ((x - HalfWidth) / HalfWidth, (y - Down) / HalfHeight);
        var (right, left) = ((int)Math.Floor((down + across + 1) / 2), (int)Math.Floor((down - across + 1) / 2));
        var row = right + left;
        return ((right - left - (row & 1)) >> 1, row);
    }
}
