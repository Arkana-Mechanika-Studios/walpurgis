using System.Text.Json;
using Darklands.Cards;
using Darklands.Core.Rules;
using Darklands.Core.World;

namespace Darklands.Simulation.Mods;

/// <content>The reading of a mod's <c>cityStates</c> (docs/MODS.md "City states").</content>
public sealed partial class ModFolder
{
    /// <summary>The states the mod declares for cities and villages, in the order written.</summary>
    public IReadOnlyList<CityStateEntry> CityStates { get; private init; } = [];

    /// <summary>The most states one mod may declare.</summary>
    public const int MaxCityStates = 32;

    private const string CityStateExample = "{ \"besieged\": { \"title\": \"Under siege\", \"conditions\": [\"siege\"] } }";

    private static readonly string[] CityStateKeys = ["title", "arrival", "conditions", "prices", "closedShops", "menus", "//"];

    private static readonly string[] CityMenuKeys = ["at", "when", "hide", "text", "picture", "pictureFallback", "smallPicture", "lightText", "//"];

    /// <summary>
    /// Declares each city state as a yes or no per place among the mod's state, so that a condition reads it (<c>state.besieged</c>) and the
    /// companion file keeps it. Done before the cards are read; what is wrong with a state is said by <see cref="ReadCityStates"/>.
    /// </summary>
    /// <returns>The states a card may start.</returns>
    private static HashSet<string> DeclareCityStates(JsonElement root, string id, Dictionary<string, StateValue> state, List<string> problems)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        if (!root.TryGetProperty("cityStates", out var declared))
        {
            return names;
        }
        if (declared.ValueKind != JsonValueKind.Object)
        {
            problems.Add($"{id}: \"cityStates\" in {ManifestName} must be an object, e.g. {CityStateExample}");
            return names;
        }
        foreach (var one in declared.EnumerateObject())
        {
            if (!StateValue.IsName(one.Name))
            {
                problems.Add($"{id}: city state \"{one.Name}\": a name is a letter, then letters and digits, at most {StateValue.MaxNameLength}");
            }
            else if (state.Keys.Any(k => string.Equals(k, one.Name, StringComparison.OrdinalIgnoreCase)))
            {
                problems.Add($"{id}: city state \"{one.Name}\": the mod's \"state\" or \"cityStates\" already has a value of that name");
            }
            else if (names.Count == MaxCityStates)
            {
                problems.Add($"{id}: a mod declares at most {MaxCityStates} city states");
                break;
            }
            else
            {
                names.Add(one.Name);
                state[one.Name] = new StateValue(id, one.Name, StateKind.Flag, PerPlace: true);
            }
        }
        return names;
    }

    /// <summary>The mod's <c>cityStates</c>: a problem line for each one that cannot be used, a warning for what would surprise its author.</summary>
    private static List<CityStateEntry> ReadCityStates(JsonElement root, string id, IReadOnlySet<string> names, IReadOnlyList<DataCardDefinition> cards,
        CardReader values, List<string> problems, List<string> warnings)
    {
        var states = new List<CityStateEntry>();
        foreach (var name in names)
        {
            var before = values.Problems.Count;
            if (values.CityState(root.GetProperty("cityStates").GetProperty(name), name, id, cards) is { } read)
            {
                var where = $"{id}: city state \"{name}\"";
                // a picture is one thing on the screen, wherever the mod shows it (as for its cards)
                if (read.Pictures.FirstOrDefault(p => cards.Select(c => c.PictureFile).OfType<ModPicture>().Concat(states.SelectMany(s => s.Pictures)).Concat(read.Pictures)
                    .Any(other => string.Equals(p.Name, other.Name, StringComparison.OrdinalIgnoreCase) && p != other)) is { } differs)
                {
                    problems.Add($"{where} shows {differs.Name} with another pictureFallback, smallPicture or lightText than the mod does elsewhere; give it the same");
                    continue;
                }
                states.Add(read);
                if (!values.CityStatesStarted.Contains(name))
                {
                    warnings.Add($"{where} never begins: no card starts it with \"cityState\"");
                }
                if (read.Look.Conditions.HasFlag(CityConditions.Siege | CityConditions.Precautions))
                {
                    warnings.Add($"{where} has both \"siege\" and \"precautions\"; the game knows a city as one or the other: the siege is what shows");
                }
                // (in a mod's own place the .SAV always wakes on the map)
                if (read.Look.ArrivalCard is { } arrival && values.CityStatesInTheGamesPlaces.Contains(name)
                    && cards.First(c => c.Number == arrival).SavesAs is not (CityOutskirts or VillageSquare))
                {
                    warnings.Add($"{where}: a game saved in its arrival card {arrival} and loaded without the mod wakes elsewhere: \"savesAs\" {CityOutskirts} wakes it "
                        + $"before the city, {VillageSquare} on the village's square");
                }
            }
            problems.AddRange(values.Problems.Skip(before));
        }
        return states;
    }

    /// <summary>The game's cards for arriving at a city and at a village.</summary>
    public const int CityOutskirts = 0x04, VillageSquare = 0x85;

    private sealed partial class CardReader
    {
        /// <summary>The mod's city states, by name.</summary>
        public IReadOnlySet<string> CityStateNames { get; init; } = new HashSet<string>();

        /// <summary>The city states the cards read so far start (shared by the mod's cards).</summary>
        public ISet<string> CityStatesStarted { get; init; } = new HashSet<string>();

        /// <summary>Those of them a card starts at a place that may be the game's: any but a mod's own new place (shared likewise).</summary>
        public ISet<string> CityStatesInTheGamesPlaces { get; init; } = new HashSet<string>();

        /// <summary>One city state, its name already checked; null with its problem in <see cref="Problems"/>.</summary>
        public CityStateEntry? CityState(JsonElement e, string name, string id, IReadOnlyList<DataCardDefinition> cards)
        {
            var where = $"{id}: city state \"{name}\"";
            if (e.ValueKind != JsonValueKind.Object)
            {
                return Fail<CityStateEntry>($"{where} must be an object, e.g. {CityStateExample}");
            }
            if (e.EnumerateObject().Select(p => p.Name).FirstOrDefault(n => !CityStateKeys.Contains(n)) is { } unknown)
            {
                return Fail<CityStateEntry>($"{where} knows title, arrival, conditions, prices, closedShops and menus, not \"{unknown}\"");
            }
            var title = Text(e, "title") ?? name;
            int? arrival = null;
            if (e.TryGetProperty("arrival", out var a))
            {
                if (!WholeNumber(a, out var number) || number <= CardRegistry.LastOriginalCard || cards.All(c => c.Number != number))
                {
                    return Fail<CityStateEntry>($"{where}: \"arrival\" is the number of one of the mod's own new cards ({CardRegistry.LastOriginalCard + 1} and up)");
                }
                arrival = number;
            }
            var conditions = CityConditions.None;
            if (ReadWords(e, "conditions", where, [.. CityStateEntry.ConditionWords.Select(c => c.Word)]) is not { } words
                || ReadWords(e, "closedShops", where, ShopKinds.Closable) is not { } closed)
            {
                return null;
            }
            foreach (var word in words)
            {
                conditions |= CityStateEntry.ConditionWords.First(c => c.Word == word).Condition;
            }
            CityPrices? prices = null;
            if (e.TryGetProperty("prices", out var p) && (prices = ReadCityPrices(p, $"{where}: \"prices\"")) is null)
            {
                return null;
            }
            var pictures = new List<ModPicture>();
            if (ReadCityMenus(e, where, id, name, pictures) is not { } menus)
            {
                return null;
            }
            var look = new CityState(id, name)
            {
                Conditions = conditions, ArrivalCard = arrival, Prices = prices, ClosedShops = closed.ToHashSet(StringComparer.Ordinal), Menus = menus,
            };
            return new CityStateEntry(look, title, pictures);
        }

        // a list of words, each one of those known and named once; empty when left out
        private List<string>? ReadWords(JsonElement holder, string key, string where, IReadOnlyList<string> known)
        {
            if (!holder.TryGetProperty(key, out var list))
            {
                return [];
            }
            var words = list.ValueKind == JsonValueKind.Array ? list.EnumerateArray().Select(w => w.ValueKind == JsonValueKind.String ? w.GetString()! : "").ToList() : null;
            return words is not null && words.All(known.Contains) && words.Distinct().Count() == words.Count ? words
                : Fail<List<string>>($"{where}: \"{key}\" is a list of these, each once: {string.Join(", ", known)}");
        }

        // { "buy": 200, "sell": 100 }, either left out: the game's
        private CityPrices? ReadCityPrices(JsonElement prices, string where)
        {
            bool Percent(string key, int least, int most, out int percent)
            {
                percent = 100;
                return !prices.TryGetProperty(key, out var v) || (WholeNumber(v, out percent) && percent >= least && percent <= most);
            }
            if (prices.ValueKind == JsonValueKind.Object && prices.EnumerateObject().All(k => k.Name is "buy" or "sell")
                && Percent("buy", CityStateEntry.LeastBuy, CityStateEntry.MostBuy, out var buy)
                && Percent("sell", CityStateEntry.LeastSell, CityStateEntry.MostSell, out var sell))
            {
                return new CityPrices(buy, sell);
            }
            Fail<CityStateEntry>($"{where} is {{ \"buy\": 200, \"sell\": 100 }}, in % of the game's prices: \"buy\", what the party pays, from {CityStateEntry.LeastBuy} to "
                + $"{CityStateEntry.MostBuy}; \"sell\", what it is paid, from {CityStateEntry.LeastSell} to {CityStateEntry.MostSell}");
            return null;
        }

        // the menus a state changes: [{ "at": "citySquare", "when": "day", "hide": ["market"], "text": "...", "picture": "mod:<id>/square.png" }]
        private List<CityMenu>? ReadCityMenus(JsonElement state, string where, string id, string name, List<ModPicture> pictures)
        {
            var menus = new List<CityMenu>();
            if (!state.TryGetProperty("menus", out var list))
            {
                return menus;
            }
            if (list.ValueKind != JsonValueKind.Array)
            {
                return Fail<List<CityMenu>>($"{where}: \"menus\" is a list, e.g. [{{ \"at\": \"citySquare\", \"hide\": [\"market\"] }}]");
            }
            var index = 0;
            foreach (var e in list.EnumerateArray())
            {
                if (ReadCityMenu(e, $"{where}, menu #{++index}", id, name, index, pictures) is not { } read)
                {
                    return null;
                }
                menus.AddRange(read);
            }
            return menus;
        }

        private List<CityMenu>? ReadCityMenu(JsonElement e, string where, string id, string name, int index, List<ModPicture> pictures)
        {
            if (e.ValueKind != JsonValueKind.Object || e.EnumerateObject().Any(p => !CityMenuKeys.Contains(p.Name)))
            {
                return Fail<List<CityMenu>>($"{where} is an object of at, when, hide, text and picture (with pictureFallback, smallPicture and lightText)");
            }
            if (Text(e, "at") is not { } at || WayIn.Named(at) is not { } way)
            {
                return Fail<List<CityMenu>>($"{where} needs an \"at\": one of {string.Join(", ", WayIn.All.Select(w => w.Name))}");
            }
            var atNight = way.Hours != WayHours.DayOnly;
            AttachmentTime? when = !e.TryGetProperty("when", out _) ? AttachmentTime.Any : Text(e, "when") switch
            {
                "any" => AttachmentTime.Any,
                "day" => AttachmentTime.Day,
                "night" when atNight => AttachmentTime.Night,
                _ => null,
            };
            if (when is not { } hours)
            {
                return Fail<List<CityMenu>>($"{where}: \"when\" is \"day\", \"night\" or \"any\"" + (atNight ? "" : $"; the {way.Name} is shut at night"));
            }
            var cards = ModCityStates.Cards(way, hours).ToList();
            var named = cards.SelectMany(c => CityMenuLines.OfCard[c.Card]).ToList();
            var canHide = named.Where(l => l.Kept is null).Select(l => l.Name).Distinct().ToList();
            var hide = e.TryGetProperty("hide", out var h) && h.ValueKind == JsonValueKind.Array
                ? h.EnumerateArray().Select(w => w.ValueKind == JsonValueKind.String ? w.GetString()! : "").ToList()
                : e.TryGetProperty("hide", out _) ? null : [];
            if (hide?.Select(w => named.FirstOrDefault(l => l.Name == w && l.Kept is not null)).FirstOrDefault(l => l is not null) is { } kept)
            {
                return Fail<List<CityMenu>>($"{where}: the line \"{kept.Name}\" can never be hidden: {kept.Kept}");
            }
            if (hide is null || !hide.All(canHide.Contains))
            {
                return Fail<List<CityMenu>>($"{where}: \"hide\" is a list of the lines to leave out"
                    + (canHide.Count > 0 ? $" of the {way.Name}'s menu: {string.Join(", ", canHide)}" : $"; the {way.Name}'s menu has none that can be"));
            }
            byte[]? opening = null;
            if (e.TryGetProperty("text", out var t))
            {
                if (t.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(t.GetString()) || Bytes(t.GetString()!, where) is not { } bytes)
                {
                    return Fail<List<CityMenu>>($"{where}: \"text\" is the words shown before the menu's lines, in printable ASCII");
                }
                opening = bytes;
            }
            if (!ReadCityPicture(e, where, out var picture, pictures))
            {
                return null;
            }
            if (hide.Count == 0 && opening is null && picture is null)
            {
                return Fail<List<CityMenu>>($"{where} changes nothing: give it lines to \"hide\", a \"text\" or a \"picture\"");
            }
            return [.. cards.Select(c => new CityMenu(c.Card, c.ByDay)
            {
                Hidden = CityMenuLines.OfCard[c.Card].Where(l => hide.Contains(l.Name)).SelectMany(l => l.Lines).ToHashSet(),
                Opening = opening,
                OpeningKey = ModTextKeys.CityMenu(id, name, way.Name, index),
                Picture = picture,
            })];
        }

        // the picture as a card's: a number or a name of the game's, or the mod's own with what goes with it
        private bool ReadCityPicture(JsonElement e, string where, out string? picture, List<ModPicture> pictures)
        {
            picture = null;
            if (!e.TryGetProperty("picture", out var p))
            {
                return !new[] { "pictureFallback", "smallPicture", "lightText" }.Any(k => e.TryGetProperty(k, out _))
                    || Fail<string>($"{where}: \"pictureFallback\", \"smallPicture\" and \"lightText\" go with a \"picture\" of the mod") is not null;
            }
            picture = p.ValueKind switch
            {
                JsonValueKind.Number when TryReadInt(p, out var number) => PictureNames.Of(number),
                JsonValueKind.String => p.GetString(),
                _ => null,
            };
            if (string.IsNullOrEmpty(picture))
            {
                Fail<string>($"{where}: \"picture\" must be a picture number, a picture name or a picture of the mod (mod:<id>/<file>.png)");
                return false;
            }
            if (ModFileNames.IsModName(picture))
            {
                if (ReadModPicture(e, picture) is not { } own)
                {
                    return false;
                }
                pictures.Add(own);
                picture = own.Name;
            }
            return true;
        }

        /// <summary><c>cityState</c> (with <c>at</c>, <c>for</c>) or <c>endCityState</c> (with <c>at</c>): a state of the mod begins or ends.</summary>
        private CardAction? ReadCityStateAction(JsonElement effects, JsonElement value, string key, string where, string at)
        {
            var name = value.ValueKind == JsonValueKind.String ? value.GetString()! : null;
            if (name is null || !CityStateNames.Contains(name))
            {
                return Fail<CardAction>(CityStateNames.Count == 0
                    ? $"{at} names one of the mod's \"cityStates\", and the mod has none"
                    : $"{at} must name one of the mod's \"cityStates\" ({string.Join(", ", CityStateNames)})");
            }
            List<CardPlace>? places = [CardPlace.Here];
            if (effects.TryGetProperty("at", out var where2))
            {
                if (key == "endCityState" && where2.ValueKind == JsonValueKind.String && where2.GetString() == "everywhere")
                {
                    return new CardAction.EndCityState(mod, name, null);
                }
                places = ReadPlaces(where2, $"{where}: \"at\"");
                if (places is null)
                {
                    return null;
                }
            }
            if (key == "endCityState")
            {
                return new CardAction.EndCityState(mod, name, places);
            }
            CityStatesStarted.Add(name);
            if (places.Any(p => p.NewPlaceId is null))
            {
                CityStatesInTheGamesPlaces.Add(name);
            }
            if (!effects.TryGetProperty("for", out var time))
            {
                return new CardAction.StartCityState(mod, name, places, null);
            }
            return ReadDeadline(time, $"{where}: \"for\"") is { } hours ? new CardAction.StartCityState(mod, name, places, hours) : null;
        }

        // one place, or a list of them
        private List<CardPlace>? ReadPlaces(JsonElement at, string where)
        {
            if (at.ValueKind != JsonValueKind.Array)
            {
                return ReadPlace(at, where) is { } one ? [one] : null;
            }
            if (at.GetArrayLength() == 0)
            {
                return Fail<List<CardPlace>>($"{where} is a place, or a list of places: \"here\", \"city:12\", \"old-mill:mill\" (a mod's new place), [\"city:12\", \"city:40\"]");
            }
            var places = new List<CardPlace>();
            foreach (var one in at.EnumerateArray())
            {
                if (ReadPlace(one, where) is not { } place)
                {
                    return null;
                }
                places.Add(place);
            }
            return places;
        }
    }
}
