using System.Collections.Immutable;
using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.RecordsPage;

/// <content>
/// Taking a map out of the mod. In mod.json it is a step of the undo as any other change of the story. The map's files stay where they are
/// until the next Save, which moves them out of the mod, after mod.json, to the put-aside folder (<see cref="PutAsideCopy.ForMap"/>): the mod
/// on the disk is whole at every moment, and nothing is deleted. An Undo after that Save copies them back.
/// A map made here goes the same way when its making is undone, and at once when no Save has named it in mod.json: a map one tried and did
/// not like leaves nothing in the mod.
/// </content>
// Not in the original: the Workshop's page of maps.
internal sealed partial class RecordsProject
{
    // the maps taken out here, a part of every moment of the undo: a map whose bringing in was undone is none of them, and its files stay
    private ImmutableHashSet<string> _mapsOut = [];

    // where the files of the maps taken out are since a Save
    private readonly Dictionary<string, MapAside> _mapsAside = [];

    /// <summary>The files of a map taken out, in the put-aside folder.</summary>
    /// <param name="Folder">The folder they are in.</param>
    /// <param name="Texts">
    /// The map's texts as they are there; null when they are another program's, which nobody has looked at here.
    /// </param>
    /// <param name="Own">
    /// Where the map is as it was changed here, when another program had changed it too: each is kept by itself; else null.
    /// </param>
    private sealed record MapAside(string Folder, MapDraft? Texts, string? Own);

    // the maps whose files the last Save wrote though nothing was changed on them: they were gone from the disk
    private readonly List<string> _writtenAnew = [];

    /// <summary>The maps taken out whose files are in the mod's folder still: the next Save moves them away.</summary>
    public IReadOnlyList<string> MapsTakenOut =>
        [.. _mapsOut.Where(id => !MapIds.Contains(id) && !_mapsAside.ContainsKey(id) && Directory.Exists(MapFolder(id))).Order(StringComparer.Ordinal)];

    /// <summary>
    /// What the last Save says of the files of maps taken out: where they are now, or why they are in the mod's folder still.
    /// </summary>
    public IReadOnlyList<string> MapsOutWords { get; private set; } = [];

    /// <summary>Whether a map of this code was taken out, and an Undo can bring it back.</summary>
    public bool IsTakenOut(string id) => MapsTakenOut.Contains(id) || _mapsAside.ContainsKey(id) && !_unmade.Contains(id);

    // ---- a map made here, and undone ----

    // the maps made here since the mod was opened, with their files as they were made; and those of them whose making is undone now
    private readonly Dictionary<string, IReadOnlyList<string>> _made = [];
    private readonly HashSet<string> _unmade = [];

    /// <summary>What the last Undo did with the files of a map made here, in words, or "".</summary>
    public string UnmadeByStep { get; private set; } = "";

    /// <summary>A map made here was undone after a Save: the next Save moves its files away, and Redo brings it back.</summary>
    public bool IsUnmade(string id) => _unmade.Contains(id);

    /// <summary>A number no map has that is in the mod, lies in its folder, or that an Undo can bring back.</summary>
    public int FreeMapNumber()
    {
        var drafts = Maps.Select(m => m.Json).Concat(MapsNotNamed().Concat(MapsTakenOut).Select(id => MapDraft.Read(Folder, MapFolder(id), id).Json))
            .Concat(_mapsAside.Where(m => !_unmade.Contains(m.Key)).Select(m => m.Value.Texts?.Json));
        var used = drafts.Select(json => CardPhrases.Int(json?["number"]) ?? 0).ToHashSet();
        var most = used.DefaultIfEmpty(0).Max();
        // (one taken out long ago may have a number between them, so the next is behind them all)
        return most < int.MaxValue ? Math.Max(most, 0) + 1 : Enumerable.Range(1, int.MaxValue).First(n => !used.Contains(n));
    }

