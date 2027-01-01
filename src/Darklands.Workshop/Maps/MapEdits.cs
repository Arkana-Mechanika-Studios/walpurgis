using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Maps;

/// <summary>A change of a map: the texts it then has, or why it was refused.</summary>
/// <param name="Draft">The map's new texts; null when it was refused.</param>
/// <param name="Refused">Why nothing changes, in words, or null.</param>
/// <param name="Label">What the undo calls the step ("Moved Isleham").</param>
/// <param name="Said">More there is to say of it, or "".</param>
/// <param name="Story">mod.json's story parts when they change with it, or null.</param>
internal sealed record MapEdit(MapDraft? Draft, string? Refused, string Label, string Said = "", JsonObject? Story = null)
{
    /// <summary>An edit refused with <paramref name="why"/>.</summary>
    public static MapEdit No(string why) => new(null, why, "");
}

/// <summary>
/// The edits of a map of the mod's own (docs/workshop/14-maps.md): each reads the map as it stands and gives its new texts, in which nothing
/// but the words and letters concerned is another (<see cref="WorldText"/>, <see cref="LandText"/>). What the game would refuse is not asked
/// here: its own reader looks at the result (<see cref="RecordsProject.EditMap"/>).
/// </summary>
// Not in the original: the Workshop's page of maps.
internal static partial class MapEdits
{
    private const string Cities = "cities", Places = "places", Crossings = "crossings", Docks = "docks";

    private static (string List, int Index) Entry(int number) => number < Location.CityCount ? (Cities, number) : (Places, number - Location.CityCount);

    // the text with one town or place changed
    private static string Changed(string world, OwnSpot spot, Action<JsonObject> change)
    {
        var (list, index) = Entry(spot.Number);
        var json = (JsonObject)((JsonArray)MapDraft.ObjectOf(world)![list]!)[index]!.DeepClone();
        change(json);
        return WorldText.Set(world, list, index, json);
    }

    private static void Put(JsonObject json, string field, JsonNode? value)
    {
        if (value is null)
        {
            json.Remove(field);
        }
        else
        {
            json[field] = value.DeepClone();
        }
    }

    private static string N(int number) => number.ToString(CultureInfo.InvariantCulture);

    // ---- where things stand ----

    /// <summary>A town or place moved to a square; a town's ground and gate go along with it.</summary>
    public static MapEdit Move(OwnMap map, int number, (int Column, int Row) at)
    {
        if (map.Spot(number) is not { } spot || map.Draft.Land is not { } land || map.Land is null)
        {
            return MapEdit.No("The land of this map cannot be read, so nothing can be moved on it.");
        }
        if (spot.At == at)
        {
            return new MapEdit(map.Draft, null, "");
        }
        var stand = new MapStand(map, land, spot);
        if (stand.WhyNot(at) is { } why)
        {
            return MapEdit.No($"{spot.Name} cannot stand there: {why}.");
        }
        var letters = stand.Letters(at);
        var gate = spot.IsTown ? stand.GateFor(at) : null;
        var world = Changed(map.Draft.World!, spot, json =>
        {
            (json["x"], json["y"]) = (at.Column, at.Row);
            if (gate is var (column, row))
            {
                json["exit"] = new JsonArray(column, row);
            }
        });
        var said = $"Moved {spot.Name}." + LettersSaid(map, letters);
        if (gate is { } now && spot.Exit is { } was && stand.HasRoad(was) && !stand.HasRoad(now))
        {
            said += " No road leads to its gate now.";
        }
        if (!spot.IsTown && spot.Id is null)
        {
            said += " It has no code: saved games know it by where it stands, and in games begun before it will be a new place.";
        }
        said += LiesSaid(spot.IsTown ? stand.LiesOn(at) : "");
        return new MapEdit(map.Draft.WithWorld(world).WithLand(land.With(letters), stand.Covers(at)), null, $"Moved {spot.Name}", said);
    }

    // how many squares of the land's file an edit changes, in words
    private static string LettersSaid(OwnMap map, Dictionary<(int Column, int Row), char> letters)
    {
        var changed = letters.Count(l => map.Draft.Land![l.Key.Column, l.Key.Row] != l.Value);
        return changed == 0 ? "" : $" {Counted.Of(changed, "square")} of {map.Draft.LandName} changed with it.";
    }

