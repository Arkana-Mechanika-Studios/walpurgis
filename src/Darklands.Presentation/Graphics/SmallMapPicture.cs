using Darklands.Content.Formats.Graphics;
using Darklands.Core.World;

namespace Darklands.Presentation.Graphics;

/// <summary>
/// The land of a mod's map as the party information screen (F6) shows it, in the place the game's picture has its own land: drawn from the
/// map's squares, in colours the screen's picture has, or the author's own picture (<c>smallMap</c> in world.json), made as small as the screen
/// needs it. Only the land: the towns' dots and the party's marker go over it (<see cref="PartyInfoScreen"/>).
/// </summary>
/// <remarks>Nothing of the game's small map is used: its colours are the screen's, its lines are the mod's land.</remarks>
// Not in the original: the 1.3 mods' second map.
public static class SmallMapPicture
{
    /// <summary>What a dot of the drawn land stands for.</summary>
    public enum Land
    {
        Open,
        Sea,
        River,
        Woods,
        Hills,
    }

    // the colours the land is drawn in, as red, green and blue; the nearest ones the screen's picture has are taken
    private static readonly uint[] OpenShades = [0xDBC796, 0xE3D39E, 0xDFCB9A, 0xEBD7A2];
    private static readonly uint[] SeaShades = [0x000086, 0x00009E];
    private static readonly uint[] WoodShades = [0x7D7541, 0x958555, 0x6D6939];
    private static readonly uint[] HillShades = [0xAEA075, 0x8E7D5D, 0xC3AE82, 0x796949];
    private const uint CoastShade = 0x0004CF, RiverShade = 0x4141FF, MarginShade = 0xC3AE82, RimShade = 0x65593F;

    /// <summary>What a square of the map counts as here.</summary>
    public static Land Of(int terrain) => terrain switch
    {
        Terrain.Ocean => Land.Sea,
        Terrain.MajorRiver => Land.River,
        >= 12 and <= 17 => Land.Woods,
        >= 18 and <= 23 => Land.Hills,
        _ => Land.Open,
    };

    /// <summary>
    /// The land dot by dot, row by row: what most of the squares under the dot are. A great river shows wherever it runs over dry land, for it
    /// is one or two squares wide and would be lost.
    /// </summary>
    /// <param name="area">Where the land lies on the screen.</param>
    /// <param name="terrain">The terrain code of a square (column, row).</param>
    public static Land[] Dots(SmallMapArea area, Func<int, int, int> terrain)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        var dots = new Land[area.Width * area.Height];
        Span<int> found = stackalloc int[5];
        for (var i = 0; i < dots.Length; i++)
        {
            var (column, row, columnEnd, rowEnd) = area.SquaresUnder(i % area.Width, i / area.Width);
            found.Clear();
            for (var r = row; r < rowEnd; r++)
            {
                for (var c = column; c < columnEnd; c++)
                {
                    found[(int)Of(terrain(c, r))]++;
                }
            }
            var squares = (columnEnd - column) * (rowEnd - row);
            var most = found[(int)Land.Sea] * 2 > squares ? Land.Sea : found[(int)Land.River] > 0 ? Land.River : Land.Open;
            if (most == Land.Open)
            {
                foreach (var kind in new[] { Land.Woods, Land.Hills, Land.Sea })
                {
                    if (found[(int)kind] > found[(int)most])
                    {
                        most = kind;
                    }
                }
            }
            dots[i] = most;
        }
        return dots;
    }

    /// <summary>The colours a picture is drawn with: the only ones the land may use, for they stay as they are while the screen is open.</summary>
    public static IReadOnlyList<byte> ColoursOf(IndexedImage picture)
    {
        ArgumentNullException.ThrowIfNull(picture);
        return [.. picture.Pixels.ToArray().Distinct().Where(c => c != 0).Order()];
    }

    /// <summary>
    /// The whole inside of the frame: parchment, and in its middle the land with a thin line round it.
    /// </summary>
    /// <param name="area">Where the land lies.</param>
    /// <param name="land">The land's dots in the palette (<see cref="Drawn"/> or the author's picture).</param>
    /// <param name="palette">The screen's colours.</param>
    /// <param name="colours">The indices that may be used (<see cref="ColoursOf"/>).</param>
    public static byte[] Framed(SmallMapArea area, byte[] land, uint[] palette, IReadOnlyList<byte> colours)
    {
        ArgumentNullException.ThrowIfNull(land);
        const int Side = SmallMapArea.FrameSide;
        var (margin, rim) = (Nearest(palette, colours, MarginShade), Nearest(palette, colours, RimShade));
        var pixels = new byte[Side * Side];
        for (var i = 0; i < pixels.Length; i++)
        {
            var (x, y) = (SmallMapArea.FrameX + i % Side - area.X, SmallMapArea.FrameY + i / Side - area.Y);
            // (what is see-through in an author's picture shows the parchment)
            pixels[i] = x >= 0 && y >= 0 && x < area.Width && y < area.Height ? land[y * area.Width + x] is not 0 and var dot ? dot : margin
                : x >= -1 && y >= -1 && x <= area.Width && y <= area.Height ? rim : margin;
        }
        return pixels;
    }

    /// <summary>
    /// The land in the palette's colours: the sea lighter along the coast, the dry land in a few shades that keep it from looking flat.
    /// </summary>
    public static byte[] Drawn(SmallMapArea area, Func<int, int, int> terrain, uint[] palette, IReadOnlyList<byte> colours)
    {
        var dots = Dots(area, terrain);
        byte[] Colours(params uint[] shades) => [.. shades.Select(s => Nearest(palette, colours, s))];
        var (open, sea, woods, hills) = (Colours(OpenShades), Colours(SeaShades), Colours(WoodShades), Colours(HillShades));
        var (coast, river) = (Nearest(palette, colours, CoastShade), Nearest(palette, colours, RiverShade));
        bool Dry(int x, int y) => x >= 0 && y >= 0 && x < area.Width && y < area.Height && dots[y * area.Width + x] is not (Land.Sea or Land.River);
        var pixels = new byte[dots.Length];
        for (var i = 0; i < pixels.Length; i++)
        {
            var (x, y) = (i % area.Width, i / area.Width);
            var shade = Grain(x, y);
            pixels[i] = dots[i] switch
            {
                Land.Sea => Dry(x - 1, y) || Dry(x + 1, y) || Dry(x, y - 1) || Dry(x, y + 1) ? coast : sea[shade % sea.Length],
                Land.River => river,
                Land.Woods => woods[shade % woods.Length],
                Land.Hills => hills[shade % hills.Length],
                _ => open[shade % open.Length],
            };
        }
        return pixels;
    }

    // which of a land's shades a dot gets: scattered, and the same each time, with no draw of the game's chance
    private static int Grain(int x, int y)
    {
        var mixed = unchecked((uint)(x * 73856093) ^ (uint)(y * 19349663));
        return (int)((mixed ^ mixed >> 13) % 97);
    }

    // the nearest colour of the palette among those that may be used, as the eye weighs it (green most, blue least)
    private static byte Nearest(uint[] palette, IReadOnlyList<byte> colours, uint wanted) => colours.MinBy(c =>
    {
        int Off(int shift) => (int)(palette[c] >> shift & 0xFF) - (int)(wanted >> shift & 0xFF);
        return 3 * Off(16) * Off(16) + 6 * Off(8) * Off(8) + Off(0) * Off(0);
    });
}
