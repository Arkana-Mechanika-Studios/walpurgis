using Darklands.Cards;
using Darklands.Content;
using Darklands.Content.Formats.Characters;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;
using Darklands.Presentation.Views;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// A mod's quest started for show (docs/MODS.md "Quest details"): a game of the Workshop's own stands in a city, the quest starts as a
/// card would start it, with the game's own draws, and the quest screen's own model says what its page shows. So the example on the
/// Quests and state page is what a player could see, and the places counted are those the game would choose from.
/// </summary>
// Not in the original: the Workshop's Quests and state page.
internal sealed class QuestExample
{
    private readonly GameState _state;
    private readonly WorldData _world;
    private readonly IPersonalNames _names;

    private readonly string _mod;

    // the name of a map, or of a town or place on it, by its full name ("north-mod:northland:isle"); null: there is none
    private readonly Func<string, string?> _onMaps;

    private QuestExample(GameData data, int city, uint seed, string mod, Func<string, string?>? onMaps)
    {
        (_mod, _onMaps) = (mod, onMaps ?? (_ => null));
        _world = data.World;
        _names = new TablePersonalNames(PersonalNamesDecoder.Decode(data.Original.FileBytes("DARKLAND.EXE")));
        _state = NewGame.TranslationTest(_world, seed, 0, null, () => seed);
        _state.Date = new Core.Time.GameDate(12, 8, 4, 1412);
        City = city;
        _state.CurrentLocation = city;
        _state.MapPosition = _state.Locations[city].Position;
    }

    /// <summary>The city the example starts in, by number.</summary>
    public int City { get; }

    /// <summary>A game standing in <paramref name="city"/>, or null when the player's files cannot be read. Another seed draws other names and places.</summary>
    /// <param name="data">The game's records with the mod's changes and new places.</param>
    /// <param name="city">The city.</param>
    /// <param name="seed">The seed of the draws.</param>
    /// <param name="mod">The mod's id: a random destination may be one of its own places.</param>
    /// <param name="onMaps">The name of a map of the mod, or of a place on one, by its full name (RecordsProject.NameOnMaps); null: it has no
    /// maps.</param>
    public static QuestExample? In(GameData data, int city, uint seed, string mod = "", Func<string, string?>? onMaps = null)
    {
        try
        {
            return new QuestExample(data, city, seed, mod, onMaps);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>A seed of its own for each Try, so that it draws another spot each time.</summary>
    public static uint NewSeed() => (uint)Random.Shared.Next(1, int.MaxValue);

    /// <summary>A place's name as the player's files have it.</summary>
    public string PlaceName(int place) => place >= 0 && place < _state.Locations.Count ? _state.Locations[place].Name : "";

    /// <summary>How many places the game would choose the quest's random destination from, started in this city.</summary>
    public int Places(QuestDestination destination) => QuestDetails.Candidates(_state, destination, _mod).Count;

    /// <summary>How many squares the game would draw a random spot from, started in this city, and whether they are at the distance asked for.</summary>
    public (int Count, bool AtTheDistance) Spots(string distance)
    {
        var spots = QuestDetails.Spots(_state, distance);
        var here = _state.Locations[City];
        var (from, to) = QuestDestination.Bands[distance];
        return (spots.Count, spots.Count > 0 && Core.Rules.LocationRules.Distance(here.X, here.Y, spots[0].Column, spots[0].Row) is var first && first >= from && first <= to);
    }

    /// <summary>
    /// The spot a quest would lead to, started in this city (drawn for a random one), with its map's full name (null: the game's lands); or
    /// null: to none.
    /// </summary>
    public (string? Map, int Column, int Row)? SpotOf(QuestDestination destination) =>
        QuestDetails.Draw(_state, _state.Random.Below, new QuestDeclaration(_mod, "", "", []) { Destination = destination })?.Destination is ModQuestTarget.Square square
            ? (square.Map, square.Column, square.Row) : null;

    /// <summary>
    /// The quest's page on the quest screen, just started at its first journal entry (null: no entry to show).
    /// <paramref name="quests"/>: all the mod's quests, whose words a text may use.
    /// </summary>
    public QuestRow? Page(QuestDeclaration quest, IReadOnlyList<QuestDeclaration> quests, string modName)
    {
        if (quest.Entries.Count == 0)
        {
            return null;
        }
        var hour = ModStates.HourNumber(_state.Date);
        var progress = new ModQuest
        {
            Status = QuestStatus.Active,
            StartHour = hour,
            DeadlineHour = quest.DeadlineHours is { } hours ? hour + hours : null,
            Details = QuestDetails.Draw(_state, _state.Random.Below, quest),
        };
        progress.Reach(quest.Entries[0].Name);
        string Words(GameText text) => OriginalMessageText.OwnWords(text) ?? text.Id;
        var speech = new QuestSpeech
        {
            Words = Words,
            Place = PlaceName,
            Named = at => _onMaps($"{at.Map}:{at.Id}"),
            LandNamed = map => map is null ? null : _onMaps(map),
            Spot = (column, row) => Simulation.Overland.OnFoot.LookAt(_state, column, row),
            Item = code => _state.Item(code).Name,
            Substance = code => QuestWords.IsSubstance(_state.Item(code).Type),
            Name = (table, k) => k >= 0 && k < _names.Count(table) ? _names.Name(table, k) : "",
            Money = money => money.ToString(),
            ModText = _ => null,
        };
        string Filled(string text) => QuestWords.Fill(text, name => QuestWords.Find(quests, name) is var (named, ending)
            ? QuestWords.Value(named, ending, named.Id == quest.Id ? progress : null, hour, speech) : null);
        var shown = new ModQuestShown(modName, quest.Id, Filled(quest.Title), progress, quest.Entries.ToDictionary(e => e.Name, e => Filled(e.Text), StringComparer.Ordinal))
        {
            Details = ModQuestDetailsShown.Of(quest, progress, speech),
        };
        return QuestsModel.Rows(new QuestsSources
        {
            Now = hour,
            ModQuests = [shown],
            Words = Words,
            PlaceName = (_, place) => PlaceName(place),
            ItemName = speech.Item,
            MonthName = month => _world.Words.Text(OriginalWords.MonthNames, month),
            TellingWords = t => t.Text,
            ValueWords = v => v.Shown,
        }).SingleOrDefault();
    }
}
