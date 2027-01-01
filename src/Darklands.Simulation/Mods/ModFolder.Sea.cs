using System.Text.Json;
using Darklands.Cards;
using Darklands.Content.Maps;
using Darklands.Simulation.Maps;

namespace Darklands.Simulation.Mods;

/// <content>Reads what a mod says of the sea and of coming to a place: <c>arrivals</c>, <c>passages</c> and <c>sail</c> (docs/MODS.md).</content>
public sealed partial class ModFolder
{
    /// <summary>The most <c>arrivals</c>, and the most <c>passages</c>, of a mod.</summary>
    public const int MaxArrivals = 64, MaxPassages = 64;

    /// <summary>The mod's cards on coming to places of a map, in its own order.</summary>
    public IReadOnlyList<ArrivalEntry> Arrivals { get; private init; } = [];

    /// <summary>When ships sail to a map.</summary>
    public IReadOnlyList<PassageEntry> Passages { get; private init; } = [];

    /// <summary>Every voyage the mod's cards order.</summary>
    public IEnumerable<CardAction.Sail> Voyages => Cards.SelectMany(c => c.Pages).SelectMany(p => p.Options.Select(o => o.Effects.Sail).Prepend(p.Effects.Sail)).OfType<CardAction.Sail>();

    // the objects of a list of mod.json with only these keys, each with the words that name it in a problem line
    private static IEnumerable<(JsonElement Entry, string Where)> Entries(JsonElement root, string id, string list, string one, string example,
        int most, string[] keys, List<string> problems)
    {
        if (!root.TryGetProperty(list, out var all))
        {
            yield break;
        }
        if (all.ValueKind != JsonValueKind.Array)
        {
            problems.Add($"{id}: \"{list}\" in {ManifestName} must be a list, e.g. [{example}]");
            yield break;
        }
        if (all.GetArrayLength() > most)
        {
            problems.Add($"{id}: a mod has at most {most} {list}");
            yield break;
        }
        var index = 0;
        foreach (var e in all.EnumerateArray())
        {
            var where = $"{id}: {one} #{++index}";
            if (e.ValueKind != JsonValueKind.Object)
            {
                problems.Add($"{where} must be an object, e.g. {example}");
            }
            else if (e.EnumerateObject().Select(p => p.Name).FirstOrDefault(n => n != "//" && !keys.Contains(n)) is { } unknown)
            {
                problems.Add($"{where} knows {string.Join(", ", keys)}, not \"{unknown}\"");
            }
            else
            {
                yield return (e, where);
            }
        }
    }

    // an entry's "if"; false: it has one that cannot be read
    private static bool ReadIf(JsonElement e, string where, CardReader conditions, List<string> problems, out CardCondition? condition)
    {
        condition = null;
        if (!e.TryGetProperty("if", out var asked))
        {
            return true;
        }
        var before = conditions.Problems.Count;
        condition = conditions.Condition(asked, $"{where}, \"if\"");
        problems.AddRange(conditions.Problems.Skip(before));
        return condition is not null;
    }

    /// <summary>The mod's <c>arrivals</c>: a list of <c>{ "at": "northland:isle", "card": 366, "if": ... }</c>.</summary>
    private static List<ArrivalEntry> ReadArrivals(JsonElement root, string id, IReadOnlyList<DataCardDefinition> cards, CardReader conditions, List<string> problems)
    {
        const string Example = "{ \"at\": \"northland:isle\", \"card\": 366 }";
        var read = new List<ArrivalEntry>();
        var lands = conditions.Shared.Lands ?? LandWords.None(id);
        foreach (var (e, where) in Entries(root, id, "arrivals", "arrival", Example, MaxArrivals, ["at", "card", "if"], problems))
        {
            conditions.Shared.NewWords.Add("arrivals");
            string? wrong = null;
            if (Text(e, "at") is not { } at || lands.PlaceNamed(at, out wrong) is not { } place)
            {
                wrong ??= lands.NoSuchMap(Text(e, "at"));
                problems.Add($"{where}: " + (wrong is not null ? $"\"at\": {wrong}" : "\"at\" is a city or place of a map, e.g. \"northland:isle\"; for one of the game's own "
                    + "places a city state has an \"arrival\", and a new place has its \"card\""));
            }
            else if (!e.TryGetProperty("card", out var c) || OwnCard(c, cards) is not { Number: > CardRegistry.LastOriginalCard } card)
            {
                problems.Add($"{where} needs a \"card\": the number or the name of one of the mod's own new cards ({CardRegistry.LastOriginalCard + 1} and up)");
            }
            else if (ReadIf(e, where, conditions, problems, out var condition))
            {
                read.Add(new(id, place.InItsLand, card.Number, condition));
            }
        }
        return read;
    }