    private static string LiesSaid(string what) => what.Length == 0 ? "" : $" It lies on {what} now: that comes back when you move it on.";

    /// <summary>A town's gate put on another square.</summary>
    public static MapEdit Gate(OwnMap map, int number, (int Column, int Row) gate)
    {
        if (map.Spot(number) is not { IsTown: true } town || map.Draft.Land is not { } land || map.Land is null)
        {
            return MapEdit.No("Only a town has a gate.");
        }
        return new MapStand(map, land, town).WhyNoGate(gate) is { } why ? MapEdit.No($"The gate cannot be there: {why}.")
            : town.Exit == gate ? new MapEdit(map.Draft, null, "")
            : new MapEdit(map.Draft.WithWorld(Changed(map.Draft.World!, town, json => json["exit"] = new JsonArray(gate.Column, gate.Row))), null,
                $"Moved the gate of {town.Name}", $"Moved the gate of {town.Name}.");
    }

    /// <summary>
    /// A new town or place of <paramref name="kind"/> on a square, last in its list as the game's order counts; <paramref name="number"/> is
    /// the number it got. A town begins small, with the little nearly every town has (<see cref="TownLook.New"/>). Its code is made from its
    /// name, and none of
    /// <paramref name="used"/>, those saved games may know.
    /// </summary>
    public static MapEdit PutDown(OwnMap map, string kind, (int Column, int Row) at, IReadOnlySet<string> used, out int number)
    {
        var town = kind == OwnSpot.Town;
        var count = ((map.Json?[town ? Cities : Places] as JsonArray)?.Count ?? 0);
        number = town ? count : Location.CityCount + count;
        if (map.Draft.Land is not { } land || map.Land is null)
        {
            return MapEdit.No("The land of this map cannot be read, so nothing can be put on it.");
        }
        if (count >= (town ? Location.CityCount : ModMapReader.MostPlaces))
        {
            return MapEdit.No($"A map has at most {(town ? $"{N(Location.CityCount)} towns" : $"{N(ModMapReader.MostPlaces)} places besides its towns")}.");
        }
        var word = town ? "town" : MapWords.Kind(kind);
        var name = town ? "New town" : MapWords.NewName(kind);
        var stand = new MapStand(map, land, kind);
        if (stand.WhyNot(at) is { } why)
        {
            return MapEdit.No($"The {word} cannot stand there: {why}.");
        }
        var id = IdFrom(map, name, used);
        JsonObject json;
        if (town)
        {
            var (column, row) = stand.GateFor(at)!.Value;
            json = new JsonObject
            {
                ["id"] = id, ["name"] = name, ["x"] = at.Column, ["y"] = at.Row, ["exit"] = new JsonArray(column, row),
            };
            TownLook.New(count, harbour: false).WriteInto(json);
        }
        else
        {
            json = new JsonObject { ["id"] = id, ["name"] = name, ["kind"] = kind, ["x"] = at.Column, ["y"] = at.Row };
        }
        var letters = stand.Letters(at);
        return new MapEdit(map.Draft.WithWorld(WorldText.Add(map.Draft.World!, town ? Cities : Places, json)).WithLand(land.With(letters), stand.Covers(at)), null,
            $"Put down a {word}", $"Put down a {word}: give it its name in the panel." + LettersSaid(map, letters) + LiesSaid(stand.LiesOn(at)));
    }

    private static int Far((int Column, int Row) a, (int Column, int Row) b) =>
        (a.Column - b.Column) * (a.Column - b.Column) * 16 + (a.Row - b.Row) * (a.Row - b.Row);

