using Darklands.Cards;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;
using Darklands.Core.Lands;
using Darklands.Presentation.Tellings;
using Darklands.Presentation.Views;
using Darklands.Simulation.Mods;

namespace Darklands.Presentation;

// Not in the original: the 1.3 quest journal and its screen (docs/QUESTS.md; decisions QUESTS-1, QUESTS-2, QUESTS-Q2..Q20).
public sealed partial class DarklandsGame
{
    /// <summary>
    /// Turns the quest journal's recording on (decision QUESTS-Q11: the player's game, Classic included) or off (the test hosts, which
    /// never turn it on). It only reads the cards the game draws; the game plays the same either way.
    /// </summary>
    public bool RecordsQuests
    {
        get => _ui.Tellings is not null;
        set => _ui.Tellings = value ? _ui.Tellings ?? new TellingRecorder(_ui) { Report = line => _ui.LanguageReport?.Invoke(line) } : null;
    }

    /// <summary>
    /// The quest screen over the game being played (null on the start screen): its rows made now, from the game's journal (its entries
    /// first brought up to the game's own records, decision QUESTS-Q15) and the loaded mods' started quests, in the language played.
    /// </summary>
    public IRegistryView? QuestsView(int? closeKey = null)
    {
        if (Playing is not { } state)
        {
            return null;
        }
        var recorder = _ui.Tellings ?? new TellingRecorder(_ui) { Report = line => _ui.LanguageReport?.Invoke(line) };
        // a game saved before it had a journal (or a task heard where nothing recorded it): its tasks and waiting rewards told again, on a
        //   copy of the game (QuestRecovery); nothing of the game played changes
        new QuestRecovery(_ui, WorldOf(state), recorder, _personalNames ??= new TablePersonalNames(Content.Formats.Characters.PersonalNamesDecoder.Decode(_ui.Assets.Files.Read("DARKLAND.EXE")))).FillGaps(state);
        var journal = QuestJournals.Find(state);
        journal?.Follow(state);
        var sources = new QuestsSources
        {
            Journal = journal,
            Now = ModStates.HourNumber(state.Date),
            ModQuests = ModQuestsShown(state),
            Words = _ui.Words,
            PlaceName = (land, i) => PlaceIn(state, land, i),
            ItemName = code => _ui.ItemName(code, state.Item(code).Name),
            MonthName = month => _ui.Word(OriginalWords.MonthNames, month),
            TellingWords = recorder.Words,
            ValueWords = value => TellingText.Resolve(value, _ui.Language),
        };
        return new QuestsView(QuestsLook.Of(_ui), QuestsModel.Rows(sources), closeKey);
    }

    // the started quests of the mods loaded now, each with its title and journal texts in the language played (the mod's own words when
    //   its translation has none); a mod's quest whose mod is not loaded now is not shown (its words are the mod's)
    private List<ModQuestShown> ModQuestsShown(GameState state)
    {
        var shown = new List<ModQuestShown>();
        var held = ModStates.All(state);
        var now = ModStates.HourNumber(state.Date);
        var speech = QuestNames(state);
        foreach (var mod in _mods.Played)
        {
            if (!held.TryGetValue(mod.Source.Id, out var modState))
            {
                continue;
            }
            foreach (var declared in mod.Quests)
            {
                if (!modState.Quests.TryGetValue(declared.Id, out var progress) || progress.Status == QuestStatus.NotStarted)
                {
                    continue;
                }
                // the quest words of the mod's own quests filled in, and nothing else (every other $ stays as the mod wrote it)
                string Filled(string words) => QuestWords.Fill(words, name => QuestWords.Find(mod.Quests, name) is var (quest, ending)
                    ? QuestWords.Value(quest, ending, modState.Quests.GetValueOrDefault(quest.Id), now, speech) : null);
                var title = Filled(ModWords(ModTextKeys.QuestTitle(mod.Source.Id, declared.Id), declared.Title));
                var entries = declared.Entries.ToDictionary(e => e.Name,
                    e => Filled(ModWords(ModTextKeys.QuestEntry(mod.Source.Id, declared.Id, e.Name), e.Text)), StringComparer.Ordinal);
                shown.Add(new ModQuestShown(mod.Source.Name, declared.Id, title, progress, entries) { Details = ModQuestDetailsShown.Of(declared, progress, speech) });
            }
        }
        return shown;
    }

    // a place's name; one of a land the party is not in, with that land's name
    private string PlaceIn(GameState state, string? land, int index) => LandNames.PlaceIn(state, land, index, _ui.PlaceName, _ui.Words, ModTextShown);

    private string ModWords(string key, string own) => ModTextShown(key) is { } words ? TextCodes.FromTags(words) : own;

    // a mod's own text in the language played, by its key, or null: as the mod wrote it
    private string? ModTextShown(string key) => _ui.Language is { } pack ? _ui.ModTexts.Get(pack, key) : null;

    // a played mod's map by its full name, whether or not the party has been there
    private Core.World.MapInfo? Chart(string map) => Content.GameData.For(_files) is { ModMaps.Count: > 0 } withMaps ? withMaps.MapWorld(map)?.Map : null;

    // the names in the quests' words as the screens show them; the same words the cards' texts get (QuestSpeech.Of)
    private QuestSpeech QuestNames(GameState state)
    {
        var names = _personalNames ??= new TablePersonalNames(Content.Formats.Characters.PersonalNamesDecoder.Decode(_ui.Assets.Files.Read("DARKLAND.EXE")));
        return new QuestSpeech
        {
            Words = _ui.Words,
            Place = i => PlaceIn(state, state.Data.Map?.FullName, i),
            PlaceElsewhere = (land, i) => PlaceIn(state, land, i),
            Land = state.Data.Map?.FullName,
            Named = place => LandNames.PlaceNamed(state, place, _ui.PlaceName, _ui.Words, ModTextShown, Chart),
            LandNamed = map => map is null || Chart(map) is not null ? LandNames.Of(map is null ? null : Chart(map), _ui.Words, ModTextShown) : null,
            Spot = (column, row) => Simulation.Overland.OnFoot.LookAt(state, column, row),
            Item = code => _ui.ItemName(code, state.Item(code).Name),
            Substance = code => QuestWords.IsSubstance(state.Item(code).Type),
            Name = (table, k) => k < 0 || k >= names.Count(table) ? "" : _ui.Language is null ? names.Name(table, k) : _ui.Word(CardContext.WordsOf(table), k),
            Money = money => CardPackWords.Money(_ui.Language, money) ?? money.ToString(),
            ModText = ModTextShown,
        };
    }
}
