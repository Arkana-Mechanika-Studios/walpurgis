using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Core.World;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The mod's new places in the project (docs/MODS.md "New places"): written in mod.json's <c>places</c>, so they are held and changed as the
/// story parts are (<see cref="StoryWays"/>, <see cref="PlaceEdits"/>), and laid on the page's own data after the game's 414.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsProject
{
    /// <summary>The mod's new places as the page holds them, saved or not.</summary>
    public IReadOnlyList<StoryPlace> AddedPlaces => PlaceEdits.Of(_story, Id);

    /// <summary>The new places with a square, as the game would lay them if all of them were there; their arrival cards are not looked up.</summary>
    internal IReadOnlyList<NewPlace> LaidPlaces => [.. AddedPlaces.Where(p => p.Square is not null)
        .Select(p => new NewPlace(p.Id, p.Kind.Word, p.Name, p.Icon, p.Square!.Value.Column, p.Square.Value.Row, p.Notice, p.Card ?? CardWords.FirstNewCard) { Picture = p.Picture })];

    // the number the place gets when the mod is played alone, or null: the mod adds no such place
    private int? PlaceAlone(string id) => AddedPlaces.Select(p => p.Id).ToList().IndexOf(id) is >= 0 and var at ? Location.GameCount + at : null;

    /// <summary>The names of the mod's new places for a list ("Old Mill (this mod)"), each by its id.</summary>
    public IReadOnlyList<HelpOption> OwnPlaces() => [.. AddedPlaces.Select(p => new HelpOption(p.Id, p.Name + SearchPick.ThisModSuffix))];

    /// <summary>The mod's new place an event on a date waits for (its condition asks the party to be there), or null.</summary>
    public StoryPlace? PlaceOfEvent(string? id) => StoryWays.AllEvents(_story).Select(e => e.Event).FirstOrDefault(e => CardPhrases.Str(e["id"]) == id) is { } e
        && CardPhrases.OwnPlaceAsked(e["if"]) is { } place ? AddedPlaces.FirstOrDefault(p => p.Id == place) : null;

    /// <summary>What of the mod names the place <paramref name="id"/>.</summary>
    public IReadOnlyList<string> NamesPlace(string id) => PlaceEdits.Named(_story, _cards, id);

    /// <summary>The game's map with the mod's changes to its places, and the mod's own places but <paramref name="without"/>: where that one may stand.</summary>
    public GameData MapFor(string? without) => Laid([.. ModPlaces.Of(Patches)], [.. LaidPlaces.Where(p => p.Id != without)]);

    private (string Key, GameData Game)? _laid;

    // the game's data with these changes to the places only, kept until they are others (the check of the whole map takes a moment)
    private GameData Laid(IReadOnlyList<RecordPatch> changes, IReadOnlyList<NewPlace> places)
    {
        if (changes.Count == 0 && places.Count == 0)
        {
            return Game;
        }
        var key = string.Join(";", changes.Cast<object>().Concat(places));
        if (_laid is not { } kept || kept.Key != key)
        {
            _laid = kept = (key, GameData.With(Game.Files, [new ModRecords(Id, "", "", changes) { NewPlaces = places }]));
        }
        return kept.Game;
    }

    // what the game says of the saved places' squares, on its map with the mod's changes to its own places
    private IEnumerable<RecordFinding> PlaceFindings(ModFolder mod) => mod.Places.Count == 0 ? []
        : ModNewPlaces.Check(mod.Places, Laid([.. ModPlaces.Of(Patches)], [])).Problems.Select(p => new RecordFinding(ModFolders.ManifestName, "", p[(Id.Length + 2)..]));
}
