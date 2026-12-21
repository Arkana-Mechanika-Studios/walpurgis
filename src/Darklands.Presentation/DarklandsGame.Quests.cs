using Darklands.Cards;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;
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
        new QuestRecovery(_ui, World, recorder, _personalNames ??= new TablePersonalNames(Content.Formats.Characters.PersonalNamesDecoder.Decode(_ui.Assets.Files.Read("DARKLAND.EXE")))).FillGaps(state);
        var journal = QuestJournals.Find(state);
        journal?.Follow(state);
        var sources = new QuestsSources
        {
            Journal = journal,
            Now = ModStates.HourNumber(state.Date),
            ModQuests = ModQuestsShown(state),
            Words = _ui.Words,
            PlaceName = i => i >= 0 && i < state.Locations.Count ? _ui.PlaceName(state.Locations[i]) : "",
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
                var title = ModWords(ModTextKeys.QuestTitle(mod.Source.Id, declared.Id), declared.Title);
                var entries = declared.Entries.ToDictionary(e => e.Name, e => ModWords(ModTextKeys.QuestEntry(mod.Source.Id, declared.Id, e.Name), e.Text), StringComparer.Ordinal);
                shown.Add(new ModQuestShown(mod.Source.Name, declared.Id, title, progress, entries));
            }
        }
        return shown;
    }

    private string ModWords(string key, string own) =>
        _ui.Language is { } pack && _ui.ModTexts.Get(pack, key) is { } words ? TextCodes.FromTags(words) : own;
}
