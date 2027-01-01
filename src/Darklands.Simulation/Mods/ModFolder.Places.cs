using System.Text.Json;
using Darklands.Content.Records;
using Darklands.Core;

namespace Darklands.Simulation.Mods;

/// <content>The reading of a mod's <c>places</c> (docs/MODS.md "New places").</content>
public sealed partial class ModFolder
{
    /// <summary>The places the mod adds to the travel map, in the order written.</summary>
    public IReadOnlyList<ModPlaceEntry> Places { get; private init; } = [];

    /// <summary>The mod's own pictures on the travel map: its places', and the marks of its map events and its borders.</summary>
    public IEnumerable<ModPicture> MapPictures => Places.Select(p => p.PictureFile).Concat(MapEvents.Select(e => e.MarkPicture))
        .Concat(Borders.Select(b => b.MarkPicture)).OfType<ModPicture>();

    // a picture of the mod's own on the travel map, by its name in mod.json; the file is looked at when the map shows it
    private static ModPicture? MapPictureOf(string folder, string id, string named, out string? problem) =>
        ModFileNames.Resolve(folder, id, named, ModFileNames.PictureExtensions, out problem) is var (name, path) ? new ModPicture(name, path, null, "", false) : null;

    /// <summary>The most places one mod may add.</summary>
    public const int MaxPlaces = 64;

    private static readonly string[] PlaceKeys = ["name", "kind", "icon", "at", "notice", "card", "if", "//"];

    /// <summary>
    /// The mod's <c>places</c>: <c>{ "mill": { "name": "Old Mill", "kind": "village", "at": [152, 410], "icon": 8, "notice": 3, "card": 368,
    /// "if": ... } }</c> (<c>icon</c>: one of the game's by its number, or a picture of the mod's own by its name), each by a name of the mod's
    /// own that never changes (a saved game knows the place by it). A problem line for each one that cannot be used. Whether its square can be stood on is asked later, with the game's map (<see cref="ModNewPlaces.Check"/>).
    /// </summary>
    private static List<ModPlaceEntry> ReadPlaces(JsonElement root, string id, string folder, IReadOnlyList<DataCardDefinition> cards, CardReader conditions, List<string> problems)
    {
        var places = new List<ModPlaceEntry>();
        if (!root.TryGetProperty("places", out var all))
        {
            return places;
        }
        if (all.ValueKind != JsonValueKind.Object)
        {
            problems.Add($"{id}: \"places\" in {ManifestName} must be an object of places by name, e.g. {{ \"mill\": {{ \"name\": \"Old Mill\", \"kind\": \"village\", \"at\": [152, 410] }} }}");
            return places;
        }
        foreach (var entry in all.EnumerateObject().Where(p => p.Name != "//"))
        {
            var where = $"{id}: place \"{entry.Name}\"";
            if (!NewItems.IsPlainName(entry.Name))
            {
                problems.Add($"{where}: a place's name in mod.json starts with a lower-case letter and holds only lower-case letters, digits and \"-\"");
            }
            else if (places.Any(p => p.Key == entry.Name))
            {
                problems.Add($"{where} is written twice");
            }
            else if (places.Count == MaxPlaces)
            {
                problems.Add($"{id}: a mod adds at most {MaxPlaces} places");
                break;
            }
            else if (ReadPlace(entry.Value, where, id, folder, entry.Name, cards, conditions, problems) is { } place)
            {
                places.Add(place);
            }
        }
        return places;
    }

    // one place, or null with the problem
    private static ModPlaceEntry? ReadPlace(JsonElement e, string where, string id, string folder, string key, IReadOnlyList<DataCardDefinition> cards, CardReader conditions,
        List<string> problems)
    {
        ModPlaceEntry? Fail(string why)
        {
            problems.Add($"{where}{why}");
            return null;
        }
        if (e.ValueKind != JsonValueKind.Object)
        {
            return Fail(" must be an object");
        }
        if (e.EnumerateObject().Select(p => p.Name).FirstOrDefault(n => !PlaceKeys.Contains(n)) is { } unknown)
        {
            return Fail($" knows name, kind, icon, at, notice, card and if, not \"{unknown}\"");
        }
        // the name goes into the card texts and onto the map, so it holds only what their fonts show; a translation may write any letters
        var name = Text(e, "name")?.Trim() ?? "";
        if (name.Length is 0 or > ModPlaceEntry.MaxName || name.Contains('$', StringComparison.Ordinal) || name.Any(char.IsControl)
            || GameTextCodec.Decode(GameTextCodec.Encode(name)) != name)
        {
            return Fail($" needs a \"name\" of at most {ModPlaceEntry.MaxName} letters the game can show, without $");
        }
        if (NewPlaceKind.Of(Text(e, "kind") ?? "") is not { } kind)
        {
            return Fail($" needs a \"kind\", one of {string.Join(", ", NewPlaceKind.All.Select(k => k.Word))} (a whole new city cannot be added)");
        }
        var icon = kind.Icon;
        ModPicture? picture = null;
        if (e.TryGetProperty("icon", out var i) && i.ValueKind == JsonValueKind.String)
        {
            // the cell of the map keeps the kind's own icon: what the steps read, and what is shown when the file cannot be
            picture = MapPictureOf(folder, id, i.GetString()!, out var wrong);
            if (picture is null)
            {
                return Fail($": \"icon\": {wrong}");
            }
        }
        else if (i.ValueKind != JsonValueKind.Undefined && (!WholeNumber(i, out icon) || !PlaceRules.Icons.Contains(icon)))
        {
            return Fail($": \"icon\" must be one of the icons the game's own places use: {string.Join(", ", PlaceRules.Icons)} (0 is a city's, 15 a lair's), "
                + $"or a picture of the mod's own (\"mod:{id}/pictures/mill.png\")");
        }
        if (!e.TryGetProperty("at", out var at) || ReadSquare(at) is not var (column, row))
        {
            return Fail(" needs an \"at\": the square of the travel map it stands on, as [column, row], e.g. [152, 410]");
        }
        // the map shows a name only when the mod asks for it
        var notice = 0;
        if (e.TryGetProperty("notice", out var n) && (!WholeNumber(n, out notice) || notice is < 0 or > ModPlaceEntry.MaxNotice))
        {
            return Fail($": \"notice\" is a whole number of squares from 0 (its name is not shown on the map, as without it) to {ModPlaceEntry.MaxNotice}");
        }
        var card = ModPlaceEntry.NoCard;
        if (e.TryGetProperty("card", out var c))
        {
            if (OwnCard(c, cards) is not { } own)
            {
                return Fail(": \"card\" must be the number or the name of one of the mod's own cards");
            }
            card = own.Number;
            if (card <= CardRegistry.LastOriginalCard)
            {
                return Fail($": card {card} is a game card; a place opens one of the mod's new cards ({CardRegistry.LastOriginalCard + 1} and up)");
            }
        }
        CardCondition? condition = null;
        if (e.TryGetProperty("if", out var asked))
        {
            var before = conditions.Problems.Count;
            condition = conditions.Condition(asked, $"{where}, \"if\"");
            // (the reader names the card it reads; there is none here)
            problems.AddRange(conditions.Problems.Skip(before).Select(p => p.Replace($"{id}: card #0: ", "", StringComparison.Ordinal)));
            if (condition is null)
            {
                return null;
            }
        }
        return new ModPlaceEntry($"{id}:{key}", kind.Word, name, icon, column, row, notice, card, condition) { Picture = picture?.Name, PictureFile = picture };
    }
}
