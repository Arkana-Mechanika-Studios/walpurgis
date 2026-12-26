using Darklands.Platform;

namespace Darklands.Rendering;

/// <summary>
/// The text layer of a frame (L-6b set 2): the glyphs of scalable fonts the frame shows (their 1x pixels carry <see cref="TextGlyphs"/>
/// ids) drawn again at the output's resolution, as one picture over the scaled frame. Each output pixel of a glyph's box takes the
/// text's colour from the glyph's nearest 1x pixel (what the frame shows there, after the game's xor, recolours and fades) and its
/// background from the nearest pixel of the row that is not the glyph's, blended by the glyph's coverage; so the 1x pixels are hidden
/// under it. A frame without such glyphs gives no picture.
/// The 1x pixels are also taken out of the frame the host scales (<see cref="Erase"/>: each gets the background the layer gives its
/// cell), so no window pixel the layer leaves clear can show one: a graphics card stretches the frame by each window pixel's centre,
/// the layer's cells are cut by their edges, and the picture filters spread a pixel into its neighbours; at sizes that are not whole
/// multiples of 320x200, or with a filter, thin ticks of the 1x letters showed at the HD letters' edges.
/// A text's shadow (the same text drawn first a pixel away, as the saved-games list's and the party screen's lines: see
/// <see cref="ShadowOf"/>) is drawn as a light emboss: a quarter of a game pixel from the text (at least one output pixel) and half
/// as strong; the frame's own shadow, a whole game pixel away, read at the output's resolution as a second, blurred copy of the text.
/// A drop shadow (<see cref="DropShadow"/>, off by default: the player's <c>text.shadow</c> setting, or a font slot's <c>"shadow": true</c>)
/// puts a soft dark copy of each letter a third of a game pixel down and to the right, under every letter, so the text reads better
/// over a varied picture. Off, the layer draws exactly what it drew without it.
/// </summary>
// Not in the original: the 1.1 font packs. It reads the frame only.
public sealed class TextLayer
{
    private RgbaImage? _image;
    private long _signature;
    private readonly List<(int At, uint Colour)> _erase = [];

    /// <summary>
    /// The drop shadow under the letters (the player's <c>text.shadow</c>): true for every scalable font's text, false for none, null
    /// (the default) as each font's slot asks (<see cref="IScalableFont.DropShadow"/>; the slots of the packs we ship do not).
    /// </summary>
    public bool? DropShadow { get; set; }

    /// <summary>
    /// Takes the glyphs the last <see cref="Item"/> drew out of a 320x200 picture of the frame: each 1x pixel gets the background the
    /// layer gives its cell (glyphs that do not show, <see cref="Unseen"/>, keep theirs).
    /// </summary>
    public void Erase(RgbaImage frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        foreach (var (at, colour) in _erase)
        {
            frame.Argb[at] = colour;
        }
    }

