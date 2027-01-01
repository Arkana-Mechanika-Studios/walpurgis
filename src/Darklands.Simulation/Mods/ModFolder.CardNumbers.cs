using Darklands.Content;
using Darklands.Content.Records;

namespace Darklands.Simulation.Mods;

/// <content>The mod with its new cards under the numbers they run by (<see cref="ModCardNumbers"/>).</content>
public sealed partial class ModFolder
{
    /// <summary>
    /// The mod as it is played: its new cards, and everything in it that names a card, with the numbers of this run. The mod's own numbers
    /// stay in <see cref="DataCardDefinition.LocalNumber"/>, <see cref="EncounterEntry.LocalCard"/> and the text keys.
    /// </summary>
    /// <param name="numbers">The numbers of the mods played together.</param>
    /// <param name="problems">A line for each page leading to a card nobody has, or that several mods have.</param>
    internal ModFolder Numbered(ModCardNumbers numbers, List<string> problems)
    {
        int Own(int card) => numbers.Of(Source.Id, card);
        CardTarget Target(DataCardDefinition card, CardTarget target)
        {
            if (target is not CardTarget.Card to)
            {
                return target;
            }
            if (numbers.Resolve(this, to, out var why) is { } number)
            {
                return new CardTarget.Card(number);
            }
            problems.Add($"card {card.LocalNumber} {why}");
            return to;
        }
        DataPage Page(DataCardDefinition card, DataPage page) => page.WithTargets(t => Target(card, t)) with
        {
            // (a card nobody has is never the one before: it is left out, and is no mistake, as before)
            PreviousCards = page.PreviousCards is { } before
                ? [.. before.Select(b => numbers.Resolve(this, b, out _)).OfType<int>().Select(n => new CardTarget.Card(n))] : null,
        };
        return new ModFolder(this,
            [.. Cards.Select(c => c with { Number = Own(c.LocalNumber), Pages = c.Pages.Select(p => Page(c, p)).ToList() })],
            [.. Encounters.Select(e => e with { Card = Own(e.LocalCard) })],
            [.. Attachments.Select(a => a with { Card = Own(a.Card) })])
        {
            Pack = Pack, IsPackFolder = IsPackFolder, Maps = Maps, MapPlacesNamed = MapPlacesNamed, Companions = Companions,
            MapEvents = [.. MapEvents.Select(e => e with { Card = Own(e.Card) })],
            Arrivals = [.. Arrivals.Select(a => a with { Card = Own(a.Card) })],
            Passages = Passages,
            Borders = Borders,
            Places = [.. Places.Select(p => p with { ArrivalCard = Own(p.ArrivalCard) })],
            Events = [.. Events.Select(e => e with { Card = Own(e.Card) })],
            CityStates = [.. CityStates.Select(s => s with { Look = s.Look with { ArrivalCard = s.Look.ArrivalCard is { } card ? Own(card) : null } })],
        };
    }

    /// <summary>The mod's record changes with the numbers of this run: a place may lead to one of the mod's own new cards.</summary>
    internal IReadOnlyList<RecordPatch> NumberedPatches(ModCardNumbers numbers, IReadOnlyList<RecordPatch> patches) =>
        [.. patches.Select(p => ModPlaces.NamesACard(p) ? p with { Value = numbers.Of(Source.Id, (int)p.Value) } : p)];

    // the same mod with other cards; the author's warnings stay one list, which the mod set still adds to
    private ModFolder(ModFolder from, IReadOnlyList<DataCardDefinition> cards, IReadOnlyList<EncounterEntry> encounters, IReadOnlyList<AttachmentEntry> attachments)
        : this(from.Folder, from.Source, from.Description, cards, from.Problems, from.State, from.Quests, from.NewRecordsNamed, from.Info, null, from.Kinds, encounters, attachments)
    {
        _warnings = from._warnings;
    }
}
