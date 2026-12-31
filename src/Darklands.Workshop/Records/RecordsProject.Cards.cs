using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The mod's cards in the project (WORKSHOP-1, the card editor): read from its mod.json when the mod is opened, changed by the card
/// editor's edits (each one step of the undo history, like a field typed), and written back by <see cref="Save"/> into mod.json
/// with the rest of the file kept as written (<see cref="ModCards.Write"/>). A card is a JSON object that is never changed once in
/// the list: an edit puts a new one in its place, so the history keeps the old.
/// </summary>
// Not in the original: the Workshop's card editor.
internal sealed partial class RecordsProject
{
    // the mod's cards as the editor holds them, in mod.json's order
    private readonly List<JsonObject> _cards = [];

    // the parts of mod.json around the cards the editor changes (menu lines, encounters, state, quests: StoryWays), and the editor's
    //   layout of the graphs (EditorLayout): each one object, replaced by an edit
    private JsonObject _story = [];
    private JsonObject _layout = [];

    // the game's records by kind, read once for the names the cards show
    private readonly Dictionary<string, IReadOnlyList<RecordRow>> _rowsByKind = new(StringComparer.Ordinal);

    /// <summary>The mod's cards as the editor holds them (with the changes not saved yet).</summary>
    public IReadOnlyList<ModCard> ModCardList => [.. _cards.Select(ModCard.Of)];

    /// <summary>The card of number <paramref name="number"/>, or null.</summary>
    public ModCard? ModCardOf(int number) => _cards.Select(ModCard.Of).FirstOrDefault(c => c.Number == number);

    /// <summary>The cards' JSON as the editor holds them (the check of the cards being edited; the tests).</summary>
    internal IReadOnlyList<JsonObject> CardJson => _cards;

    /// <summary>The cards, or the story parts around them, differ from those last saved (or opened).</summary>
    public bool CardsChanged => !_cards.SequenceEqual(_saved.Cards, ReferenceEqualityComparer.Instance) || StoryChanged;

    // the story parts differ from those last saved
    private bool StoryChanged => _saved.Story.Count == 0 || !ReferenceEquals(_saved.Story[0], _story);

    // the layout differs from the one last saved
    private bool LayoutChanged => _saved.Layout.Count == 0 || !ReferenceEquals(_saved.Layout[0], _layout);

    /// <summary>The story parts around the cards as the editor holds them: menu lines, encounters, state, quests (StoryWays).</summary>
    internal JsonObject Story => _story;

    /// <summary>The card editor's layout of the graphs as it holds it (EditorLayout).</summary>
    internal JsonObject Layout => _layout;

    // the cards, the story parts and the layout read when the mod is opened (a mod.json that cannot be read gives none: Check says why)
    private void ReadCards()
    {
        _cards.AddRange(ModCards.Read(Folder));
        _story = StoryWays.Of(DiskManifest());
        var layout = EditorLayout.Read(Folder);
        _usedIds = UsedIds.From(layout);
        _layout = Boxes(layout);
    }

    // the layout without the ids given up, which are held beside it (UsedIds) and are no step of the undo
    private static JsonObject Boxes(JsonObject layout)
    {
        var boxes = (JsonObject)layout.DeepClone();
        boxes.Remove("used");
        boxes.Remove("about");
        return boxes;
    }

    // the cards and story parts written into mod.json when they changed since the last save (an untouched mod.json is never
    //   written), the layout beside it
    private void WriteCards()
    {
        var held = Current();
        if (CardsChanged)
        {
            NotChangedSince(ModFolders.ManifestName);
            Wrote(ModFolders.ManifestName, ModCards.Write(Folder, _cards, _story, _takenOut), state => state with { Cards = held.Cards, Story = held.Story });
        }
        // (from here on only what the Workshop itself needs is missing, which no page shows as a change)
        _unfinished = true;
        if (LayoutChanged || _usedIdsChanged)
        {
            Wrote(EditorLayout.FileName, EditorLayout.Write(Folder, _layout, _usedIds), state => state with { Layout = held.Layout });
            _usedIdsChanged = false;
        }
    }

