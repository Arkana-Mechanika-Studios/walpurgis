using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Simulation.Overland;
using Darklands.Workshop.Cards;

namespace Darklands.Workshop.Maps;

/// <summary>
/// How a map's tiles look in one season: the author's own, chosen as the game chooses them (<see cref="MapTileset"/>), and the game's where
/// the author has none, from the player's copy. Nothing of it is ever written to a file.
/// </summary>
// Not in the original: the Workshop's page of a map's tiles.
internal sealed class TileLook
{
    /// <summary>How many pixels here one of the game's has, a side; and a tile's size.</summary>
    public const int Scale = 4, Width = WorldMap.TileWidth * Scale, Height = 12 * Scale;

    /// <summary>
    /// The seasons as the page names them: the word in a file's name, and a month the season is seen in whole (0: January).
    /// </summary>
    public static readonly IReadOnlyList<(string Step, string Words, int Month)> Seasons =
        [("", "Summer", 5), ("autumn", "Autumn", 9), ("winter", "Winter", 0), ("spring", "Spring", 3)];

    private readonly OverlandTiles _tiles;
    private readonly HdPack _pack;
    private readonly uint[] _colours;
    private readonly bool _small;

    // the colours before the season changed them, when the large pictures turn with the game's; else null
    private readonly uint[]? _unseasoned;
    private readonly Dictionary<(int Code, int Mask), (uint[] Pixels, string? Step)> _made = [];

    private TileLook(GameAssets assets, string map, MapTileFiles? files, string step, bool small)
    {
        var first = assets.Picture("mapicons");
        _tiles = new OverlandTiles(first.Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image);
        var canvas = new Canvas(new Screen());
        canvas.UsePalette(first);
        var unseasoned = (uint[])canvas.Screen.Palette.Clone();
        var month = Seasons.First(s => s.Step == step).Month;
        var background = SeasonPalette.Apply(new OverlandScreen.CanvasPaletteBytes(canvas), month, 1).Background;
        _colours = [.. canvas.Screen.Palette.Select(c => c | 0xFF000000u)];
        Ground = _colours[background];
        var sets = new MapTilesets(files is null ? new Dictionary<string, MapTileFiles>() : new Dictionary<string, MapTileFiles> { [map] = files });
        _tiles.UseMapTiles(sets.Of(map), MapSeasons.StepOf(month, 1), unseasoned);
        _pack = small ? HdPack.Empty : HdPack.Empty.WithLayer(sets.Full);
        (_small, _unseasoned) = (small, files is { FollowsPalette: true } ? unseasoned : null);
    }

