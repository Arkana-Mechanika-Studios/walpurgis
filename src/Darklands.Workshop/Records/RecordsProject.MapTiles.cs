using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.RecordsPage;

/// <content>
/// The tiles of the mod's own maps (docs/MODS.md "Tiles of your own"): the files in a map's folder of tiles, changed here as everything else
/// is, by a step of the undo, and written with the next Save. A file nobody touched here is not held: it is read where it lies. One that was
/// touched is held in every moment of the undo by its content (<see cref="TileStore"/>), so that an Undo after a Save brings the picture
/// before it back.
/// </content>
// Not in the original: the Workshop's page of a map's tiles.
internal sealed partial class RecordsProject
{
    /// <summary>
    /// The name a map's folder of tiles gets here, and the word in world.json that names it.
    /// </summary>
    public const string TilesWord = "tiles";

    // the files touched so far, by their paths in the mod ("world/northland/tiles/PICS/MAPICONS.PIC#r14c15.png"), each with where its content
    // is kept, or null: there is none. It is never changed but replaced, as the undo keeps it
    private ImmutableSortedDictionary<string, string?> _tiles = TileStore.None;

    // the same files as they were last read from the disk or written there
    private readonly Dictionary<string, (string? Content, string Stamp)> _tilesOnDisk = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>What the last Save says of the tiles that others took the place of, or that were taken out.</summary>
    private readonly List<string> _tileWords = [];

    // ---- reading ----

    // the map a file in the mod is of
    private static string MapOfTile(string file) => file.Split('/')[1];

    private string OnDisk(string file) => Path.Combine(Folder, file);

    // what the disk has of a file, looked at once
    private string? TileOnDisk(string file)
    {
        if (!_tilesOnDisk.TryGetValue(file, out var known))
        {
            _tilesOnDisk[file] = known = (TileStore.Keep(OnDisk(file)), TileStamp(file));
        }
        return known.Content;
    }

    private string TileStamp(string file)
    {
        var there = new FileInfo(OnDisk(file));
        return there.Exists ? string.Create(CultureInfo.InvariantCulture, $"{there.Length}|{there.LastWriteTimeUtc.Ticks}") : "";
    }

    /// <summary>
    /// Looks at the files held once more. One that another program wrote since takes the place of what the disk had, in every moment of the
    /// undo: an Undo must not write back what is no longer there. What was changed here stays as it is here.
    /// </summary>
    private void SyncTiles()
    {
        foreach (var (file, (content, stamp)) in _tilesOnDisk.ToList())
        {
            // (a map that was taken out, or whose folder is away just now, says nothing of its files)
            if (!MapIds.Contains(MapOfTile(file)) || !Directory.Exists(MapFolder(MapOfTile(file))) || TileStamp(file) is var now && now == stamp)
            {
                continue;
            }
            string? read;
            try
            {
                read = TileStore.Keep(OnDisk(file));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                continue;       // (open in the program that writes it: looked at again)
            }
            _tilesOnDisk[file] = (read, now);
            if (read == content)
            {
                continue;
            }
            // (what was changed here is another content than the disk's was, and stays)
            TilesInEveryMoment(tiles => tiles.TryGetValue(file, out var held) && held == content ? tiles.SetItem(file, read) : tiles);
        }
    }

    // changes what each moment of the undo has of the tiles: what is held now, what was saved, and every step
    private void TilesInEveryMoment(Func<ImmutableSortedDictionary<string, string?>, ImmutableSortedDictionary<string, string?>> change)
    {
        RecordsState In(RecordsState state) => change(state.Tiles) is var tiles && ReferenceEquals(tiles, state.Tiles) ? state : state with { Tiles = tiles };
        _tiles = change(_tiles);
        (_saved, _recorded) = (In(_saved), In(_recorded));
        _checkedState = _checkedState is { } seen ? In(seen) : null;
        for (var i = 0; i < _undo.Count; i++)
        {
            _undo[i] = _undo[i] with { Before = In(_undo[i].Before) };
        }
        for (var i = 0; i < _redo.Count; i++)
        {
            _redo[i] = _redo[i] with { Before = In(_redo[i].Before) };
        }
        DropEmptySteps();
    }

    // the files that are here other than on the disk, each with its content here, or null: it is taken out
    private IEnumerable<KeyValuePair<string, string?>> ChangedTiles() => _tiles.Where(t => MapIds.Contains(MapOfTile(t.Key)) && t.Value != TileOnDisk(t.Key));

    // the same for the game's reader (ModManifest.Unsaved): where to read each, "" for one that is gone
    private IEnumerable<KeyValuePair<string, string>> UnsavedTiles() =>
        ChangedTiles().Select(t => new KeyValuePair<string, string>(t.Key, t.Value is null ? "" : TileStore.For(t.Value, t.Key)));