    /// <summary>
    /// A town or place taken out, with the ships that sail to it. Refused while a story names it (<paramref name="named"/> says where). With
    /// fewer than two towns left the map is unfinished again, and the page says so (<see cref="MapSteps"/>).
    /// </summary>
    public static MapEdit TakeOut(OwnMap map, int number, IReadOnlyList<string> named, JsonObject story)
    {
        if (map.Spot(number) is not { } spot)
        {
            return MapEdit.No("It is not on the map any more.");
        }
        // another with the same code stays: what names the code goes on meaning that one
        var twins = Twins(map, spot);
        if (named.Count > 0 && twins.Count == 0)
        {
            return MapEdit.No($"The mod still names {spot.Name}, in {MapWords.List(named)}. Change that first.");
        }
        var world = map.Draft.World!;
        var ships = 0;
        var gone = spot.IsTown && !twins.Any(t => t.IsTown);
        if (gone && spot.Id is not null)
        {
            foreach (var other in map.Spots.Where(s => s.IsTown && s != spot && DocksOf(s).Contains(spot.Id!)))
            {
                world = Changed(world, other, json => PutDocks(json, DocksOf(other).Where(d => d != spot.Id)));
                ships++;
            }
            ships += DocksOf(spot).Count(d => map.Spots.FirstOrDefault(s => s.Id == d) is { } other && !DocksOf(other).Contains(spot.Id!));
            var crossings = map.Json?[Crossings] as JsonArray ?? [];
            for (var i = crossings.Count - 1; i >= 0; i--)
            {
                if (spot.Id is not null && CardPhrases.Str((crossings[i] as JsonObject)?["city"]) == spot.Id)
                {
                    world = WorldText.Remove(world, Crossings, i).Text;
                    ships++;
                }
            }
        }
        var (list, index) = Entry(number);
        (world, var comment) = WorldText.Remove(world, list, index);
        var draft = map.Draft.WithWorld(world);
        var letters = new Dictionary<(int Column, int Row), char>();
        if (spot.IsTown && map.Land is not null && map.Draft.Land is { } land && spot.At is not null)
        {
            var stand = new MapStand(map, land, spot);
            letters = stand.Left();
            draft = draft.WithLand(land.With(letters), stand.Uncovered());
        }
        // a new game that began in this very town begins nowhere now
        JsonObject? changed = null;
        if (gone && spot.Id is not null && BeginsIn(story, map, spot.Id))
        {
            changed = (JsonObject)story.DeepClone();
            ((JsonObject)changed["maps"]![map.Id]!).Remove("newGame");
        }
        var label = $"Took out {spot.Name}" + (ships == 0 ? "" : $" and {Counted.Of(ships, "ship line")}");
        return new MapEdit(draft, null, label, label + "." + LettersSaid(map, letters) + (comment ? " The comment above it went with it." : "")
            + (changed is null ? "" : " New games began there: none begins on this map now."), changed);
    }

    // the others of a map that have the code of one: a mistake, made by hand in the file
    private static List<OwnSpot> Twins(OwnMap map, OwnSpot spot) => spot.Id is null ? [] : [.. map.Spots.Where(s => s.Number != spot.Number && s.Id == spot.Id)];

    // whether a new game begins in the town of this code
    private static bool BeginsIn(JsonObject story, OwnMap map, string id) =>
        CardPhrases.Str(((story["maps"] as JsonObject)?[map.Id] as JsonObject)?["newGame"]) == id;

    // ---- what the file says of them ----

    /// <summary>The name of the map itself.</summary>
    public static MapEdit NameOfMap(OwnMap map, string name)
    {
        var root = (JsonObject)map.Json!.DeepClone();
        root["name"] = name.Trim();
        return new MapEdit(map.Draft.WithWorld(KeptJson.Write(map.Draft.World!, root)), null, $"Named the map {name.Trim()}");
    }

    /// <summary>
    /// The author's own picture for the small map (F6) by its file in the map's folder, or none (null): the game draws the land.
    /// </summary>
    public static MapEdit SmallMap(OwnMap map, string? file) => OneWord(map, "smallMap", file, "The small map (F6)");

    /// <summary>The folder of the map's own tiles, by its name in the map's folder; null: it has none.</summary>
    public static MapEdit Tiles(OwnMap map, string? folder) => OneWord(map, "tiles", folder, "The map's tiles");

