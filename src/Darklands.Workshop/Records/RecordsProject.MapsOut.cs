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

    /// <summary>What of the mod names a map or something on it, in words (<see cref="MapEdits.Named"/>).</summary>
    public IReadOnlyList<string> NamesOfMap(string map) => MapEdits.Named(UnsavedManifest() ?? _story, Id, map, null);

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
