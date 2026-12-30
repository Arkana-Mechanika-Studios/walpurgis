using Darklands.Content.Records;

namespace Darklands.Simulation.Mods;

/// <content>What a mod's author should know of the lands its entries count in (docs/MODS.md "Naming a land and a place").</content>
public sealed partial class ModFolder
{
    private static bool AsksForTheLand(CardCondition? condition) => condition?.Tests.Any(t => t.AsksForTheLand) == true;

    // whether it asks for the game's own lands, so that it never holds on a map
    private static bool NeedsHome(CardCondition? condition) =>
        condition?.Tests.Any(t => t is CardTest.Expression { Condition.NeedsHome: true }) == true;

    // whether a menu line, an encounter or an event with this "if" can come up on a map: only one that asks for a land does
    // (CardCondition.CountsHere)
    private static bool CountsOnAMap(CardCondition? condition) => AsksForTheLand(condition) && !NeedsHome(condition);

    // an event at a place or square of a map, or at the square of one a quest leads to; a quest to a random spot leads to one of the land it began in
    private static bool IsOnAMap(MapSpot spot, Dictionary<string, QuestDeclaration> quests) => spot switch
    {
        MapSpot.Square square => square.Map is not null,
        MapSpot.QuestDestination to => quests.GetValueOrDefault(to.Quest)?.Destination is { Square: not null, SquareMap: not null },
        _ => true,
    };

    /// <summary>
    /// The notes on <c>reputation</c> at a place of the game's own lands in a card that can come up on a map, where it does nothing (the game rolls
    /// it for the place around the party). A card can when something of the mod's starts it there (<paramref name="onAMap"/>, and the arrival's
    /// card of a city state on a map), when a voyage to a map leads to it, when it stands in for a card of the game's, or when such a card leads to
    /// it or begins a quest there whose random spot starts it. The way on from a voyage home, and one that asks for <c>world(home)</c>, are not
    /// followed. A mod that has no map (<paramref name="hasMaps"/>) and starts nothing on another mod's has no notes.
    /// </summary>
    private static List<string> StandingsAtHome(string id, IReadOnlyList<DataCardDefinition> cards, IEnumerable<int> onAMap,
        IReadOnlyList<MapEventEntry> mapEvents, IReadOnlyList<CityStateEntry> states, bool hasMaps)
    {
        var byNumber = cards.ToDictionary(c => c.Number);
        var notes = new List<string>();
        var ways = cards.SelectMany(c => c.Pages.SelectMany(WaysOf)).ToList();
        var sails = ways.Where(w => w.Effects.Sail is { Map: not null }).ToList();
        var toDo = new Queue<int>(onAMap.Concat(sails.SelectMany(w => CardsOf(w.Then))));
        // a state's card is shown where the state is: on a map by its dates, or begun there by a card
        void ArrivalOf(string state)
        {
            foreach (var arrival in states.Where(s => s.Id == state).Select(s => s.Look.ArrivalCard).OfType<int>())
            {
                toDo.Enqueue(arrival);
            }
        }

        foreach (var state in states.Where(s => s.Dates?.Places.Any(p => p.Map is not null) == true))
        {
            ArrivalOf(state.Id);
        }
        foreach (var begun in ways.SelectMany(w => w.Effects.Actions).OfType<CardAction.StartCityState>().Where(a => a.At.Any(p => p.Map is not null)))
        {
            ArrivalOf(begun.State);
        }
        if (!hasMaps && toDo.Count == 0)
        {
            return notes;
        }
        foreach (var card in cards.Where(c => c.Overrides))
        {
            toDo.Enqueue(card.Number);
        }
        var seen = new HashSet<int>();
        while (toDo.TryDequeue(out var number))
        {
            if (!byNumber.TryGetValue(number, out var card) || !seen.Add(number))
            {
                continue;
            }
            var pages = new Queue<string>([card.Pages[0].Id]);
            var seenPages = new HashSet<string>(StringComparer.Ordinal);
            while (pages.TryDequeue(out var name))
            {
                if (!seenPages.Add(name) || card.Pages.FirstOrDefault(p => p.Id == name) is not { } page)
                {
                    continue;
                }
                foreach (var way in WaysOf(page))
                {
                    foreach (var action in way.Effects.Actions)
                    {
                        if (action is CardAction.Reputation { At: { Map: null } at } && at != CardPlace.Here)
                        {
                            notes.Add($"{id}: card {number}: page \"{name}\": \"reputation\" at \"{at}\" does nothing when the card comes up on a map: "
                                + "the game rolls it for the place around the party");
                        }
                        else if (action is CardAction.StartCityState begun && begun.At.Contains(CardPlace.Here))
                        {
                            ArrivalOf(begun.State);
                        }
                        else if (action is CardAction.StartQuest { Quest: { Destination.RandomSpot: true } quest })
                        {
                            foreach (var there in mapEvents.Where(e => e.At is MapSpot.QuestDestination to && to.Quest == quest.Id && !NeedsHome(e.If)))
                            {
                                toDo.Enqueue(there.Card);
                            }
                        }
                    }
                    var stays = way.Effects.Sail is null ? way.Then.Concat(way.Else) : way.Else;
                    foreach (var target in stays)
                    {
                        if (target is CardTarget.Page to)
                        {
                            pages.Enqueue(to.Id);
                        }
                    }
                    foreach (var next in CardsOf(stays))
                    {
                        toDo.Enqueue(next);
                    }
                }
            }
        }
        return [.. notes.Distinct(StringComparer.Ordinal)];
    }