    /// <summary>The cards and story parts in mod.json on disk are the ones the editor holds.</summary>
    private bool SavedCardsMatch()
    {
        var saved = ModCards.Read(Folder);
        return saved.Count == _cards.Count && saved.Zip(_cards).All(p => JsonNode.DeepEquals(p.First, p.Second))
            && JsonNode.DeepEquals(WithoutEmptyParts(StoryWays.Of(DiskManifest())), WithoutEmptyParts(_story));

        // (a part with nothing in it says no more than none)
        static JsonObject WithoutEmptyParts(JsonObject story) =>
            new(story.Where(p => p.Value is not (JsonObject { Count: 0 } or JsonArray { Count: 0 })).Select(p => KeyValuePair.Create(p.Key, p.Value?.DeepClone())));
    }

    /// <summary>
    /// Puts an edit of the story parts in place (<see cref="StoryWays"/>): one step of the history, under the edit's label. Returns
    /// why it was refused (nothing changes), or null.
    /// </summary>
    public string? EditStory(Func<JsonObject, StoryEdit> edit, int? followCard = null)
    {
        AboutToChange();
        var done = edit(_story);
        if (done.Story is not { } story)
        {
            return done.Refused;
        }
        if (SameText(story, _story))
        {
            // the choice clicked was the one there already: no step that would take nothing back
            return null;
        }
        _story = story;
        // the card's saved-game place follows its way in in the same step (trip 6: a card reached from the gate saved as the map)
        if (followCard is int number && _cards.FindIndex(c => ModCard.Of(c).Number == number) is >= 0 and var at
            && StoryWays.SavesAsFollowing(_story, number, ModCard.Of(_cards[at]).SavesAs) is int follows
            && CardEdits.SetSavesAs(_cards[at], follows).Card is { } followed)
        {
            _cards[at] = followed;
        }
        Recorded(done.Label);
        return null;
    }

