using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The mod as it is held, with the changes not saved, written into a folder beside the mod's own and taken back from there: what the last
/// handler (Shell/LastHandler.cs) puts aside when something in the Workshop went wrong.
/// </summary>
// Not in the original: the Workshop.
internal sealed partial class RecordsProject
{
    /// <summary>
    /// Writes what is held into <paramref name="folder"/>, which is not there yet: the files a Save writes, in the texts the mod's files had
    /// when they were last read. The mod's folder is not touched. Of the pictures and sounds only the maps' tiles that were changed here are
    /// copied: the Workshop changes no other.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="asRead">
    /// A second folder for the mod as its files said it when they were last read, or null: with it, what is changed in the files after this
    /// can be told from what is put aside (<see cref="TakeBack"/>).
    /// </param>
    public void PutAside(string folder, string? asRead = null)
    {
        WriteInto(folder, Current() with { Maps = _drafts });
        if (asRead is not null)
        {
            try
            {
                WriteInto(asRead, _base with { Maps = new Dictionary<string, MapDraft>(_onDisk) });
            }
            catch (Exception)
            {
                // the work itself is put aside, which counts: without this it is only taken back whole
                Clear(asRead);
            }
        }
    }

    private void WriteInto(string folder, RecordsState state)
    {
        try
        {
            Directory.CreateDirectory(folder);
            foreach (var (file, text) in _texts)
            {
                if (text is not null)
                {
                    var to = Path.Combine(folder, file);
                    Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                    File.WriteAllText(to, text);
                }
            }
            WriteMaps(folder, state);
            var copy = Open(folder, Game);
            copy.Hold(state);
            copy.Settle(mine: true);
            copy.Save();
        }
        catch (Exception)
        {
            // whatever it was (a word twice in mod.json, the fault itself): the files are written without looking at any again
            Clear(folder);
            WritePlain(folder, state);
        }
    }

    // a state's files as plain texts: a mod.json with what the Workshop changes in one, the record files, the layout and the maps
    private void WritePlain(string folder, RecordsState state)
    {
        Directory.CreateDirectory(folder);
        var root = new JsonObject { ["spec"] = ModInfo.LatestSpec, ["id"] = Id, ["name"] = Id, ["version"] = "1.0.0" };
        foreach (var (key, value) in StoryOf(state))
        {
            root[key] = value?.DeepClone();
        }
        root["cards"] = new JsonArray([.. state.Cards.Select(c => (JsonNode)c.DeepClone())]);
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), root.ToJsonString(ModManifestAbout.Written) + "\n");
        foreach (var kind in RecordPatchFiles.PatchableKinds)
        {
            RecordPatchFiles.Write(folder, kind, PatchesOf(state), state.Items, state.Enemies, state.Saints, state.Potions);
        }
        EditorLayout.Write(folder, LayoutIn(state), _usedIds);
        WriteMaps(folder, state);
    }

    /// <summary>Deletes a folder the Workshop made, also when a file in it is marked as not to be written.</summary>
    internal static void Clear(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }
        Directory.Delete(folder, recursive: true);
    }

    private static void WriteMaps(string folder, RecordsState state)
    {
        foreach (var (id, draft) in state.Maps)
        {
            var to = Directory.CreateDirectory(Path.Combine(folder, Darklands.Content.Maps.ModMapReader.Folder, id)).FullName;
            foreach (var (name, bytes) in draft.Files())
            {
                File.WriteAllBytes(Path.Combine(to, name), bytes);
            }
        }
        WriteTiles(folder, state);
    }

    /// <summary>
    /// Takes what was put aside in <paramref name="folder"/> into this mod, as one step of the undo: nothing is written before a Save. What
    /// the mod's files say otherwise since then than they did (<paramref name="asRead"/>) stays, and is asked about where it was changed in
    /// what was put aside too, as in <see cref="TakeFromDisk"/>. Returns whether anything came back that the mod does not say already, and
    /// in words what was changed in the files since.
    /// </summary>
    public (bool Any, IReadOnlyList<string> Since) TakeBack(string folder, string? asRead = null)
    {
        AboutToChange();
        _ = Maps;
        var aside = Open(folder, Game);
        _ = aside.Maps;
        var read = asRead is not null && Directory.Exists(asRead) ? Open(asRead, Game) : null;
        _ = read?.Maps;
        // (what says the same as this mod is no change: this mod's own is held then)
        var here = Current();
        var steps = _undo.Count;
        var since = Hold(RecordPatchFiles.PatchableKinds.Aggregate(aside.Current(), (state, kind) => SameKind(state, here, kind) ? WithKind(state, here, kind) : state),
            read?._drafts);
        if (read is not null)
        {
            _base = read.Current();
            since.AddRange(Weigh());
            since.AddRange(_asked.Select(c => c.Words));
        }
        EveryMoment((_, _, _) => { });
        TakeTiles(folder);
        Recorded("What was put aside");
        return (_undo.Count > steps, [.. since.Distinct()]);
    }

    // holds another project's state of this mod: its maps' texts belong to this folder then. With the maps as they were read when it was
    // made, one that was changed in its files since stays as it is there, or is asked about when it was changed in both. Returns these in
    // words
    private List<string> Hold(RecordsState state, IReadOnlyDictionary<string, MapDraft>? asRead = null)
    {
        var since = new List<string>();
        Restore(state with
        {
            Maps = _drafts, Tiles = _tiles,
            Layout = state.Layout.Count > 0 && JsonNode.DeepEquals(state.Layout[0], _layout) ? [_layout] : state.Layout,
        });
        // (the maps named now are read first: what this folder has of them has to be known before they are changed)
        _ = Maps;
        var drafts = new Dictionary<string, MapDraft>(_drafts);
        foreach (var (id, draft) in state.Maps)
        {
            if (!_onDisk.TryGetValue(id, out var here) || draft.SameFiles(here))
            {
                continue;
            }
            if (asRead?.GetValueOrDefault(id) is { } read && !read.SameFiles(here))
            {
                since.Add($"the map \"{id}\"");
                if (draft.SameFiles(read))
                {
                    continue;
                }
                (_onDisk[id], _elsewhere[id]) = (read.In(MapFolder(id)), here);
            }
            drafts[id] = draft.In(MapFolder(id));
        }
        _drafts = drafts;
        return since;
    }
}