    // a file or folder of the map's that world.json names by one word
    private static MapEdit OneWord(OwnMap map, string word, string? file, string label)
    {
        var root = (JsonObject)map.Json!.DeepClone();
        Put(root, word, file is null ? null : JsonValue.Create(file));
        return new MapEdit(map.Draft.WithWorld(KeptJson.Write(map.Draft.World!, root)), null, label);
    }

    /// <summary>One word of a town or place set, or taken out (null: what the game gives without it).</summary>
    public static MapEdit Set(OwnMap map, int number, string field, JsonNode? value, string label) =>
        map.Spot(number) is not { } spot ? MapEdit.No("It is not on the map any more.")
        : JsonNode.DeepEquals(spot.Json[field], value) ? new MapEdit(map.Draft, null, "")
        : new MapEdit(map.Draft.WithWorld(Changed(map.Draft.World!, spot, json => Put(json, field, value))), null, $"{label} of {spot.Name}");

    /// <summary>
    /// Its name. While the code was made from the name before and no saved version had it (<paramref name="saved"/>), the code follows; else
    /// it stays, as saved games and stories know the town by it.
    /// </summary>
    public static MapEdit Rename(OwnMap map, int number, string name, Func<string, bool> saved, IReadOnlySet<string> used, Func<string, bool> named, JsonObject story)
    {
        if (map.Spot(number) is not { } spot)
        {
            return MapEdit.No("It is not on the map any more.");
        }
        var renamed = Set(map, number, "name", name.Trim(), "Name") with { Label = $"Named {spot.Name} {name.Trim()}" };
        if (renamed.Draft is not { } draft || draft == map.Draft || spot.Id is not { } id || saved(id) || named(id) || Twins(map, spot).Count > 0
            || !Regex.IsMatch(id, $"^{Regex.Escape(PlaceEdits.KeyOf(spot.Name, _ => false))}(-[0-9]+)?$", RegexOptions.CultureInvariant))
        {
            return renamed;
        }
        return WithCode(renamed, map, spot, IdFrom(map, name.Trim(), used, without: id), story, follows: true);
    }

    /// <summary>
    /// Another code for a town or place, or its first one; ships, crossings and the new game follow. Refused while a story names it, and for
    /// one that another has. When two have the same code by mistake, only this one gets another; <paramref name="meant"/> says whether what
    /// names the code means this one, and is asked for where that is not clear (<see cref="AskWhich"/>).
    /// </summary>
    public static MapEdit ChangeId(OwnMap map, int number, string id, IReadOnlyList<string> named, JsonObject story, bool? meant = null)
    {
        if (map.Spot(number) is not { } spot)
        {
            return MapEdit.No("It is not on the map any more.");
        }
        id = id.Trim();
        if (id == spot.Id)
        {
            return new MapEdit(map.Draft, null, "");
        }
        if (!ModMapReader.IsValidId(id))
        {
            return MapEdit.No("A code has small letters without accents, digits and - only.");
        }
        if (map.Spots.FirstOrDefault(s => s.Id == id) is { } other)
        {
            return MapEdit.No($"{other.Name} has this code: no two on a map have the same.");
        }
        if (meant is null && AskWhich(map, number, named, story) is { } asked)
        {
            return MapEdit.No($"{spot.Name} and {asked.Other.Name} have the same code, and {MapWords.List(asked.Names)} {(asked.Names.Count > 1 ? "name" : "names")} it. "
                + "Say first which of the two is meant.");
        }
        if (named.Count > 0 && meant != false)
        {
            return MapEdit.No($"The mod still names {spot.Name} by its code, in {MapWords.List(named)}. Change that first.");
        }
        var label = $"Code of {spot.Name}";
        return spot.Id is not null ? WithCode(new MapEdit(map.Draft, null, label), map, spot, id, story, follows: meant != false)
            : new MapEdit(map.Draft.WithWorld(Changed(map.Draft.World!, spot, json => json["id"] = id)), null, label);
    }

