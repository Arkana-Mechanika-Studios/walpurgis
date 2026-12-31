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

    private WorldMap _map;
    private readonly OverlandTiles _tiles;
    private readonly uint[] _colours, _unseasoned;
    private readonly uint _background;
    private string _own = "";
    private readonly Dictionary<(int Column, int Row), (WriteableBitmap Picture, long Seen)> _blocks = [];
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
    /// Forgets the blocks that show square (<paramref name="column"/>, <paramref name="row"/>) or one that takes its shape from it.
    /// </summary>
    public void Changed(int column, int row)
    {
        // the squares beside it choose their tile by it, and each tile reaches a row above and below its own
        for (var r = row - 2; r <= row + 2; r++)
        {
            for (var c = column - 2; c <= column + 2; c++)
            {
                if (c >= 0 && r >= 0)
                {
                    _blocks.Remove((c / BlockColumns, r / BlockRows));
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
                if (!_blocks.TryGetValue((column, row), out var block))
                {
                    // (one at least in every frame, or a busy machine would never come to an end)
                    if (Drawn > before && time.Elapsed.TotalMilliseconds > FrameMilliseconds)
                    {
                        Unfinished = true;
                        continue;
                    }
                    block.Picture = Make(column, row);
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
        for (var row = firstRow - 2; row < firstRow + BlockRows + 2; row++)
        {
            for (var column = firstColumn - 1; column <= firstColumn + BlockColumns; column++)
            {
                // past the edge the land goes on, as the game draws a mod's map
                var code = _map.CellGoingOn(column, row);
                if (!_tiles.Draws(code))
                {
                    continue;
                }
                var tile = code >= Terrain.FirstPlaceIcon ? _tiles.Icon(code) : _tiles.Tile(code, WorldMap.NeighbourMask(column, row, _map.CellGoingOn));
                // (counted from the block's first row, which is even: the rows above the land are odd and even like the others)
                var (x, y) = WorldMap.PixelOf(column - firstColumn, row - firstRow + BlockRows);
                Put(pixels, tile, x, y - BlockRows * WorldMap.RowHeight - TileAbove);
            }
        }
        return pixels;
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
