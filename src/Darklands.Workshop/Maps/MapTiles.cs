using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Darklands.Content;
using Darklands.Content.Formats.Graphics;
using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Simulation.Overland;
using Darklands.Workshop.MapPicker;

namespace Darklands.Workshop.Maps;

/// <summary>
/// The land of a map close up, in the game's own tiles from the player's own copy and in the colours of June: drawn in blocks of 16 squares
/// by 64 rows, each when it is first seen, and kept in memory while there is room. No block is ever written to a file. A square that changes
/// has only the blocks it touches drawn again.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed class MapTiles
{
    /// <summary>A block's size in squares, and in the game's pixels (it is as wide as it is high).</summary>
    public const int BlockColumns = 16, BlockRows = 64, BlockSide = BlockColumns * WorldMap.TileWidth;

    /// <summary>The blocks kept besides those in sight.</summary>
    private const int Kept = 40;

    /// <summary>The time a frame may spend on new blocks: the others come in the next ones, over the coloured picture.</summary>
    private const double FrameMilliseconds = 25;

    // a tile is 12 pixels high and a row 4: a square's tile begins a row above it and ends a row below
    private const int TileAbove = WorldMap.RowHeight;

    private const int June = 5;

    /// <summary>What lies over a square that cannot be picked (premultiplied ARGB).</summary>
    public const uint ShadeColour = 0xB0141418;

    private WorldMap _map;
    private readonly OverlandTiles _tiles;
    private readonly uint[] _colours, _unseasoned;
    private readonly uint _background;
    private string _own = "";
    private readonly Dictionary<(int Column, int Row), (WriteableBitmap Picture, long Seen)> _blocks = [];

    // the blocks to be drawn again: their old picture is shown until that is done, or the land would flicker under the brush
    private readonly HashSet<(int Column, int Row)> _old = [];
    private long _frame;

    private MapTiles(WorldMap map, GameAssets assets)
    {
        _map = map;
        var colours = assets.Picture("mapicons");
        _tiles = new OverlandTiles(colours.Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image);
        var canvas = new Canvas(new Screen());
        canvas.UsePalette(colours);
        _unseasoned = (uint[])canvas.Screen.Palette.Clone();
        var background = SeasonPalette.Apply(new OverlandScreen.CanvasPaletteBytes(canvas), June, 1).Background;
        _colours = [.. canvas.Screen.Palette.Select(c => c | 0xFF000000u)];
        _background = _colours[background];
    }

    /// <summary>The tiles of <paramref name="map"/>, or null when the player's files cannot be read: the coloured picture then stays.</summary>
    public static MapTiles? Of(WorldMap map, GameFiles files)
    {
        try
        {
            return new MapTiles(map, new GameAssets(files));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or KeyNotFoundException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    /// <summary>Another land of the same size; its changed squares are told one by one (<see cref="Changed"/>).</summary>
    public void Use(WorldMap map) => _map = map;

    /// <summary>
    /// Draws with the map's own tiles from now on (null: the game's alone). When they are others than before, or a file of them is, every
    /// block is drawn again.
    /// </summary>
    public void UseTiles(string map, MapTileFiles? files)
    {
        var signature = Signature(files);
        if (signature == _own)
        {
            return;
        }
        _own = signature;
        var sets = files is null ? MapTilesets.None : new MapTilesets(new Dictionary<string, MapTileFiles> { [map] = files });
        _tiles.UseMapTiles(sets.Of(map), MapSeasons.StepOf(June, 1), _unseasoned);
        _blocks.Clear();
        _old.Clear();
    }

    private Func<int, int, bool>? _shaded;

    /// <summary>
    /// Darkens the squares <paramref name="shaded"/> names, each as the diamond it is (null: none). It is asked for squares past the edge
    /// too.
    /// </summary>
    public void Shade(Func<int, int, bool>? shaded)
    {
        _shaded = shaded;
        _old.UnionWith(_blocks.Keys);
    }

    // what stands on a square besides what the map has there: the terrain or icon drawn, and a picture of the mod's own over it
    private readonly Dictionary<(int Column, int Row), (int Code, IndexedImage? Picture)> _stands = [];

    /// <summary>
    /// Puts a place on a square of the picture with the game's <paramref name="icon"/>, or with a picture of the mod's own from
    /// <paramref name="file"/>, when it can be read: then it stands on the land, as the game draws it.
    /// </summary>
    public void Stand(int column, int row, int icon, string? file)
    {
        if (_map.Has(column, row))
        {
            var own = file is null ? null : OwnMapPicture.Read(file, _unseasoned, ref _steady);
            _stands[(column, row)] = (own is null ? Terrain.PlaceIconCode(icon) : _map.TerrainCell(column, row), own);
            Changed(column, row);
        }
    }

    private IReadOnlyList<byte>? _steady;

    /// <summary>Whether a square shows a town's or a place's picture.</summary>
    public bool Shows(int column, int row) =>
        _map.Has(column, row) && (_stands.ContainsKey((column, row)) || _map.HasIcon(column, row) || _map.TerrainCell(column, row) == Terrain.City);

    /// <summary>
    /// The land painted and not put in place yet: a square's code, or null where the map says it. The icons of the places stay over it.
    /// </summary>
    public Func<int, int, int?>? Painted { get; set; }

    // what stands on a square; past the edge the land goes on, as the game draws a mod's map
    private int CellAt(int column, int row)
    {
        if (_stands.Count > 0 && _stands.TryGetValue((column, row), out var stand))
        {
            return stand.Code;
        }
        if (Painted is { } painted)
        {
            var (c, r) = (Math.Clamp(column, 0, _map.Width - 1), Math.Clamp(row, 0, _map.Height - 1));
            if (painted(c, r) is { } code && ((c, r) != (column, row) || !_map.HasIcon(c, r)))
            {
                return code;
            }
        }
        return _map.CellGoingOn(column, row);
    }

    /// <summary>
    /// What tells one state of a map's tiles from another: which files they are, how long and how old each is; empty for none.
    /// </summary>
    public static string Signature(MapTileFiles? files)
    {
        if (files is null)
        {
            return "";
        }
        static string Of(string path) => new FileInfo(path) is { Exists: true } file
            ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{path}|{file.Length}|{file.LastWriteTimeUtc.Ticks}\n") : path + "\n";
        return files.FollowsPalette + string.Concat(files.Singles.OrderBy(s => s.Key).Select(s => $"{s.Key}{Of(s.Value)}"))
            + string.Concat(files.Sheets.OrderBy(s => s.Key).Select(s => $"{s.Key}{Of(s.Value)}"));
    }

    /// <summary>How many blocks were drawn so far (the tests: a changed square draws only its own again).</summary>
    public int Drawn { get; private set; }

    /// <summary>How many frames were drawn so far (the tests: on a busy machine a frame asked for may come later).</summary>
    public long Frames => _frame;

    /// <summary>A block in sight was left for the next frame.</summary>
    public bool Unfinished { get; private set; }

    /// <summary>
    /// The same for many squares; more than there are in a few blocks, and all blocks are drawn again as they come in sight.
    /// </summary>
    public void Changed(IReadOnlyCollection<(int Column, int Row)> squares)
    {
        const int Many = 20 * BlockColumns * BlockRows;
        if (squares.Count > Many)
        {
            _old.UnionWith(_blocks.Keys);
            return;
        }
        foreach (var (column, row) in squares)
        {
            Changed(column, row);
        }
    }

    /// <summary>
    /// The blocks that show square (<paramref name="column"/>, <paramref name="row"/>), or one that takes its shape from it, are drawn again.
    /// </summary>
    public void Changed(int column, int row)
    {
        // the squares beside it choose their tile by it, and each tile reaches a row above and below its own
        for (var r = Math.Max(0, row - 2) / BlockRows; r <= (row + 2) / BlockRows; r++)
        {
            for (var c = Math.Max(0, column - 2) / BlockColumns; c <= (column + 2) / BlockColumns; c++)
            {
                if (_blocks.ContainsKey((c, r)))
                {
                    _old.Add((c, r));
                }
            }
        }
    }

    /// <summary>
    /// Draws the blocks in sight: <paramref name="offset"/> is where the map's corner is in the view, <paramref name="land"/> the part of the
    /// view the land covers.
    /// </summary>
    public void Draw(DrawingContext context, Point offset, double zoom, Rect land)
    {
        _frame++;
        Unfinished = false;
        var side = BlockSide * zoom;
        var before = Drawn;
        var time = Stopwatch.StartNew();
        using var clip = context.PushClip(land);
        for (var row = Block(land.Top - offset.Y); row <= Block(land.Bottom - offset.Y - 0.01); row++)
        {
            for (var column = Block(land.Left - offset.X); column <= Block(land.Right - offset.X - 0.01); column++)
            {
                var there = _blocks.TryGetValue((column, row), out var block);
                if (!there || _old.Contains((column, row)))
                {
                    // (one at least in every frame, or a busy machine would never come to an end)
                    if (Drawn == before || time.Elapsed.TotalMilliseconds <= FrameMilliseconds)
                    {
                        block.Picture = Make(column, row);
                        _old.Remove((column, row));
                    }
                    else
                    {
                        Unfinished = true;
                        if (!there)
                        {
                            continue;
                        }
                    }
                }
                _blocks[(column, row)] = (block.Picture, _frame);
                // whole pixels of the view, or thin lines of the ground would show between the blocks
                var (left, top) = (Math.Round(offset.X + column * side), Math.Round(offset.Y + row * side));
                context.DrawImage(block.Picture, new Rect(left, top, Math.Round(offset.X + (column + 1) * side) - left, Math.Round(offset.Y + (row + 1) * side) - top));
            }
        }
        foreach (var old in _blocks.Where(b => b.Value.Seen < _frame).OrderByDescending(b => b.Value.Seen).Skip(Kept).Select(b => b.Key).ToList())
        {
            _blocks.Remove(old);
            _old.Remove(old);
        }

        int Block(double at) => Math.Max(0, (int)Math.Floor(at / side));
    }

    private WriteableBitmap Make(int blockColumn, int blockRow)
    {
        Drawn++;
        var pixels = PixelsOf(blockColumn, blockRow);
        var picture = new WriteableBitmap(new PixelSize(BlockSide, BlockSide), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Opaque);
        using var frame = picture.Lock();
        for (var y = 0; y < BlockSide; y++)
        {
            Marshal.Copy((int[])(object)pixels, y * BlockSide, frame.Address + y * frame.RowBytes, BlockSide);
        }
        return picture;
    }

    /// <summary>The pixels of one block: every tile that reaches into it, row by row from the top as the map screen draws them.</summary>
    internal uint[] PixelsOf(int blockColumn, int blockRow)
    {
        var pixels = new uint[BlockSide * BlockSide];
        Array.Fill(pixels, _background);
        var (firstColumn, firstRow) = (blockColumn * BlockColumns, blockRow * BlockRows);
        Func<int, int, int> cell = CellAt;
        for (var row = firstRow - 2; row < firstRow + BlockRows + 2 + OwnAfterRows; row++)
        {
            for (var column = firstColumn - 1; column <= firstColumn + BlockColumns; column++)
            {
                var code = CellAt(column, row);
                if (!_tiles.Draws(code))
                {
                    continue;
                }
                var tile = code >= Terrain.FirstPlaceIcon ? _tiles.Icon(code) : _tiles.Tile(code, WorldMap.NeighbourMask(column, row, cell));
                // (counted from the block's first row, which is even: the rows above the land are odd and even like the others)
                var (x, y) = WorldMap.PixelOf(column - firstColumn, row - firstRow + BlockRows);
                Put(pixels, tile, x, y - BlockRows * WorldMap.RowHeight - TileAbove);
            }
            for (var column = firstColumn - 1; _stands.Count > 0 && column <= firstColumn + BlockColumns; column++)
            {
                if (_stands.GetValueOrDefault((column, row - OwnAfterRows)).Picture is { } own)
                {
                    // in the middle of its tile, its foot on the tile's (as OverlandMark)
                    var (x, y) = WorldMap.PixelOf(column - firstColumn, row - OwnAfterRows - firstRow + BlockRows);
                    Put(pixels, own, x + (WorldMap.TileWidth - own.Width) / 2, y - BlockRows * WorldMap.RowHeight - TileAbove + TileHeight - own.Height);
                }
            }
        }
        if (_shaded is { } shaded)
        {
            Darken(pixels, firstColumn, firstRow, shaded);
        }
        return pixels;
    }

    // a tile's height, and how many rows below its own are drawn before a place's own picture, which stays whole (as OverlandPage draws it)
    private const int TileHeight = 12, OwnAfterRows = 2;

    // the shade over the diamonds of the squares that have it, pixel by pixel
    private static void Darken(uint[] pixels, int firstColumn, int firstRow, Func<int, int, bool> shaded)
    {
        for (var i = 0; i < pixels.Length; i++)
        {
            // (a block begins with an even row, so its squares lie as the land's first ones do)
            var (column, row) = TileDiamond.SquareAt(i % BlockSide + 0.5, i / BlockSide + 0.5);
            if (shaded(firstColumn + column, firstRow + row))
            {
                pixels[i] = 0xFF000000u | Under(pixels[i], 16) | Under(pixels[i], 8) | Under(pixels[i], 0);
            }
        }

        static uint Under(uint land, int shift) => (land >> shift & 0xFF) * (255 - (ShadeColour >> 24)) / 255 + (ShadeColour >> shift & 0xFF) << shift;
    }

    // one tile, its colour 0 left as it is
    private void Put(uint[] pixels, IndexedImage tile, int left, int top)
    {
        // (a square of the plain without a picture, where others have one, is a single clear pixel)
        for (var y = Math.Max(0, -top); y < tile.Height && top + y < BlockSide; y++)
        {
            for (var x = Math.Max(0, -left); x < tile.Width && left + x < BlockSide; x++)
            {
                if (tile.Pixels[y * tile.Width + x] is not 0 and var colour)
                {
                    pixels[(top + y) * BlockSide + left + x] = _colours[colour];
                }
            }
        }
    }
}
