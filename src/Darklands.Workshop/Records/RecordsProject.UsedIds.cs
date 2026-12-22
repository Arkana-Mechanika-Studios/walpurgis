using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Workshop.CardEditor;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The ids that parts of the mod had and gave up (<see cref="UsedIds"/>). A saved game remembers an event, a place, a city state and a card
/// by its id, also after the mod's new version took it out: something new under the old id would seem met, or shown, already. So the
/// Workshop gives no such id again. Only what was in a saved mod.json counts, as no game was played with the rest. They are kept beside
/// mod.json with the editor's layout (<see cref="EditorLayout"/>), as only the modder's own Workshop needs them; Undo does not touch them.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsProject
{
    // the ids given up in the versions saved, and whether some are not in the layout's file yet
    private UsedIds _usedIds = new();
    private bool _usedIdsChanged;

    /// <summary>The ids of one kind (<see cref="UsedIds"/>) nothing new may have: those of the version last saved, and those given up before it.</summary>
    public IReadOnlySet<string> UsedBefore(string kind) =>
        SavedIds().Where(i => i.Kind == kind).Select(i => i.Id).Concat(_usedIds.Of(kind)).ToHashSet(StringComparer.Ordinal);

    // remembers the ids the version last saved has and the one being saved has not (taken out, or gone with an Undo)
    private void GiveUpIds()
    {
        foreach (var (kind, id) in SavedIds().Except(IdsOf(_story, _cards)))
        {
            _usedIdsChanged |= _usedIds.Add(kind, id);
        }
    }

    private IEnumerable<(string Kind, string Id)> SavedIds() => IdsOf(_saved.Story.Count > 0 ? _saved.Story[0] : [], _saved.Cards);

    private static IEnumerable<(string Kind, string Id)> IdsOf(JsonObject story, IEnumerable<JsonObject> cards) =>
        UsedIds.In(story).Concat(cards.Select(c => (UsedIds.Cards, ModCard.Of(c).Number.ToString(CultureInfo.InvariantCulture))));
}
