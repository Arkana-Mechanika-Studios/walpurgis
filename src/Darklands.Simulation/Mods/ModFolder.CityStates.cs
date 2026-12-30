using System.Text.Json;
using Darklands.Cards;
using Darklands.Core.Rules;
using Darklands.Core.Time;
using Darklands.Core.World;

namespace Darklands.Simulation.Mods;

/// <content>The reading of a mod's <c>cityStates</c> (docs/MODS.md "City states").</content>
public sealed partial class ModFolder
{
    /// <summary>The states the mod declares for cities and villages, in the order written.</summary>
    public IReadOnlyList<CityStateEntry> CityStates { get; private init; } = [];

    /// <summary>Whether a city state of the mod begins by the calendar: something to play, also in a mod without a card.</summary>
    public bool HasDatedStates => CityStates.Any(s => s.Dates is not null);

    /// <summary>The most states one mod may declare.</summary>
    public const int MaxCityStates = 32;

    private const string CityStateExample = "{ \"besieged\": { \"title\": \"Under siege\", \"conditions\": [\"siege\"] } }";

    private static readonly string[] CityStateKeys = ["title", "arrival", "conditions", "prices", "closedShops", "menus", "dates", "in", "lord", "//"];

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
                // (the days are read with the rest of the state; a card that asks for the state asks for them too)
                var dated = one.Value.ValueKind == JsonValueKind.Object && one.Value.TryGetProperty("dates", out _);
                state[one.Name] = new StateValue(id, one.Name, StateKind.Flag, PerPlace: true) { Dates = dated ? new CityStateDates(id, one.Name) : null };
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
                if (!values.CityStatesStarted.Contains(name) && read.Dates is null)
                {
                    warnings.Add($"{where} never begins: no card starts it with \"cityState\", and it has no \"dates\"");
                }
                foreach (var other in states.SkipLast(1).Where(s => s.Dates is not null && read.Dates?.MeetsWith(s.Dates) == true))
                {
                    warnings.Add($"{where} is on at the same time and place as \"{other.Id}\": both conditions hold there, and the one written later, \"{name}\", gives the arrival card, "
                        + "the prices and the menus' words");
                }
                if (read.Look.Conditions.HasFlag(CityConditions.Siege | CityConditions.Precautions))
                {
                    warnings.Add($"{where} has both \"siege\" and \"precautions\"; the game knows a city as one or the other: the siege is what shows");
                }
                // (in a mod's own place the .SAV always wakes on the map)
                if (read.Look.ArrivalCard is { } arrival && values.CityStatesInTheGamesPlaces.Contains(name)
                    && cards.First(c => c.Number == arrival).SavesAs is not (null or CityOutskirts or VillageSquare))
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
                return Fail<CityStateEntry>($"{where} knows title, arrival, conditions, lord, prices, closedShops, menus, dates and in, not \"{unknown}\"");
            }
            var title = Text(e, "title") ?? name;
            int? arrival = null;
            if (e.TryGetProperty("arrival", out var a))
            {
                if (OwnCard(a, cards) is not { Number: > CardRegistry.LastOriginalCard and var number })
                {
                    return Fail<CityStateEntry>($"{where}: \"arrival\" is the number or the name of one of the mod's own new cards ({CardRegistry.LastOriginalCard + 1} and up)");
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
            string? lord = null;
            if (e.TryGetProperty("lord", out var l))
            {
                if (!conditions.HasFlag(CityConditions.OtherLord))
                {
                    return Fail<CityStateEntry>($"{where}: \"lord\" names the lord the condition \"otherLord\" brings; add it to \"conditions\"");
                }
                if ((lord = Content.Records.NewItems.Words(l, CityStateEntry.LongestLord, out var problem)) is null)
                {
                    return Fail<CityStateEntry>($"{where}: \"lord\" {problem}");
                }
                Shared.NewWords.Add("lord");
            }
            if (conditions.HasFlag(CityConditions.OtherLord))
            {
                Shared.NewWords.Add("otherLord");
            }
            var dates = state[name].Dates;
            if (dates is null && e.TryGetProperty("in", out _))
            {
                return Fail<CityStateEntry>($"{where}: \"in\" goes with \"dates\": where the state is on in those days");
            }
            if (dates is not null && !ReadCityDates(e, where, dates, name))
            {
                return null;
            }
            var look = new CityState(id, name)
            {
                Conditions = conditions, ArrivalCard = arrival, Prices = prices, ClosedShops = closed.ToHashSet(StringComparer.Ordinal), Menus = menus,
                Lord = lord, LordKey = lord is null ? "" : ModTextKeys.CityLord(id, name),
            };
            return new CityStateEntry(look, title, pictures) { Dates = dates };
        }

        private const string DatesExample = "\"dates\": [{ \"from\": { \"day\": 1, \"month\": 5 }, \"until\": { \"day\": 24, \"month\": 9 } }], \"in\": [\"city:12\"]";

        /// <summary>
        /// <c>dates</c> and <c>in</c>: the spans of days the state is on by the calendar, and the places. False with the problem said.
        /// </summary>
        private bool ReadCityDates(JsonElement e, string where, CityStateDates dates, string name)
        {
            Shared.NewWords.Add("dates");
            var list = e.GetProperty("dates");
            if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() is 0 or > CityStateDates.MaxSpans)
            {
                return No($"\"dates\" is a list of 1 to {CityStateDates.MaxSpans} spans of days, e.g. {DatesExample}");
            }
            if (!e.TryGetProperty("in", out var places))
            {
                return No($"\"dates\" needs \"in\", the places the state is on at in those days, e.g. {DatesExample}");
            }
            if (ReadPlaces(places, $"{where}: \"in\"") is not { } named)
            {
                return false;
            }
            if (named.Contains(CardPlace.Here))
            {
                return No("\"in\" names places, not \"here\": no card runs when the days come");
            }
            var spans = new List<CityStateSpan>();
            foreach (var one in list.EnumerateArray())
            {
                if (ReadSpan(one, $"{where}, \"dates\" {spans.Count + 1}") is not { } span)
                {
                    return false;
                }
                spans.Add(span);
            }
            (dates.Spans, dates.Places) = (spans, [.. named.Distinct()]);
            if (named.Any(p => p.NewPlaceId is null))
            {
                CityStatesInTheGamesPlaces.Add(name);
            }
            return true;

            bool No(string why)
            {
                Fail<CityStateDates>($"{where}: {why}");
                return false;
            }
        }

        // { "from": { "day": 1, "month": 5, "year": 1410 }, "until": { "day": 24, "month": 9, "year": 1410 } }, or "days" in place of "until"
        private CityStateSpan? ReadSpan(JsonElement one, string where)
        {
            const string with = "with a \"year\" if it comes only once";
            var keys = one.ValueKind == JsonValueKind.Object ? one.EnumerateObject().Select(p => p.Name).Where(k => k != "//").ToList() : [];
            if (keys.Count != 2 || !keys.Contains("from") || !(keys.Contains("until") || keys.Contains("days")))
            {
                return Fail<CityStateSpan>($"{where} has a \"from\", the first day, and an \"until\", the day it is over, or \"days\", how many it lasts: {DatesExample}");
            }
            var from = one.GetProperty("from");
            if (DayOfTheYear(from, ["year"], $"{where}: \"from\"", with) is not { } first || !TheYear(from, $"{where}: \"from\"", "the state is on", out var year))
            {
                return null;
            }
            if (one.TryGetProperty("days", out var d))
            {
                return WholeNumber(d, out var days) && days is >= 1 and <= CityStateSpan.MaxDays ? new CityStateSpan(first, year, null, null, days)
                    : Fail<CityStateSpan>($"{where}: \"days\" is a whole number of days from 1 to {CityStateSpan.MaxDays}");
            }
            var until = one.GetProperty("until");
            if (DayOfTheYear(until, ["year"], $"{where}: \"until\"", with) is not { } last || !TheYear(until, $"{where}: \"until\"", "the state ends", out var lastYear))
            {
                return null;
            }
            if (year is null && lastYear is not null)
            {
                return Fail<CityStateSpan>($"{where}: \"until\" has a \"year\" and \"from\" has none: give both one, or neither, and it comes every year");
            }
            var span = new CityStateSpan(first, year, last, lastYear, null);
            if (first == last && lastYear == year)
            {
                return Fail<CityStateSpan>($"{where} begins and ends on the same day: the \"until\" day is no longer part of it, so one day is \"days\": 1");
            }
            // (a saint's feast is known once the game's table is there; the years alone say most of it)
            if (lastYear < year || (!span.ByAFeast && lastYear is not null && span.In(year!.Value, null) is var (start, end) && end <= start))
            {
                return Fail<CityStateSpan>($"{where} ends before it begins");
            }
            if (lastYear > year + 1 || (!span.ByAFeast && lastYear is not null && span.In(year!.Value, null) is var (begin, over) && over - begin > CityStateSpan.MaxDays * GameDate.HoursPerDay))
            {
                return Fail<CityStateSpan>($"{where} is longer than a year; write it as two spans, one after the other");
            }
            // Easter moves: what is some days long in one year goes round to the next year's Easter in another
            if (span.YearsItGoesRound() is { Count: > 0 } round)
            {
                Shared.Notes.Add($"{where}: in {(round.Count > 3 ? $"{round.Count} years of the game, {round[0]} the first," : string.Join(" and ", round))} the day it ends comes before the day it "
                    + "begins, because Easter moves, and the state then lasts nearly a year, until that day of the next: count both days from Easter, or use \"days\"");
            }
            return span;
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
                    return new CardAction.EndCityState(mod, name, null) { Dates = state[name].Dates };
                }
                places = ReadPlaces(where2, $"{where}: \"at\"");
                if (places is null)
                {
                    return null;
                }
            }
            if (key == "endCityState")
            {
                return new CardAction.EndCityState(mod, name, places) { Dates = state[name].Dates };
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