    /// <summary>The layer's draw item for <paramref name="screen"/> at <paramref name="output"/>, or null when the frame shows no such glyph.</summary>
    public DrawItem? Item(Screen screen, DisplayRectangle output)
    {
        ArgumentNullException.ThrowIfNull(screen);
        var glyphs = new Dictionary<int, List<int>>();
        var signature = 17L * 31 + output.Width * 7919 + output.Height;
        if (DropShadow is { } shadowSet)
        {
            // a change of the setting draws the layer again (null, the default, adds nothing: the signature is as it was)
            signature = signature * 31 + (shadowSet ? 2 : 3);
        }
        for (var i = 0; i < screen.Texels.Length; i++)
        {
            var texel = screen.Texels[i];
            // a pixel the pointer is drawn over keeps the letter it covers (1.1.4: the letter stays whole, under the pointer)
            CoveredPixel under = default;
            var onTop = screen.OnTop.Count > 0 && screen.OnTop.TryGetValue(i, out under);
            if (onTop)
            {
                texel = under.Texel;
            }
            if (texel <= -2 && (onTop || screen.Owners[i] == 0))
            {
                if (!glyphs.TryGetValue(texel, out var pixels))
                {
                    glyphs[texel] = pixels = [];
                }
                pixels.Add(i);
                signature = signature * 31 + texel * 131 + (onTop ? 7 : 0) + screen.Palette[ColorIndex(screen, i)];
            }
            else if (onTop)
            {
                signature = signature * 31 + i;
            }
        }
        if (glyphs.Count == 0 || output.Width <= 0 || output.Height <= 0)
        {
            _image = null;
            _erase.Clear();
            return null;
        }
        // the backgrounds the glyphs are drawn over count too (a glyph's box takes them)
        foreach (var (texel, pixels) in glyphs)
        {
            if (TextGlyphs.Of(texel) is { } g)
            {
                for (var y = g.Y; y < g.Y + g.Font.Height; y++)
                {
                    for (var x = g.X - 1; x <= g.X + g.Font.Advance(g.Code); x++)
                    {
                        if ((uint)x < Screen.Width && (uint)y < Screen.Height)
                        {
                            signature = signature * 31 + screen.Palette[screen.Pixels[y * Screen.Width + x]];
                        }
                    }
                }
            }
        }
        if (_image is not null && _image.Width == output.Width && _image.Height == output.Height && signature == _signature)
        {
            return new DrawItem(_image, output, DrawFilter.Nearest, Whole, FrameArea.Whole);
        }
        _signature = signature;
        _beforeTheFade = RepeatsItsColours(screen.Palette);
        _erase.Clear();
        var image = _image is { } kept && kept.Width == output.Width && kept.Height == output.Height ? kept : new RgbaImage(output.Width, output.Height);
        Array.Clear(image.Argb);
        var (sx, sy) = ((double)output.Width / Screen.Width, (double)output.Height / Screen.Height);
        // in the order they were first drawn (a glyph's id is its first drawing's): an embossed heading's face, drawn after its shadow a
        // pixel away, stays over it (the order the frame is read in would put the shadow over the face, a row lower)
        var drawn = new Dictionary<TextGlyphs.Glyph, int>();
        foreach (var key in glyphs.Keys)
        {
            if (TextGlyphs.Of(key) is { } shown)
            {
                drawn.TryAdd(shown, key);
            }
        }
        // the drop shadow (off unless the player's text.shadow or a font's slot asks for it): every shadow first, under all the letters
        byte[]? shade = null;
        foreach (var (texel, pixels) in glyphs)
        {
            if (TextGlyphs.Of(texel) is { } g && WantsDropShadow(screen, g, texel, pixels, drawn))
            {
                shade ??= new byte[image.Width * image.Height];
                AddDropShadow(shade, image.Width, image.Height, g, sx, sy);
            }
        }
        if (shade is not null)
        {
            DrawDropShadows(image, screen, shade, sx, sy);
        }
        foreach (var (texel, pixels) in glyphs.OrderByDescending(g => g.Key))
        {
            if (TextGlyphs.Of(texel) is { } g && !pixels.All(at => Unseen(screen, g, at)))
            {
                Draw(image, screen, g, texel, pixels, sx, sy, _erase, ShadowOf(g, texel, drawn));
            }
        }
        image.Changed();
        _image = image;
        return new DrawItem(image, output, DrawFilter.Nearest, Whole, FrameArea.Whole);
    }

    // a placement for the whole screen: the host draws the layer as a picture (no filter), not as the game's frame
    private static readonly AssetPlacement Whole = new("text layer", 0, 0, Screen.Width, Screen.Height, false, false, []);

