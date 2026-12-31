using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Darklands.Content.Maps;

/// <summary>
/// Reads the folder of a map's own tiles (<c>tiles</c> in world.json): what its files are by their names, and their sizes by their first
/// bytes. Whatever is wrong is a warning, never a problem: the game's own tile stands in, and the map is played.
/// </summary>
/// <remarks>
/// The folder is a picture pack's, so that one somebody has drawn can be used as it is: what a pack may hold besides the land is passed over
/// with a word.
/// </remarks>
// Not in the original: the 1.3 maps' own tiles.
public static partial class MapTileReader
{
    /// <summary>The smallest size of one tile that loses nothing, which is the game's.</summary>
    public const int Width = 16, Height = 12;

    /// <summary>The largest file of a single tile, a side.</summary>
    public const int MostSide = 512;

    /// <summary>How many times larger than the game's a whole sheet may be.</summary>
    public const int MostSheetScale = 16;

    /// <summary>The pictures looked at: more than a pack for everything in the game has.</summary>
    public const int MostFiles = 20_000;

    private const string NotUsed = "is not used", OnlyFirst = "only the first", NotRead = "cannot be read";

    /// <summary>
    /// Whether a warning says that something which may well be a picture of the land was left out: too large, open in another program, or
    /// past the most files looked at.
    /// </summary>
    public static bool LeavesOut(MapFinding finding)
    {
        ArgumentNullException.ThrowIfNull(finding);
        return new[] { NotUsed, OnlyFirst, NotRead }.Any(words => finding.Words.Contains(words, StringComparison.Ordinal));
    }

    // how far from 4 to 3 a picture may be before it is told
    private const double ShapeTolerance = 0.05;

    // how many names a warning says before it only counts
    private const int NamesSaid = 3;

    private const string Manifest = "pack.json";

    // PICS/MAPICONS.PIC#R9C0.WINTER: the sheet, then the row and column of one picture, then when it is seen
    [GeneratedRegex(@"^PICS/(?<sheet>MAPICONS|MAPICON2)\.PIC(#R(?<row>0|[1-9]\d?)C(?<column>0|[1-9]\d?))?(\.(?<step>[A-Z0-9]+))?$")]
    private static partial Regex Name();

    // the sizes read so far: the Workshop reads the same folder at every change of the mod
    private static readonly ConcurrentDictionary<(string Path, long Length, DateTime Written), ((int Width, int Height)? Size, string? Problem)> Known = new();

    /// <summary>
    /// The tiles in the folder <paramref name="name"/> of the map's own, or null when there are none to use.
    /// </summary>
    /// <param name="modFolder">The mod's folder.</param>
    /// <param name="mapFolder">The map's in it, "world/northland".</param>
    /// <param name="name">What world.json says.</param>
    /// <param name="found">Takes the warnings.</param>
    /// <param name="unsaved">Files to read in place of the folder's (<see cref="ModManifest.Unsaved"/>), or null.</param>
    public static MapTileFiles? Read(string modFolder, string mapFolder, JsonElement name, MapFindings found, IReadOnlyDictionary<string, string>? unsaved = null)
    {
        ArgumentNullException.ThrowIfNull(found);
        if (ModLimits.TextOf(name) is not { } folder || !ModLimits.IsName(folder))
        {
            found.Warning("\"tiles\" must be the name of a folder in the map's folder, without a dot or a space at its end; the land is drawn with the game's own tiles");
            return null;
        }
        if (ModLimits.LinkOnTheWay(modFolder, $"{mapFolder}/{folder}") is { } link)
        {
            found.Warning($"{link} is a link, and the game never follows one; the land is drawn with the game's own tiles");
            return null;
        }
        var path = Path.Combine(modFolder, mapFolder, folder);
        var start = $"{mapFolder}/{folder}/";
        var held = (unsaved ?? new Dictionary<string, string>()).Where(u => u.Key.StartsWith(start, StringComparison.Ordinal))
            .ToDictionary(u => u.Key[start.Length..], u => u.Value, StringComparer.OrdinalIgnoreCase);
        var there = Directory.Exists(path) || held.Values.Any(v => v.Length > 0);
        var called = InAnotherCase(Path.Combine(modFolder, mapFolder), folder);
        if (called is not null)
        {
            found.Warning($"the folder of the tiles is called \"{called}\", and \"tiles\" says \"{folder}\": {CaseMatters}");
        }
        if (!there)
        {
            if (called is null)
            {
                found.Warning($"the folder of the tiles, \"{folder}\", is not in the map's folder; the land is drawn with the game's own tiles");
            }
            return null;
        }
        var reading = new Reading(path, folder, found, held);
        return reading.Done();
    }

