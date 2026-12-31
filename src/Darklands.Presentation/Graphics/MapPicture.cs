using Darklands.Content.Formats.Graphics;
using Darklands.Platform;
using Darklands.Simulation.Overland;

namespace Darklands.Presentation.Graphics;

/// <summary>
/// A mod's own picture on the travel map (docs/MODS.md "A picture of your own on the map"): the size it is drawn at, and its pixels in
/// colours of the map's own palette.
/// </summary>
/// <remarks>
/// New code (no original). A picture stands in one square of the map: 16 by 12 pixels of the game, or as much more as a picture pack's
/// squares are bigger. A larger one is scaled down to fit, its shape kept; a smaller one stays small. It takes only colours no season
/// changes, so it looks the same in summer and in snow, and the palette of the map is never touched. The full picture is laid over this
/// one by the window, as a card's is (<see cref="ModPictures"/>), when it is larger.
/// </remarks>
public static class MapPicture
{
    /// <summary>The advised size: one square of the map in the game's pixels.</summary>
    public const int Width = 16, Height = 12;

    /// <summary>The largest file, a side.</summary>
    public const int MaxSide = 512;

    // a picture that would be thinner than this on the map cannot be recognised
    private const double ThinnestSide = 3;

    /// <summary>
    /// A picture file's size, when it can stand on the map: a PNG of at most <see cref="MaxSide"/> a side that is neither tiny nor a thin
    /// strip; null with the reason in words otherwise. Reads only the first bytes.
    /// </summary>
    public static (int Width, int Height)? Check(string path, out string? problem)
    {
        if (ModPictures.Check(path, out problem) is not var (width, height))
        {
            return null;
        }
        if (width > MaxSide || height > MaxSide)
        {
            problem = $"the picture is {width}x{height}; on the map it is as small as {Width}x{Height}, and the file may be at most {MaxSide}x{MaxSide}";
            return null;
        }
        var fit = Fit(width, height);
        if (width * fit < ThinnestSide || height * fit < ThinnestSide)
        {
            problem = $"the picture is {width}x{height}: on the map ({Width}x{Height}) nothing of it could be recognised";
            return null;
        }
        return (width, height);
    }

    // how much a picture is made smaller to stand in the square (never larger)
    private static double Fit(int width, int height) => Math.Min(1, Math.Min((double)Width / width, (double)Height / height));

    /// <summary>The size a picture of <paramref name="width"/> by <paramref name="height"/> is drawn at when the map's squares are <paramref name="geometry"/>'s.</summary>
    public static (int Width, int Height) SizeOn(TileGeometry geometry, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        var fit = Fit(width, height);
        int Side(int side, int cell, int square) => Math.Clamp((int)Math.Round(side * fit * cell / square, MidpointRounding.AwayFromZero), 1, cell);
        return (Side(width, geometry.CellWidth, Width), Side(height, geometry.CellHeight, Height));
    }

    /// <summary>
    /// The picture in the map's palette at <paramref name="size"/>: made smaller by the mean of the pixels under each (the see-through ones
    /// count by how much they show), or larger by repeating them; a pixel less than half covered is clear (index 0).
    /// </summary>
    public static byte[] Reduce(int width, int height, uint[] argb, (int Width, int Height) size, uint[] palette, IReadOnlyList<byte> colours)
    {
        ArgumentNullException.ThrowIfNull(argb);
        ArgumentNullException.ThrowIfNull(palette);
        ArgumentNullException.ThrowIfNull(colours);
        var pixels = new byte[size.Width * size.Height];
        for (var i = 0; i < pixels.Length; i++)
        {
            var (x0, x1) = Under(i % size.Width, size.Width, width);
            var (y0, y1) = Under(i / size.Width, size.Height, height);
            double alpha = 0, red = 0, green = 0, blue = 0;
            for (var y = y0; y < y1; y++)
            {
                for (var x = x0; x < x1; x++)
                {
                    var c = argb[y * width + x];
                    var a = (double)(c >> 24);
                    (alpha, red, green, blue) = (alpha + a, red + a * (c >> 16 & 0xFF), green + a * (c >> 8 & 0xFF), blue + a * (c & 0xFF));
                }
            }
            if (alpha >= 127.5 * (x1 - x0) * (y1 - y0))
            {
                pixels[i] = Nearest(red / alpha, green / alpha, blue / alpha);
            }
        }
        return pixels;

        // the picture's pixels under pixel `at` of `to`: at least one
        static (int From, int To) Under(int at, int to, int from)
        {
            var first = at * from / to;
            return (first, Math.Max(first + 1, (at + 1) * from / to));
        }

        // the nearest colour as the eye weighs it (green most, blue least)
        byte Nearest(double r, double g, double b) => colours.MinBy(c =>
        {
            var (dr, dg, db) = (r - (palette[c] >> 16 & 0xFF), g - (palette[c] >> 8 & 0xFF), b - (palette[c] & 0xFF));
            return 3 * dr * dr + 6 * dg * dg + db * db;
        });
    }

