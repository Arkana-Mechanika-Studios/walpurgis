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
        foreach (var (kind, id) in SavedIds().Except(IdsOf(_story, _cards).Concat(IdsOnMaps(_drafts))))
        {
            _usedIdsChanged |= _usedIds.Add(kind, id);
        }
    }

    // remembers at once ids that were taken out by hand in the files: nothing need be saved here for it, and the next time the Workshop opens
    // the mod nothing shows that they were there
    private void GiveUpNow(IEnumerable<(string Kind, string Id)> ids)
    {
        if (ids.ToList().Count(i => _usedIds.Add(i.Kind, i.Id)) == 0)
        {
            return;
        }
        try
        {
            var text = ReadText(EditorLayout.FileName);
            if (text == _texts.GetValueOrDefault(EditorLayout.FileName))
            {
                Wrote(EditorLayout.FileName, EditorLayout.Write(Folder, LayoutIn(_saved), _usedIds), state => state);
            }
            else if (EditorLayout.Of(text ?? "{}") is { } layout)
            {
                // (another program wrote it, and it is looked at yet: what it says stays)
                _ = _usedIds.AddAll(UsedIds.From(layout));
                EditorLayout.Write(Folder, layout, _usedIds);
            }
            else
            {
                _usedIdsChanged = true;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // (written with the next Save then)
            _usedIdsChanged = true;
        }
    }

    private IEnumerable<(string Kind, string Id)> SavedIds() => IdsOf(_saved.Story.Count > 0 ? _saved.Story[0] : [], _saved.Cards).Concat(IdsOnMaps(_saved.Maps));

    // the codes of the towns and places of the mod's maps, each with its map's: "northland:isle"
    private static IEnumerable<(string Kind, string Id)> IdsOnMaps(IReadOnlyDictionary<string, Maps.MapDraft> maps) =>
        maps.SelectMany(m => m.Value.Ids().Select(id => (UsedIds.OnMaps, $"{m.Key}:{id}")));

    private static IEnumerable<(string Kind, string Id)> IdsOf(JsonObject story, IEnumerable<JsonObject> cards) =>
        UsedIds.In(story).Concat(cards.Select(c => (UsedIds.Cards, ModCard.Of(c).Number.ToString(CultureInfo.InvariantCulture))));
}
