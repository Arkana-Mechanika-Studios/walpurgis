using Darklands.Cards;

namespace Darklands.Simulation.Mods;

/// <content>What a mod's author should know of its ways from the open country to the game's cards of a place (docs/MODS.md "Back to the
/// map").</content>
public sealed partial class ModFolder
{
    /// <summary>
    /// The warnings on ways that lead from the open country to a card of the game that needs a place (<see cref="CardsThatNeedAPlace"/>), a
    /// city's street, say. Away from every place the game refuses the step and goes back to the map; near one the party goes in there, as a
    /// mod may want. Followed from the cards met on the road (encounters, events at a square of the map or on a date, and the mod's cards
    /// laid over the game's own road cards) through the mod's own cards.
    /// </summary>
    /// <remarks>
    /// A condition that asks for the place is answered as the open country answers it: behind <c>inCity</c> only the "otherwise" goes on,
    /// behind <c>not inCity</c> only the "next". Left out is what the check cannot know: a way over the sea, which ends in a harbour, the
    /// card before, another mod's card, and what the game's own cards lead on to.
    /// </remarks>
    private static List<string> WaysToAPlace(string id, IReadOnlyList<DataCardDefinition> cards, IReadOnlyList<EncounterEntry> encounters,
        IReadOnlyList<MapEventEntry> mapEvents, IReadOnlyList<EventEntry> events)
    {
        var byNumber = cards.ToDictionary(c => c.Number);
        var notes = new List<string>();
        var toDo = new Queue<int>(
        [
            .. encounters.Where(e => MayHoldOutside(e.If)).Select(e => e.Card),
            .. mapEvents.Where(e => e.At is not MapSpot.OnAMap && MayHoldOutside(e.If)).Select(e => e.Card),
            .. events.Where(e => e.Where.HasFlag(EventGround.Road) && MayHoldOutside(e.If)).Select(e => e.Card),
            .. cards.Where(c => c.Overrides && CardsThatNeedAPlace.MetOnTheRoad.Contains(c.Number)).Select(c => c.Number),
        ]);
        var seen = new HashSet<int>();
        while (toDo.TryDequeue(out var number))
        {
            if (!seen.Add(number) || !byNumber.TryGetValue(number, out var card))
            {
                continue;
            }
            foreach (var page in PagesReached(card))
            {
                foreach (var target in WaysOnTheRoad(page))
                {
                    // "original" of a card laid over one of the game's is the game's card
                    if ((target is CardTarget.Original ? card.Number : target is CardTarget.Card { Mod: null } to ? to.Number : (int?)null) is not { } next)
                    {
                        continue;
                    }
                    if (target is CardTarget.Card && byNumber.ContainsKey(next))
                    {
                        toDo.Enqueue(next);
                    }
                    else if (CardsThatNeedAPlace.Contains(next))
                    {
                        // a page that asks for the place already needs another way, not the question
                        var advice = page.If?.HoldsInTheOpenCountry is null ? "If it is meant for a city only, ask for it: \"if\": \"inCity\""
                            : "This is the way its \"if\" takes there: lead it back to the map (12) or to a card of your own";
                        notes.Add($"{id}: card {number}: page \"{page.Id}\" leads to the game's card {next}, which needs a city, a village or a castle, and the card can "
                            + $"come up in the open country: where no place is near, the party goes back to the map instead. {advice}");
                    }
                }
            }
        }
        return [.. notes.Distinct(StringComparer.Ordinal)];
    }

    // the card's pages a way on the road leads to, from its first
    private static IEnumerable<DataPage> PagesReached(DataCardDefinition card)
    {
        var toDo = new Queue<string>([card.Pages[0].Id]);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (toDo.TryDequeue(out var name))
        {
            if (!seen.Add(name) || card.Pages.FirstOrDefault(p => p.Id == name) is not { } page)
            {
                continue;
            }
            yield return page;
            foreach (var to in WaysOnTheRoad(page).OfType<CardTarget.Page>())
            {
                toDo.Enqueue(to.Id);
            }
        }
    }

    // where a page and its options lead while the party stays in the open country
    private static IEnumerable<CardTarget> WaysOnTheRoad(DataPage page)
    {
        // a voyage that succeeds ends in a harbour: only its other way stays here
        static IEnumerable<CardTarget?> Ways(CardEffects effects, CardTarget? next, CardTarget? otherwise, CardTarget? noRoom) =>
            effects.Sail is null ? [next, otherwise, noRoom] : [otherwise, noRoom];
        // an "if" page does nothing but choose its way; the open country may settle which
        IEnumerable<CardTarget?> own = page.If?.HoldsInTheOpenCountry switch
        {
            true => [page.Next],
            false => [page.Otherwise],
            null => Ways(page.Effects, page.Next, page.Otherwise, page.IfNoRoom),
        };
        // an option whose "if" does not hold is not shown
        return own.Concat(page.Results?.All ?? [])
            .Concat(page.Options.Where(o => MayHoldOutside(o.Condition)).SelectMany(o => Ways(o.Effects, o.Next, o.Otherwise, o.IfNoRoom)))
            .OfType<CardTarget>();
    }

    private static bool MayHoldOutside(CardCondition? condition) => condition?.HoldsInTheOpenCountry != false;
}