    /// <summary>
    /// The tiles of the map <paramref name="map"/> (its full name) in a season, as large as the author made them or, with
    /// <paramref name="small"/>, as in the game's 320x200 picture. Null when the player's files cannot be read.
    /// </summary>
    public static TileLook? Of(GameFiles game, string map, MapTileFiles? files, string step, bool small)
    {
        try
        {
            return new TileLook(new GameAssets(game), map, files, step, small);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or KeyNotFoundException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    /// <summary>The colour of the bare ground in this season.</summary>
    public uint Ground { get; }

    /// <summary>
    /// The word of the season's file the author's picture comes from ("" for the one of all the year), or null: the game's own is drawn.
    /// </summary>
    public string? StepOf(int code, int mask) => Make(code, mask).Step;

    /// <summary>One tile, <see cref="Width"/> by <see cref="Height"/>, see-through where the ground is seen.</summary>
    public uint[] Tile(int code, int mask) => Make(code, mask).Pixels;

    private (uint[] Pixels, string? Step) Make(int code, int mask)
    {
        if (_made.TryGetValue((code, mask), out var made))
        {
            return made;
        }
        if (!_tiles.Draws(code))
        {
            return _made[(code, mask)] = (new uint[Width * Height], null);
        }
        var tile = _tiles.Tile(code, mask);
        // whose it is and of which season, the name of the drawing says (for the plain it may be the one picture that stands for all)
        var step = _tiles.OfMapNow is not { } of ? null : MapTileFiles.Steps.Prepend("").FirstOrDefault(s =>
            tile.AssetName == MapIcons.OfMap(of.Map, code, mask, s) || code == 0 && tile.AssetName == MapIcons.OfMap(of.Map, 0, MapTileFiles.Sheet - 1, s));
        var pixels = new uint[Width * Height];
        if (step is not null && !_small && _pack.Find(tile.AssetName!) is { } full)
        {
            Fit(full, pixels);
            if (_unseasoned is { } own && PaletteEffect.Of(tile.Pixels, own, _colours) is { } effect)
            {
                // (large pictures that turn with the game's colours: the game reckons their colours anew for each season, in this way)
                for (var i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = pixels[i] >> 24 == 0 ? pixels[i] : effect.Apply(i / Width * tile.Height / Height * tile.Width + i % Width * tile.Width / Width, pixels[i]);
                }
            }
        }
        else if (tile.Width == WorldMap.TileWidth)
        {
            for (var i = 0; i < pixels.Length; i++)
            {
                var colour = tile.Pixels[i / Width / Scale * tile.Width + i % Width / Scale];
                pixels[i] = colour == 0 ? 0 : _colours[colour];
            }
        }
        return _made[(code, mask)] = (pixels, step);
    }

    // a picture at a tile's size, the nearest of its points for each pixel: as the game's window draws it (MapLayerPainter), so that the
    // edges of the tiles look here as they do there
    private static void Fit(RgbaImage picture, uint[] pixels)
    {
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = picture.Argb[i / Width * picture.Height / Height * picture.Width + i % Width * picture.Width / Width];
        }
    }

    /// <summary>One tile on the ground, for a list; <paramref name="pale"/> shows it as not the author's.</summary>
    public ArgbImage On(int code, int mask, bool pale)
    {
        var pixels = new uint[Width * Height];
        Array.Fill(pixels, Ground);
        Put(pixels, Width, Height, Tile(code, mask), 0, 0);
        return new ArgbImage(Width, Height, pale ? [.. pixels.Select(Pale)] : pixels);
    }

    // half way to the page's own dark ground
    private static uint Pale(uint colour) => 0xFF000000u | (colour >> 1 & 0x7F7F7F) + 0x101112u;

    /// <summary>The size of a sample land's picture.</summary>
    public const int LandWidth = SampleLand.Columns * Width + Width / 2, LandHeight = (SampleLand.Rows * WorldMap.RowHeight + 8) * Scale;

    /// <summary>Where the picture of a square's tile begins in the sample land's picture.</summary>
    public static (int X, int Y) At(int column, int row) => WorldMap.PixelOf(column, row) is var (x, y) ? (x * Scale, y * Scale) : default;

    /// <summary>
    /// The square whose diamond a point of the sample land's picture is in, or null outside the land. The squares lie in rows of diamonds
    /// that reach into each other, each half a tile wide of its neighbours above and below.
    /// </summary>
    public static (int Column, int Row)? SquareAt(double x, double y)
    {
        (int, int)? best = null;
        var least = double.MaxValue;
        var middle = (int)(y / Scale / WorldMap.RowHeight) - 1;
        for (var row = middle - 1; row <= middle + 2; row++)
        {
            for (var column = (int)(x / Width) - 1; column <= (int)(x / Width) + 1; column++)
            {
                if (column is < 0 or >= SampleLand.Columns || row is < 0 or >= SampleLand.Rows)
                {
                    continue;
                }
                var (left, top) = At(column, row);
                var far = Math.Abs(x - left - Width / 2.0) / (Width / 2.0) + Math.Abs(y - top - Height / 2.0) / (4.0 * Scale);
                if (far <= 1 && far < least)
                {
                    (best, least) = ((column, row), far);
                }
            }
        }
        return best;
    }

    /// <summary>A sample land in these tiles, drawn row by row from the top as the game draws its map.</summary>
    public ArgbImage Land(SampleLand land)
    {
        var pixels = new uint[LandWidth * LandHeight];
        Array.Fill(pixels, Ground);
        for (var row = 0; row < SampleLand.Rows; row++)
        {
            for (var column = 0; column < SampleLand.Columns; column++)
            {
                var (code, mask) = land.Picture(column, row);
                var (x, y) = At(column, row);
                Put(pixels, LandWidth, LandHeight, Tile(code, mask), x, y);
            }
        }
        return new ArgbImage(LandWidth, LandHeight, pixels);
    }

    // one tile over what is there
    private static void Put(uint[] pixels, int width, int height, uint[] tile, int left, int top)
    {
        for (var y = 0; y < Height && top + y < height; y++)
        {
            for (var x = 0; x < Width && left + x < width; x++)
            {
                if (tile[y * Width + x] is var colour && colour >> 24 != 0)
                {
                    ref var under = ref pixels[(top + y) * width + left + x];
                    under = SmallMapPreview.Over(colour, under);
                }
            }
        }
    }
}
