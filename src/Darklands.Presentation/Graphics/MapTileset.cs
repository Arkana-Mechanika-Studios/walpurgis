using Darklands.Content.Formats.Graphics;
using Darklands.Content.Maps;
using Darklands.Platform;

namespace Darklands.Presentation.Graphics;

/// <summary>
/// The tiles of its own that one map brings (docs/MODS.md "Tiles of your own"), made as the 320x200 picture needs them when a square with
/// them is first drawn, and kept: they are as small as the game's. The files are not. What the author left out it does not have: the caller
/// then draws the game's own, cut from the player's copy.
/// </summary>
/// <remarks>
/// Each has a name of its own on the screen (<see cref="MapIcons.OfMap"/>), which says the map and the season's file too. So a picture pack's
/// tile of the same kind of land never lies over it, nor this one over home's, and the renderer needs to know nothing of seasons: another
/// file is another picture.
/// </remarks>
// Not in the original: the 1.3 maps' own tiles.
public sealed class MapTileset
{
    private readonly string _map;
    private readonly MapTileFiles _files;
    private readonly Action<string>? _log;
    private readonly Dictionary<(MapTilePicture Picture, TileGeometry Geometry), IndexedImage?> _made = [];
    private readonly HashSet<string> _told = new(StringComparer.Ordinal);
    private readonly HashSet<string> _steps;
    private readonly Func<uint[], IReadOnlyList<byte>> _steady;

    internal MapTileset(string map, MapTileFiles files, Func<uint[], IReadOnlyList<byte>> steady, Action<string>? log) =>
        (_map, _files, _steady, _log, _steps) = (map, files, steady, log, [.. files.Singles.Keys.Select(k => k.Step), .. files.Sheets.Keys.Select(k => k.Step)]);

    /// <summary>The map's full name.</summary>
    public string Map => _map;

    /// <summary>Whether the pictures turn with the colours of the game's seasons, rather than by files of their own.</summary>
    public bool FollowsPalette => _files.FollowsPalette;

    /// <summary>Whether there is a picture for the plain, which the game itself draws none for.</summary>
    public bool HasPlain => _files.HasPlain;

    /// <summary>
    /// The step of the year whose files are seen in <paramref name="step"/>: itself, its season when only that has files, or null when the
    /// pictures are those of all the year. So a step without a file of its own is no change.
    /// </summary>
    public string? StepShown(string? step) => step is null || FollowsPalette ? null
        : _steps.Contains(step) ? step : _steps.Contains(MapSeasons.SeasonOf(step)) ? MapSeasons.SeasonOf(step) : null;

