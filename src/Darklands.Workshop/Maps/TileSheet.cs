using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Rendering;
using Darklands.Simulation.Overland;
using Darklands.Workshop.MapPicker;

namespace Darklands.Workshop.Maps;

/// <summary>
/// An empty sheet to draw tiles on: see-through, with thin lines for each tile's edge and for the ground of its square, which is where
/// the game's own tiles have it, and a dot at each corner where the land goes on. The lines are the program's own; nothing of the game's is
/// on it. A picture that still has them is not taken (<see cref="TileDrops.Guide"/>).
/// </summary>
// Not in the original: the Workshop's page of a map's tiles.
internal static class TileSheet
{
    /// <summary>How many times larger than the game's the sheet is.</summary>
    public const int Scale = 4;

    // the game's ground is seven of its pixels high, widest in the middle one: three more above and below that, each four pixels narrower
    private const int Middle = (int)(TileDiamond.DownInPicture * Scale), MostUp = 7 * Scale / 2;

    /// <summary>
    /// The first and the last row of the ground in a column of a tile, in the sheet's pixels: the straight lines along the corners of the
    /// game's own pixels. Everything the game's ground covers is between them, so that no gap is left between two squares whose tiles fill
    /// it; what is a little too much is covered by the square in front.
    /// </summary>
    internal static (int First, int Last) Ground(int x)
    {
        var half = Math.Min(MostUp, Scale / 2 + Math.Min(x, WorldMap.TileWidth * Scale - 1 - x) / 2);
        return (Middle - half, Middle + half - 1);
    }

    /// <summary>The first sheet (0) or the second (1).</summary>
    public static RgbaImage Of(int sheet)
    {
        const int tileWidth = WorldMap.TileWidth * Scale, tileHeight = 12 * Scale, width = 16 * tileWidth, height = 16 * tileHeight;
        var pixels = new uint[width * height];
        void Dot(int x, int y) => pixels[y * width + x] = TileDrops.Guide;
        foreach (var kind in TileKind.All.Where(k => k.Code / MapTileFiles.Sheet == sheet))
        {
            foreach (var mask in kind.Masks)
            {
                var (left, top) = (mask * tileWidth, kind.Code % MapTileFiles.Sheet * tileHeight);
                for (var x = 0; x < tileWidth; x++)
                {
                    Dot(left + x, top);
                    Dot(left + x, top + tileHeight - 1);
                }
                for (var y = 0; y < tileHeight; y++)
                {
                    Dot(left, top + y);
                    Dot(left + tileWidth - 1, top + y);
                }
                // the ground of the square: a diamond as wide as the tile and two rows high, its tips cut off
                for (var x = 0; x < tileWidth; x++)
                {
                    var (first, last) = Ground(x);
                    Dot(left + x, top + first);
                    Dot(left + x, top + last);
                }
                // a thick dot on each side of it where the same land goes on; an icon has no such sides
                for (var side = 0; side < 4 && kind.Code != TileKind.Places; side++)
                {
                    if ((mask & 1 << side) == 0)
                    {
                        continue;
                    }
                    var x = side % 2 == 0 ? tileWidth / 4 : tileWidth * 3 / 4;
                    var y = side < 2 ? Ground(x).First : Ground(x).Last;
                    for (var i = 0; i < 25; i++)
                    {
                        Dot(left + x - 2 + i % 5, top + y - 2 + i / 5);
                    }
                }
            }
        }
        return new RgbaImage(width, height, pixels);
    }
}