    /// <summary>
    /// Whether it has to be asked which of two with the same code is meant before one gets another: what names the code, in words, and the
    /// other of the two. Null: nothing names it, or only one of them can be meant, as ships sail to towns alone.
    /// </summary>
    public static (OwnSpot Other, IReadOnlyList<string> Names)? AskWhich(OwnMap map, int number, IReadOnlyList<string> named, JsonObject story)
    {
        if (map.Spot(number) is not { Id: { } id } spot || Twins(map, spot) is not [var first, ..] twins)
        {
            return null;
        }
        var names = named.ToList();
        if (spot.IsTown && twins.FirstOrDefault(t => t.IsTown) is { } town)
        {
            first = town;
            if (map.Spots.Any(s => s.IsTown && DocksOf(s).Contains(id)) || CrossingsOf(map).Any(c => c.Town == id))
            {
                names.Add("a line of ships");
            }
            if (BeginsIn(story, map, id))
            {
                names.Add("the beginning of a new game");
            }
        }
        return names.Count > 0 ? (first, names) : null;
    }

    // an edit with the code of a town or place replaced by another, and with it, where what names the code follows, the ships and the new
    // game
    private static MapEdit WithCode(MapEdit edit, OwnMap map, OwnSpot one, string now, JsonObject story, bool follows)
    {
        var was = one.Id!;
        if (was == now)
        {
            return edit;
        }
        var world = Changed(edit.Draft!.World!, one, json => json["id"] = now);
        if (!follows || !one.IsTown)
        {
            return edit with { Draft = edit.Draft.WithWorld(world) };
        }
        foreach (var spot in map.Spots)
        {
            if (spot.IsTown && DocksOf(spot).Contains(was))
            {
                world = Changed(world, spot, json => PutDocks(json, DocksOf(spot).Select(d => d == was ? now : d)));
            }
        }
        var crossings = map.Json?[Crossings] as JsonArray ?? [];
        for (var i = 0; i < crossings.Count; i++)
        {
            if (crossings[i] is JsonObject crossing && CardPhrases.Str(crossing["city"]) == was)
            {
                var changed = (JsonObject)crossing.DeepClone();
                changed["city"] = now;
                world = WorldText.Set(world, Crossings, i, changed);
            }
        }
        JsonObject? begins = null;
        if (BeginsIn(story, map, was))
        {
            begins = (JsonObject)story.DeepClone();
            begins["maps"]![map.Id]!["newGame"] = now;
        }
        return edit with { Draft = edit.Draft.WithWorld(world), Story = begins };
    }

    /// <summary>
    /// The code made from a name: "Old Mill" is <c>old-mill</c>, or <c>old-mill-2</c> when that is taken on the map or was once.
    /// </summary>
    public static string IdFrom(OwnMap map, string name, IReadOnlySet<string> used, string? without = null)
    {
        var taken = map.Spots.Select(s => s.Id).OfType<string>().Where(i => i != without).ToHashSet(StringComparer.Ordinal);
        return PlaceEdits.KeyOf(name, key => taken.Contains(key) || used.Contains(key));
    }

    /// <summary>The name of one of a town's buildings, or none (null: the texts then say a plain word).</summary>
    public static MapEdit Building(OwnMap map, int number, string word, string? name)
    {
        if (map.Spot(number) is not { IsTown: true } town)
        {
            return MapEdit.No("Only a town has buildings.");
        }
        var names = (town.Json["names"] as JsonObject)?.DeepClone() as JsonObject ?? [];
        Put(names, word, name is { Length: > 0 } ? JsonValue.Create(name) : null);
        return Set(map, number, "names", names.Count > 0 ? names : null, "Names of the buildings");
    }

    /// <summary>
    /// Whether another lord may take a town. While he may, the texts call its lords by their names and the file's word on who rules it has no
    /// use: it goes in the same step. Without him, <paramref name="rule"/>, the word that went, is written again; null where none did.
    /// </summary>
    public static MapEdit ChangesHands(OwnMap map, int number, bool on, string? rule)
    {
        if (map.Spot(number) is not { } town)
        {
            return MapEdit.No("It is not on the map any more.");
        }
        return new MapEdit(map.Draft.WithWorld(Changed(map.Draft.World!, town, json =>
        {
            Put(json, "changesHands", on ? JsonValue.Create(true) : null);
            if (on && RuleWithoutUse(town) is not null)
            {
                json.Remove("rule");
            }
            else if (!on && rule is not null)
            {
                json["rule"] = rule;
            }
        })), null, $"Whether another lord may take {town.Name}");
    }