    // A map was just made here or brought in: nothing that was known of another with its code, which has left the mod, counts for this one.
    // Its files are what every moment of the undo has of a map of this code from now on, as with files another program wrote; those of the
    // other are in the put-aside folder. One brought in is its author's, whatever was made here before: its files stay after an Undo
    private void NoteNew(string id, bool made)
    {
        if (_unmade.Remove(id) || made)
        {
            ForgetTakenOut([id]);
        }
        // (where the author took one out himself, an Undo to that moment has it out still: the page says so, and the next Save puts it aside)
        _mapsOut = _mapsOut.Remove(id);
        _recorded = _recorded with { MapsOut = _mapsOut };
        _mapsAside.Remove(id);
        _onDisk.Remove(id);
        _elsewhere.Remove(id);
        _notRead.Remove(id);
        _draftStamps.Remove(id);
        _drafts = _drafts.Where(d => d.Key != id).ToDictionary();
        foreach (var file in _tilesOnDisk.Keys.Where(f => MapOfTile(f) == id).ToList())
        {
            _tilesOnDisk.Remove(file);
        }
        TilesInEveryMoment(tiles => tiles.RemoveRange(tiles.Keys.Where(f => MapOfTile(f) == id)));
        if (made)
        {
            _codesRead.Remove(id);
            _made[id] = FilesOf(id);
        }
        else
        {
            // (the codes of the other's towns and places are given up: a saved game may know them)
            _made.Remove(id);
        }
        SyncDrafts();
        DropEmptySteps();
    }

    // the files in a map's folder by their names and what is in them, and the folders by their names
    private List<string> FilesOf(string id) => [.. new DirectoryInfo(MapFolder(id)).EnumerateFileSystemInfos().OrderBy(f => f.Name, StringComparer.Ordinal)
        .Select(f => f is FileInfo ? $"{f.Name}|{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(f.FullName)))}" : f.Name + "/")];