    /// <summary>
    /// The names of all pictures that may be seen in a step of the year: of the files for each kind of land the first that is there and, on a
    /// sheet, not clear.
    /// </summary>
    internal IReadOnlySet<string> Shown(TileGeometry geometry, string? step, uint[] palette)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < MapTileFiles.Codes * MapTileFiles.Sheet; i++)
        {
            foreach (var picture in _files.For(i / MapTileFiles.Sheet, i % MapTileFiles.Sheet, step))
            {
                // (a sheet is made as a whole when its first picture is asked for; a single picture need not be opened for this)
                if (picture.OfSheet && !_made.ContainsKey((picture, geometry)))
                {
                    Make(picture, geometry, palette);
                }
                if (!_made.TryGetValue((picture, geometry), out var made) || made is not null)
                {
                    names.Add(MapIcons.OfMap(_map, picture.Code, picture.Mask, picture.Step));
                    break;
                }
            }
        }
        return names;
    }

    /// <summary>
    /// The map's own picture of a kind of land, at the size <paramref name="geometry"/> gives a square, in colours of
    /// <paramref name="palette"/> (the map's, before any season); null where the author has none that can be drawn.
    /// </summary>
    public IndexedImage? Find(int code, int mask, TileGeometry geometry, string? step, uint[] palette)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(palette);
        foreach (var picture in _files.For(code, mask, step))
        {
            if (!_made.TryGetValue((picture, geometry), out var made))
            {
                Make(picture, geometry, palette);
                made = _made[(picture, geometry)];
            }
            if (made is not null)
            {
                // (told each time it is taken into use: the same name may last have been drawn at another size of the squares, or from an
                //   earlier state of its file)
                ScreenOwners.ReplacePixels(ScreenOwners.IdOf(made.AssetName, made.Width, made.Height), made.Width, made.Height, made.Pixels);
                return made;
            }
        }
        return null;
    }

    // makes a picture, null for one that cannot be read or is clear; of a sheet all its pictures at once, so that the sheet itself, which may
    //   take fifty megabytes, need not be kept until the last of them has been seen
    private void Make(MapTilePicture picture, TileGeometry geometry, uint[] palette)
    {
        var parts = !picture.OfSheet ? [picture]
            : Enumerable.Range(0, MapTileFiles.Sheet * MapTileFiles.Sheet).Select(i => picture with
            {
                Code = picture.Code / MapTileFiles.Sheet * MapTileFiles.Sheet + i / MapTileFiles.Sheet, Mask = i % MapTileFiles.Sheet,
            }).ToArray();
        var made = new IndexedImage?[parts.Length];
        if (Open(picture.Path) is var (width, height, argb))
        {
            // with files for the seasons only the colours no season touches; else all, which then turn with the game's own land: of two that
            // look the same in summer the one that turns (the first of equals is taken, MapPicture.Reduce)
            var steady = _steady(palette);
            IReadOnlyList<byte> colours = FollowsPalette ? [.. Enumerable.Range(1, palette.Length - 1).Select(i => (byte)i).Except(steady), .. steady] : steady;
            Parallel.For(0, parts.Length, i =>
            {
                if ((picture.OfSheet ? Part(argb, width, PartOf(parts[i]).On(width, height)) : (width, height, argb)) is var (w, h, own))
                {
                    made[i] = new IndexedImage(geometry.CellWidth, geometry.CellHeight,
                        MapPicture.Reduce(w, h, own, (geometry.CellWidth, geometry.CellHeight), palette, colours),
                        MapIcons.OfMap(_map, parts[i].Code, parts[i].Mask, parts[i].Step));
                }
            });
        }
        for (var i = 0; i < parts.Length; i++)
        {
            _made[(parts[i], geometry)] = made[i];
        }
    }

    // one place of a sheet; null when nothing is there
    private static (int Width, int Height, uint[] Argb)? Part(uint[] argb, int stride, (int X, int Y, int Width, int Height) part)
    {
        if (MapTileCheck.IsClear(argb, stride, part))
        {
            return null;
        }
        var cut = new uint[part.Width * part.Height];
        for (var y = 0; y < part.Height; y++)
        {
            Array.Copy(argb, (part.Y + y) * stride + part.X, cut, y * part.Width, part.Width);
        }
        return (part.Width, part.Height, cut);
    }

    private (int Width, int Height, uint[] Argb)? Open(string path)
    {
        try
        {
            return ModPictures.ReadImage?.Invoke(path) ?? throw new InvalidDataException("this program has no PNG reader");
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            if (_told.Add(path))
            {
                _log?.Invoke($"{_map}: its tile {Path.GetFileName(path)} cannot be shown: {e.Message}; the game's own is drawn");
            }
            return null;
        }
    }

    /// <summary>Where a picture is on its sheet.</summary>
    internal static SheetPart PartOf(MapTilePicture picture) => new(picture.Column, picture.Row, MapTileFiles.Sheet, MapTileFiles.Sheet);
}

/// <summary>The tiles of the played mods' maps, by the map's full name.</summary>
// Not in the original: the 1.3 maps' own tiles.
public sealed class MapTilesets(IReadOnlyDictionary<string, MapTileFiles> files, Action<string>? log = null)
{
    private readonly Dictionary<string, MapTileset> _sets = new(StringComparer.Ordinal);
    private IReadOnlyList<byte>? _steady;

    /// <summary>No map has tiles of its own.</summary>
    public static MapTilesets None { get; } = new(new Dictionary<string, MapTileFiles>());

    /// <summary>The tiles of the map of that full name; null at home (a null name) and for a map without any.</summary>
    public MapTileset? Of(string? map)
    {
        if (map is null || !files.TryGetValue(map, out var its))
        {
            return null;
        }
        if (!_sets.TryGetValue(map, out var set))
        {
            _sets[map] = set = new MapTileset(map, its, palette => _steady ??= MapPicture.SteadyColours(palette), log);
        }
        return set;
    }

    /// <summary>
    /// The pictures as large as they were made, by the names their drawings have on the screen: what a host lays over the small ones.
    /// </summary>
    public IEnumerable<LayerPicture> Full =>
        from map in files
        from picture in map.Value.All
        select new LayerPicture(MapIcons.OfMap(map.Key, picture.Code, picture.Mask, picture.Step), picture.Path, picture.OfSheet ? MapTileset.PartOf(picture) : null)
        {
            WhenShown = true,
        };
}
