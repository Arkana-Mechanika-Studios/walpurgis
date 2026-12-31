using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Presentation;
using Darklands.Platform;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Workshop.Cards;

namespace Darklands.Workshop.Maps;

/// <summary>
/// The land of a mod's map as the player sees it on the party information screen (F6): the inside of the frame there, with the land the game
/// draws or the author's own picture, and the towns' dots and rings over it. Drawn with the game's own code (<see cref="SmallMapPicture"/>)
/// in the colours of the player's copy, three pixels for one of the screen, as a window shows an own picture finer than the screen's dots.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed class SmallMapPreview
{
    /// <summary>How many pixels of the preview one of the screen's is, and the preview's side.</summary>
    public const int Scale = 3, Side = SmallMapArea.FrameSide * Scale;

    // a town of this size and more has a ring, as on the screen (PartyInfoScreen)
    private const int LargeTown = 6;

    private readonly uint[] _palette;
    private readonly IReadOnlyList<byte> _colours;

    private SmallMapPreview(GameAssets assets)
    {
        var picture = assets.Picture("ptystats");
        var canvas = new Canvas(new Screen());
        canvas.UsePalette(picture);
        _palette = (uint[])canvas.Screen.Palette.Clone();
        _colours = SmallMapPicture.ColoursOf(picture.Image);
    }

    /// <summary>The preview from the player's files, or null when they cannot be read.</summary>
    public static SmallMapPreview? From(GameFiles files)
    {
        try
        {
            return new SmallMapPreview(new GameAssets(files));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or KeyNotFoundException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    /// <summary>
    /// The picture of <paramref name="map"/>, whose land can be read; <paramref name="own"/>: the author's own picture of it, or null;
    /// <paramref name="sizeOf"/>: how large a town is.
    /// </summary>
    public ArgbImage Draw(OwnMap map, RgbaImage? own, Func<OwnSpot, int> sizeOf)
    {
        var land = map.Land!;
        var area = SmallMapArea.Of(land.Columns, land.Rows);
        var drawn = SmallMapPicture.Drawn(area, (column, row) => land[column, row], _palette, _colours);
        var framed = SmallMapPicture.Framed(area, drawn, _palette, _colours);
        // under an own picture's clear parts the parchment shows, not the land
        var parchment = SmallMapPicture.Framed(area, new byte[drawn.Length], _palette, _colours);
        var pixels = new uint[Side * Side];
        for (var i = 0; i < pixels.Length; i++)
        {
            var (x, y) = (i % Side, i / Side);
            var (across, down) = (x - (area.X - SmallMapArea.FrameX) * Scale, y - (area.Y - SmallMapArea.FrameY) * Scale);
            var (wide, high) = (area.Width * Scale, area.Height * Scale);
            var ground = 0xFF000000u | _palette[(own is null ? framed : parchment)[y / Scale * SmallMapArea.FrameSide + x / Scale]];
            pixels[i] = own is null || across < 0 || down < 0 || across >= wide || down >= high ? ground : Over(Average(own, across, down, wide, high), ground);
        }
        var dot = 0xFF000000u | _palette[SmallMapDots.DotColor];
        foreach (var town in map.Spots.Where(s => s.IsTown))
        {
            if (town.At is not var (column, row) || !land.Has(column, row))
            {
                continue;
            }
            var (x, y) = area.DotOf(column, row);
            var large = sizeOf(town) >= LargeTown;
            for (var i = 0; i < 9; i++)
            {
                // a ring round a large town, whose middle stays free; one dot for any other
                if (large ? i != 4 : i == 4)
                {
                    Fill(x - 1 + i % 3 - SmallMapArea.FrameX, y - 1 + i / 3 - SmallMapArea.FrameY);
                }
            }
        }
        return new ArgbImage(Side, Side, pixels);

        void Fill(int x, int y)
        {
            for (var i = 0; i < Scale * Scale; i++)
            {
                pixels[(y * Scale + i / Scale) * Side + x * Scale + i % Scale] = dot;
            }
        }
    }

    // the part of a picture under one pixel of the preview, its colours averaged as their opacity weighs them
    internal static uint Average(RgbaImage picture, int across, int down, int wide, int high)
    {
        var (left, top) = (across * picture.Width / wide, down * picture.Height / high);
        var (right, bottom) = (Math.Max(left + 1, (across + 1) * picture.Width / wide), Math.Max(top + 1, (down + 1) * picture.Height / high));
        long a = 0, r = 0, g = 0, b = 0;
        for (var y = top; y < bottom; y++)
        {
            for (var x = left; x < right; x++)
            {
                var c = picture.Argb[y * picture.Width + x];
                var alpha = c >> 24;
                (a, r, g, b) = (a + alpha, r + (c >> 16 & 0xFF) * alpha, g + (c >> 8 & 0xFF) * alpha, b + (c & 0xFF) * alpha);
            }
        }
        return a == 0 ? 0 : (uint)(a / ((right - left) * (bottom - top))) << 24 | (uint)(r / a) << 16 | (uint)(g / a) << 8 | (uint)(b / a);
    }

    internal static uint Over(uint top, uint ground)
    {
        var a = top >> 24;
        uint Mix(int shift) => ((top >> shift & 0xFF) * a + (ground >> shift & 0xFF) * (255 - a)) / 255 << shift;
        return 0xFF000000u | Mix(16) | Mix(8) | Mix(0);
    }

    // the sheet's colours: paper, a pale sea, the line of the coast and of the great rivers
    private const uint Paper = 0xFFFFFFFF, Sea = 0xFFE4EEF6, Coast = 0xFF7A8A96;

    /// <summary>
    /// A sheet of the good size for the small map of <paramref name="land"/>, to draw on in any picture program: only the coast of the
    /// author's own land, thin, and the sea pale. Nothing of the game's is on it.
    /// </summary>
    public static ArgbImage Sheet(MapTerrain land)
    {
        var (width, height) = GoodSize(land);
        // finer than the screen's dots: the squares under each pixel of the sheet
        bool Wet(int x, int y) => land[Math.Min(land.Columns - 1, x * land.Columns / width),
            Math.Min(land.Rows - 1, y * land.Rows / height)] is Terrain.Ocean or Terrain.MajorRiver;
        var pixels = new uint[width * height];
        for (var i = 0; i < pixels.Length; i++)
        {
            var (x, y) = (i % width, i / width);
            var wet = Wet(x, y);
            var edge = !wet && (x > 0 && Wet(x - 1, y) || x < width - 1 && Wet(x + 1, y) || y > 0 && Wet(x, y - 1) || y < height - 1 && Wet(x, y + 1));
            pixels[i] = edge ? Coast : wet ? Sea : Paper;
        }
        return new ArgbImage(width, height, pixels);
    }

    /// <summary>The size the check calls good for a picture of the land.</summary>
    public static (int Width, int Height) GoodSize(MapTerrain land)
    {
        var area = SmallMapArea.Of(land.Columns, land.Rows);
        return (4 * area.Width, 4 * area.Height);
    }
}