    private static IEnumerable<int> CardsOf(IEnumerable<CardTarget> targets) =>
        targets.OfType<CardTarget.Card>().Where(c => c.Mod is null).Select(c => c.Number);

    // what a page and each of its options do on a map, where they lead then (after a voyage: in the land it goes to), and where when that fails
    private static IEnumerable<(CardEffects Effects, IReadOnlyList<CardTarget> Then, IReadOnlyList<CardTarget> Else)> WaysOf(DataPage page)
    {
        static IReadOnlyList<CardTarget> Known(params CardTarget?[] targets) => [.. targets.OfType<CardTarget>()];
        var onlyElsewhere = page.If is { Pfennigs: <= 0, Tests: [CardTest.Expression { Condition.OnlyAsksForAMap: true }] };
        yield return (page.Effects, [.. Known(NeedsHome(page.If) ? null : page.Next), .. page.Results?.All ?? []],
            Known(onlyElsewhere ? null : page.Otherwise, page.IfNoRoom));
        foreach (var option in page.Options.Where(o => !NeedsHome(o.Condition)))
        {
            yield return (option.Effects, Known(option.Next), Known(option.Otherwise, option.IfNoRoom));
        }
    }

    /// <summary>
    /// Says of a mod with a map which of its entries are for the game's own lands only, so that nobody waits for them on the map; of an event
    /// at a square at home that asks for a map; and of another mod's map that is named while the mod is not required.
    /// </summary>
    private static void CheckLands(string id, ModInfo info, SharedReading shared, IReadOnlyCollection<NewRecordId> named, IReadOnlyList<AttachmentEntry> attachments,
        IReadOnlyList<EncounterEntry> encounters, IReadOnlyList<EventEntry> events, IReadOnlyList<MapEventEntry> mapEvents, List<string> warnings)
    {
        static bool ForHomeOnly(CardCondition? condition) => !AsksForTheLand(condition);
        if (shared.Lands is { Maps.Count: > 0 } lands)
        {
            var home = new (int Count, string Word)[]
            {
                (attachments.Count(a => ForHomeOnly(a.If)), "attachments"), (encounters.Count(e => ForHomeOnly(e.If)), "encounters"),
                (events.Count(e => ForHomeOnly(e.If)), "events"),
            }.Where(k => k.Count > 0).Select(k => $"{k.Count} of its \"{k.Word}\"").ToList();
            if (home.Count > 0)
            {
                warnings.Add($"{id}: {string.Join(", ", home)} count in the game's own lands only: one that is meant for a map asks for it in its \"if\", "
                    + $"e.g. \"if\": \"world({lands.Maps[0].Id})\"");
            }
        }
        foreach (var one in mapEvents.Where(e => e.At is MapSpot.Square { Map: null } && !ForHomeOnly(e.If)))
        {
            warnings.Add($"{id}: map event \"{one.Id}\" stands on a square of the game's own map, so its \"if\" asks for the land in vain; on a map it is "
                + "\"at\": { \"world\": \"northland\", \"square\": [column, row] }");
        }
        foreach (var other in named.Where(n => n.Kind is LandWords.MapKind or LandWords.PlaceKind).Select(n => n.Id.Split(':')[0])
            .Distinct().Where(o => o != id && !info.Requires.ContainsKey(o)))
        {
            warnings.Add($"{id}: it names a map of the mod \"{other}\" and does not say that it needs that mod: write it in \"requires\"");
        }
    }
}