    // a glyph that is a text's shadow: the same character of the same font drawn a pixel away (across, down or both) before the
    //   text's own glyph (ids are given in the order glyphs are first drawn, so the later drawing has the lower texel); the step
    //   from the text to the shadow, or null
    private static (int Dx, int Dy)? ShadowOf(TextGlyphs.Glyph g, int texel, Dictionary<TextGlyphs.Glyph, int> drawn)
    {
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                if ((dx, dy) != (0, 0) && drawn.TryGetValue(g with { X = g.X - dx, Y = g.Y - dy }, out var face) && face < texel)
                {
                    return (dx, dy);
                }
            }
        }
        return null;
    }

    private void Draw(RgbaImage image, Screen screen, TextGlyphs.Glyph g, int texel, List<int> pixels, double sx, double sy,
        List<(int At, uint Colour)> erase, (int Dx, int Dy)? shadow = null)
    {
        var (left, top, width, height, coverage) = g.Font.Raster(g.Code, sx, sy);
        var mine = new HashSet<int>(pixels);
        uint Colour(int at) => screen.Palette[ColorIndex(screen, at)] | 0xFF000000u;
        // the text's colour at a 1x cell: its nearest glyph pixel's (under the pointer, the colour the pointer covers: a letter whose
        //   few 1x pixels are all under it still shows what sticks out); none when that pixel does not show (Unseen), so the layer
        //   shows the frame there as the frame does
        uint? Ink(int cx, int cy)
        {
            var (best, distance) = (-1, int.MaxValue);
            foreach (var at in pixels)
            {
                var d = Math.Abs(at % Screen.Width - cx) + Math.Abs(at / Screen.Width - cy);
                if (d < distance)
                {
                    (best, distance) = (at, d);
                }
            }
            return best < 0 || Unseen(screen, g, best) ? null : Colour(best);
        }
        // the background at a 1x cell: the cell itself when it is not the glyph's (or is, but does not show), else the nearest such pixel of
        //   its row (then above / below)
        //   (a pixel an odd step away is of a dither's other phase: the next one along, of the cell's phase, is taken when it is of a
        //   near colour, so a dithered background keeps its pattern instead of a flat patch of one of its two colours beside the
        //   letters; a border or another colour there is not taken)
        uint Paper(int cx, int cy) => PaperAt(screen, g, mine, cx, cy);
        // the output pixels of the glyph's 1x cells and of its raster's box
        var ox = (int)Math.Floor(g.X * sx);
        var oy = (int)Math.Floor(g.Y * sy);
        if (shadow is var (dx, dy))
        {
            // a shadow: a quarter of a game pixel from its text (at least one output pixel), not a whole one
            ox = (int)Math.Floor((g.X - dx) * sx) + dx * Math.Max(1, (int)Math.Round(sx / 4));
            oy = (int)Math.Floor((g.Y - dy) * sy) + dy * Math.Max(1, (int)Math.Round(sy / 4));
        }
        // a shadow's ink half as strong: a light emboss, not a second copy of the text
        var strength = shadow is null ? 255 : 128;
        var cells = pixels.Select(at => (X: at % Screen.Width, Y: at / Screen.Width)).ToList();
        var x0 = Math.Min(ox + left, cells.Min(c => (int)Math.Floor(c.X * sx)));
        var y0 = Math.Min(oy + top, cells.Min(c => (int)Math.Floor(c.Y * sy)));
        var x1 = Math.Max(ox + left + width, cells.Max(c => (int)Math.Ceiling((c.X + 1) * sx)));
        var y1 = Math.Max(oy + top + height, cells.Max(c => (int)Math.Ceiling((c.Y + 1) * sy)));
        for (var py = Math.Max(0, y0); py < Math.Min(image.Height, y1); py++)
        {
            for (var px = Math.Max(0, x0); px < Math.Min(image.Width, x1); px++)
            {
                var (cx, cy) = ((int)(px / sx), (int)(py / sy));
                if ((uint)cx < Screen.Width && (uint)cy < Screen.Height && Covered(screen, cy * Screen.Width + cx))
                {
                    // the pointer is over the letter there: the frame shows it (1.1.4)
                    continue;
                }
                var (rx, ry) = (px - ox - left, py - oy - top);
                var cover = rx >= 0 && rx < width && ry >= 0 && ry < height ? coverage[ry * width + rx] : 0;
                var onGlyphCell = mine.Contains(cy * Screen.Width + cx);
                if (cover == 0 && !onGlyphCell)
                {
                    continue;
                }
                var paper = Paper(cx, cy);
                ref var target = ref image.Argb[py * image.Width + px];
                // over what is drawn already (a neighbour's box, a shadow under the text) the ink is blended with that, not with the paper
                var under = target == 0 ? paper : target;
                var colour = cover == 0 || Ink(cx, cy) is not { } ink ? paper : Blend(ink, under, cover * strength / 255);
                // where two glyphs' boxes meet, the more inked pixel stays
                if (target == 0 || cover > 0)
                {
                    target = colour;
                }
            }
        }
        // the frame under the layer without the glyph: its 1x pixels in the background the layer gives their cells
        foreach (var at in pixels)
        {
            if (!Covered(screen, at) && !Unseen(screen, g, at))
            {
                erase.Add((at, Paper(at % Screen.Width, at / Screen.Width)));
            }
        }
    }

    // the background at a 1x cell for glyph g, whose 1x pixels are mine (Draw's Paper; the drop shadow's with no glyph of its own)
    private uint PaperAt(Screen screen, TextGlyphs.Glyph g, HashSet<int> mine, int cx, int cy)
    {
        uint Colour(int at) => screen.Palette[screen.Pixels[at]] | 0xFF000000u;
        if (mine.Contains(cy * Screen.Width + cx) && !Covered(screen, cy * Screen.Width + cx) && Unseen(screen, g, cy * Screen.Width + cx))
        {
            return Colour(cy * Screen.Width + cx);
        }
        bool Free(int x, int y) => (uint)x < Screen.Width && (uint)y < Screen.Height && !mine.Contains(y * Screen.Width + x) && !IsGlyph(screen, y * Screen.Width + x)
            && !Covered(screen, y * Screen.Width + x);
        for (var reach = 0; reach < 16; reach++)
        {
            foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
            {
                var (x, y) = (cx + dx * reach, cy + dy * reach);
                if (Free(x, y))
                {
                    var nearest = Colour(y * Screen.Width + x);
                    return reach % 2 == 1 && Free(x + dx, y + dy) && Colour((y + dy) * Screen.Width + x + dx) is var phase && Near(phase, nearest)
                        ? phase
                        : nearest;
                }
            }
        }
        return 0xFF000000u;
    }

    // ----- the drop shadow (issue 20: a player's wish, text easier to read over a varied picture) -----

    // how strong the shadow's ink is at a glyph's full coverage (0..255): a soft dark, not black
    private const int ShadowStrength = 150;

    // whether glyph g gets the drop shadow: the player's setting, else what its font's slot asks; never a text's own shadow (the frame's
    //   shadow, a pixel away: ShadowOf) nor a text that has one (it would be shadowed twice), nor a glyph drawn by xor that does not all
    //   show (its colour is not the frame's there) or that the game has not coloured yet (NotYetColoured)
    private bool WantsDropShadow(Screen screen, TextGlyphs.Glyph g, int texel, List<int> pixels, Dictionary<TextGlyphs.Glyph, int> drawn)
    {
        if (!(DropShadow ?? g.Font.DropShadow) || ShadowOf(g, texel, drawn) is not null)
        {
            return false;
        }
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                if ((dx, dy) != (0, 0) && drawn.TryGetValue(g with { X = g.X + dx, Y = g.Y + dy }, out var shadow) && shadow > texel)
                {
                    return false;
                }
            }
        }
        return pixels.All(at => !Unseen(screen, g, at)) && !NotYetColoured(screen, g, pixels);
    }

    // the first of the colours a card's picture is drawn in; below it are the screens' own (the text's among them)
    private const byte FirstPictureColor = 0x20;

    // a card's option line before the picture fades: xor-ed over the picture and meant to be invisible, it has the picture's colours,
    //   nearly those around it but not always the same ones; the fade then gives it the text's (CardScreen.ShowOptionLines). A shadow
    //   under it showed its letters too early, as dark ghosts over the picture (issue 20)
    private static bool NotYetColoured(Screen screen, TextGlyphs.Glyph g, List<int> pixels) =>
        g.Xor != 0 && pixels.All(at => ColorIndex(screen, at) >= FirstPictureColor);

    // the step from a glyph to its drop shadow, in output pixels: a third of a game pixel down and to the right (at least one pixel)
    private static (int Dx, int Dy) DropShadowStep(double sx, double sy) => (Math.Max(1, (int)Math.Round(sx / 3)), Math.Max(1, (int)Math.Round(sy / 3)));

    // the glyph's raster, moved by the shadow's step, into the shadow's coverage (the most covered of the glyphs that fall on a pixel, so
    //   the shadows of neighbouring letters do not darken where they meet)
    private static void AddDropShadow(byte[] shade, int imageWidth, int imageHeight, TextGlyphs.Glyph g, double sx, double sy)
    {
        var (left, top, width, height, coverage) = g.Font.Raster(g.Code, sx, sy);
        var (dx, dy) = DropShadowStep(sx, sy);
        var ox = (int)Math.Floor(g.X * sx) + left + dx;
        var oy = (int)Math.Floor(g.Y * sy) + top + dy;
        for (var ry = 0; ry < height; ry++)
        {
            for (var rx = 0; rx < width; rx++)
            {
                var (px, py) = (ox + rx, oy + ry);
                if ((uint)px < imageWidth && (uint)py < imageHeight && coverage[ry * width + rx] is var cover && cover > shade[py * imageWidth + px])
                {
                    shade[py * imageWidth + px] = cover;
                }
            }
        }
    }

    // the shadows into the layer's picture, before any letter: each shaded pixel the cell's background darkened by the coverage (the
    //   letters are then drawn over it, their ink blended with the shadow where they meet it); none where the pointer is (1.1.4)
    private void DrawDropShadows(RgbaImage image, Screen screen, byte[] shade, double sx, double sy)
    {
        var papers = new Dictionary<int, uint>();
        var none = new HashSet<int>();
        for (var py = 0; py < image.Height; py++)
        {
            for (var px = 0; px < image.Width; px++)
            {
                var cover = shade[py * image.Width + px];
                var (cx, cy) = ((int)(px / sx), (int)(py / sy));
                if (cover == 0 || (uint)cx >= Screen.Width || (uint)cy >= Screen.Height || Covered(screen, cy * Screen.Width + cx))
                {
                    continue;
                }
                var cell = cy * Screen.Width + cx;
                if (!papers.TryGetValue(cell, out var paper))
                {
                    papers[cell] = paper = PaperAt(screen, default, none, cx, cy);
                }
                image.Argb[py * image.Width + px] = Blend(0xFF000000u, paper, cover * ShadowStrength / 255);
            }
        }
    }

    // a pixel of a glyph drawn by xor that does not show: its colour is the one its index had before the xor (a card's option lines
    //   before the picture fades: the picture repeats colours 0x20..0x7F in 0xA0..0xFF, so a line xor-ed by 0x80 over either half
    //   changes no colour there; over the picture's own 0x00..0x1F it shows). A glyph none of whose pixels show is not drawn again;
    //   one partly over such colours is drawn where it shows only (drawing all of it in the frame's colours left faint outlines of the
    //   option lines over a varied picture before the fade). Some pictures repeat a few of their colours only nearly: there the frame
    //   shows scattered 1x pixels, and the letters drawn again would be read, faintly, so a near colour of the picture's counts too,
    //   until the fade begins (_beforeTheFade)
    private bool Unseen(Screen screen, TextGlyphs.Glyph g, int at)
    {
        if (g.Xor == 0)
        {
            return false;
        }
        var index = ColorIndex(screen, at);
        var (shown, before) = (screen.Palette[index], screen.Palette[index ^ g.Xor]);
        return shown == before || _beforeTheFade && index >= FirstPictureColor && Near(shown, before);
    }

    // whether the frame's picture still has its colours twice, as a card's has before the fade: most of 0x20..0x7F are exactly those of
    //   0xA0..0xFF (a few may be off by a little); the fade's first step parts them all, one half to grey, the other to dark or light
    private bool _beforeTheFade;

    private static bool RepeatsItsColours(uint[] palette)
    {
        const int half = 0x80;
        var same = 0;
        for (var i = FirstPictureColor; i < half; i++)
        {
            same += palette[i] == palette[i + half] ? 1 : 0;
        }
        return same * 2 > half - FirstPictureColor;
    }

    // two colours of one dither: no channel more than 0x30 apart
    private static bool Near(uint a, uint b) =>
        Math.Abs((int)(a >> 16 & 0xFF) - (int)(b >> 16 & 0xFF)) <= 0x30 && Math.Abs((int)(a >> 8 & 0xFF) - (int)(b >> 8 & 0xFF)) <= 0x30
        && Math.Abs((int)(a & 0xFF) - (int)(b & 0xFF)) <= 0x30;

    private static bool IsGlyph(Screen screen, int at) => screen.Texels[at] <= -2 && screen.Owners[at] == 0;

    // a pixel the pointer is drawn over (Screen.OnTop): the layer leaves it to the frame (1.1.4)
    private static bool Covered(Screen screen, int at) => screen.OnTop.Count > 0 && screen.OnTop.ContainsKey(at);

    // a pixel's colour index as the game drew it: under the pointer, the one the pointer covers
    private static int ColorIndex(Screen screen, int at) =>
        screen.OnTop.Count > 0 && screen.OnTop.TryGetValue(at, out var covered) ? covered.Color : screen.Pixels[at];

    private static uint Blend(uint ink, uint paper, int cover)
    {
        uint Channel(int shift) => (uint)(((ink >> shift & 0xFF) * cover + (paper >> shift & 0xFF) * (255 - cover) + 127) / 255) << shift;
        return 0xFF000000u | Channel(16) | Channel(8) | Channel(0);
    }
}