    /// <summary>Puts a box of card <paramref name="card"/>'s graph at (x, y): one step of the history, written beside mod.json by Save.</summary>
    public void MoveBox(int card, string box, double x, double y)
    {
        AboutToChange();
        _layout = EditorLayout.Moved(_layout, card, box, x, y);
        Recorded("Moved a box in the graph of card " + card.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>Lets the editor lay out card <paramref name="card"/>'s graph again (the boxes moved go back): one step of the history.</summary>
    public void ClearLayout(int card)
    {
        AboutToChange();
        var cleared = EditorLayout.Cleared(_layout, card);
        if (!ReferenceEquals(cleared, _layout))
        {
            _layout = cleared;
            Recorded("Laid out the graph of card " + card.ToString(CultureInfo.InvariantCulture) + " again");
        }
    }

    /// <summary>
    /// Puts an edit of card <paramref name="number"/> in place (<see cref="CardEdits"/>): one step of the history, under the edit's
    /// label. Returns why it was refused (nothing changes), or null.
    /// </summary>
    /// <param name="number">The card.</param>
    /// <param name="edit">The edit.</param>
    /// <param name="place">A box of the graph put at (x, y) in the same step (a page dropped into the graph from its palette), or null.</param>
    public string? EditCard(int number, Func<JsonObject, CardEdit> edit, Func<JsonObject, (string Box, double X, double Y)?>? place = null)
    {
        AboutToChange();
        var at = _cards.FindIndex(c => ModCard.Of(c).Number == number);
        if (at < 0)
        {
            return $"The mod has no card {number.ToString(CultureInfo.InvariantCulture)}.";
        }
        var done = edit(_cards[at]);
        if (done.Card is not { } card)
        {
            return done.Refused;
        }
        // (a page written by hand may name a card of the mod by its name)
        card = CardNames.CardInNumbers(card, CardNames.Of(_cards.Select((c, i) => i == at ? card : c)));
        if (place is null && SameText(card, _cards[at]))
        {
            return null;
        }
        _cards[at] = card;
        // a page renamed keeps its place in the graph
        if (done.Renamed is { } renamed)
        {
            _layout = EditorLayout.Renamed(_layout, number, StoryBoard.PageKey(renamed.From), StoryBoard.PageKey(renamed.To));
        }
        if (place?.Invoke(card) is { } box)
        {
            _layout = EditorLayout.Moved(_layout, number, box.Box, box.X, box.Y);
        }
        Recorded(done.Label);
        return null;
    }

    // nothing is different in the file (the order of what an object holds counts: mod.json is written in it)
    private static bool SameText(JsonObject a, JsonObject b) => a.ToJsonString() == b.ToJsonString();

    /// <summary>
    /// Adds a card to the mod (a new card, or a copy of one of the game's: the copy-from view). Refused when the mod has a card of
    /// its number already. Returns why, or null.
    /// </summary>
    public string? AddCard(JsonObject card, string label)
    {
        AboutToChange();
        var number = ModCard.Of(card).Number;
        if (_cards.Any(c => ModCard.Of(c).Number == number))
        {
            return $"The mod already has a card {number.ToString(CultureInfo.InvariantCulture)}.";
        }
        _cards.Add(card);
        Recorded(label);
        return null;
    }

    /// <summary>
    /// Takes card <paramref name="number"/> out of the mod. Refused while anything of the mod leads to it (<see cref="ModCards.WhereShown"/>: another of
    /// its cards, an encounter, a spot on the map, an event on a date, a city state's or a new place's arrival, a line on the game's menus), which would
    /// lead nowhere: those are named. Returns why, or null.
    /// </summary>
    public string? RemoveCard(int number)
    {
        AboutToChange();
        var at = _cards.FindIndex(c => ModCard.Of(c).Number == number);
        if (at < 0)
        {
            return $"The mod has no card {number.ToString(CultureInfo.InvariantCulture)}.";
        }
        if (ModCards.WhereShown(Manifest(), ModCardList, number).Where(s => !s.StartsWith("It replaces", StringComparison.Ordinal)).ToList() is { Count: > 0 } ways)
        {
            return "Something still leads to this card: " + string.Join(" ", ways) + " Make it lead elsewhere first.";
        }
        _cards.RemoveAt(at);
        Recorded($"Removed card {number.ToString(CultureInfo.InvariantCulture)}");
        return null;
    }

    /// <summary>The number a new card of the mod takes: the first free one of the mod that no card taken out had.</summary>
    public int FreeCardNumber()
    {
        var own = ModCardList.Select(c => c.Number).ToList();
        var taken = own.Concat(UsedBefore(UsedIds.Cards).Select(id => int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0)).ToHashSet();
        var free = ModCards.FreeNumber(taken);
        // (when every number was used once, that of a card taken out has to do)
        return taken.Contains(free) ? ModCards.FreeNumber(own) : free;
    }

    /// <summary>
    /// The mod.json as the editor holds it: the file on disk with the story parts the editor holds (its menu lines, encounters, state
    /// and quests, changed or not), or null when it cannot be read.
    /// </summary>
    public JsonObject? Manifest()
    {
        if (DiskManifest() is not { } root)
        {
            return null;
        }
        foreach (var key in StoryWays.Keys)
        {
            if (_story.ContainsKey(key))
            {
                root[key] = _story[key]?.DeepClone();
            }
            else
            {
                root.Remove(key);
            }
        }
        return root;
    }

    // the mod.json on disk as a JSON object, its cards named by their numbers (CardNames), or null when it cannot be read
    private JsonObject? DiskManifest()
    {
        try
        {
            return ManifestOf(File.ReadAllText(Path.Combine(Folder, ModFolders.ManifestName)));
        }
        catch (Exception e) when (e is JsonException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            // (ArgumentException: a word written twice between the same braces)
            return null;
        }
    }

    private static JsonObject? ManifestOf(string text) =>
        KeptJson.Parse(text) is JsonObject root ? CardNames.InNumbers(root, CardNames.Of(CardNames.CardsOf(root))) : null;

    /// <summary>The texts of the mod's cards and lines still holding the editor's placeholder words (Check lists them, Pack asks about them).</summary>
    public IReadOnlyList<PlaceholderFound> PlaceholdersLeft() => Placeholders.In(ModCardList, _story);

    /// <summary>The pages whose title cannot be a text key (a space or a sign), so their text cannot be translated (Check says each).</summary>
    public IReadOnlyList<PlaceholderFound> UnsafeTitles() => Placeholders.UnsafeTitles(ModCardList);

    /// <summary>The "Give an item" and "Take an item" effects of the mod's cards with no item chosen yet (Check names them).</summary>
    public IReadOnlyList<PlaceholderFound> UnchosenItems() => Placeholders.UnchosenItems(ModCardList);

    /// <summary>The game's check of the cards as the editor holds them (each problem with its card and page).</summary>
    public IReadOnlyList<CardProblem> CheckCards() => ModCards.Check(Folder, Id, Manifest(), _cards, MapTexts());

    /// <summary>
    /// The names the card editor's phrases choose from (CARDS-1): the game's items, saints, formulas, enemy types and cities from the
    /// player's own files (shown only, never written into the mod: mod.json writes their ids), the mod's new ones, the values and
    /// quests the mod declares, and the sounds in its sound folder.
    /// </summary>
    public PhraseNames PhraseNames()
    {
        List<HelpOption> Rows(string kind) => [.. GameRows(kind).Select(r => new HelpOption(r.Id, r.Title.Length > 0 ? $"{r.Title}" : r.Id))];
        var items = Rows("item");
        items.AddRange(_newItems.Select(i => new HelpOption(i.Id, i.Name + " (this mod)")));
        var saints = Rows("saint").Take(NewSaints.FirstNumber).ToList();
        saints.AddRange(_newSaints.Select(s => new HelpOption(s.Id, s.Name + " (this mod)")));
        var formulas = Rows("formula");
        formulas.AddRange(_newPotions.Select(p => new HelpOption(p.Id, p.Name + " (this mod)")));
        var enemies = Rows("enemy");
        enemies.AddRange(_newEnemies.Select(e => new HelpOption(e.Id, e.Name + " (this mod)")));
        var sounds = new List<HelpOption>();
        var folder = Path.Combine(Folder, "sound");
        if (Directory.Exists(folder))
        {
            foreach (var file in Directory.EnumerateFiles(folder).Where(f => Path.GetExtension(f).ToLowerInvariant() is ".ogg" or ".wav").Order(StringComparer.OrdinalIgnoreCase))
            {
                sounds.Add(new HelpOption($"mod:{Id}/sound/{Path.GetFileName(file)}", Path.GetFileName(file)));
            }
        }
        return new PhraseNames(items, saints, formulas, enemies, Rows("city"), StoryWays.State(_story), StoryWays.Quests(_story, NameOf), sounds)
        {
            Companions = [.. (_story["companions"] as JsonObject ?? []).Where(c => c.Key != "//")
                .Select(c => new HelpOption(c.Key, CardPhrases.Str((c.Value as JsonObject)?["name"]) ?? c.Key))],
            Villages = Villages(), OwnPlaces = OwnPlaces(), Maps = Lands(), Later = LaterNames(), CityStates = [.. StoryWays.CityStates(_story).Select(s => new HelpOption(s.Id, $"“{s.Title}”"))],
        };
    }

    // the events a card may ask for, by the title of the card each starts; two events of one card also by where they start
    private List<HelpOption> LaterNames()
    {
        var asked = StoryWays.AllEvents(_story).Select(e => e.Event).Where(e => StoryWays.EventKind(e) == "asked").ToList();
        return [.. asked.Select(e =>
        {
            var card = CardPhrases.Int(e["card"]) ?? 0;
            var several = asked.Count(o => CardPhrases.Int(o["card"]) == card) > 1;
            return new HelpOption(CardPhrases.Str(e["id"]) ?? "", $"“{ModCardOf(card)?.Display(40) ?? "card " + CardPhrases.N(card)}”{(several ? EventWords.Where(e) + $" ({CardPhrases.Str(e["id"])})" : "")}");
        })];
    }

    /// <summary>
    /// The places a quest can lead to, by name with their kind ("Ulm (city)"): the game's cities, villages, castles, monasteries and
    /// mining villages (none when the player's files cannot be read), and the mod's own new places. Each value is the id mod.json writes:
    /// <c>city:12</c>, <c>place:128</c>, <c>old-mill:mill</c>.
    /// </summary>
    public IReadOnlyList<HelpOption> QuestPlaces()
    {
        if (GameRows("city") is not { Count: > 0 } cities)
        {
            return [];
        }
        var kinds = Darklands.Simulation.Mods.QuestDestination.KindIcons.ToDictionary(k => k.Value, k => k.Key == "miningVillage" ? "mining village" : k.Key);
        return [.. OwnPlaces(), .. Game.World.CreateLocations().Select((place, index) => (place, index)).Where(p => kinds.ContainsKey(p.place.Icon))
            .Select(p => new HelpOption((p.index < cities.Count ? "city:" : "place:") + p.index.ToString(System.Globalization.CultureInfo.InvariantCulture), $"{p.place.Name} ({kinds[p.place.Icon]})"))
            .OrderBy(o => o.Words, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>The mod's quests as the page holds them, saved or not, read by the game's own reader (one it cannot read is left out).</summary>
    public IReadOnlyList<QuestDeclaration> StoryQuests() =>
        // (the maps by their codes alone, without the land: a quest names no more of them)
        ModFolder.Parse(MapIds.Count == 0 ? Folder : "", Id, new JsonObject
        {
            ["version"] = "1.0", ["quests"] = _story["quests"]?.DeepClone() ?? new JsonObject(),
            ["maps"] = new JsonObject(MapIds.Select(id => KeyValuePair.Create<string, JsonNode?>(id, new JsonObject()))),
        }.ToJsonString(), NumberAlone).Quests;

    /// <summary>
    /// A dungeon page's <c>dungeon</c> as the game reads it, or null and why (the card editor's example). The page is read alone, with the
    /// mod's state, so that a mistake elsewhere on the card does not matter here.
    /// </summary>
    public (DataDungeon? Dungeon, string Why) ReadDungeon(JsonObject page)
    {
        const int number = 1000;
        var alone = new JsonObject { ["id"] = "dungeon", ["dungeon"] = page["dungeon"]?.DeepClone(), ["won"] = "previous", ["beaten"] = "previous" };
        var mod = ModFolder.Parse(Folder, Id, new JsonObject
        {
            ["version"] = "1.0",
            ["state"] = _story["state"]?.DeepClone() ?? new JsonObject(),
            ["cards"] = new JsonArray(new JsonObject { ["number"] = number, ["pages"] = new JsonArray(alone) }),
        }.ToJsonString(), NumberAlone);
        var dungeon = mod.Cards.FirstOrDefault()?.Pages.FirstOrDefault()?.Dungeon;
        // the reader's words without the place, which the form shows already
        var why = mod.Problems.FirstOrDefault() ?? "";
        const string place = "\"dungeon\"";
        return (dungeon, why.IndexOf(place, StringComparison.Ordinal) is >= 0 and var at ? why[(at + place.Length)..].TrimStart(':', ',', ' ') : why);
    }

    /// <summary>An enemy type's number by its id (<c>enemy:7</c>, or the mod's own as when it is played alone); null when unknown.</summary>
    public int? EnemyNumber(string id) =>
        id.StartsWith("enemy:", StringComparison.Ordinal) && int.TryParse(id.AsSpan(6), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number)
            ? number : NumberAlone("enemy", id);

    // the builder of examples, kept until the mod's records change
    private (string Records, CardEditor.DungeonBench Bench)? _dungeonBench;

    /// <summary>The game's castle and mine builders over the player's files and the mod's records (the card editor's example).</summary>
    public CardEditor.DungeonBench DungeonBench()
    {
        var records = string.Join(";", [.. _newEnemies.Select(e => $"{e.Id}={e.Base}"), .. _newItems.Select(i => i.Id), .. Patches.Where(p => p.Kind is "enemy" or "item").Select(p => p.ToString())]);
        if (_dungeonBench is not { } kept || kept.Records != records)
        {
            _dungeonBench = kept = (records, new CardEditor.DungeonBench(Layered));
        }
        return kept.Bench;
    }

    // the game's places whose arrival card is the village square, by name (none when the player's files cannot be read)
    private List<HelpOption> Villages()
    {
        var rows = GameRows("place");
        if (rows.Count == 0 || Darklands.Simulation.Mods.WayIn.All.FirstOrDefault(w => w.Name == "villageSquare") is not { } square)
        {
            return [];
        }
        var kind = RecordCatalogue.Kind("place")!;
        var arrival = kind.Field("arrivalCard")!;
        return [.. rows.Where((_, index) => kind.Read(Game, index, arrival, null) == square.DayCard)
            .Select(r => new HelpOption(r.Id, r.Title.Length > 0 ? $"{r.Title} (village)" : r.Id)).OrderBy(o => o.Words, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// The sound files of the mod a card may name as its <c>music</c> (<c>.ogg</c>, <c>.wav</c>, <c>.mid</c>), as the names mod.json writes
    /// them (<c>mod:&lt;id&gt;/sound/&lt;file&gt;</c>) with the file's name, by name.
    /// </summary>
    public IReadOnlyList<HelpOption> MusicFiles()
    {
        var folder = Path.Combine(Folder, "sound");
        return !Directory.Exists(folder) ? [] : [.. Directory.EnumerateFiles(folder)
            .Where(f => Darklands.Simulation.Mods.ModFileNames.MusicExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .Order(StringComparer.OrdinalIgnoreCase)
            .Select(f => new HelpOption($"mod:{Id}/sound/{Path.GetFileName(f)}", Path.GetFileName(f)))];
    }

    // the game's records of a kind, read once (none when the player's files cannot be read)
    private IReadOnlyList<RecordRow> GameRows(string word)
    {
        if (!_rowsByKind.TryGetValue(word, out var rows))
        {
            try
            {
                rows = RecordCatalogue.Kind(word)?.Rows(Game) ?? [];
            }
            catch (Exception e) when (e is IOException or InvalidDataException or ArgumentOutOfRangeException)
            {
                rows = [];
            }
            _rowsByKind[word] = rows;
        }
        return rows;
    }

    /// <summary>
    /// The name of an item, saint, enemy type or formula a card names by its id (<c>item:58</c>, <c>wayside-shrine:pilgrim-badge</c>):
    /// the game's from the player's own files, the mod's from its new things; null when unknown.
    /// </summary>
    public string? NameOf(string id)
    {
        if (_newItems.FirstOrDefault(i => i.Id == id) is { } item)
        {
            return item.Name;
        }
        if (_newSaints.FirstOrDefault(s => s.Id == id) is { } saint)
        {
            return saint.Name;
        }
        if (_newEnemies.FirstOrDefault(e => e.Id == id) is { } enemy)
        {
            return enemy.Name;
        }
        if (_newPotions.FirstOrDefault(p => p.Id == id) is { } potion)
        {
            return potion.Name;
        }
        if (AddedPlaces.FirstOrDefault(p => p.Id == id) is { } place)
        {
            return place.Name;
        }
        if (SpotNamed(id) is var (_, spot))
        {
            return spot.Name;
        }
        if (MapIds.Contains(id))
        {
            return Maps.First(m => m.Id == id).Name;
        }
        var colon = id.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0 || !int.TryParse(id[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            return null;
        }
        return GameRows(id[..colon]).FirstOrDefault(r => r.Index == number)?.Title;
    }
}