    // whether a Save has a tile to write or to take away
    private bool TilesChanged => ChangedTiles().Any();

    // why nothing may be written to a file of a map's tiles, or null: its folder leads out of the mod, to files that are not the mod's
    private string? LedElsewhere(string file) => ModLimits.LinkOnTheWay(Folder, file) is not { } link ? null
        : $"{link} is a link to something elsewhere, which is no part of the mod, and nothing is written there. Put a folder of the map's own in its place";

    // the files of a map's folder of tiles by name, length and time
    private IEnumerable<string> TilesStamp(string map)
    {
        var folder = TilesNamed(map) ?? TilesWord;
        var path = Path.Combine(MapFolder(map), folder);
        return !Directory.Exists(path) || ModLimits.LinkOnTheWay(Folder, $"{ModMapReader.Folder}/{map}/{folder}") is not null ? []
            : ModLimits.Files(path).Select(f => string.Create(CultureInfo.InvariantCulture, $"{map}/{f.Path}|{f.File.Length}|{f.File.LastWriteTimeUtc.Ticks}\n"));
    }

    // ---- changing ----

    // the folder world.json names, or null when it names none, or what is no name of a folder
    private string? TilesNamed(string map) =>
        _drafts.GetValueOrDefault(map)?.Json?[TilesWord] is JsonValue word && word.TryGetValue<string>(out var named) && ModLimits.IsName(named) ? named : null;

    /// <summary>The folder of a map's tiles, as world.json names it, or as it will be named once the first tile is there.</summary>
    public string TilesFolder(string map)
    {
        if (TilesNamed(map) is { } named)
        {
            return named;
        }
        // (a file of that name is something else)
        return Enumerable.Range(1, 99).Select(n => n == 1 ? TilesWord : string.Create(CultureInfo.InvariantCulture, $"{TilesWord}-{n}"))
            .First(name => !File.Exists(Path.Combine(MapFolder(map), name)));
    }

