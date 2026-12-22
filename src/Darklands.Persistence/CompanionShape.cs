using System.Text.Json;
using System.Text.Json.Nodes;

namespace Darklands.Persistence;

/// <summary>
/// What a companion file (<see cref="ModdedSaves"/>) looks like: every part this program writes, with the kind of its value. A file with a
/// part of another kind was changed by hand or damaged, and is not used at all: the game then loads as the plain saved game, rather than
/// with half of what the mods remembered. A part that is not there is no fault (an older version did not write it), nor is one this
/// program does not know (a newer one wrote it).
/// </summary>
/// <remarks>
/// New code (no original). Some parts are left to their readers, which drop what they cannot read with a line in the notes, as
/// docs/MODS.md says: the values and quests of a mod (its new version may have changed them), its dungeons (made anew), the journal's
/// entries and the typed names.
/// </remarks>
internal static class CompanionShape
{
    // looks at one part: null when it is as it should be, else the path of what is not, from this part on ("" for the part itself)
    private delegate string? Shape(JsonNode? node);

    /// <summary>The path of the first part of the file that is not of its kind (<c>state/old-mill/until</c>), or null: the file is whole.</summary>
    public static string? Fault(JsonObject file) => File(file);

    // ---- the kinds of value ----

    private static readonly Shape Anything = _ => null;

    private static readonly Shape Word = node => node?.GetValueKind() == JsonValueKind.String ? null : "";

    private static readonly Shape Flag = node => node?.GetValueKind() is JsonValueKind.True or JsonValueKind.False ? null : "";

    private static readonly Shape Whole = node => Number(node) is null ? "" : null;

    // a value the .SAV holds as a 16-bit word, for the game's own places
    private static readonly Shape GameWord = node => Number(node) is >= short.MinValue and <= ushort.MaxValue ? null : "";

    // a game card or place by its number, a mod's by its id ("old-mill:366", "old-mill:mill")
    private static readonly Shape NumberOrId = node =>
        Number(node) is not null || (node?.GetValueKind() == JsonValueKind.String && ((string)node!).Contains(':')) ? null : "";

    // an event of the game as its record's bytes in hexadecimal digits
    private static readonly Shape EventRecord = node =>
        node?.GetValueKind() == JsonValueKind.String && (string)node! is { Length: 2 * EventRecords.Size } digits && digits.All(char.IsAsciiHexDigit) ? null : "";

    private static readonly Shape Things = node => NewPlaceStores.CanRead(node) ? null : "";

    private static int? Number(JsonNode? node) =>
        node is JsonValue value && value.GetValueKind() == JsonValueKind.Number && value.TryGetValue<int>(out var number) ? number : null;

    // a list, each entry of one shape
    private static Shape ListOf(Shape entry, int? count = null) => node =>
    {
        if (node is not JsonArray list || (count is { } n && list.Count != n))
        {
            return "";
        }
        return First(list.Select((one, i) => (i.ToString(System.Globalization.CultureInfo.InvariantCulture), entry(one))));
    };

    // an object whose names are ids or numbers, each value of one shape
    private static Shape Each(Shape value) => node => node is JsonObject all ? First(all.Select(p => (p.Key, value(p.Value)))) : "";

    // an object with parts of its own; those it does not have, and others, are no fault
    private static Shape With(params (string Name, Shape Shape)[] parts) => node =>
        node is JsonObject one ? First(parts.Where(p => one.ContainsKey(p.Name)).Select(p => (p.Name, p.Shape(one[p.Name])))) : "";

    private static Shape Either(Shape one, Shape other) => node => one(node) is null ? null : other(node);

    private static string? First(IEnumerable<(string Name, string? Fault)> parts) =>
        parts.Where(p => p.Fault is not null).Select(p => p.Fault!.Length == 0 ? p.Name : $"{p.Name}/{p.Fault}").FirstOrDefault();

    // ---- the file ----

    private static readonly Shape Marks = ListOf(With(("id", Word), ("name", Word), ("version", Word), ("hash", Word)));