    /// <summary>The mod's <c>passages</c>: a list of <c>{ "to": "northland", "if": ... }</c>.</summary>
    private static List<PassageEntry> ReadPassages(JsonElement root, string id, CardReader conditions, List<string> problems)
    {
        const string Example = "{ \"to\": \"northland\", \"if\": \"state.passage\" }";
        var read = new List<PassageEntry>();
        var lands = conditions.Shared.Lands ?? LandWords.None(id);
        foreach (var (e, where) in Entries(root, id, "passages", "passage", Example, MaxPassages, ["to", "if"], problems))
        {
            conditions.Shared.NewWords.Add("passages");
            string? wrong = null;
            if (Text(e, "to") is not { } to || lands.MapNamed(to, out wrong) is not { } map)
            {
                problems.Add($"{where}: " + (wrong is not null ? $"\"to\": {wrong}" : "\"to\" is a map, e.g. \"northland\"; the way home is never closed"));
            }
            else if (!e.TryGetProperty("if", out _))
            {
                problems.Add($"{where} needs an \"if\": when ships sail there and its borders are open (without a passage in the list they always are)");
            }
            else if (ReadIf(e, where, conditions, problems, out var condition))
            {
                read.Add(new(id, map, condition!));
            }
        }
        foreach (var closed in read.Where(p => lands.Maps.FirstOrDefault(m => m.FullName == p.To) is { Crossings.Count: 0, Borders.Count: 0 })
            .Select(p => p.To).Where(to => !lands.Maps.SelectMany(m => m.Borders).Any(b => b.ToLand == to)).Distinct())
        {
            conditions.Shared.Notes.Add($"{id}: \"passages\" speaks of {closed}, which has no \"crossings\" and no \"borders\": no way is offered there anyway, only a card's \"sail\" leads there");
        }
        return read;
    }

    private sealed partial class CardReader
    {
        /// <summary><c>sail</c>, with <c>to</c>: the party goes to another land, to a named town or to the one its crossings lead to.</summary>
        private CardAction? ReadSail(JsonElement effects, JsonElement value, string where, string at)
        {
            Shared.NewWords.Add("sail");
            var lands = Shared.Lands ?? LandWords.None(mod);
            string? wrong = null, map = null;
            if (value.ValueKind != JsonValueKind.String || (map = lands.MapNamed(value.GetString()!, out wrong)) is null && wrong is not null)
            {
                return Fail<CardAction>($"{at}: {wrong ?? "a land is needed here, \"home\" or a map, e.g. \"northland\""}");
            }
            var own = lands.Maps.FirstOrDefault(m => m.FullName == map);
            if (!effects.TryGetProperty("to", out var to))
            {
                return own is { Crossings.Count: 0 } && own.NewGame?.City is null
                    ? Fail<CardAction>($"{where}: the map \"{own.Id}\" has no \"crossings\", so \"sail\" needs a \"to\", the town the party comes to, e.g. \"to\": \"{own.Cities[0].Id}\"")
                    : new CardAction.Sail(map, null);
            }
            var word = to.ValueKind == JsonValueKind.String ? to.GetString()! : "";
            if (map is null)
            {
                return ReadPlace(to, $"{where}: \"to\"") is not { } city ? null
                    : city is { Map: null, Index: >= 0 and < Core.World.Location.CityCount } ? new CardAction.Sail(null, city.InItsLand)
                    : Fail<CardAction>($"{where}: \"to\" is one of the game's towns, \"city:0\" to \"city:{Core.World.Location.CityCount - 1}\"");
            }
            if (own is not null && own.CityNumber(word) < 0)
            {
                return Fail<CardAction>($"{where}: \"to\": the map \"{own.Id}\" has no city \"{word}\"; it has {string.Join(", ", own.Cities.Select(c => c.Id))}");
            }
            return lands.PlaceNamed($"{map}:{word}", out wrong) is { } town ? new CardAction.Sail(map, town.InItsLand)
                : Fail<CardAction>($"{where}: \"to\": {wrong ?? "a city of the map by its id, e.g. \"isle\""}");
        }

        /// <summary>
        /// The ways on of a page or a choice whose <c>do</c> sails: <c>next</c>, a card shown in the land the party comes to, may be left
        /// out, for the harbour's wharf; <c>otherwise</c> is for when no ship sails. Null on a problem.
        /// </summary>
        private (CardTarget Next, CardTarget? Otherwise)? ReadSailTargets(JsonElement holder, string where, bool overrides)
        {
            CardTarget? next = new CardTarget.Ashore(), otherwise = null;
            if (holder.TryGetProperty("next", out _) && (next = ReadTarget(holder, "next", where, overrides)) is null
                || holder.TryGetProperty("otherwise", out _) && (otherwise = ReadTarget(holder, "otherwise", where, overrides)) is null)
            {
                return null;
            }
            if (otherwise is null)
            {
                Shared.Notes.Add($"{_where}: {where}: \"sail\" needs an \"otherwise\", where the card goes on when no ship can sail: in a game with the Original rules, or when the party is "
                    + "in that land already; without it the card ends where the party is");
            }
            return (next!, otherwise);
        }

        // "arrival" is the card the place itself would show, unless a page of the card is called so
        private static CardTarget Arrival(CardTarget target, IReadOnlyList<DataPage> pages) =>
            target is CardTarget.Page { Id: "arrival" } && pages.All(p => p.Id != "arrival") ? new CardTarget.Arrival() : target;

        // a "sail" is the last thing a card does: what is wrong with the ways on of the pages that sail, or null
        private static string? AfterSail(IReadOnlyList<DataPage> pages)
        {
            foreach (var (page, next) in pages.Where(p => p.Effects.Sail is not null).Select(p => (p, p.Next!))
                .Concat(pages.SelectMany(p => p.Options.Where(o => o.Effects.Sail is not null).Select(o => (p, o.Next)))))
            {
                if (next is CardTarget.Page or CardTarget.Original or CardTarget.Previous)
                {
                    return $"page \"{page.Id}\": the card ends as the party sails, so its \"next\" is a card to show in the land it comes to, by its number or name, or \"arrival\"; "
                        + "without a \"next\" the party stands at the wharf of the harbour";
                }
            }
            return null;
        }
    }
}