    /// <summary>
    /// The tiles in any folder, a picture pack's too, or null when it has none: for the Workshop, which copies them into a map.
    /// </summary>
    public static MapTileFiles? ReadFolder(string folder, MapFindings found)
    {
        ArgumentNullException.ThrowIfNull(found);
        return new Reading(folder, Path.GetFileName(folder), found, new Dictionary<string, string>()).Done();
    }

    // Windows finds a file whatever capitals it is asked for with; elsewhere it must be written as it is called
    private const string CaseMatters = "write both the same, capitals too, or a player on Linux does not see them";

    // what a folder's file or folder is really called, when only its capitals are other than those of the name; null when it is called so
    private static string? InAnotherCase(string folder, string name)
    {
        try
        {
            var called = new DirectoryInfo(folder).EnumerateFileSystemInfos().Select(e => e.Name).Where(n => n.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
            return called.Contains(name) ? null : called.FirstOrDefault();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// The pictures (.png) among some files by the names a pack gives them, which know no capitals; of two that are the same but for capitals
    /// (on Linux both can be there) the first, and the others apart.
    /// </summary>
    /// <param name="files">Paths in the folder, with <c>/</c>, in order.</param>
    internal static (Dictionary<string, string> Files, List<string> Twins) ByName(IEnumerable<string> files)
    {
        var (named, twins) = (new Dictionary<string, string>(StringComparer.Ordinal), new List<string>());
        foreach (var file in files)
        {
            if (!named.TryAdd(Key(file[..^4]), file))
            {
                twins.Add(file);
            }
        }
        return (named, twins);
    }

    private static string Key(string asset) => asset.Replace('\\', '/').ToUpperInvariant();

    /// <summary>
    /// The size of a picture that can be used, one tile or a whole sheet; null with the reason in words otherwise. Reads only the first
    /// bytes.
    /// </summary>
    public static (int Width, int Height)? Size(string path, bool sheet, out string? problem)
    {
        var file = new FileInfo(path);
        ((int Width, int Height)? Size, string? Problem) read;
        if (!file.Exists)
        {
            problem = "the file is not there";
            return null;
        }
        if (!Known.TryGetValue((path, file.Length, file.LastWriteTimeUtc), out read))
        {
            read = (PngHeader.Size(path, out var why), why);
            Known[(path, file.Length, file.LastWriteTimeUtc)] = read;
        }
        problem = read.Problem;
        if (read.Size is not var (width, height))
        {
            return null;
        }
        const int sheetWidth = MapTileFiles.Sheet * Width, sheetHeight = MapTileFiles.Sheet * Height;
        if (sheet && (width < sheetWidth || width % sheetWidth != 0 || width / sheetWidth > MostSheetScale || height * sheetWidth != width * sheetHeight))
        {
            problem = $"it is {width}x{height}; a whole sheet is {sheetWidth}x{sheetHeight}, or 2, 3 and up to {MostSheetScale} times as large";
            return null;
        }
        if (!sheet && (width < 1 || height < 1 || width > MostSide || height > MostSide))
        {
            problem = $"it is {width}x{height}; the most for one tile is {MostSide}x{MostSide}";
            return null;
        }
        return (width, height);
    }

    // one reading of a folder; held: the files that stand in for some of its own, by their names in it, "" for one that is gone
    private sealed class Reading(string path, string shown, MapFindings found, IReadOnlyDictionary<string, string> held)
    {
        // where each file is read, by its name in the folder, and the other way round for those that are elsewhere
        private string FileOf(string name) => held.TryGetValue(name, out var elsewhere) ? elsewhere : Path.Combine(path, name);
        private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _files = new(StringComparer.Ordinal);
        private readonly Dictionary<(int Code, int Mask, string Step), string> _singles = [];
        private readonly Dictionary<(int Sheet, string Step), string> _sheets = [];
        private readonly Dictionary<string, (int Width, int Height)> _sizes = new(StringComparer.Ordinal);
        // the paths of all files in the folder as they are written there, whatever they are
        private readonly HashSet<string> _there = new(StringComparer.Ordinal);
        private bool _palette, _onlyTurns;

        public MapTileFiles? Done()
        {
            List();
            ReadManifest();
            Sort();
            if (_singles.Count + _sheets.Count == 0)
            {
                Say("it has no picture of a kind of land, by the names of a picture pack (PICS/MAPICONS.PIC#r9c0.png); the land is drawn with the game's own tiles");
                return null;
            }
            var files = new MapTileFiles(path, _palette) { Singles = _singles, Sheets = _sheets, Names = _names, ManifestOnlyTurns = _onlyTurns };
            Judge(files);
            return files;
        }

        private void Say(string words) => found.Warning($"the tiles in \"{shown}\": {words}");

        // the first names of some files, and how many more there are
        private string Named(IReadOnlyCollection<string> files) => Listed([.. files.Select(NameOf)]);

        private string NameOf(string file) => _names.GetValueOrDefault(file) ?? Path.GetRelativePath(path, file).Replace('\\', '/');

        private static string Listed(IReadOnlyCollection<string> names) => string.Join(", ", names.Order(StringComparer.Ordinal).Take(NamesSaid))
            + (names.Count > NamesSaid ? $" and {(names.Count - NamesSaid).ToString(CultureInfo.InvariantCulture)} more" : "");

        // the pictures by the names a pack gives them; a link is never followed
        private void List()
        {
            try
            {
                _there.UnionWith(ModLimits.Files(path).Select(f => f.Path).Where(f => !held.ContainsKey(f)));
                foreach (var (name, elsewhere) in held.Where(h => h.Value.Length > 0))
                {
                    _there.Add(name);
                    _names[elsewhere] = name;
                }
                var pictures = _there.Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal).ToList();
                if (pictures.Count > MostFiles)
                {
                    Say($"there are {pictures.Count.ToString(CultureInfo.InvariantCulture)} pictures in it, and {OnlyFirst} "
                        + $"{MostFiles.ToString(CultureInfo.InvariantCulture)} by their names are looked at");
                }
                var (named, twins) = ByName(pictures.Take(MostFiles));
                foreach (var (key, file) in named)
                {
                    _files[key] = FileOf(file);
                }
                if (twins.Count > 0)
                {
                    Say($"{Listed(twins)}: there is another file of the same name but for its capitals, which is used");
                }
                if (ModLimits.Links(path) is { Count: > 0 } links)
                {
                    Say($"{Listed(links)}: {(links.Count == 1 ? "a link, which" : "links, which")} the game never follows; passed over");
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Say($"the folder {NotRead} ({e.Message})");
            }
        }

        // the folder's pack.json: names for files, and how the pictures follow the seasons
        private void ReadManifest()
        {
            var file = FileOf(Manifest);
            if (_there.FirstOrDefault(f => f.Equals(Manifest, StringComparison.OrdinalIgnoreCase)) is { } called && !_there.Contains(Manifest))
            {
                Say($"{called} must be called {Manifest}, in small letters, or a player on Linux sees the tiles without what it says");
            }
            if (!File.Exists(file) || new FileInfo(file).LinkTarget is not null)
            {
                return;
            }
            try
            {
                if (ModLimits.TextFileProblem(file) is { } tooLarge)
                {
                    Say(tooLarge);
                    return;
                }
                using var document = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    Say($"{Manifest} must be an object; it is passed over");
                    return;
                }
                if (document.RootElement.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Object)
                {
                    foreach (var asset in assets.EnumerateObject())
                    {
                        Take(asset);
                    }
                }
                if (document.RootElement.TryGetProperty("map", out var map) && map.ValueKind == JsonValueKind.Object)
                {
                    ReadMap(map);
                    _onlyTurns = document.RootElement.EnumerateObject().All(p => p.NameEquals("map")) && map.EnumerateObject().All(p => p.NameEquals("seasons"));
                }
            }
            // (InvalidOperationException: half a letter where a name should be, which is good JSON and no text)
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                Say($"{Manifest} cannot be read ({e.Message}); it is passed over");
            }
        }

        // "PICS\\MAPICONS.PIC#r9c0": "woods.png": a file of the folder, whatever it is called
        private void Take(JsonProperty asset)
        {
            var file = ModLimits.TextOf(asset.Value) ?? "";
            if (!ModLimits.IsSafeRelative(file) || !file.Split('/', '\\').All(part => part == "." || ModLimits.IsName(part))
                || ModLimits.LinkOnTheWay(path, file.Replace('\\', '/')) is not null)
            {
                Say($"{Manifest}: \"{asset.Name}\" must name a file in the folder");
            }
            else if (!_there.Contains(Written(file)) && !File.Exists(FileOf(Written(file))))
            {
                Say($"{Manifest}: \"{asset.Name}\": the file \"{file}\" is not there");
            }
            else
            {
                // (the file no longer stands for what it is called, as in a pack it may; what it is named for here comes first)
                var written = Written(file);
                _files[Key(asset.Name)] = FileOf(written);
                if (!_there.Contains(written) && _there.FirstOrDefault(f => f.Equals(written, StringComparison.OrdinalIgnoreCase)) is { } called)
                {
                    Say($"{Manifest}: \"{asset.Name}\": the file is called \"{called}\", not \"{file}\": {CaseMatters}");
                }
            }
        }

        // a file's name in the folder as pack.json gives it, without a "./" and with "/"
        private string Written(string file) => Path.GetRelativePath(path, Path.GetFullPath(Path.Combine(path, file))).Replace('\\', '/');

        private void ReadMap(JsonElement map)
        {
            if (map.TryGetProperty("seasons", out var seasons))
            {
                _palette = ModLimits.TextOf(seasons) == "palette";
                if (!_palette && ModLimits.TextOf(seasons) != "files")
                {
                    Say($"{Manifest}: \"seasons\" is \"files\" or \"palette\"; it is taken as \"files\"");
                }
            }
            var sizes = map.EnumerateObject().Select(p => p.Name).Where(n => n is "tile" or "rowStep" or "oddShift" or "party").ToList();
            if (sizes.Count > 0)
            {
                Say($"{Manifest}: {string.Join(", ", sizes.Select(s => $"\"{s}\""))} {(sizes.Count == 1 ? "is" : "are")} passed over: "
                    + "how large the squares are is the player's choice");
            }
        }

        // which picture each file is
        private void Sort()
        {
            List<string> party = [], unknown = [], other = [];
            foreach (var (key, file) in _files.OrderBy(f => f.Key, StringComparer.Ordinal))
            {
                var name = Name().Match(key);
                var step = name.Groups["step"].Value.ToLowerInvariant();
                if (!name.Success || step.Length > 0 && !MapTileFiles.Steps.Contains(step))
                {
                    (key.StartsWith("PICS/CHARICON.PIC", StringComparison.Ordinal) ? party
                        : key.StartsWith("PICS/MAPICON", StringComparison.Ordinal) ? unknown : other).Add(file);
                    continue;
                }
                var sheet = name.Groups["sheet"].Value == "MAPICONS" ? 0 : 1;
                var single = name.Groups["row"].Success;
                var (row, column) = single ? (Number(name, "row"), Number(name, "column")) : (0, 0);
                if (row >= MapTileFiles.Sheet || column >= MapTileFiles.Sheet)
                {
                    unknown.Add(file);
                }
                else if (Size(file, !single, out var problem) is not { } size)
                {
                    Say($"{Named([file])} {NotUsed}: {problem}");
                }
                else
                {
                    _sizes[file] = size;
                    if (single)
                    {
                        _singles[(sheet * MapTileFiles.Sheet + row, column, step)] = file;
                    }
                    else
                    {
                        _sheets[(sheet, step)] = file;
                    }
                }
            }
            if (unknown.Count > 0)
            {
                Say($"{Named(unknown)}: no tile has this name; it is #r and a row of 0 to 15, c and a column of 0 to 15, and then perhaps a season "
                    + $"(.{string.Join(", .", MapTileFiles.Steps)})");
            }
            if (party.Count > 0)
            {
                Say($"{Named(party)}: the party's figure is the same in every land; passed over");
            }
            if (other.Count > 0)
            {
                Say($"{Named(other)}: not a picture of the land; passed over (a picture pack can bring it)");
            }
            if (File.Exists(Path.Combine(path, "travel-art.json")))
            {
                Say("travel-art.json is a picture pack's; passed over");
            }
        }

        private static int Number(Match name, string group) => int.Parse(name.Groups[group].Value, CultureInfo.InvariantCulture);

        // what the author may not have meant so
        private void Judge(MapTileFiles files)
        {
            var single = _singles.Values.Distinct().ToList();
            Tell(single.Where(f => _sizes[f] is var (w, h) && Math.Abs((double)w * Height / (h * Width) - 1) > ShapeTolerance),
                "a tile is 4 wide to 3 high, as 64x48: another shape is stretched to it");
            Tell(single.Where(f => _sizes[f] is var (w, h) && (w < Width || h < Height)), $"smaller than a square of the map ({Width}x{Height})");
            var seasonal = _singles.Where(s => s.Key.Step.Length > 0).ToList();
            if (_palette)
            {
                Tell([.. seasonal.Select(s => s.Value), .. _sheets.Where(s => s.Key.Step.Length > 0).Select(s => s.Value)],
                    "the pictures turn with the game's colours (\"seasons\": \"palette\"), so the files for a season are never shown");
            }
            else
            {
                Tell([.. seasonal.Where(s => !files.For(s.Key.Code, s.Key.Mask, null).Any()).Select(s => s.Value),
                    .. _sheets.Where(s => s.Key.Step.Length > 0 && !_sheets.ContainsKey((s.Key.Sheet, ""))).Select(s => s.Value)],
                    "there is no picture for the rest of the year, when the game's own tile is drawn");
            }
            if (files.HasPlain && !files.For(0, MapTileFiles.Sheet - 1, null).Any())
            {
                Say("the plain has no picture PICS/MAPICONS.PIC#r0c15.png, which stands wherever another of the plain's is missing: there the plain is bare");
            }

            void Tell(IEnumerable<string> which, string words)
            {
                var some = which.Distinct().ToList();
                if (some.Count > 0)
                {
                    Say($"{Named(some)}: {words}");
                }
            }
        }
    }
}