    /// <summary>
    /// The word on who rules a town that has no use once another lord may take it, or null. That it has a lord with a name is said by both.
    /// </summary>
    public static string? RuleWithoutUse(OwnSpot town) => CardPhrases.Str(town.Json["rule"]) is { } rule && rule != TownSet.RuleWords.First(r => r.Rule == TownRule.Named).Word ? rule : null;

    /// <summary>
    /// A building of a town ticked or not. A list in the file gets or loses this one word and keeps its comments and whatever else it says;
    /// without a list all the town has, <paramref name="has"/>, is written out. Refused where the town cannot do without it.
    /// </summary>
    public static MapEdit Buildings(OwnMap map, int number, CityContents has, CityContents building, bool on)
    {
        has = on ? has | building : has & ~building;
        var word = TownSet.BuildingWords.First(b => b.Building == building).Word;
        var what = MapWords.Building(word);
        var list = TownLook.Written(has);
        if (map.Spot(number)?.Json["buildings"] is JsonArray written)
        {
            list = [.. written.Where(b => on || CardPhrases.Str(b) != word).Select(b => b?.DeepClone())];
            if (on)
            {
                list.Insert(PlaceFor([.. list.Select(CardPhrases.Str)], [.. TownSet.BuildingWords.Select(b => b.Word)], word), word);
            }
        }
        return !on && TownSet.WhyNot(has) is not null ? MapEdit.No($"The {what}{MapWords.Needed(building)["It".Length..]}")
            : Ticked(Set(map, number, "buildings", list, "Buildings"), map, number, what, on);
    }

    /// <summary>
    /// How good a shop of a town is, 0 for none. What the file says of other shops stays as it is written; where it says nothing of shops,
    /// all the town has, <paramref name="has"/>, are written out.
    /// </summary>
    public static MapEdit Shop(OwnMap map, int number, IReadOnlyDictionary<CityShop, int> has, CityShop shop, int quality)
    {
        var word = TownSet.ShopWords.First(s => s.Shop == shop).Word;
        var what = MapWords.Shop(word);
        var was = has.ContainsKey(shop);
        var shops = map.Spot(number)?.Json["shops"] is JsonObject written ? (JsonObject)written.DeepClone() : TownLook.Written(has);
        if (quality > 0 && !shops.ContainsKey(word))
        {
            shops.Insert(PlaceFor([.. shops.Select(s => s.Key)], [.. TownSet.ShopWords.Select(s => s.Word)], word), word, quality);
        }
        Put(shops, word, quality > 0 ? JsonValue.Create(quality) : null);
        var edit = Set(map, number, "shops", shops, $"How good the {what} is:");
        return was == quality > 0 ? edit : Ticked(edit, map, number, what, quality > 0);
    }

    // where a new word goes in a list: before the first that comes after it in the order the guide and the panel have
    private static int PlaceFor(List<string?> list, List<string> order, string word) =>
        list.FindIndex(w => w is not null && order.IndexOf(w) > order.IndexOf(word)) is >= 0 and var at ? at : list.Count;

    // what the Undo button says of a tick
    private static MapEdit Ticked(MapEdit edit, OwnMap map, int number, string what, bool on) =>
        edit.Label.Length == 0 || map.Spot(number) is not { } town ? edit : edit with { Label = on ? $"Gave {town.Name} {OneOf(what)}" : $"Took the {what} from {town.Name}" };

    // "a blacksmith", "an armourer"; a university begins with the sound of "you"
    private static string OneOf(string what) => (what[0] is 'a' or 'e' or 'i' or 'o' ? "an " : "a ") + what;

    /// <summary>
    /// A town made like town <paramref name="home"/> of the game: its file names that town, and says nothing of its own any more of size,
    /// rule, fair, buildings and shops. So the mod holds nothing of the game; the names stay as they are.
    /// </summary>
    public static MapEdit TakeOver(OwnMap map, int number, int home, string homeName) =>
        map.Spot(number) is not { IsTown: true } town ? MapEdit.No("It is not on the map any more.")
        : new MapEdit(map.Draft.WithWorld(Changed(map.Draft.World!, town, json =>
        {
            foreach (var own in new[] { "size", "rule", "fair", "buildings", "shops" })
            {
                json.Remove(own);
            }
            json["like"] = home;
        })), null, $"Made {town.Name} like {homeName}", $"{town.Name} has now what {homeName} has in the game. You can change it in the panel.");

