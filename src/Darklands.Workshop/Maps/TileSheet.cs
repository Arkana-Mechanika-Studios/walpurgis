using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Rendering;
using Darklands.Simulation.Overland;

namespace Darklands.Workshop.Maps;

/// <summary>
/// An empty sheet to draw tiles on: see-through, with thin lines for each tile's edge and for the square in its middle, and a dot at each
/// corner where the land goes on. The lines are the program's own; nothing of the game's is on it. A picture that still has them is not
/// taken (<see cref="TileDrops.Guide"/>).
/// </summary>
// Not in the original: the Workshop's page of a map's tiles.
internal static class TileSheet
{
    /// <summary>How many times larger than the game's the sheet is.</summary>
    public const int Scale = 4;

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
                // the square of the land: a diamond as wide as the tile and two rows high, in its middle
                for (var x = 0; x < tileWidth / 2; x++)
                {
                    var up = tileHeight / 2 - 1 - x / 2;
                    foreach (var (across, down) in new[] { (x, up), (tileWidth - 1 - x, up), (x, tileHeight - 1 - up), (tileWidth - 1 - x, tileHeight - 1 - up) })
                    {
                        Dot(left + across, top + down);
                    }
                }
                // a thick dot on each side of it where the same land goes on; an icon has no such sides
                for (var side = 0; side < 4 && kind.Code != TileKind.Places; side++)
                {
                    if ((mask & 1 << side) == 0)
                    {
                        continue;
                    }
                    var (x, y) = (side % 2 == 0 ? tileWidth / 4 : tileWidth * 3 / 4, side < 2 ? tileHeight / 2 - tileWidth / 8 : tileHeight / 2 + tileWidth / 8);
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
