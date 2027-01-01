using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Content.Maps;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The changes to the mod's own maps: the texts of each map's two files are held as a draft (<see cref="MapDraft"/>), each edit
/// (<see cref="MapEdits"/>) makes another, a step of the undo, and Save writes those that differ from the disk. The land is often open in a
/// text editor beside the Workshop: a file changed there is taken over, or, when the same map was changed here too, nothing is written until
/// the modder has said which to keep.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed partial class RecordsProject
{
    // the maps' texts with the changes not saved yet, and as they were last read from the disk or written there, by the maps' codes. The
    // first is never changed but replaced, as the undo history keeps it
    private IReadOnlyDictionary<string, MapDraft> _drafts = new Dictionary<string, MapDraft>();
    private readonly Dictionary<string, MapDraft> _onDisk = [];

    // the texts another program wrote over a map that is changed here too; and each map's two files by length and time, when last looked at
    private readonly Dictionary<string, MapDraft> _elsewhere = [];
    private readonly Dictionary<string, string> _draftStamps = [];

    // the maps a file of which cannot be read just now, with its name; and how often each map was read again because another program changed
    // it
    private readonly Dictionary<string, string> _notRead = [];
    private readonly Dictionary<string, int> _mapReads = [];

    // the codes each map's file had when it was last read or written without a mistake in it
    private readonly Dictionary<string, IReadOnlyList<string>> _codesRead = [];

    /// <summary>The maps whose files were changed in another program while they are changed here too: Save waits for a choice.</summary>
    public IReadOnlyCollection<string> MapsChangedElsewhere => _elsewhere.Keys;

    /// <summary>
    /// The maps one of whose files, named here, cannot be read just now: another program has it open, or it was moved away. They are held as
    /// they were read last, with their undo, and looked at again each time.
    /// </summary>
    public IReadOnlyDictionary<string, string> MapsNotRead => _notRead;

    /// <summary>
    /// Why the files of a map as another program wrote them cannot be read at all (one is too large now), or null: they can, or nothing is to
    /// be chosen.
    /// </summary>
    public string? NeverReadElsewhere(string id) => _elsewhere.GetValueOrDefault(id)?.NeverRead;

    /// <summary>
    /// How often the texts of a map were taken anew from the disk: what was known of it by a number may be another town or place since.
    /// </summary>
    public int MapReads(string id) => _mapReads.GetValueOrDefault(id);

    // ---- reading ----

    // the texts of every map the mod names, as the disk has them now where nothing is changed here
    private void SyncDrafts()
    {
        BringBackMaps();
        SyncTiles();
        foreach (var id in MapIds)
        {
            var held = _drafts.GetValueOrDefault(id);
            if (held is not null && _elsewhere.TryGetValue(id, out var theirs) && held.SameFiles(_onDisk[id]))
            {
                // the changes made here were undone: there is nothing to choose any more
                TakeDraft(id, theirs);
                continue;
            }
            if (held is not null && _elsewhere.TryGetValue(id, out var same) && held.SameFiles(same))
            {
                // (or they say here what the files say: the steps to and from it stay)
                _elsewhere.Remove(id);
                (_onDisk[id], _saved) = (held, WithDraft(_saved, id, held, always: true));
                continue;
            }
            if (held is not null && _draftStamps.GetValueOrDefault(id) == StampOf(held))
            {
                continue;
            }
            var disk = MapDraft.Read(Folder, MapFolder(id), id);
            _draftStamps[id] = StampOf(disk);
            if (disk is { NotRead: { } file, NeverRead: null })
            {
                // (a file open elsewhere has the same length and time once it can be read again)
                _draftStamps.Remove(id);
                if (held is not null && _onDisk.TryGetValue(id, out var last) && (disk.World is null ? last.World is not null : disk.World == last.World && last.Land is not null))
                {
                    _notRead[id] = file;
                    continue;
                }
            }
            _notRead.Remove(id);
            if (held is not null && _onDisk.TryGetValue(id, out var known) && disk.SameFiles(known))
            {
                _elsewhere.Remove(id);
                continue;
            }
            if (held is null || held.SameFiles(_onDisk[id]))
            {
                TakeDraft(id, disk);
            }
            else if (disk.SameFiles(held))
            {
                // the same change was made there
                (_onDisk[id], _saved) = (held, WithDraft(_saved, id, held, always: true));
                _codesRead[id] = [.. held.Ids()];
            }
            else
            {
                _elsewhere[id] = disk;
            }
        }
    }

    // the two files of a map by length and time
    private static string StampOf(MapDraft draft) => string.Concat(new[] { ModMapReader.FileName, draft.LandNamed }.OfType<string>().Select(name =>
    {
        var file = new FileInfo(Path.Combine(draft.Folder, name));
        return file.Exists ? string.Create(CultureInfo.InvariantCulture, $"{name}|{file.Length}|{file.LastWriteTimeUtc.Ticks}\n") : name + "\n";
    }));

    // whether a file of a map's folder is one of the two whose text is held
    private bool IsHeld(string map, string file) => _drafts.TryGetValue(map, out var draft)
        && (string.Equals(file, ModMapReader.FileName, StringComparison.OrdinalIgnoreCase) || string.Equals(file, draft.LandName, StringComparison.OrdinalIgnoreCase)
            || file.EndsWith(PartOfSave, StringComparison.OrdinalIgnoreCase));

    private static RecordsState WithDraft(RecordsState state, string id, MapDraft draft, bool always) =>
        !always && state.Maps.ContainsKey(id) ? state : state with { Maps = new Dictionary<string, MapDraft>(state.Maps) { [id] = draft } };

    // a map's texts as the disk has them, for every moment of the undo history: an Undo must not write back what another program changed.
    // Steps that then change nothing any more go
    private void TakeDraft(string id, MapDraft disk)
    {
        var first = !_onDisk.TryGetValue(id, out var known);
        if (disk.Json is not null)
        {
            // a town taken out by hand is given up as one taken out on the page is, also when the file held a mistake in between
            var codes = disk.Ids().ToList();
            GiveUpNow(_codesRead.GetValueOrDefault(id, []).Except(codes).Select(code => (UsedIds.OnMaps, $"{id}:{code}")));
            _codesRead[id] = codes;
        }
        if (known?.Land is { } land && disk.Land?.Text == land.Text)
        {
            // the land is the same: what the towns were laid over is known still
            disk = disk.Covering(known.Covered);
        }
        _mapReads[id] = _mapReads.GetValueOrDefault(id) + 1;
        _onDisk[id] = disk;
        _elsewhere.Remove(id);
        _drafts = new Dictionary<string, MapDraft>(_drafts) { [id] = disk };
        // moments that shared their maps go on doing so
        RecordsState In(RecordsState state) => WithDraft(state, id, disk, always: true);
        (_saved, _recorded) = (In(_saved), In(_recorded));
        _checkedState = _checkedState is { } seen ? WithDraft(seen, id, disk, always: first) : null;
        for (var i = 0; i < _undo.Count; i++)
        {
            _undo[i] = _undo[i] with { Before = In(_undo[i].Before) };
        }
        for (var i = 0; i < _redo.Count; i++)
        {
            _redo[i] = _redo[i] with { Before = In(_redo[i].Before) };
        }
        if (!first)
        {
            DropEmptySteps();
        }
    }

    /// <summary>
    /// The choice for a map whose files were changed in another program and here: <paramref name="mine"/> keeps what is here, and Save writes
    /// it over the files; else the files are read again, and the changes here are gone with their steps of the undo, those of its tiles too.
    /// Tiles that were never saved are put aside first; when they cannot be, the choice stays open. Returns what there is to say of it.
    /// </summary>
    public string SettleMap(string id, bool mine)
    {
        AboutToChange();
        if (!_elsewhere.TryGetValue(id, out var disk))
        {
            return "";
        }
        if (mine)
        {
            _elsewhere.Remove(id);
            _onDisk[id] = disk;
            _saved = WithDraft(_saved, id, disk, always: true);
            return "Save writes the map as it is here over the files.";
        }
        string tiles;
        try
        {
            tiles = TilesAsOnDisk(id);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"Nothing was changed: the tiles that are not saved yet cannot be put aside. {e.Message}";
        }
        TakeDraft(id, disk);
        return $"The map's files were read again.{tiles}";
    }

    // ---- changing ----

    /// <summary>
    /// Puts an edit of the map <paramref name="id"/> in place: one step of the history. The game's own reader has the last word: an edit that
    /// would make a mistake the map does not have yet is refused with the reader's sentence. Returns why it was refused, or null, and what
    /// there is to say of it.
    /// </summary>
    public (string? Refused, string Said) EditMap(string id, Func<OwnMap, MapEdit> edit)
    {
        AboutToChange();
        var before = ReadMaps(saved: false);
        if (before.Maps.FirstOrDefault(m => m.Id == id) is not { } map)
        {
            return ($"The mod has no map \"{id}\".", "");
        }
        if (map.Draft.Fixed is { } why)
        {
            return (why, "");
        }
        if (_elsewhere.ContainsKey(id))
        {
            return ("The map's files were changed in another program too: choose first which to keep.", "");
        }
        MapEdit done;
        try
        {
            done = edit(map);
        }
        catch (WorldText.NotWritten no)
        {
            return (no.Message, "");
        }
        if (done.Refused is { } refused)
        {
            return (refused, "");
        }
        if (done.Draft == map.Draft && done.Story is null)
        {
            // what was chosen was there already: no step that would take nothing back
            return (null, "");
        }
        var (drafts, story) = (_drafts, _story);
        _drafts = new Dictionary<string, MapDraft>(_drafts) { [id] = done.Draft! };
        _story = done.Story ?? _story;
        var after = ReadMaps(saved: false).Maps.First(m => m.Id == id);
        // (a map may be unfinished: that is none)
        List<string> Mistakes(OwnMap of) => [.. of.Findings.Where(f => f.IsProblem && !MapSteps.IsUnfinished(f)).Select(f => f.Words)];
        var (had, has) = (Mistakes(map), Mistakes(after));
        if (has.Count > had.Count)
        {
            (_drafts, _story, _mapsHeld) = (drafts, story, before);
            var words = has.FirstOrDefault(w => !had.Contains(w)) ?? has[0];
            return (char.ToUpperInvariant(words[0]) + words[1..] + ".", "");
        }
        Recorded(done.Label);
        return (null, done.Said);
    }

    /// <summary>
    /// Where a new game may begin on a map: null (nowhere), <c>true</c> (any town) or a town's code. Returns why it was refused, or null.
    /// </summary>
    public string? SetNewGame(string id, JsonNode? newGame) => EditStory(story =>
    {
        var changed = (JsonObject)story.DeepClone();
        if ((changed["maps"] as JsonObject)?[id] is not JsonObject entry)
        {
            return StoryEdit.No($"The mod has no map \"{id}\".");
        }
        if (newGame is null)
        {
            entry.Remove("newGame");
        }
        else
        {
            entry["newGame"] = newGame.DeepClone();
        }
        return new StoryEdit(changed, null, "Where a new game begins");
    });

    /// <summary>What of the mod names a town or place of a map by its code, in words (<see cref="MapEdits.Named"/>).</summary>
    public IReadOnlyList<string> NamesOnMap(string map, string spot) => MapEdits.Named(UnsavedManifest() ?? _story, Id, map, spot);

    /// <summary>The codes on a map that a saved version had and no new town or place may have.</summary>
    public IReadOnlySet<string> UsedOnMap(string map) =>
        UsedBefore(UsedIds.OnMaps).Where(i => i.StartsWith(map + ":", StringComparison.Ordinal)).Select(i => i[(map.Length + 1)..]).ToHashSet(StringComparer.Ordinal);

    /// <summary>Whether the map's file on the disk has a town or place of this code: saved games may know it.</summary>
    public bool IsSavedOnMap(string map, string spot) => _onDisk.TryGetValue(map, out var disk) && disk.Ids().Contains(spot);

    // ---- writing ----

    // the end of the name a file has while it is written
    private const string PartOfSave = ".part";

    // a map's text differs from the disk's
    private bool MapsChanged => MapIds.Any(id => _drafts.TryGetValue(id, out var held) && _onDisk.TryGetValue(id, out var disk) && held != disk);

    // looks at the files once more: what another program wrote since is not written over
    private void MapsMayBeWritten()
    {
        SyncDrafts();
        if (MapIds.FirstOrDefault(_elsewhere.ContainsKey) is { } id)
        {
            throw new InvalidDataException($"the files of the map \"{id}\" were changed in another program, and here too. Go to New in this mod > Maps and choose which to keep");
        }
        // what a file says that is open in another program is not known, and it may be free again in a moment
        foreach (var (map, file) in _notRead.Where(n => _drafts[n.Key] != _onDisk[n.Key]))
        {
            if (File.Exists(Path.Combine(_drafts[map].Folder, file)))
            {
                throw new IOException($"{file} of the map \"{map}\" cannot be read just now, so nothing is written over it. "
                    + "Another program may have it open: close it there, and save again");
            }
        }
    }

    // a file as it was before the Save, or gone if there was none. An editor may be reading what was just written: it is tried for a moment
    private void PutBack(string path, byte[]? old, string id)
    {
        for (var tries = 1; ; tries++)
        {
            try
            {
                if (old is null)
                {
                    File.Delete(path);
                }
                else
                {
                    File.WriteAllBytes(path, old);
                }
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (tries == 10)
                {
                    // the disk has the new world.json with the old land. That is the Workshop's own doing: the next Save writes the rest
                    var half = _onDisk[id].Land is { } land ? _drafts[id].WithLand(land, _onDisk[id].Covered) : _drafts[id];
                    (_onDisk[id], _draftStamps[id], _saved) = (half, StampOf(half), WithDraft(_saved, id, half, always: true));
                    throw new IOException($"Only {Path.GetFileName(path)} of the map \"{id}\" could be written, and it cannot be put back as it was: the map's files do not go "
                        + $"together now. Leave the Workshop open, close the other programs that have them open, and save again. ({e.Message})", e);
                }
                Thread.Sleep(50);
            }
        }
    }

    /// <summary>A file of a map was put in its place (the tests: another program opens it in this moment).</summary>
    internal Action<string>? MapFileWritten { get; set; }

    /// <summary>The files of the maps the last Save wrote, by their names in the mod's folder.</summary>
    public IReadOnlyList<string> MapFilesSaved { get; private set; } = [];

    // the files whose bytes are others than the disk's: all are written beside the old ones first, so that a full disk leaves the map whole.
    // Both files of a map are new after it, or neither: when the second cannot be put in its place, the first is as it was again
    private void WriteMaps()
    {
        var saved = new List<string>();
        MapFilesSaved = saved;
        _writtenAnew.Clear();
        foreach (var id in MapIds.Where(id => _drafts.ContainsKey(id)))
        {
            var draft = _drafts[id];
            if (draft == _onDisk[id])
            {
                // (what is held is written again when its file is gone: "saved" means that the mod is on the disk)
                if (draft.Files().All(f => File.Exists(Path.Combine(draft.Folder, f.Name))))
                {
                    continue;
                }
                _writtenAnew.Add(id);
            }
            var at = "";
            var changed = new List<(string Path, byte[] Bytes, byte[]? Old)>();
            var done = new List<(string Path, byte[] Bytes, byte[]? Old)>();
            try
            {
                Directory.CreateDirectory(draft.Folder);
                foreach (var (name, bytes) in draft.Files())
                {
                    var path = Path.Combine(draft.Folder, at = name);
                    var old = File.Exists(path) ? File.ReadAllBytes(path) : null;
                    if (old is null || !old.AsSpan().SequenceEqual(bytes))
                    {
                        changed.Add((path, bytes, old));
                        File.WriteAllBytes(path + PartOfSave, bytes);
                    }
                }
                foreach (var file in changed)
                {
                    at = Path.GetFileName(file.Path);
                    File.Move(file.Path + PartOfSave, file.Path, overwrite: true);
                    done.Add(file);
                    MapFileWritten?.Invoke(file.Path);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                foreach (var (path, _, old) in done)
                {
                    PutBack(path, old, id);
                }
                throw new IOException($"{at} of the map \"{id}\" cannot be written just now, so its files are as they were. Another program may have it open, "
                    + $"or it is protected against writing. Mend that, and save again. ({e.Message})", e);
            }
            finally
            {
                foreach (var (path, _, _) in changed.Where(f => File.Exists(f.Path + PartOfSave)))
                {
                    File.Delete(path + PartOfSave);
                }
            }
            saved.AddRange(changed.Select(f => $"{ModMapReader.Folder}/{id}/{Path.GetFileName(f.Path)}"));
            (_onDisk[id], _saved) = (draft, WithDraft(_saved, id, draft, always: true));
            _codesRead[id] = [.. draft.Ids()];
            _draftStamps[id] = StampOf(draft);
            _notRead.Remove(id);
        }
    }

    // the maps' files on the disk are the texts held
    private bool SavedMapsMatch() => MapIds.All(id => _drafts.TryGetValue(id, out var held) && MapDraft.Read(Folder, MapFolder(id), id).SameFiles(held)) && SavedTilesMatch();
}