    /// <summary>
    /// Puts files into a map's folder of tiles, or takes them out: by their names in it ("PICS/MAPICONS.PIC#r14c15.png"), each with the file
    /// its content is taken from, or null for one that is taken out. All of it is one step of the undo, called <paramref name="label"/>; Save
    /// writes it. The first tile has the folder named in world.json, and the last one taken out takes the name out again. Returns why it was
    /// refused, or null.
    /// </summary>
    public string? ChangeTiles(string map, string label, IReadOnlyDictionary<string, string?> files)
    {
        AboutToChange();
        var folder = TilesFolder(map);
        string PathOf(string file) => $"{ModMapReader.Folder}/{map}/{folder}/{file}";
        if (files.Keys.Select(f => LedElsewhere(PathOf(f))).FirstOrDefault(why => why is not null) is { } elsewhere)
        {
            return $"Nothing was changed: {elsewhere}.";
        }
        var contents = new Dictionary<string, string?>();
        try
        {
            foreach (var (file, from) in files)
            {
                contents[PathOf(file)] = from is null ? null : TileStore.Keep(from) ?? throw new IOException($"{Path.GetFileName(from)} is not there");
                _ = TileOnDisk(PathOf(file));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"Nothing was changed: {e.Message}";
        }
        // what the disk has of them belongs to every moment before this one
        TilesInEveryMoment(tiles => tiles.AddRange(contents.Keys.Where(f => !tiles.ContainsKey(f)).Select(f => new KeyValuePair<string, string?>(f, TileOnDisk(f)))));
        var before = _tiles;
        return InOneStep(label, () =>
        {
            _tiles = _tiles.SetItems(contents);
            // (what the word says may be no name of a folder at all: with a tile there, it is mended)
            var json = _drafts.GetValueOrDefault(map)?.Json;
            var any = FilesOfTiles(map, folder).Any();
            if (any ? TilesNamed(map) == folder : json?.ContainsKey(TilesWord) != true)
            {
                return null;
            }
            var refused = EditMap(map, m => MapEdits.Tiles(m, any ? folder : null)).Refused;
            _tiles = refused is null ? _tiles : before;
            return refused;
        });
    }

    // the files in a map's folder of tiles as they stand here, by their names in it
    private IEnumerable<string> FilesOfTiles(string map, string folder)
    {
        var start = $"{ModMapReader.Folder}/{map}/{folder}/";
        var path = Path.Combine(MapFolder(map), folder);
        var there = !Directory.Exists(path) || ModLimits.LinkOnTheWay(Folder, start.TrimEnd('/')) is not null ? [] : ModLimits.Files(path).Select(f => f.Path);
        return there.Where(f => !_tiles.ContainsKey(start + f))
            .Concat(_tiles.Where(t => t.Value is not null && t.Key.StartsWith(start, StringComparison.OrdinalIgnoreCase)).Select(t => t.Key[start.Length..]));
    }

    // ---- writing ----

    /// <summary>
    /// Writes the tiles that are here other than on the disk. Each is written beside its place first; the ones that lose their place, and
    /// those taken out, go to the put-aside folder, for the author may have them nowhere else. When one cannot be written, all are as they
    /// were.
    /// </summary>
    private void WriteTiles(DateTime at)
    {
        _tileWords.Clear();
        _tilesWritten.Clear();
        // (a map whose folder is gone is written anew, and what is held of its tiles with it)
        foreach (var file in _tilesOnDisk.Keys.Where(f => MapIds.Contains(MapOfTile(f)) && !Directory.Exists(MapFolder(MapOfTile(f)))).ToList())
        {
            _tilesOnDisk[file] = (null, "");
        }
        var changed = ChangedTiles().Select(t => (File: t.Key, New: t.Value, Old: TileOnDisk(t.Key))).ToList();
        if (changed.Select(t => LedElsewhere(t.File)).FirstOrDefault(why => why is not null) is { } elsewhere)
        {
            throw new IOException($"{elsewhere}, and save again.");
        }
        foreach (var map in changed.GroupBy(t => MapOfTile(t.File)))
        {
            var done = new List<(string File, string? New, string? Old)>();
            var file = "";
            try
            {
                foreach (var tile in map.Where(t => t.New is not null))
                {
                    file = tile.File;
                    Directory.CreateDirectory(Path.GetDirectoryName(OnDisk(file))!);
                    Copy(tile.New!, OnDisk(file) + PartOfSave);
                }
                var aside = PutTilesAside(map.Key, [.. map.Where(t => t.Old is not null).Select(t => (t.File, t.Old!))], at);
                foreach (var tile in map)
                {
                    file = tile.File;
                    done.Add(tile);
                    if (tile.New is null)
                    {
                        File.Delete(OnDisk(file));
                    }
                    else
                    {
                        File.Move(OnDisk(file) + PartOfSave, OnDisk(file), overwrite: true);
                    }
                }
                if (aside is not null)
                {
                    _tileWords.Add(aside);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                foreach (var (put, _, old) in done)
                {
                    TryPutBack(OnDisk(put), old);
                }
                throw new IOException($"{file} cannot be written just now, so the map's tiles are as they were. Another program may have it open, or it is protected "
                    + $"against writing. Mend that, and save again. ({e.Message})", e);
            }
            finally
            {
                foreach (var part in map.Select(t => OnDisk(t.File) + PartOfSave).Where(File.Exists))
                {
                    TryDelete(part);
                }
            }
            foreach (var (put, content, old) in map)
            {
                _tilesOnDisk[put] = (content, TileStamp(put));
                ClearEmpty(Path.GetDirectoryName(OnDisk(put))!, MapFolder(map.Key));
                _tilesWritten.Add((put, old));
            }
        }
        // (a map's step back brings them back, and the Save after it writes them)
        _saved = _saved with { Tiles = _tiles };
    }

    // the tiles the Save that is under way has written, with what was there before
    private readonly List<(string File, string? Old)> _tilesWritten = [];

    // the tiles of the maps whose texts could not be written, as they were before this Save: the two are written together or not at all
    private void TilesBack()
    {
        foreach (var (file, old) in _tilesWritten.Where(t => _drafts[MapOfTile(t.File)] != _onDisk[MapOfTile(t.File)]))
        {
            if (old is not null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(OnDisk(file))!);
            }
            TryPutBack(OnDisk(file), old);
            ClearEmpty(Path.GetDirectoryName(OnDisk(file))!, MapFolder(MapOfTile(file)));
            // (one that could not be put back is looked at anew, and is what it is)
            _tilesOnDisk.Remove(file);
            _saved = _saved with { Tiles = _saved.Tiles.SetItem(file, TileOnDisk(file)) };
        }
        _tilesWritten.Clear();
    }

    // a file's content as it is kept, written by its name; it is the author's to change, whatever the first one was
    private static void Copy(string content, string to)
    {
        File.Copy(content, to, overwrite: true);
        File.SetAttributes(to, FileAttributes.Normal);
    }

    private static void TryPutBack(string path, string? content)
    {
        try
        {
            if (content is null)
            {
                File.Delete(path);
            }
            else
            {
                Copy(content, path);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // (it is written with the next Save: what the disk has is looked at anew)
        }
    }

    // the folders that are empty now, up to the map's own
    private static void ClearEmpty(string folder, string upTo)
    {
        while (folder.Length > upTo.Length && Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
        {
            Directory.Delete(folder);
            folder = Path.GetDirectoryName(folder)!;
        }
    }

    // the contents put aside since the mod was opened: once is enough
    private readonly HashSet<string> _tilesPutAside = new(StringComparer.Ordinal);

    // the tiles that lose their place, copied to a folder of their own by the names they had; what is said of it, or null: none was new
    private string? PutTilesAside(string map, IReadOnlyList<(string File, string Content)> old, DateTime at, bool saved = true)
    {
        var fresh = old.Where(o => !_tilesPutAside.Contains(o.Content)).ToList();
        if (fresh.Count == 0)
        {
            return null;
        }
        var folder = PutAsideCopy.ForTiles(Id, map, at);
        var start = $"{ModMapReader.Folder}/{map}/";
        foreach (var (file, content) in fresh)
        {
            var to = Path.Combine(folder, file[start.Length..]);
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            Copy(content, to);
        }
        _tilesPutAside.UnionWith(fresh.Select(f => f.Content));
        var (one, tiles) = (fresh.Count == 1, Counted.Of(fresh.Count, "tile"));
        return (saved ? $"{tiles} that {(one ? "is" : "are")} no longer on the map {map}" : $"{tiles} of the map {map} that {(one ? "was" : "were")} not saved")
            + $" {(one ? "is" : "are")} in {folder}.";
    }

    // the files are what is held
    private bool SavedTilesMatch() => _tiles.Where(t => MapIds.Contains(MapOfTile(t.Key))).All(t => TileStore.Keep(OnDisk(t.Key)) == t.Value);

    // ---- a map taken out, and the last handler ----

    // the tiles of a map changed here and not saved, written into the copy of its folder; the disk is known to have them so once it is back.
    // What the copy has of them, which may be another program's by now, goes to a folder of its own first: the mod's was the only one.
    // Returns what is said of that, or null
    private string? PutHeldTiles(string map, string to, DateTime at)
    {
        var start = $"{ModMapReader.Folder}/{map}/";
        string InCopy(string file) => Path.Combine(to, file[start.Length..]);
        var changed = _tiles.Where(t => t.Key.StartsWith(start, StringComparison.OrdinalIgnoreCase) && t.Value != TileOnDisk(t.Key))
            .Select(t => (File: t.Key, Content: t.Value, There: TileStore.Keep(InCopy(t.Key)))).ToList();
        var said = PutTilesAside(map, [.. changed.Where(t => t.There is not null && t.There != t.Content).Select(t => (t.File, t.There!))], at);
        foreach (var (file, content, _) in changed)
        {
            var path = InCopy(file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (content is null)
            {
                File.Delete(path);
            }
            else
            {
                Copy(content, path);
            }
            _tilesOnDisk[file] = (content, "");
        }
        return said;
    }

    /// <summary>
    /// The tiles of a map as the disk has them, in every moment of the undo: its files are read again, and what was changed here is gone. The
    /// pictures that were brought in and never saved go to the put-aside folder. Returns what is said of them, or "".
    /// </summary>
    private string TilesAsOnDisk(string map)
    {
        var changed = _tiles.Where(t => MapOfTile(t.Key) == map && t.Value != TileOnDisk(t.Key)).ToList();
        var said = PutTilesAside(map, [.. changed.Where(t => t.Value is not null).Select(t => (t.Key, t.Value!))], DateTime.Now, saved: false);
        TilesInEveryMoment(tiles => tiles.SetItems(tiles.Keys.Where(f => MapOfTile(f) == map).Select(f => new KeyValuePair<string, string?>(f, TileOnDisk(f))).ToList()));
        return said is null ? "" : " " + said;
    }

    // the list of the tiles that were touched, in a mod put aside: the taken out ones cannot be told from its files
    private const string TouchedTiles = "tiles-touched.json";

    private static void WriteTiles(string folder, RecordsState state)
    {
        if (state.Tiles.IsEmpty)
        {
            return;
        }
        foreach (var (file, content) in state.Tiles.Where(t => t.Value is not null))
        {
            var to = Path.Combine(folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            Copy(content!, to);
        }
        File.WriteAllText(Path.Combine(folder, TouchedTiles), new JsonArray([.. state.Tiles.Keys.Select(k => (JsonNode)k)]).ToJsonString());
    }

    // the tiles of a mod put aside, taken into this one
    private void TakeTiles(string folder)
    {
        var list = Path.Combine(folder, TouchedTiles);
        if (!File.Exists(list) || JsonNode.Parse(File.ReadAllText(list)) is not JsonArray touched)
        {
            return;
        }
        var contents = touched.Select(CardPhrases.Str).OfType<string>().Where(f => MapIds.Contains(MapOfTile(f)))
            .ToDictionary(f => f, f => TileStore.Keep(Path.Combine(folder, f)));
        TilesInEveryMoment(tiles => tiles.AddRange(contents.Keys.Where(f => !tiles.ContainsKey(f)).Select(f => new KeyValuePair<string, string?>(f, TileOnDisk(f)))));
        _tiles = _tiles.SetItems(contents);
    }
}