    // a battlefield packed (DungeonSaves), with the mods' items and enemies in it
    private static readonly Shape Field = With(("data", Word),
        ("items", ListOf(With(("code", Whole), ("id", Word), ("standIn", Whole), ("weight", Whole)))),
        ("enemies", ListOf(With(("sheet", Whole), ("id", Word), ("variant", Whole), ("standIn", Whole)))));

    private static readonly Shape Quest = Either(
        With(("deadline", Whole), ("entries", ListOf(Anything)), ("from", NumberOrId), ("onRoad", Flag), ("paid", Flag),
            ("giver", With(("list", Word), ("names", ListOf(Whole)))), ("destination", Each(Anything)), ("reward", With(("florins", Whole), ("reputation", Whole)))),
        // (one that is no object at all is dropped with a note)
        node => node is JsonObject ? "" : null);

    private static readonly Shape ModState = With(("version", Word), ("declared", Each(Word)), ("game", Each(Anything)), ("places", Each(Anything)), ("until", Each(Whole)),
        ("quests", Each(Quest)), ("encountersMet", Each(Whole)), ("mapEvents", Each(With(("met", Whole), ("resting", Flag)))),
        ("events", With(("since", Each(Whole)), ("due", Each(Whole)), ("shown", Each(Whole)))),
        ("dungeons", Each(With(("definition", Word), ("found", Flag), ("leaderEndsTheVisit", Flag), ("field", Field)))));

    private static readonly Shape Brews = ListOf(With(("event", Whole), ("potion", Word), ("grade", Whole)));

    private static readonly Shape Place = With(("reputation", GameWord), ("flags", GameWord), ("mark", GameWord), ("localValues", ListOf(GameWord, 3)),
        ("recorded", ListOf(GameWord, 3)), ("cacheHandle", Whole), ("store", Things), ("events", ListOf(EventRecord)), ("brews", Brews),
        ("characters", ListOf(Either(Whole, With(("at", Whole), ("in", Whole), ("name", Word), ("short", Word))))));

    private static readonly Shape Telling = With(("hour", Whole), ("at", Whole), ("item", Whole), ("place", Whole), ("card", Word), ("block", Whole), ("text", Word), ("language", Word),
        ("conditions", ListOf(Flag)), ("values", Each(With(("shown", Word), ("parts", ListOf(Either(Word, With(("key", Word), ("text", Word)))))))), ("recovered", Flag));

    private static readonly Shape Journal = With(("version", Whole), ("entries", ListOf(With(("kind", Word),
        ("subject", With(("tag", Whole), ("place", Whole), ("giver", Whole), ("owner", Whole), ("type", Whole), ("day", Whole), ("year", Whole))),
        ("group", Word), ("ending", Word), ("until", Whole), ("tellings", ListOf(Telling))))));

    private static readonly Shape File = With(("format", Whole), ("mods", Marks), ("playedWith", Marks), ("cards", Each(NumberOrId)),
        ("items", ListOf(With(("in", Word), ("at", ListOf(Whole)), ("item", Word), ("standIn", Whole), ("count", Whole)))),
        ("saints", ListOf(With(("record", Whole), ("saint", Word)))),
        ("formulae", ListOf(With(("record", Whole), ("formula", Word), ("grade", Whole)))),
        ("brews", Brews),
        ("state", Each(ModState)),
        ("newPlaces", With(("party", Word), ("atArrival", Flag), ("battle", Word), ("places", Each(Place)))),
        ("encounterUnderWay", Flag), ("interrupted", With(("card", NumberOrId), ("previous", NumberOrId), ("arrival", Flag))),
        ("dungeon", With(("mod", Word), ("card", NumberOrId), ("page", Word), ("previous", NumberOrId), ("definition", Word), ("newEachTime", Flag), ("castle", Flag),
            ("leader", Flag), ("leaderEndsTheVisit", Flag), ("clearedLevels", Whole), ("carried", Whole), ("object", NumberOrId), ("field", Field))),
        ("placesFrom", ListOf(Word)), ("placeCards", Each(Each(NumberOrId))),
        ("names", ListOf(With(("savedAs", Word), ("shortSavedAs", Word), ("name", Word), ("short", Word)))), ("journal", Journal));
}