    // the files of maps made here whose making is undone now: moved to the put-aside folder. Once a Save has named the map in mod.json they
    // stay until the next one, as those of a map taken out. Files that were changed or added by another program stay too: the page offers
    // them
    private void PutUnmadeAside()
    {
        _unmade.ExceptWith(MapIds);
        var named = new Lazy<HashSet<string>>(() => DiskManifest() is { } disk ? [.. MapsOf(StoryWays.Of(disk))] : [.. _made.Keys]);
        foreach (var (id, files) in _made.Where(m => !MapIds.Contains(m.Key) && !_mapsOut.Contains(m.Key) && !_mapsAside.ContainsKey(m.Key)).ToList())
        {
            if (!Directory.Exists(MapFolder(id)))
            {
                continue;
            }
            if (named.Value.Contains(id))
            {
                _mapsOut = _mapsOut.Add(id);
                _unmade.Add(id);
                continue;
            }
            try
            {
                if (FilesOf(id).SequenceEqual(files))
                {
                    _mapsAside[id] = PutAside(id, DateTime.Now).Aside;
                    _unmade.Add(id);
                    UnmadeByStep = $"The map's files are in {_mapsAside[id].Folder}.";
                    var world = Path.Combine(Folder, ModMapReader.Folder);
                    if (!Directory.EnumerateFileSystemEntries(world).Any())
                    {
                        Directory.Delete(world);
                    }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // (another program has one of them open: they stay, and the page offers them)
            }
        }
    }

    /// <summary>
    /// The mod is left and its changes are not saved: maps made here that no Save has named go to the put-aside folder, those taken out again
    /// too. Should the mod stay open after all, they come back when they are looked at next.
    /// </summary>
    public void LeaveUnsaved()
    {
        var (story, saved, takenOut, before) = (_story, StoryWays.Of(DiskManifest()), _mapsOut, _unmade.ToHashSet());
        (_story, _mapsOut) = (saved, []);
        PutUnmadeAside();
        (_story, _mapsOut) = (story, takenOut);
        // (one that was taken out comes back with Undo, not with Redo)
        _unmade.ExceptWith(MapIds.Concat(takenOut.Except(before)));
    }

    /// <summary>What of the mod names a map or something on it, in words (<see cref="MapEdits.Named"/>).</summary>
    public IReadOnlyList<string> NamesOfMap(string map) => [.. MapEdits.Named(UnsavedManifest() ?? _story, Id, map, null),
        .. Maps.Where(m => m.Id != map && OwnBorder.In(m, Id).Any(b => b.Beyond == map)).Select(m => $"the borders of {m.Name}")];

    // what Check says of a name in the story ("northland:isle") that is of a map this mod had: taken out here, or lying in its folder without
    // a word in mod.json. Null: it is of no such map
    private string? MapOutNamed(string named)
    {
        var id = named.Split(':') is [var map, _] ? map : null;
        return id is null || MapIds.Contains(id) || !_drafts.ContainsKey(id) && !Directory.Exists(MapFolder(id)) ? null
            : $"the story names this town or place on the map \"{id}\", which is not in the mod: put the map back (New in this mod > Maps, or Undo), or take the name out. "
                + "The game does not play the mod as it is";
    }

    /// <summary>
    /// Takes a map out of the mod, one step of the undo; what the stories name in it stays written, and Check tells of it. Returns why it was
    /// refused, or null.
    /// </summary>
    public string? TakeOutMap(string id)
    {
        if (_elsewhere.ContainsKey(id))
        {
            return "The map's files were changed in another program too: choose first which to keep.";
        }
        var name = Maps.FirstOrDefault(m => m.Id == id)?.Name ?? id;
        var before = _mapsOut;
        _mapsOut = _mapsOut.Add(id);
        var refused = EditStory(story =>
        {
            var changed = (JsonObject)story.DeepClone();
            if (changed["maps"] is not JsonObject maps || !maps.Remove(id))
            {
                return StoryEdit.No($"The mod has no map \"{id}\".");
            }
            if (maps.Count == 0)
            {
                changed.Remove("maps");
            }
            return new StoryEdit(changed, null, $"Took out the map {name}");
        });
        _mapsOut = refused is null ? _mapsOut : before;
        return refused;
    }

    // the files of the maps taken out, moved out of the mod's folder. One that cannot go now stays, which harms nothing, as the mod does not
    // name it: it is told, and tried again with the next Save
    private void PutMapsAside(DateTime at)
    {
        var said = _writtenAnew.Select(id => $"The files of the map {NameOf(id)} were gone from the mod's folder: its towns, places and land are written again. "
            + "Pictures that lay beside them are not among what the Workshop keeps, but for the tiles changed here since the mod was opened.").ToList();
        said.InsertRange(0, _tileWords);
        MapsOutWords = said;
        string NameOf(string id) => CardPhrases.Str(_drafts.GetValueOrDefault(id)?.Json?["name"]) ?? id;
        foreach (var id in MapsTakenOut)
        {
            var name = NameOf(id);
            try
            {
                var (aside, tiles) = PutAside(id, at);
                _mapsAside[id] = aside;
                said.Add(aside.Own is null ? $"The map {name} is out of the mod; its files are in {aside.Folder}."
                    : $"The map {name} is out of the mod. Another program had changed it too, so both are kept: as that wrote it in {aside.Folder}, "
                        + $"as it was here in {aside.Own}.");
                if (tiles is not null)
                {
                    said.Add(tiles);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                said.Add($"The map {name} is out of the mod, but its files are in world/{id} still, and the next Save tries again: {e.Message}");
            }
        }
        var world = Path.Combine(Folder, ModMapReader.Folder);
        if (said.Count > 0 && Directory.Exists(world) && !Directory.EnumerateFileSystemEntries(world).Any())
        {
            Directory.Delete(world);
        }
    }

    // one map's files moved to the put-aside folder, with what was changed here and not saved; and what is said of the tiles that lost their
    //   place by it, or null
    private (MapAside Aside, string? Tiles) PutAside(string id, DateTime at)
    {
        var from = MapFolder(id);
        if (ModLimits.LinkOnTheWay(Folder, $"{ModMapReader.Folder}/{id}") is { } link)
        {
            throw new IOException($"{link} is a link to a folder elsewhere, and is left as it is.");
        }
        foreach (var file in _tiles.Keys.Where(f => MapOfTile(f) == id))
        {
            _ = TileOnDisk(file);
        }
        var asKnown = _onDisk.TryGetValue(id, out var known) && MapDraft.Read(Folder, from, id).SameFiles(known);
        // under another name first: that fails at once, with nothing done, when another program has one of the files open
        var part = FreePart(from);
        Directory.Move(from, part);
        var folder = PutAsideCopy.ForMap(Id, id, at);
        var to = Path.Combine(folder, id);
        var (texts, own, tiles) = (asKnown ? known : null, (string?)null, (string?)null);
        try
        {
            CopyFolder(part, to);
            tiles = PutHeldTiles(id, to, at);
            if (_drafts.TryGetValue(id, out var held) && known is not null && held != known)
            {
                // (changed in another program too since it was taken out: both are kept, each by itself)
                own = asKnown ? null : Directory.CreateDirectory(Path.Combine(folder, "as the Workshop had it", id)).FullName;
                foreach (var (name, bytes) in held.Files())
                {
                    File.WriteAllBytes(Path.Combine(own ?? to, name), bytes);
                }
                texts = asKnown ? held : null;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Directory.Move(part, from);
            TryClear(folder);
            throw;
        }
        TryClear(part);
        return (new MapAside(to, texts, own), tiles);
    }

    // the files of a map taken out that is in the mod again with an Undo, copied back. What was put aside stays there too.
    // The files are the Workshop's own writing then, with what was changed and not saved before the map was taken out: an Undo goes on
    // behind that, and the next Save writes what it came to
    private void BringBackMaps()
    {
        foreach (var (id, (from, texts, _)) in _mapsAside.Where(m => MapIds.Contains(m.Key)).ToList())
        {
            var to = MapFolder(id);
            if (!Directory.Exists(to) && Directory.Exists(from))
            {
                var part = FreePart(to);
                try
                {
                    CopyFolder(from, part);
                    Directory.Move(part, to);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // the page says that the files cannot be read; it is tried again when they are looked at next
                    TryClear(part);
                    continue;
                }
                if (texts is not null)
                {
                    (_onDisk[id], _saved) = (texts, WithDraft(_saved, id, texts, always: true));
                }
                _draftStamps.Remove(id);
                if (_made.ContainsKey(id))
                {
                    // (as they went out of the mod: with what was painted since the map was made)
                    _made[id] = FilesOf(id);
                }
            }
            _mapsAside.Remove(id);
        }
    }

    // mod.json names these maps again, and it was not done here (a version control tool brought it back): that they were once taken out is
    // forgotten in every moment of the undo. Their files are the author's, who may take the name out again and keep them
    private void ForgetTakenOut(IReadOnlyCollection<string> maps)
    {
        RecordsState In(RecordsState state) => state with { MapsOut = state.MapsOut.Except(maps) };
        _mapsOut = _mapsOut.Except(maps);
        (_saved, _recorded) = (In(_saved), In(_recorded));
        for (var i = 0; i < _undo.Count; i++)
        {
            _undo[i] = _undo[i] with { Before = In(_undo[i].Before) };
        }
        for (var i = 0; i < _redo.Count; i++)
        {
            _redo[i] = _redo[i] with { Before = In(_redo[i].Before) };
        }
    }

    // the maps a story of mod.json names
    private static IEnumerable<string> MapsOf(JsonObject story) => (story["maps"] as JsonObject ?? []).Select(m => m.Key);

    // a name beside a map's folder that nothing there has, for the time of a copy
    private static string FreePart(string folder) =>
        Enumerable.Range(1, int.MaxValue).Select(n => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{folder}-{n}{PartOfSave}")).First(p => !Path.Exists(p));

    // a folder with all in it; a link in it is not followed, and nothing is copied then
    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var entry in new DirectoryInfo(from).EnumerateFileSystemInfos())
        {
            if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                throw new IOException($"{entry.Name} is a link to something elsewhere, and is left as it is.");
            }
            var copy = Path.Combine(to, entry.Name);
            if (entry is DirectoryInfo)
            {
                CopyFolder(entry.FullName, copy);
            }
            else
            {
                File.Copy(entry.FullName, copy);
            }
        }
    }

    private static void TryClear(string folder)
    {
        try
        {
            Clear(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // (what is left has a name nothing reads)
        }
    }
}
