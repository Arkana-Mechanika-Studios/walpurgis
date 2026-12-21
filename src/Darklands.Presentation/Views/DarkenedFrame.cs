using Darklands.Platform;
using Darklands.Presentation.Graphics;

namespace Darklands.Presentation.Views;

/// <summary>
/// The game's frame darkened under a registry view's page: every colour the frame uses at a third of its light, the colours the page
/// itself draws with (the startup colours, and <paramref name="pageIndices"/>: the rope's, the parchment) taken by the nearest darkened
/// colour of the others, so the page's colours and the darkened frame share one palette. Made once and kept while the frame under the
/// view stays the same (the view host copies the same frame each time).
/// </summary>
// Not in the original: the 1.2 registry views (the settings screen; the 1.3 quest screen).
internal sealed class DarkenedFrame(IReadOnlyCollection<int> pageIndices)
{
    private Screen? _darkened;
    private byte[]? _source;
    private uint[] _sourcePalette = [];

    /// <summary>Replaces <paramref name="screen"/>'s pixels and palette by the darkened frame.</summary>
    public void Apply(Screen screen)
    {
        if (_darkened is null || !SameFrame(screen))
        {
            _darkened = Darkened(screen);
        }
        _darkened.Pixels.CopyTo(screen.Pixels, 0);
        _darkened.Palette.CopyTo(screen.Palette, 0);
    }

    private bool SameFrame(Screen frame) => _source is { } source && source.AsSpan().SequenceEqual(frame.Pixels) && _sourcePalette.AsSpan().SequenceEqual(frame.Palette);

    private Screen Darkened(Screen frame)
    {
        _source = (byte[])frame.Pixels.Clone();
        _sourcePalette = (uint[])frame.Palette.Clone();
        var reserved = new bool[256];
        for (var i = 0; i < 16; i++)
        {
            reserved[i] = true;
        }
        foreach (var i in pageIndices)
        {
            reserved[i] = true;
        }
        var dark = new uint[256];
        for (var i = 0; i < 256; i++)
        {
            dark[i] = Dim(frame.Palette[i]);
        }
        // a reserved colour's pixels take the free colour nearest to its darkened colour
        var map = new byte[256];
        for (var i = 0; i < 256; i++)
        {
            map[i] = (byte)i;
            if (!reserved[i])
            {
                continue;
            }
            var best = -1;
            var bestDistance = long.MaxValue;
            for (var j = 16; j < 256; j++)
            {
                if (reserved[j])
                {
                    continue;
                }
                var distance = Distance(dark[i], dark[j]);
                if (distance < bestDistance)
                {
                    (best, bestDistance) = (j, distance);
                }
            }
            map[i] = (byte)(best < 0 ? 0 : best);
        }
        var result = new Screen();
        for (var p = 0; p < frame.Pixels.Length; p++)
        {
            result.Pixels[p] = map[frame.Pixels[p]];
        }
        // the startup colours as every screen keeps them (the page's inks)
        for (var i = 0; i < 16; i++)
        {
            var c = Palette.StartupColors[i];
            result.Palette[i] = 0xFF000000u | (uint)c.R << 16 | (uint)c.G << 8 | c.B;
        }
        for (var i = 16; i < 256; i++)
        {
            result.Palette[i] = dark[i];
        }
        return result;
    }

    private static uint Dim(uint argb) =>
        0xFF000000u | (((argb >> 16) & 0xFF) / 3) << 16 | (((argb >> 8) & 0xFF) / 3) << 8 | ((argb & 0xFF) / 3);

    private static long Distance(uint a, uint b)
    {
        long dr = (int)((a >> 16) & 0xFF) - (int)((b >> 16) & 0xFF);
        long dg = (int)((a >> 8) & 0xFF) - (int)((b >> 8) & 0xFF);
        long db = (int)(a & 0xFF) - (int)(b & 0xFF);
        return (dr * dr) + (dg * dg) + (db * db);
    }
}
