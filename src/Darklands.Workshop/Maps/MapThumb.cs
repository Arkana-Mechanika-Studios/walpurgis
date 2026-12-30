using Avalonia.Media.Imaging;
using Darklands.Core.World;
using Darklands.Simulation.Overland;
using Darklands.Workshop.Cards;
using Darklands.Workshop.CardsPage;
using Darklands.Workshop.MapPicker;

namespace Darklands.Workshop.Maps;

/// <summary>A small picture of a map's whole land in the colours of the map view, with a dot for each town.</summary>
// Not in the original: the Workshop's page of maps.
internal static class MapThumb
{
    private const int Longest = 300;
    private const uint Dot = 0xFFC83A30, Edge = 0xFFFFFFFF;

    /// <summary>The picture of <paramref name="map"/>, whose land could be read.</summary>
    public static Bitmap Of(OwnMap map)
    {
        var (columns, rows) = (map.Land!.Columns, map.Land.Rows);
        // a square is four times as wide as it is high
        var (wide, high) = ((double)columns * WorldMap.TileWidth, (double)rows * WorldMap.RowHeight);
        var scale = Longest / Math.Max(wide, high);
        var (width, height) = (Math.Max(1, (int)(wide * scale)), Math.Max(1, (int)(high * scale)));
        var pixels = new uint[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                pixels[y * width + x] = WorldMapView.Colour(map.Land[Math.Min(columns - 1, x * columns / width), Math.Min(rows - 1, y * rows / height)]);
            }
        }
        foreach (var town in map.Spots.Where(s => s.IsTown && s.At is var (column, row) && map.Land.Has(column, row)))
        {
            var (cx, cy) = (town.At!.Value.Column * width / columns, town.At.Value.Row * height / rows);
            for (var y = Math.Max(0, cy - 2); y <= Math.Min(height - 1, cy + 2); y++)
            {
                for (var x = Math.Max(0, cx - 2); x <= Math.Min(width - 1, cx + 2); x++)
                {
                    pixels[y * width + x] = Math.Abs(x - cx) == 2 || Math.Abs(y - cy) == 2 ? Edge : Dot;
                }
            }
        }
        return CardsUi.Bitmap(new ArgbImage(width, height, pixels));
    }
}