    /// <summary>The indices of the map's palette (<paramref name="palette"/>: MAPICONS.PIC's, before any season) that no day of the year changes; not 0, which is clear.</summary>
    public static IReadOnlyList<byte> SteadyColours(uint[] palette)
    {
        ArgumentNullException.ThrowIfNull(palette);
        var steady = Enumerable.Repeat(true, palette.Length).ToArray();
        for (var month = 0; month < 12; month++)
        {
            for (var day = 1; day <= 31; day++)
            {
                var canvas = new Canvas(new Screen());
                palette.CopyTo(canvas.Screen.Palette, 0);
                SeasonPalette.Apply(new OverlandScreen.CanvasPaletteBytes(canvas), month, day);
                for (var i = 0; i < palette.Length; i++)
                {
                    steady[i] &= canvas.Screen.Palette[i] == palette[i];
                }
            }
        }
        return [.. Enumerable.Range(1, palette.Length - 1).Where(i => steady[i]).Select(i => (byte)i)];
    }
}

/// <summary>
/// The played mods' own pictures on the travel map, by name, made when first shown and kept. One that is missing or cannot be used is told
/// once, and the map shows the game's icon of the place's kind (or the pennant) instead.
/// </summary>
// Not in the original: the mods' new places and map events.
public sealed class MapPictures(IReadOnlyDictionary<string, string> files, Action<string>? log = null)
{
    private readonly Dictionary<(string Name, TileGeometry Geometry), IndexedImage?> _made = [];
    private readonly HashSet<string> _told = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<byte>? _steady;

    /// <summary>No mod pictures.</summary>
    public static MapPictures None { get; } = new(new Dictionary<string, string>());

    /// <summary>
    /// The pictures larger than the map shows them, for the window's layer of full pictures: each file under the name its drawing on the map
    /// has (<see cref="MapIcons.Own"/>). A picture drawn pixel for pixel needs none and stays as crisp as the map round it.
    /// </summary>
    public IEnumerable<LayerPicture> Full =>
        from file in files
        where MapPicture.Check(file.Value, out _) is var (width, height) && (width > MapPicture.Width || height > MapPicture.Height)
        from bigger in new[] { false, true }
        select new LayerPicture(MapIcons.Own(file.Key, bigger), file.Value);

    /// <summary>
    /// The picture of that name as the map draws it at <paramref name="geometry"/>, in <paramref name="palette"/>'s colours (the map's own,
    /// before any season); null when it cannot be shown, which is told once.
    /// </summary>
    public IndexedImage? Find(string name, TileGeometry geometry, uint[] palette)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        if (_made.TryGetValue((name, geometry), out var made))
        {
            return made;
        }
        var problem = "no played mod names it";
        if (files.TryGetValue(name, out var path) && MapPicture.Check(path, out problem) is not null)
        {
            try
            {
                var (width, height, argb) = ModPictures.ReadImage?.Invoke(path) ?? throw new InvalidDataException("this program has no PNG reader");
                var size = MapPicture.SizeOn(geometry, width, height);
                var pixels = MapPicture.Reduce(width, height, argb, size, palette, _steady ??= MapPicture.SteadyColours(palette));
                var asset = MapIcons.Own(name, !geometry.IsOriginal);
                made = new IndexedImage(size.Width, size.Height, pixels, asset);
                // its pixels for the map's layer of full pictures, its colours so that the full picture follows a fade of the screen
                var owner = ScreenOwners.IdOf(asset, size.Width, size.Height);
                ScreenOwners.SetPixels(owner, size.Width, size.Height, pixels);
                ScreenOwners.SetOwnColors(owner, pixels, palette);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            {
                problem = e.Message;
            }
        }
        if (made is null && _told.Add(name))
        {
            log?.Invoke($"mod picture {name}: {problem}; the map shows the game's own icon");
        }
        _made[(name, geometry)] = made;
        return made;
    }
}
