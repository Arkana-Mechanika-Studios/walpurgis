using System.Collections.Concurrent;

namespace Darklands.Content.Maps;

/// <summary>
/// What only the pictures themselves tell of a map's own tiles: one that cannot be read, one with nothing in it, a sheet without a clear
/// place. And how much memory they take, which hangs on what is clear. Asked by the mod check and by the Workshop, not when the game starts:
/// hundreds of files would have to be unpacked, and the game tells what it cannot read when it would draw it.
/// </summary>
// Not in the original: the 1.3 maps' own tiles.
public static class MapTileCheck
{
    /// <summary>
    /// The memory the pictures of one season may take before the author is told (they are kept as long as that season is seen).
    /// </summary>
    public const long AdvisedBytes = 64L * 1024 * 1024;

    /// <summary>
    /// How the program reads a PNG for this: its size and its pixels, alpha highest. Set by the hosts and the Workshop, whose PNG reader it
    /// is; null: the pictures are not opened.
    /// </summary>
    public static Func<string, (int Width, int Height, uint[] Argb)>? ReadPng { get; set; }

    // what was seen in the files looked at so far: the Workshop asks at every change of the mod
    private static readonly ConcurrentDictionary<(string Path, long Length, DateTime Written, bool Sheet), Seen> Known = new();

    // what a file is when it is opened: why it cannot be read, its size, and which of its tiles are clear (of a single picture the one)
    private sealed record Seen(string? Wrong, int Width, int Height, bool[] Clear);

    /// <summary>The warnings about the pictures of <paramref name="tiles"/>, each a sentence for the author.</summary>
    public static IReadOnlyList<MapFinding> Find(MapTileFiles tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        if (ReadPng is not { } read)
        {
            return [];
        }
        var files = tiles.Singles.Values.Select(f => (Path: f, Sheet: false)).Concat(tiles.Sheets.Values.Select(f => (Path: f, Sheet: true))).Distinct()
            .OrderBy(f => f.Path, StringComparer.Ordinal).ToList();
        var seen = files.AsParallel().AsOrdered().Select(f => (f.Path, f.Sheet, Look: Look(f.Path, f.Sheet, read))).ToList();
        var folder = Path.GetFileName(tiles.Folder);
        List<MapFinding> found = [];
        void Say(string words) => found.Add(new MapFinding($"the tiles in \"{folder}\": {words}", IsProblem: false) { Topic = MapTopic.Tiles });
        string Name(string file) => Path.GetRelativePath(tiles.Folder, file).Replace('\\', '/');
        foreach (var (path, _, look) in seen.Where(s => s.Look.Wrong is not null))
        {
            Say($"{Name(path)} cannot be read ({look.Wrong}); another picture, or the game's own, is drawn");
        }
        var empty = seen.Where(s => s is { Sheet: false, Look.Wrong: null } && s.Look.Clear[0]).Select(s => Name(s.Path)).ToList();
        if (empty.Count > 0)
        {
            Say($"{string.Join(", ", empty.Take(3))}{(empty.Count > 3 ? $" and {empty.Count - 3} more" : "")}: "
                + "nothing is in the picture, so nothing is drawn on its squares but the bare ground");
        }
        foreach (var (path, _, _) in seen.Where(s => s is { Sheet: true, Look.Wrong: null } && !s.Look.Clear.Contains(true)))
        {
            Say($"{Name(path)}: no place on the sheet is clear, so none of its {MapTileFiles.Sheet * MapTileFiles.Sheet} tiles is the game's; "
                + "leave clear (see-through) what you did not draw");
        }
        var most = MapTileFiles.Steps.Prepend(null).Max(step => Bytes(tiles, step));
        if (most > AdvisedBytes)
        {
            Say($"shown as large as they are, those of one season take {most / (1024 * 1024)} MB of memory, more than {AdvisedBytes / (1024 * 1024)}; "
                + "on the map a tile is seldom larger than 128x96");
        }
        return found;
    }

    /// <summary>
    /// The memory the pictures seen in a step of the year (null: summer) take when the window shows them as large as they are: each single
    /// one whole, and of a sheet the tiles that are seen. 0 when the pictures cannot be opened here.
    /// </summary>
    public static long Bytes(MapTileFiles tiles, string? step)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        if (ReadPng is not { } read)
        {
            return 0;
        }
        var looks = new Dictionary<(string, bool), Seen>();
        var shown = new HashSet<(string Path, int? Place)>();
        for (var code = 0; code < MapTileFiles.Codes; code++)
        {
            for (var mask = 0; mask < MapTileFiles.Sheet; mask++)
            {
                // the first that is there and not clear is the one that is seen
                if (tiles.For(code, mask, step).FirstOrDefault(p => Of(p.Path, p.OfSheet) is { Wrong: null } look && !(p.OfSheet && look.Clear[p.Place])) is { } first)
                {
                    shown.Add((first.Path, first.OfSheet ? first.Place : null));
                }
            }
        }
        return shown.Sum(s => Of(s.Path, s.Place is not null) is var look && s.Place is null ? 4L * look.Width * look.Height
            : 4L * (look.Width / MapTileFiles.Sheet) * (look.Height / MapTileFiles.Sheet));

        Seen Of(string path, bool sheet) => looks.TryGetValue((path, sheet), out var known) ? known : looks[(path, sheet)] = Look(path, sheet, read);
    }

    /// <summary>Whether every pixel of a rectangle is see-through: the tile is then left out of its sheet.</summary>
    public static bool IsClear(uint[] argb, int stride, (int X, int Y, int Width, int Height) part)
    {
        ArgumentNullException.ThrowIfNull(argb);
        for (var y = part.Y; y < part.Y + part.Height; y++)
        {
            for (var x = part.X; x < part.X + part.Width; x++)
            {
                if (argb[y * stride + x] >> 24 != 0)
                {
                    return false;
                }
            }
        }
        return true;
    }

    // what is in a file, looked at once
    private static Seen Look(string path, bool sheet, Func<string, (int Width, int Height, uint[] Argb)> read)
    {
        var file = new FileInfo(path);
        if (!file.Exists)
        {
            return new Seen("the file is not there", 0, 0, []);
        }
        return Known.GetOrAdd((path, file.Length, file.LastWriteTimeUtc, sheet), _ =>
        {
            try
            {
                var (width, height, argb) = read(path);
                var across = sheet ? MapTileFiles.Sheet : 1;
                var (w, h) = (width / across, height / across);
                return new Seen(null, width, height, [.. Enumerable.Range(0, across * across).Select(i => IsClear(argb, width, (i % across * w, i / across * h, w, h)))]);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                return new Seen(e.Message, 0, 0, []);
            }
        });
    }
}