    /// <summary>
    /// Its text in the file as its author wrote it by hand. The code is not changed this way: <see cref="ChangeId"/> asks what goes with it.
    /// </summary>
    public static MapEdit Text(OwnMap map, int number, string text)
    {
        if (map.Spot(number) is not { } spot)
        {
            return MapEdit.No("It is not on the map any more.");
        }
        text = text.Trim();
        if (text == spot.Text.Trim())
        {
            return new MapEdit(map.Draft, null, "");
        }
        if (MapDraft.ObjectOf(text) is not { } json)
        {
            return MapEdit.No("This is no text the program can read: it begins with { and ends with }, has a comma between two words, and no word twice.");
        }
        if (CardPhrases.Str(json["id"]) != spot.Id)
        {
            return MapEdit.No($"The code (\"id\") is {(spot.Id is null ? "given" : "changed")} with \"{(spot.Id is null ? "Give it a code…" : "Change the code…")}\", which tells what goes with it.");
        }
        var (list, index) = Entry(number);
        return new MapEdit(map.Draft.WithWorld(WorldText.Replace(map.Draft.World!, list, index, text)), null, $"The text of {spot.Name}");
    }

    // ---- ships ----

    /// <summary>The codes of the towns a town's ships sail to, as the file has them.</summary>
    public static List<string> DocksOf(OwnSpot town) => [.. (town.Json[Docks] as JsonArray ?? []).Select(CardPhrases.Str).OfType<string>()];

    private static void PutDocks(JsonObject json, IEnumerable<string> docks)
    {
        var list = docks.Distinct(StringComparer.Ordinal).Select(d => (JsonNode)JsonValue.Create(d)).ToArray();
        Put(json, Docks, list.Length > 0 ? new JsonArray(list) : null);
    }

    /// <summary>The passages to the game's lands: a town's code, and the number of the harbour at home.</summary>
    public static IEnumerable<(string? Town, int? Home)> CrossingsOf(OwnMap map) => (map.Json?[Crossings] as JsonArray ?? []).OfType<JsonObject>()
        .Select(c => (CardPhrases.Str(c["city"]), CardPhrases.Int(c["homeCity"])));

    /// <summary>Whether ships sail from one town of the map to another (<paramref name="there"/>), and whether they sail back.</summary>
    public static MapEdit Ships(OwnMap map, int from, int to, bool there, bool back)
    {
        if (map.Spot(from) is not { IsTown: true, Id: { } here } town || map.Spot(to) is not { IsTown: true, Id: { } far } other || from == to)
        {
            return MapEdit.No("Ships sail from one town of the map to another.");
        }
        foreach (var (one, more) in new[] { (town, there && !DocksOf(town).Contains(far)), (other, back && !DocksOf(other).Contains(here)) })
        {
            if (more && ShipsFrom(map, one) >= ModMapReader.MostPorts)
            {
                return MapEdit.No(NoMoreShips(one));
            }
        }
        string With(string world, OwnSpot one, string code, bool sail) => DocksOf(one).Contains(code) == sail ? world
            : Changed(world, one, json => PutDocks(json, sail ? DocksOf(one).Append(code) : DocksOf(one).Where(d => d != code)));
        var world = With(With(map.Draft.World!, town, far, there), other, here, back);
        var label = $"Ships between {town.Name} and {other.Name}";
        return new MapEdit(map.Draft.WithWorld(world), null, label, (there, back) switch
        {
            (true, true) => $"Ships sail between {town.Name} and {other.Name}.",
            (true, false) => $"Ships sail from {town.Name} to {other.Name}, and none back.",
            (false, true) => $"Ships sail from {other.Name} to {town.Name}, and none back.",
            _ => $"No ships sail between {town.Name} and {other.Name} any more.",
        });
    }

