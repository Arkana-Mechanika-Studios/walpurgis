using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Maps;

/// <summary>
/// A map's two files as the Workshop holds them, with the changes not saved yet: the very text of each, so that what nobody changed is
/// written back byte for byte. A draft is never changed; an edit makes another one, and the undo history keeps the old.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed record MapDraft
{
    // UTF-8 that says so when some bytes are none
    private static readonly UTF8Encoding Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static readonly byte[] Mark = [0xEF, 0xBB, 0xBF];

    private static long _made;

    private MapDraft(string id, string folder) => (Id, Folder) = (id, folder);

    /// <summary>The map's code: its folder's name in the mod's world folder.</summary>
    public string Id { get; }

    /// <summary>The map's folder on the disk.</summary>
    public string Folder { get; private init; }

    /// <summary>A number no other draft has, for telling whether something was read from this one.</summary>
    public long Number { get; private init; } = Interlocked.Increment(ref _made);

    /// <summary>world.json's text without a mark at its start, or null: the file cannot be read.</summary>
    public string? World { get; private init; }

    /// <summary>
    /// world.json's object, never changed; null when the file is no JSON a program can read, or has a word twice in one object.
    /// </summary>
    public JsonObject? Json { get; private init; }

    /// <summary>The name of the land's file in <see cref="Folder"/>, or null: none is named that can be read.</summary>
    public string? LandName { get; private init; }

    /// <summary>The land's letters, or null without a file.</summary>
    public LandText? Land { get; private init; }

    /// <summary>
    /// The name of the file of the map that could not be read, or null: both could. It may be open in another program just now, or be
    /// missing.
    /// </summary>
    public string? NotRead { get; private init; }

    /// <summary>
    /// Why that file will not be read as it is (it is too large, or behind a link), or null: it may be readable again in a moment.
    /// </summary>
    public string? NeverRead { get; private init; }

    /// <summary>The name of the land's file as world.json gives it, also when it could not be read.</summary>
    public string? LandNamed { get; private init; }

    /// <summary>
    /// What lay under the ground of the towns that were put or moved here since the files were read: each square with its letter, which comes
    /// back when the town moves on. The land's own file has no room for it.
    /// </summary>
    public ImmutableDictionary<(int Column, int Row), char> Covered { get; private init; } = ImmutableDictionary<(int Column, int Row), char>.Empty;

    /// <summary>Why the page cannot change this map, in words, or null: it can.</summary>
    public string? Fixed { get; private init; }

    // whether the files begin with a mark that says they are UTF-8 (some editors write one): it is written again
    private bool WorldMarked { get; init; }
    private bool LandMarked { get; init; }

    /// <summary>
    /// Reads the map in <paramref name="folder"/>, which must be in the mod's folder <paramref name="modFolder"/>. A file behind a link, or
    /// one too large for the game, is not read.
    /// </summary>
    public static MapDraft Read(string modFolder, string folder, string id)
    {
        var world = TextFile.Read(modFolder, folder, ModMapReader.FileName);
        var json = world is null ? null : ObjectOf(world.Text);
        var landName = json is null ? null : CardPhrases.Str(json["map"]);
        // without a readable world.json the land may still be found: the one text file beside it
        landName ??= Directory.Exists(folder) && Directory.GetFiles(folder, "*.txt") is [var only] ? Path.GetFileName(only) : null;
        var land = landName is { Length: > 0 } && landName == Path.GetFileName(landName) ? TextFile.Read(modFolder, folder, landName) : null;
        var notRead = world is null ? ModMapReader.FileName : land is null ? landName : null;
        return new MapDraft(id, folder)
        {
            NeverRead = notRead is { Length: > 0 } && notRead == Path.GetFileName(notRead) ? TextFile.WhyNever(modFolder, folder, notRead) : null,
            World = world?.Text, WorldMarked = world?.Marked == true, Json = json,
            LandNamed = landName, NotRead = notRead,
            LandName = land is null ? null : landName, Land = land is null ? null : LandText.Of(land.Text), LandMarked = land?.Marked == true,
            Fixed = world is null ? $"{ModMapReader.FileName} cannot be read."
                : json is null ? $"{ModMapReader.FileName} {(OwnMap.WrittenTwice(world.Text) is null ? "is no JSON the program can read" : "has a name twice between the same braces")}, so the page changes nothing on this map. Mend it in a text editor first."
                : !world.Exact || land is { Exact: false }
                    ? $"{(world.Exact ? landName : ModMapReader.FileName)} is not written as UTF-8 text, so the page could not write it back as it was. Save it as UTF-8 in a text editor first."
                : null,
        };
    }

    /// <summary>The draft with another text of world.json, which must be an object still.</summary>
    public MapDraft WithWorld(string text) =>
        text == World ? this : this with { World = text, Json = ObjectOf(text) ?? throw new JsonException("the map's text is no object"),
            Number = Interlocked.Increment(ref _made) };

    /// <summary>The same texts for the map's files in another folder.</summary>
    public MapDraft In(string folder) => this with { Folder = folder };

    /// <summary>The draft just read, with what the towns on its land are known to cover.</summary>
    public MapDraft Covering(ImmutableDictionary<(int Column, int Row), char> covered) => this with { Covered = covered };

    /// <summary>The draft with another land, and what the towns' ground on it covers.</summary>
    public MapDraft WithLand(LandText land, ImmutableDictionary<(int Column, int Row), char> covered) =>
        ReferenceEquals(land, Land) ? this : this with { Land = land, Covered = covered, Number = Interlocked.Increment(ref _made) };

    /// <summary>The codes of its towns and places.</summary>
    public IEnumerable<string> Ids() => new[] { "cities", "places" }.SelectMany(list => Json?[list] as JsonArray ?? []).OfType<JsonObject>()
        .Select(e => CardPhrases.Str(e["id"])).OfType<string>();

    /// <summary>The bytes of the files the page may write, by their names.</summary>
    public IEnumerable<(string Name, byte[] Bytes)> Files()
    {
        if (Fixed is not null || World is null)
        {
            yield break;
        }
        yield return (ModMapReader.FileName, Bytes(World, WorldMarked));
        if (Land is not null && LandName is not null)
        {
            yield return (LandName, Bytes(Land.Text, LandMarked));
        }
    }

    private static byte[] Bytes(string text, bool marked) => [.. marked ? Mark : [], .. Strict.GetBytes(text)];

    /// <summary>Whether two drafts would be the same files.</summary>
    public bool SameFiles(MapDraft other) => ReferenceEquals(this, other)
        || World == other.World && WorldMarked == other.WorldMarked && LandName == other.LandName && LandMarked == other.LandMarked && Fixed == other.Fixed
            && (ReferenceEquals(Land, other.Land) || Land is not null && other.Land is not null && Land.DifferentFrom(other.Land) is { Count: 0 });

    /// <summary>
    /// How many changes lie between two drafts, as the number of changes not saved counts them: what is said of each town, place and line of
    /// ships, one that was moved counted once; at least one when they are not the same.
    /// </summary>
    public int ChangesFrom(MapDraft other) => this == other ? 0 : Json is null || other.Json is null ? 1 : Math.Max(1, JsonSpot.Count(other.Json, Json, ["x", "y", "exit"]));

    /// <summary>
    /// The texts for the game's reader in place of the files (<see cref="ModManifest.Unsaved"/>); none of a map it must read from the disk
    /// itself.
    /// </summary>
    public IEnumerable<KeyValuePair<string, string>> Texts()
    {
        if (Fixed is not null || World is null)
        {
            yield break;
        }
        yield return new($"{ModMapReader.Folder}/{Id}/{ModMapReader.FileName}", World);
        if (Land is not null)
        {
            yield return new($"{ModMapReader.Folder}/{Id}/{LandName}", Land.Text);
        }
    }

    /// <summary>The object of a file, or null: no JSON, or a word written twice in one object.</summary>
    public static JsonObject? ObjectOf(string text)
    {
        try
        {
            var root = KeptJson.Parse(text) as JsonObject;
            LookInto(root);
            return root;
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    // an object made from a text finds a word written twice, or a text with half a letter, only when it is looked into, and then throws:
    // here, and never later
    private static void LookInto(JsonNode? node)
    {
        _ = (node as JsonValue)?.TryGetValue<string>(out _);
        foreach (var inside in node switch { JsonObject o => o.Select(p => p.Value), JsonArray a => a, _ => [] })
        {
            LookInto(inside);
        }
    }

    // a text file as read: whether it began with the mark, and whether its text gives the same bytes again
    private sealed record TextFile(string Text, bool Marked, bool Exact)
    {
        // why a file that is there is not read as it is, in words, or null
        public static string? WhyNever(string modFolder, string folder, string file)
        {
            var path = Path.Combine(folder, file);
            return !File.Exists(path) ? null : ModLimits.LinkOnTheWay(modFolder, Path.GetRelativePath(modFolder, path).Replace('\\', '/')) is not null
                ? $"{file} is behind a link: it is not read" : ModLimits.TextFileProblem(path);
        }

        public static TextFile? Read(string modFolder, string folder, string file)
        {
            var path = Path.Combine(folder, file);
            try
            {
                if (!File.Exists(path) || WhyNever(modFolder, folder, file) is not null)
                {
                    return null;
                }
                var bytes = File.ReadAllBytes(path);
                var marked = bytes.AsSpan().StartsWith(Mark);
                try
                {
                    return new TextFile(Strict.GetString(bytes, marked ? Mark.Length : 0, bytes.Length - (marked ? Mark.Length : 0)), marked, Exact: true);
                }
                catch (DecoderFallbackException)
                {
                    // read as the game reads it, to be shown only
                    return new TextFile(File.ReadAllText(path), marked, Exact: false);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
