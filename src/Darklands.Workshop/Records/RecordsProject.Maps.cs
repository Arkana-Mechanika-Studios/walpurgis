using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Content.Records;
using Darklands.Core.World;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Maps;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The mod's own maps in the project (docs/MODS.md "A map of your own"). Which maps the mod has, and where a new game begins on them, stands in
/// mod.json (<c>maps</c>) and is changed as the other story parts are, a step of the undo each. The maps themselves are held as the texts of
/// their files (<see cref="MapDraft"/>), and what is changed on them is in RecordsProject.MapEdits.cs.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed partial class RecordsProject
{
    /// <summary>What was read of the maps, and what it was read from.</summary>
    private sealed record MapReading(string From, ModFolder Mod, IReadOnlyList<OwnMap> Maps)
    {
        /// <summary>The game's walk over the maps, begun when it is first asked for.</summary>
        public Task<MapWalk>? Walk { get; set; }
    }

    /// <summary>The maps as the game makes them, and what its check finds on them.</summary>
    /// <param name="Worlds">The world of each sound map, by the map's code.</param>
    private sealed record MapWalk(IReadOnlyDictionary<string, WorldData> Worlds, IReadOnlyList<(string Map, MapFinding Finding)> Findings);

    // the maps as last read: with the changes not saved yet, and as mod.json on disk names them (for Check)
    private MapReading? _mapsHeld, _mapsSaved;

    // "maps" as mod.json had it when it was last read or written, and the file it was read from by its length and time
    private JsonNode? _mapsOnDisk;
    private string _manifestStamp = "";

    /// <summary>
    /// Takes over what was changed by hand under <c>maps</c> in mod.json while the mod is open (many type <c>newGame</c> and <c>gameQuests</c>
    /// there): the page and Save go on from the file's words, and only what was changed here since is written over them. It is no step of the
    /// undo. True when something was taken over.
    /// </summary>
    /// <param name="always">Also when the file's length and time are as they were (before a Save).</param>
    public bool TakeMapsFromDisk(bool always = false)
    {
        var file = new FileInfo(Path.Combine(Folder, ModFolders.ManifestName));
        var stamp = file.Exists ? string.Create(CultureInfo.InvariantCulture, $"{file.Length}|{file.LastWriteTimeUtc.Ticks}") : "";
        if (!always && stamp == _manifestStamp || DiskManifest() is not { } root)
        {
            return false;
        }
        _manifestStamp = stamp;
        var (was, now) = (_mapsOnDisk, root["maps"]?.DeepClone());
        if (JsonNode.DeepEquals(was, now))
        {
            return false;
        }
        // every moment of the undo history gets them, or an Undo would take them away again. Moments with the same story keep having the same
        var taken = new Dictionary<JsonObject, JsonObject>(ReferenceEqualityComparer.Instance);
        JsonObject Taken(JsonObject story)
        {
            if (!taken.TryGetValue(story, out var changed))
            {
                var mine = story["maps"];
                var maps = Both(was, mine, now);
                changed = story;
                if (!JsonNode.DeepEquals(maps, mine))
                {
                    changed = (JsonObject)story.DeepClone();
                    changed.Remove("maps");
                    if (maps is not null)
                    {
                        changed["maps"] = maps;
                    }
                }
                taken[story] = changed;
            }
            return changed;
        }
        RecordsState In(RecordsState state) => state with { Story = [.. state.Story.Select(Taken)] };
        _story = Taken(_story);
        (_saved, _recorded) = (In(_saved), In(_recorded));
        foreach (var steps in new[] { _undo, _redo })
        {
            for (var i = 0; i < steps.Count; i++)
            {
                steps[i] = steps[i] with { Before = In(steps[i].Before) };
            }
        }
        _mapsOnDisk = now;
        return true;
    }

    // what the file says now and what was changed here since it was read, a word of an object at a time; where both changed the same, the file's
    private static JsonNode? Both(JsonNode? was, JsonNode? mine, JsonNode? file)
    {
        if (JsonNode.DeepEquals(was, mine) || JsonNode.DeepEquals(mine, file))
        {
            return file?.DeepClone();
        }
        if (JsonNode.DeepEquals(was, file) || mine is null)
        {
            return mine?.DeepClone();
        }
        if (mine is not JsonObject here || file is not JsonObject there)
        {
            return file?.DeepClone();
        }
        var both = new JsonObject();
        foreach (var key in there.Select(p => p.Key).Union(here.Select(p => p.Key)))
        {
            if (Both((was as JsonObject)?[key], here[key], there[key]) is { } value)
            {
                both[key] = value;
            }
        }
        return both;
    }

    /// <summary>The codes of the mod's maps, in mod.json's order.</summary>
    public IReadOnlyList<string> MapIds => _story["maps"] is JsonObject maps ? [.. maps.Select(m => m.Key).Where(ModMapReader.IsValidId)] : [];

    /// <summary>The mod's maps as their files stand now.</summary>
    public IReadOnlyList<OwnMap> Maps => MapIds.Count == 0 ? [] : ReadMaps(saved: false).Maps;

    /// <summary>What mod.json says of a map ("newGame", "gameQuests"), or null.</summary>
    public JsonObject? MapEntry(string id) => (_story["maps"] as JsonObject)?[id] as JsonObject;

    /// <summary>The voyages the mod's cards order, and the passages its story opens, for the words on who can come to a map.</summary>
    public ModFolder MapStory => ReadMaps(saved: false).Mod;

    /// <summary>The maps lying in the mod's world folder that mod.json does not name: the game does not see them.</summary>
    public IReadOnlyList<string> MapsNotNamed()
    {
        var world = Path.Combine(Folder, ModMapReader.Folder);
        return Directory.Exists(world)
            // (".part": a copy that was broken off, MapSource.Bring)
            ? [.. Directory.GetDirectories(world).Select(d => Path.GetFileName(d)!)
                .Where(d => !MapIds.Contains(d) && !d.EndsWith(".part", StringComparison.Ordinal) && File.Exists(Path.Combine(world, d, ModMapReader.FileName)))
                .Order(StringComparer.Ordinal)]
            : [];
    }

    /// <summary>
    /// The game's walk over the maps as they stand: whether the party can come to each town and place. It takes a second on a large map, so
    /// it is done beside the page; asked again it is the same task until a file or mod.json changes.
    /// </summary>
    public async Task<IReadOnlyList<(string Map, MapFinding Finding)>> MapFindingsNow() => (await Walk(ReadMaps(saved: false)).ConfigureAwait(false)).Findings;

    /// <summary>The walk over the maps as they stand is done: <see cref="MapWorld"/> answers at once.</summary>
    public bool MapsWalked => Walk(ReadMaps(saved: false)).IsCompleted;

    /// <summary>The world of a map as the game makes it, with the player's own copy of the game; null while the map has mistakes.</summary>
    public WorldData? MapWorld(string id) => Walk(ReadMaps(saved: false)).GetAwaiter().GetResult().Worlds.GetValueOrDefault(id);

    // the maps' findings for the check of the files as saved, each at its town or place, and the lines of the mod's own check they stand for
    private IReadOnlyList<(string Map, MapFinding Finding)> SavedMapFindings()
    {
        var reading = ReadMaps(saved: true);
        return reading.Maps.Count == 0 ? [] : [.. reading.Mod.MapFindings, .. Walk(reading).GetAwaiter().GetResult().Findings];
    }

    // a finding on a map as the check tells it; the problems panel goes to the town or place it is about
    private static RecordFinding OnMap((string Map, MapFinding Finding) found) =>
        new($"{ModMapReader.Folder}/{found.Map}/{ModMapReader.FileName}", "", found.Finding.Words) { Map = found.Map, OnMap = found.Finding };

    /// <summary>What the check finds on the maps that keeps no mod from being played: about a town or place, or about the map as a whole.</summary>
    public IReadOnlyList<RecordFinding> MapWarnings() => [.. SavedMapFindings().Where(f => !f.Finding.IsProblem).Select(OnMap)];

    // whether a line of the mod's own reading only says again what a finding on a map says at its place
    private bool SaysMapFinding(ModFolder mod, string line) => mod.MapFindings.Any(f => line == $"{Id}: map \"{f.Map}\": {f.Finding.Words}");

    private MapReading ReadMaps(bool saved)
    {
        ref var kept = ref saved ? ref _mapsSaved : ref _mapsHeld;
        SyncDrafts();
        var drafts = saved ? _onDisk : _drafts;
        var manifest = saved ? ModFolders.Read(Folder)
            : new ModManifest(Folder, Id, UnsavedManifest()?.ToJsonString(), null) { Unsaved = MapIds.SelectMany(id => drafts[id].Texts()).ToDictionary() };
        var from = string.Join('|', _notRead) + MapStamp() + string.Concat(drafts.OrderBy(d => d.Key, StringComparer.Ordinal).Select(d => $"{d.Key}|{d.Value.Number}\n")) + manifest.Json;
        if (kept?.From == from)
        {
            return kept;
        }
        // (right after a save both are the same reading)
        var other = saved ? _mapsHeld : _mapsSaved;
        if (other?.From == from)
        {
            return kept = other;
        }
        var mod = ModFolder.From(manifest);
        var named = saved ? CardEditor.StoryWays.Of(DiskManifest())["maps"] as JsonObject : _story["maps"] as JsonObject;
        return kept = new MapReading(from, mod, [.. (named ?? []).Select(m => m.Key).Where(ModMapReader.IsValidId).Select(id =>
            OwnMap.Of(drafts.TryGetValue(id, out var draft) ? draft : MapDraft.Read(Folder, MapFolder(id), id), mod.Maps.FirstOrDefault(m => m.Id == id), [.. mod.MapFindings.Where(f => f.Map == id).Select(f => f.Finding)]))]);
    }

    // mod.json with the changes not saved yet, the cards' too: a card not saved yet may sail to a map
    private JsonObject? UnsavedManifest()
    {
        if (Manifest() is not { } root)
        {
            return null;
        }
        if (_cards.Count > 0 || root.ContainsKey("cards"))
        {
            root["cards"] = new JsonArray([.. _cards.Select(c => (JsonNode)c.DeepClone())]);
        }
        return root;
    }

    private string MapFolder(string id) => Path.Combine(Folder, ModMapReader.Folder, id);

    // the other files of the maps by name, length and time (their pictures; the texts are held): changed in another program, they are read
    // again
    private string MapStamp()
    {
        var world = new DirectoryInfo(Path.Combine(Folder, ModMapReader.Folder));
        try
        {
            return !world.Exists ? "" : string.Concat(world.GetDirectories().SelectMany(d => d.GetFiles().Where(f => !IsHeld(d.Name, f.Name))).OrderBy(f => f.FullName, StringComparer.Ordinal)
                .Select(f => string.Create(CultureInfo.InvariantCulture, $"{f.FullName}|{f.Length}|{f.LastWriteTimeUtc.Ticks}\n")));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    // walks the sound maps as ModSet.Load does when the game reads the mod
    private Task<MapWalk> Walk(MapReading reading)
    {
        if (reading.Walk is { } begun)
        {
            return begun;
        }
        var (files, id, patches, maps, voyages) = (Game.Files, Id, Patches, reading.Mod.Maps, reading.Mod.Voyages.ToList());
        return reading.Walk = Task.Run(() =>
        {
            var worlds = new Dictionary<string, WorldData>(StringComparer.Ordinal);
            var found = new List<(string, MapFinding)>();
            if (maps.Count > 0)
            {
                var game = GameData.With(files, [new ModRecords(id, "", "", patches) { Maps = maps }]);
                foreach (var map in maps)
                {
                    var world = worlds[map.Id] = game.MapWorld(map.FullName)!;
                    found.AddRange(ModMapCheck.Find(map, world, game.World, voyages, goOn: true).All.Select(f => (map.Id, f)));
                }
            }
            return new MapWalk(worlds, found);
        });
    }

    /// <summary>
    /// Names a map that lies in the world folder in mod.json, with where a new game may begin on it (null: nowhere; <c>true</c>: any town; a
    /// town's code). One step of the undo, which leaves the map's files where they are. Returns why it was refused, or null.
    /// </summary>
    public string? NameMap(string id, string name, JsonNode? newGame) => EditStory(story =>
    {
        if (!ModMapReader.IsValidId(id))
        {
            return StoryEdit.No($"\"{id}\" cannot be a map's code: small letters, digits and - only.");
        }
        var changed = (JsonObject)story.DeepClone();
        if (changed["maps"] is not JsonObject maps)
        {
            changed["maps"] = maps = [];
        }
        if (maps.ContainsKey(id))
        {
            return StoryEdit.No($"The mod has a map \"{id}\" already.");
        }
        maps[id] = newGame is null ? new JsonObject() : new JsonObject { ["newGame"] = newGame.DeepClone() };
        return new StoryEdit(changed, null, $"Brought in the map {name}");
    });
}