    /// <summary>How far ships of one harbour go, in words.</summary>
    public const string MostShips = "Ships from one harbour can sail to four others at most";

    private static string NoMoreShips(OwnSpot town) => $"{MostShips}, and those of {town.Name} do already.";

    /// <summary>How many harbours a town's ships sail to, those at home too.</summary>
    public static int ShipsFrom(OwnMap map, OwnSpot town) => DocksOf(town).Count + CrossingsOf(map).Count(c => c.Town is not null && c.Town == town.Id);

    /// <summary>
    /// Whether ships sail between a town of the map and harbour <paramref name="home"/> of the game's lands, always both ways.
    /// </summary>
    public static MapEdit HomeShips(OwnMap map, int number, int home, string homeName, bool sail)
    {
        if (map.Spot(number) is not { IsTown: true, Id: { } id } town)
        {
            return MapEdit.No("Ships sail from a town of the map.");
        }
        var at = CrossingsOf(map).ToList().IndexOf((id, home));
        if (at >= 0 == sail)
        {
            return new MapEdit(map.Draft, null, "");
        }
        if (sail && ShipsFrom(map, town) >= ModMapReader.MostPorts)
        {
            return MapEdit.No(NoMoreShips(town));
        }
        var world = sail ? WorldText.Add(map.Draft.World!, Crossings, new JsonObject { ["city"] = id, ["homeCity"] = home })
            : WorldText.Remove(map.Draft.World!, Crossings, IndexOf(map, id, home)).Text;
        return new MapEdit(map.Draft.WithWorld(world), null, $"Ships between {town.Name} and {homeName}",
            sail ? $"Ships sail between {town.Name} and {homeName}, in the game's own lands." : $"No ships sail between {town.Name} and {homeName} any more.");
    }

    // the place of a crossing in the file's list, whatever else stands there
    private static int IndexOf(OwnMap map, string town, int home)
    {
        var all = (JsonArray)map.Json![Crossings]!;
        return Enumerable.Range(0, all.Count).First(i => all[i] is JsonObject c && CardPhrases.Str(c["city"]) == town && CardPhrases.Int(c["homeCity"]) == home);
    }

    // ---- who names a town ----

    /// <summary>
    /// What of the mod names a town or place of a map: its cards, and the parts of <paramref name="manifest"/>, its mod.json with the changes
    /// not saved yet. Its code stands there as <c>northland:isle</c>, with the mod's own before it, or as the <c>to</c> of a <c>sail</c>.
    /// Where only an item, an enemy type or a saint can stand, the same words name one of those (a map may be called like the mod itself).
    /// </summary>
    /// <param name="manifest">The mod's mod.json.</param>
    /// <param name="mod">The mod's id.</param>
    /// <param name="map">The map's code.</param>
    /// <param name="id">The town's or place's code; null: whatever names the map or anything on it.</param>
    public static IReadOnlyList<string> Named(JsonObject manifest, string mod, string map, string? id)
    {
        // as a whole word: in a text of its own, or inside a condition written as a formula
        var full = $"({Regex.Escape(mod)}:)?{Regex.Escape(map)}";
        var word = new Regex(id is null ? $"(?<![\\w:-]){full}:[a-z0-9]|\\bworld\\(\\s*{full}\\s*\\)"
            : $"(?<![\\w:-]){full}:{Regex.Escape(id)}(?![\\w-])", RegexOptions.CultureInvariant);
        // the map itself: where a passage or a voyage leads, or a square lies
        bool IsMap(JsonNode? node) => CardPhrases.Str(node) is { } named && (named == map || named == $"{mod}:{map}");
        bool Holds(JsonObject o) => o.Any(p => word.IsMatch(p.Key))
            || (id is null ? IsMap(o["sail"]) || IsMap(o["world"]) || !o.ContainsKey("sail") && IsMap(o["to"]) : CardPhrases.Str(o["to"]) == id && IsMap(o["sail"]));
        return StoryNames.Where(manifest, (manifest["cards"] as JsonArray ?? []).OfType<JsonObject>(),
            (key, text) => StoryNames.CanName(key, "place") && word.IsMatch(text), Holds);
    }
}
