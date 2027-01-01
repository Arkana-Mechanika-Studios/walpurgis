using System.Globalization;
using Darklands.Content.Formats.Exe;
using Darklands.Core;

namespace Darklands.Content.Formats.Text.Strings;

/// <summary>
/// A rule's <see cref="GameMessage"/> or a card's <see cref="GameText"/> in the original's words, read from the player's
/// DARKLAND.EXE: the original-language source of the game's texts, beside <see cref="OriginalTextExtractor"/> (an <c>exe:DS:offset</c>
/// or <c>exe:290E:offset</c> id is the string there; a built sentence is put together from the EXE's pieces as the original does).
/// The rewrite's own notices (<c>id:rw.*</c>) are its own English. Only the presentation asks it (the game carries ids: the L-0
/// architecture test); the localiser takes its place in front of the screens with the language setting.
/// </summary>
public sealed class OriginalMessageText(DarklandsExecutable exe)
{
    private readonly OriginalWords _words = new(exe);

    // orig: raise-skill-by R029+0x02EA and ability-change-notice R021+0x0080: the skill's name (the far table 290E:2137, OriginalWords.SkillNames), " changed from " (DS:26BE), the old
    //   value, " to " (DS:26CD), the new value, in text-bank-buffer (DS:9085)
    private const int ChangedFrom = 0x26BE;
    private const int To = 0x26CD;

    // orig: chance-line R029+0x5B62: "Chance of success is " (DS:27CD), the low value, " to " (DS:27E5), the high value; a value is "N%" at
    //   Basic, else grade-words[v / 20]
    private const int ChanceOfSuccessIs = 0x27CD;
    private const int ChanceTo = 0x27E5;

    // orig: the Shift hint R043+0x27E6: "The chance of success is " (DS:5284), then "N%" (Basic) or a grade word, "hopeless" (DS:52A0) for 0
    private const int TheChanceOfSuccessIs = 0x5284;
    private const int Hopeless = 0x52A0;

    private const int MaxLength = 200;

    // the end of every notice about a map a saved game cannot go on in, and what a translator should know of those notices
    private static string InTheHarbour(GameText t) => $"Your party is in {t.Word("city")}, where it took ship, with everything it carries.";

    private const string BuildingNote = "a plain word for a building, a square or a lord of a city on a mod's map whose author gave it no name; it stands in the "
        + "middle of the cards' sentences, as the names of the game's cities do ('you reach the market'), so it is without an article, and small";

    private const string InTheHarbourNote = "a game saved on a mod's map that cannot go on there: $city is the city at home the party is in now, "
        + "$land the map, $mod the mod's name and version, $file the name of a file beside the saved game";

    // The rewrite's own notices (no original text: the screens a test host does not have, the dispatcher's and mod cards' notices).
    private static readonly Dictionary<string, Func<GameText, string>> Own = new(StringComparer.Ordinal)
    {
        [GameTextIds.TradingUnavailable] = t => $"{t.Word("name")}: trading is not available here.",
        [GameTextIds.CampUnavailable] = _ => "Camping is not available here.",
        [GameTextIds.AlchemyUnavailable] = _ => "Alchemy is not available here.",
        [GameTextIds.ItemStoreUnavailable] = _ => "The item store is not available here.",
        [GameTextIds.CharacterSheetUnavailable] = _ => "The character sheet is not available here.",
        [GameTextIds.PartyInfoUnavailable] = _ => "Party information is not available here.",
        [GameTextIds.LootUnavailable] = _ => "Loot is not available here.",
        [GameTextIds.BattleUnavailable] = _ => "Battles are not available here: you win.",
        [GameTextIds.CardNotInTable] = t => $"Card {t.Word("number")} is not in the card table.",
        [GameTextIds.CardHasNoScript] = t => $"{t.Word("name")} has no script.",
        [GameTextIds.ModCardGoesRound] = t => $"{t.Word("name")} goes round in circles: back to the card before.",
        [GameTextIds.ModDungeonShut] = _ => "The way in is blocked. You turn back.",
        ["id:rw.notice.and-more"] = t => $"... and {t.Word("count")} more",
        // the load's refusals and the missing mods' notice (DarklandsGame), one box a line
        ["id:rw.save.damaged.1"] = _ => "This saved game is damaged and cannot be loaded.",
        // the item store's refused Put (Storing.NoRoomMessage, the data-safety fix FixCacheStoreLimit): own text
        ["id:rw.store.no-room"] = _ => Darklands.Core.Rules.Storing.NoRoomMessage,
        ["id:rw.save.impossible.1"] = _ => "This saved game holds values no game can have",
        ["id:rw.save.impossible.2"] = _ => "and cannot be loaded.",
        ["id:rw.notice.press-a-key"] = _ => "Press a key.",
        ["id:rw.card.more"] = _ => "(more ...)",
        // the last line of a page of choices, when the mods' lines are more than one page holds (CardScreen, MenuPages)
        ["id:rw.card.more-choices"] = _ => "(more choices ...)",
        ["id:rw.card.more-choices.hint"] = _ => "The other choices.",
        // a shop a mod's city state has closed (CardContext.Barter); own text
        ["id:rw.city.shop-closed"] = t => $"{t.Word("name")}: closed.",
        // Not in the original: a passage to a mod's map that fails (the 1.3 mods' second map); the fare has been given back
        ["id:rw.docks.no-ship"] = t => $"No ship sails to {t.Word("place")}.",
        ["id:rw.save.mods-missing.one"] = _ => "This game was saved with the mod",
        ["id:rw.save.mods-missing.many"] = _ => "This game was saved with the mods",
        ["id:rw.save.mods-missing.more"] = t => $"and {t.Word("count")} more",
        ["id:rw.save.mods-missing.one-end.1"] = _ => "which is not loaded now. It goes on",
        ["id:rw.save.mods-missing.one-end.2"] = _ => "without it. Press a key.",
        ["id:rw.save.mods-missing.many-end.1"] = _ => "which are not loaded now. It goes on",
        ["id:rw.save.mods-missing.many-end.2"] = _ => "without them. Press a key.",
        ["id:rw.save.mods-places.one"] = _ => "This game was started without the",
        ["id:rw.save.mods-places.many"] = _ => "This game was started without the",
        ["id:rw.save.mods-places.one-end.1"] = _ => "places of this mod. It keeps",
        ["id:rw.save.mods-places.many-end.1"] = _ => "places of these mods. It keeps",
        ["id:rw.save.mods-places.end.2"] = _ => "its own places. Press a key.",
        ["id:rw.save.mods-changed.one"] = _ => "This game was saved with another",
        ["id:rw.save.mods-changed.many"] = _ => "This game was saved with other",
        ["id:rw.save.mods-changed.one-end.1"] = _ => "version of this mod. It goes on",
        ["id:rw.save.mods-changed.one-end.2"] = _ => "with it as it is. Press a key.",
        ["id:rw.save.mods-changed.many-end.1"] = _ => "versions of these mods. It goes on",
        ["id:rw.save.mods-changed.many-end.2"] = _ => "with them as they are. Press a key.",
        ["id:rw.save.rules-kept.1"] = _ => "This game keeps the rules it was",
        ["id:rw.save.rules-kept.2"] = t => $"started with: {t.Word("rules")}.",
        // a saved game whose rules record cannot be read (RulesRecord: damaged, or of a newer version): it plays Original
        ["id:rw.save.rules-unreadable.1"] = _ => "This game's rules cannot be read;",
        ["id:rw.save.rules-unreadable.2"] = t => $"it is played with: {t.Word("rules")}.",
        // a saved game whose rules record turns on switches this version does not have (a newer version's): it goes on without them
        ["id:rw.save.rules-unknown.1"] = _ => "This game was saved with rules",
        ["id:rw.save.rules-unknown.2"] = _ => "this version does not have. It goes",
        ["id:rw.save.rules-unknown.3"] = _ => "on without them. Press a key.",
        // the card at a mod's border with another land
        ["id:rw.border.text"] = t => $"You have come to a border. Beyond it lies {t.Word("land")}.",
        ["id:rw.border.cross"] = _ => "...cross the border.",
        ["id:rw.border.stay"] = _ => "...stay on this side.",
        ["id:rw.border.cross.hint"] = _ => "The party walks on into the other land.",
        ["id:rw.border.stay.hint"] = _ => "The party stays where it is.",
        // the question of a new game when a mod's map can be chosen (BeginningMenu): the question, the line of the game's own lands, and what
        //   Shift says over the lines
        ["id:rw.new-game.where"] = _ => "Where does the adventure begin?",
        ["id:rw.new-game.home"] = _ => "In the game's own lands",
        ["id:rw.new-game.home.hint"] = _ => "The world of the game itself.",
        ["id:rw.new-game.map.hint"] = _ => "Another land, from a mod.",
        // a map chosen there after the player has turned new games to the Original rules in the settings
        ["id:rw.new-game.original-rules.1"] = _ => "With the Original rules there is no",
        ["id:rw.new-game.original-rules.2"] = _ => "other land. The adventure begins",
        ["id:rw.new-game.original-rules.3"] = _ => "in the game's own lands.",
        // a game saved on a mod's own map that cannot go on there: one text in one box, broken into lines by the program
        ["id:rw.save.map.no-file"] = t => $"This game was saved in another land, but the file {t.Word("file")} that belongs to it is not there. {InTheHarbour(t)}",
        ["id:rw.save.map.file-not-read"] = t => $"This game was saved in another land, but the file {t.Word("file")} that belongs to it cannot be read. {InTheHarbour(t)}",
        ["id:rw.save.map.file-newer"] = t =>
            $"This game was saved in another land, but the file {t.Word("file")} that belongs to it was written by a newer version of Walpurgis. {InTheHarbour(t)}",
        ["id:rw.save.map.file-of-another"] = t =>
            $"This game was saved in another land, but the file {t.Word("file")} beside it belongs to another saved game. {InTheHarbour(t)}",
        ["id:rw.save.map.mod-off"] = t => $"Your party was in {t.Word("land")}, a land of the mod {t.Word("mod")}. The mod is not switched on. {InTheHarbour(t)} "
            + $"To go on in {t.Word("land")}, switch the mod on and load this saved game again.",
        ["id:rw.save.map.gone"] = t => $"Your party was in {t.Word("land")}, but the mod {t.Word("mod")} no longer has this land. {InTheHarbour(t)}",
        ["id:rw.save.map.not-usable"] = t => $"Your party was in {t.Word("land")}, but this land cannot be used; the program's log says why. {InTheHarbour(t)}",
        ["id:rw.save.map.rules"] = t => $"Your party was in {t.Word("land")}. This game's rules cannot be read, and with the Original rules there is no other land. {InTheHarbour(t)}",
        ["id:rw.save.map.moved"] = t => $"The place in {t.Word("land")} where your party was is no longer there. Your party is in {t.Word("city")}.",
        // a game played with mods that the 1992 game has saved over since: what the mods remembered is not in that game's file
        ["id:rw.save.saved-over"] = t => "This game has since been saved again by a program that knows no mods, such as the original game. The party and its things are as it "
            + $"saved them. What the mods remembered, their quests, stories and lands, is lost to this game: {t.Word("mods")}.",
        // the load screen's comfort list (the Interface switch on Comfort): the real date and time a game was saved, short in the list
        //   (day, month: its number and its English short name, time) and whole under the buttons
        ["id:rw.save.list.saved-short"] = t => $"{t.Word("day")} {t.Word("monthName")} {t.Word("time")}",
        ["id:rw.save.list.saved-at"] = t => $"{t.Word("date")} {t.Word("time")}",
        ["id:rw.save.list.saved"] = _ => "Saved on",
        // the monastery's tutors in Fixed (FixTeacherFeeTold; Monastery_CityM00): the page's heading, and one tutor's line ($skill, $fee: the
        //   skill's name and the fee in the money words of $Money1)
        [GameTextIds.TutorFees] = _ => "Each tutor asks his own fee:",
        [GameTextIds.TutorFee] = t => $"{t.Word("skill")}, {t.Word("fee")} a day",
        // the money words a card's $Money fills an amount with, in a translation (Darklands.Presentation.MoneyWords; the game without a
        //   pack writes Money.ToString, these same words): a coin with its count ($count, a number for the plural; $amount, written with
        //   separators), and the joins of two and three parts
        // the quest screen (1.3, docs/QUESTS.md; Darklands.Presentation.Views.QuestsView, QuestsTexts): its title, groups, lines and notes.
        //   A quest's own words are the cards' (or a mod's), never these: these only name the groups, the entries and when a telling was heard.
        ["id:rw.quests.title"] = _ => "Quests",
        ["id:rw.quests.menu"] = _ => "Quests",
        ["id:rw.quests.close"] = _ => "Close",
        ["id:rw.quests.keys"] = _ => "Up/Down: quest. PgUp/PgDn: page.",
        ["id:rw.quests.empty"] = _ => "The party has heard of no task yet.",
        ["id:rw.quests.group.tasks"] = _ => "Tasks",
        ["id:rw.quests.group.rumours"] = _ => "Rumours",
        ["id:rw.quests.group.waiting"] = _ => "Rewards waiting",
        ["id:rw.quests.group.done"] = _ => "Done",
        ["id:rw.quests.date"] = t => $"{t.Word("day")} {t.Word("month")} {t.Word("year")}",
        ["id:rw.quests.heard-in"] = t => $"Heard in {t.Word("place")}",
        ["id:rw.quests.heard-on-the-road"] = _ => "Heard on the road",
        ["id:rw.quests.recovered"] = _ => "Recovered from the saved game",
        ["id:rw.quests.entry.robber-knight"] = t => $"Robber knight {t.Word("name")} ({t.Word("place")})",
        ["id:rw.quests.entry.robber-knight-unnamed"] = t => $"A robber knight ({t.Word("place")})",
        ["id:rw.quests.entry.errand"] = t => $"Errand: {t.Word("item")}",
        // an errand whose item no telling named yet: "Errand", not "An errand" (font 0's space is narrow, and "An errand" read as one word)
        ["id:rw.quests.entry.errand-unnamed"] = t => $"Errand ({t.Word("place")})",
        ["id:rw.quests.entry.dragon"] = _ => "A dragon",
        ["id:rw.quests.entry.mine"] = _ => "Trouble at a mine",
        ["id:rw.quests.entry.sabbat"] = _ => "A witches' sabbat",
        ["id:rw.quests.entry.politics"] = t => $"Unrest in {t.Word("city")}",
        ["id:rw.quests.entry.politics-unnamed"] = _ => "Unrest in a city",
        ["id:rw.quests.entry.wild-hunt"] = _ => "The Wild Hunt",
        ["id:rw.quests.entry.mod"] = t => $"{t.Word("title")} ({t.Word("mod")})",
        // how an entry ended when the game, not the party, ended it (decision QUESTS-Q15): plain words, never a time limit
        ["id:rw.quests.lapsed"] = _ => "lapsed",
        ["id:rw.quests.lapsed.task"] = _ => "This task has lapsed.",
        ["id:rw.quests.lapsed.reward"] = _ => "This reward has lapsed.",
        ["id:rw.quests.lapsed.rumour"] = _ => "This rumour has lapsed.",
        // a recovered waiting reward whose offer cannot be rebuilt (decision QUESTS-Q14): the screen's own plain line
        ["id:rw.quests.reward-waits"] = t => $"The {t.Word("item")} was found; the reward waits in {t.Word("place")}.",
        // a mod's quest: its days left while active with a deadline, its last day, its status when over
        ["id:rw.quests.mod.days-left"] = t => t.Word("count") == "1" ? "1 day left." : $"{t.Word("count")} days left.",
        ["id:rw.quests.mod.last-day"] = _ => "Last day.",
        ["id:rw.quests.mod.done"] = _ => "Done.",
        ["id:rw.quests.mod.failed"] = _ => "Failed.",
        ["id:rw.quests.mod.expired"] = _ => "Expired.",
        // a mod's quest with details (docs/MODS.md "Quest details"): who gave it and where, where it leads, what it promises
        ["id:rw.quests.mod.given-by"] = t => $"Given by {t.Word("giver")}",
        ["id:rw.quests.mod.given-by-in"] = t => $"Given by {t.Word("giver")} in {t.Word("place")}",
        ["id:rw.quests.mod.given-by-on"] = t => $"Given by {t.Word("giver")} on {t.Word("road")}",
        ["id:rw.quests.mod.given-in"] = t => $"Given in {t.Word("place")}",
        ["id:rw.quests.mod.given-on"] = t => $"Given on {t.Word("road")}",
        ["id:rw.quests.mod.destination"] = t => $"To {t.Word("place")}",
        ["id:rw.quests.mod.reward"] = t => $"Reward: {t.Word("reward")}",
        ["id:rw.quests.mod.paid"] = t => $"Reward paid: {t.Word("reward")}",
        // the $-words of a mod's quests in card texts: before the quest has started, and the parts of a reward
        ["id:rw.quests.word.someone"] = _ => "someone",
        ["id:rw.quests.word.a-place"] = _ => "a place",
        // the card of a mod's new place that has none of its own (docs/MODS.md "New places")
        ["id:rw.places.arrived"] = t => $"You have come to {t.Word("place")}.",
        ["id:rw.places.quiet"] = _ => "All is quiet, and there is nothing for you to do here now.",
        ["id:rw.quests.word.a-reward"] = _ => "a reward",
        ["id:rw.quests.word.some-days"] = _ => "some",
        ["id:rw.quests.word.road-near"] = t => $"the road near {t.Word("place")}",
        ["id:rw.quests.word.item"] = t => ItemInASentence.One(t.Word("item")),
        ["id:rw.quests.word.items"] = t => $"{SmallNumber(t.Word("count"))} {ItemInASentence.Many(t.Word("item"))}",
        ["id:rw.quests.word.measure"] = t => $"a measure of {ItemInASentence.Small(t.Word("item"))}",
        ["id:rw.quests.word.measures"] = t => $"{SmallNumber(t.Word("count"))} measures of {ItemInASentence.Small(t.Word("item"))}",
        ["id:rw.quests.word.fame"] = _ => "fame",
        // a mod's own map and the game's own lands: a place of the one named in the other
        ["id:rw.lands.home"] = _ => "Germany",
        ["id:rw.lands.place"] = t => $"{t.Word("place")} ({t.Word("land")})",
        // the plain words for what the author of a map gave no name (Maps.CityNames): the game's texts put "the" before most of them,
        // and many say after it what the building is ("the ..., the town hall"), so these are other words than the texts' own
        ["id:rw.map.town"] = t => $"a town of {t.Word("land")}",
        ["id:rw.map.building.leader"] = _ => "council",
        ["id:rw.map.building.ruler"] = _ => "lord",
        ["id:rw.map.building.square"] = _ => "great square",
        ["id:rw.map.building.townHall"] = _ => "council house",
        ["id:rw.map.building.fortress"] = _ => "citadel",
        ["id:rw.map.building.cathedral"] = _ => "minster",
        ["id:rw.map.building.church"] = _ => "parish church",
        ["id:rw.map.building.market"] = _ => "market place",
        ["id:rw.map.building.mint"] = _ => "mint",
        ["id:rw.map.building.slum"] = _ => "poor quarter",
        ["id:rw.map.building.barracks"] = _ => "barracks",
        ["id:rw.map.building.pawnshop"] = _ => "pawnbroker's",
        ["id:rw.map.building.monastery"] = _ => "monastery",
        ["id:rw.map.building.inn"] = _ => "hostelry",
        ["id:rw.map.building.university"] = _ => "schools",
        // the next witches' sabbat, for a land that has none: "The next is on a night to come, far beyond the sea."
        ["id:rw.story.no-sabbat.time"] = _ => "a night to come",
        ["id:rw.story.no-sabbat.place"] = _ => "far beyond the sea",
        ["id:rw.quests.word.standing"] = t => $"a better name in {t.Word("place")}",
        ["id:rw.quests.word.list"] = t => $"{t.Word("a")}, {t.Word("b")}",
        ["id:rw.quests.word.and"] = t => $"{t.Word("a")} and {t.Word("b")}",
        // a quest's spot on the travel map: "a spot in the forest, two days north of Ulm"
        ["id:rw.quests.word.spot"] = t => $"a spot {t.Word("ground")}, {t.Word("walk")}",
        ["id:rw.quests.word.spot-elsewhere"] = t => $"a spot in {t.Word("land")}",
        ["id:rw.quests.word.spot-open"] = _ => "in the open country",
        ["id:rw.quests.word.spot-woods"] = _ => "in the forest",
        ["id:rw.quests.word.spot-marsh"] = _ => "in the marshes",
        ["id:rw.quests.word.spot-heath"] = _ => "on the heath",
        ["id:rw.quests.word.spot-hills"] = _ => "in the hills",
        ["id:rw.quests.word.spot-mountains"] = _ => "in the mountains",
        ["id:rw.quests.word.spot-road"] = _ => "on the road",
        ["id:rw.quests.word.spot-short"] = t => $"a short walk {t.Word("way")} of {t.Word("place")}",
        ["id:rw.quests.word.spot-half-day"] = t => $"half a day {t.Word("way")} of {t.Word("place")}",
        ["id:rw.quests.word.spot-day"] = t => $"a day {t.Word("way")} of {t.Word("place")}",
        ["id:rw.quests.word.spot-days"] = t => $"{SmallNumber(t.Word("count"))} days {t.Word("way")} of {t.Word("place")}",
        ["id:rw.quests.word.way-east"] = _ => "east",
        ["id:rw.quests.word.way-south-east"] = _ => "south-east",
        ["id:rw.quests.word.way-south"] = _ => "south",
        ["id:rw.quests.word.way-south-west"] = _ => "south-west",
        ["id:rw.quests.word.way-west"] = _ => "west",
        ["id:rw.quests.word.way-north-west"] = _ => "north-west",
        ["id:rw.quests.word.way-north"] = _ => "north",
        ["id:rw.quests.word.way-north-east"] = _ => "north-east",
        // the settings screen (1.2; Darklands.Presentation.Views.SettingsView, SettingsTexts): its title, rows, values and notes
        ["id:rw.settings.title"] = _ => "Settings",
        ["id:rw.settings.close"] = _ => "Close",
        ["id:rw.settings.menu"] = _ => "Settings",
        ["id:rw.settings.applies.at-once"] = _ => "Changes at once.",
        ["id:rw.settings.applies.new-games"] = _ => "For new games. The game being played keeps its rules: see Rules for this game.",
        ["id:rw.settings.applies.this-game"] = _ => "Changes this game, after you confirm. A copy is kept first.",
        ["id:rw.settings.applies.next-start"] = _ => "At the next start of the program.",
        ["id:rw.settings.fixed-by"] = t => $"Set by {t.Word("by")} at the start: it cannot change here.",
        ["id:rw.settings.keys"] = _ => "Up/Down: row. Left/Right: change. Esc: close.",
        ["id:rw.settings.row.filter"] = _ => "Picture",
        ["id:rw.settings.row.window"] = _ => "Window size",
        ["id:rw.settings.row.fullscreen"] = _ => "Full screen",
        ["id:rw.settings.row.curvature"] = _ => "CRT curvature",
        ["id:rw.settings.row.interface"] = _ => "Interface",
        ["id:rw.settings.row.rules"] = _ => "Rules for new games",
        ["id:rw.settings.row.rules-game"] = _ => "Rules for this game",
        ["id:rw.settings.yes"] = _ => "Yes",
        ["id:rw.settings.no"] = _ => "No",
        // the row "Rules for this game": the question before the game's rules change (what stays), why it cannot change now, and the result
        ["id:rw.settings.rules-game.no-game"] = _ => "No game is being played.",
        ["id:rw.settings.rules-game.question"] = t => $"Switch this game to the {t.Word("rules")} rules?",
        ["id:rw.settings.rules-game.keeps-effects"] = _ => "Potion and saint effects already running keep working as they did.",
        ["id:rw.settings.rules-game.keeps-state"] = _ => "What the old rules already did to this game stays as it is: stats, items, quests.",
        ["id:rw.settings.rules-game.standings"] = _ => "The standings with the Fugger, the Medici and the Hanse start again at 0 (the original game never kept them).",
        ["id:rw.settings.rules-game.going-back"] = _ => "Effects the Fixed rules started, such as protections lasting a day, may stop working at once.",
        ["id:rw.settings.rules-game.copy"] = _ => "A copy of this game is kept first, in the folder rules-copies of your saved games. The game is then saved again as a new file.",
        ["id:rw.settings.rules-game.changed"] = t => $"This game now plays with the {t.Word("rules")} rules. Saved as {t.Word("file")}.",
        ["id:rw.settings.rules-game.not-changed"] = t => $"The rules were not changed: {t.Word("reason")}",
        ["id:rw.settings.rules-game.not-saved"] = t => $"This game now plays with the {t.Word("rules")} rules, but it could not be saved: {t.Word("reason")} Save it yourself.",
        ["id:rw.settings.rules-game.refused.battle"] = _ => "Not in a battle: finish the fight first.",
        ["id:rw.settings.rules-game.refused.saving"] = _ => "Not on this screen: the game cannot be saved here.",
        ["id:rw.settings.rules-game.refused.map"] = _ => "Not in another land: sail home first.",
        // a saved game whose rules differ from the ones chosen for new games: where to switch it (the settings screen's row)
        // the comments of the two saves a change of the game's rules writes (23 letters at most): the copy kept first, the game after
        ["id:rw.save.rules-copy-comment"] = _ => "Before rules changed",
        ["id:rw.save.rules-comment"] = _ => "Rules changed",
        ["id:rw.save.rules-switch.1"] = t => $"This game plays with the {t.Word("rules")} rules.",
        ["id:rw.save.rules-switch.2"] = t => $"To switch it to {t.Word("chosen")}, press Alt+T,",
        ["id:rw.save.rules-switch.3"] = _ => "then Rules for this game.",
        ["id:rw.settings.row.language"] = _ => "Language",
        ["id:rw.settings.row.fonts"] = _ => "Fonts",
        ["id:rw.settings.row.sound-card"] = _ => "Sound card",
        ["id:rw.settings.row.roms"] = _ => "Roland ROMs",
        ["id:rw.settings.row.audio-pack"] = _ => "Sound pack",
        ["id:rw.settings.row.soundfont"] = _ => "SoundFont",
        ["id:rw.settings.row.clean-drawing"] = _ => "Clean drawing",
        // the row "Sound volumes" and its page (decision AUDIO-2): the music's and the sound effects' volumes, in percent
        ["id:rw.settings.row.volumes"] = _ => "Sound volumes",
        ["id:rw.settings.volumes.value"] = t => $"{t.Word("music")}% / {t.Word("effects")}%",
        ["id:rw.settings.volumes.note"] = _ => "Enter: the volumes of the music and of the sound effects.",
        ["id:rw.settings.volumes.music"] = _ => "Music",
        ["id:rw.settings.volumes.music-note"] = _ => "The game's pieces. Heard as the screen closes.",
        ["id:rw.settings.volumes.effects"] = _ => "Sound effects",
        ["id:rw.settings.volumes.effects-note"] = _ => "The battles' sounds, the opening's clips, the ending's speech. Heard as the screen closes.",
        ["id:rw.settings.volumes.level"] = t => $"{t.Word("percent")}%",
        ["id:rw.settings.volumes.no-sound"] = _ => "The game runs with no sound (No sound, or --no-audio). The volumes are kept for later.",
        ["id:rw.settings.volumes.keys"] = _ => "Up/Down: row. Left/Right: volume. Esc: back.",
        ["id:rw.settings.back"] = _ => "Back",
        ["id:rw.settings.on"] = _ => "On",
        ["id:rw.settings.off"] = _ => "Off",
        ["id:rw.settings.none"] = _ => "None",
        ["id:rw.settings.default"] = _ => "Default",
        ["id:rw.settings.interface.classic"] = _ => "Classic",
        ["id:rw.settings.interface.comfort"] = _ => "Comfort",
        ["id:rw.settings.rules.original"] = _ => "Original",
        ["id:rw.settings.rules.fixed"] = _ => "Fixed",
        ["id:rw.settings.rules.restored"] = _ => "Restored",
        ["id:rw.settings.rules.custom-row"] = t => $"Custom ({t.Word("rules")})",
        ["id:rw.settings.rules-game.custom-note"] = t => $"{t.Word("count")} {(t.Word("count") == "1" ? "switch" : "switches")} set by hand (developer mode).",
        ["id:rw.settings.rules.custom"] = t => $"Custom ({t.Word("rules")}, {t.Word("count")} {(t.Word("count") == "1" ? "switch" : "switches")} set by hand)",
        ["id:rw.settings.fonts.original"] = _ => "Original",
        ["id:rw.settings.sound.as-set-up"] = _ => "As in the game's setup",
        ["id:rw.settings.sound.none"] = _ => "No sound",
        ["id:rw.settings.filter.sharp"] = _ => "Sharp",
        ["id:rw.settings.filter.even"] = _ => "Even",
        ["id:rw.settings.filter.soft"] = _ => "Soft",
        ["id:rw.settings.filter.softcrt"] = _ => "Soft CRT",
        ["id:rw.settings.filter.hq"] = _ => "HQ",
        ["id:rw.settings.filter.crt"] = _ => "CRT",
        ["id:rw.settings.filter.crtplus"] = _ => "CRT+",
        [GameTextIds.MoneyFlorins] = t => One(t) ? "1 florin" : $"{t.Word("amount")} florins",
        [GameTextIds.MoneyGroschen] = t => $"{t.Word("amount")} groschen",
        [GameTextIds.MoneyPfennigs] = t => One(t) ? "1 pfennig" : $"{t.Word("amount")} pfennigs",
        [GameTextIds.MoneyTwo] = t => $"{t.Word("a")} and {t.Word("b")}",
        [GameTextIds.MoneyThree] = t => $"{t.Word("a")}, {t.Word("b")} and {t.Word("c")}",
    };

    // a money text's count is one (its singular); a text asked without a count (the template: its plural form) is not
    private static bool One(GameText t) =>
        t.Args.TryGetValue("count", out var count) && Convert.ToString(count, System.Globalization.CultureInfo.InvariantCulture) == "1";

    // the translator's template of a coin's money text: its plural chosen by $count, so a pack's own plural forms use the variables the
    //   template has (the check holds a translation to the template's variables); the same words as Own's
    private static readonly Dictionary<string, string> OwnTemplates = new(StringComparer.Ordinal)
    {
        [GameTextIds.MoneyFlorins] = Plural("{ $amount } florin", "{ $amount } florins"),
        [GameTextIds.MoneyGroschen] = Plural(null, "{ $amount } groschen"),
        [GameTextIds.MoneyPfennigs] = Plural("{ $amount } pfennig", "{ $amount } pfennigs"),
        ["id:rw.quests.mod.days-left"] = Plural("{ $count } day left.", "{ $count } days left."),
    };

    private static string Plural(string? one, string other) =>
        "\n    { $count ->\n" + (one is null ? "" : "        [one] " + one + "\n") + "       *[other] " + other + "\n    }";

    // a small number in letters, as English writes it in a sentence; anything else (the template's own { $count } too) stays as it is
    private static string SmallNumber(string number) => number switch
    {
        "2" => "two", "3" => "three", "4" => "four", "5" => "five", "6" => "six", "7" => "seven", "8" => "eight", "9" => "nine", "10" => "ten",
        _ => number,
    };

    /// <summary>The Fluent source the translator's template writes for one of the rewrite's own notices when its words choose a form by
    /// a variable (the money texts' plurals by <c>$count</c>); null when the template writes <see cref="OwnWords"/> as it is.</summary>
    public static string? OwnTemplate(string id) => OwnTemplates.GetValueOrDefault(id);

    // what a translator needs to know of a text's placeholders, for the texts whose names alone do not say it (the template's comment)
    private static readonly Dictionary<string, string> OwnNotes = new(StringComparer.Ordinal)
    {
        ["id:rw.settings.volumes.value"] = "the row Sound volumes' value: $music and $effects are the two volumes, whole numbers from 0 to 100 written without the % sign (keep a % or your language's own after them)",
        ["id:rw.settings.volumes.level"] = "a volume after its bar: $percent is a whole number from 0 to 100 written without the % sign (keep a % or your language's own after it)",
        ["id:rw.quests.date"] = "the date a telling was heard: $day the day of the month, $month the month's name, $year the year (reorder them as your language writes a date)",
        ["id:rw.quests.mod.days-left"] = "a mod quest's days before its deadline: $count is a whole number, 1 and more",
        ["id:rw.quests.mod.given-by-on"] = "a mod's quest given on the road: $road is the text id:rw.quests.word.road-near (the road near Ulm)",
        ["id:rw.quests.mod.given-on"] = "a mod's quest given on the road: $road is the text id:rw.quests.word.road-near (the road near Ulm)",
        ["id:rw.quests.word.someone"] = "a mod's quest before it starts: stands in a card's text for the name of who gives it",
        ["id:rw.quests.word.a-place"] = "a mod's quest before it starts: stands in a card's text for the name of a place",
        ["id:rw.quests.word.a-reward"] = "a mod's quest before it starts: stands in a card's text for what is promised",
        ["id:rw.border.text"] = "the card a travelling party sees as it steps onto a border between two lands of a mod; $land is the name of the land beyond, e.g. rw.lands.home",
        ["id:rw.border.cross"] = "an answer on the card at a border (rw.border.text)",
        ["id:rw.border.stay"] = "an answer on the card at a border (rw.border.text)",
        ["id:rw.border.cross.hint"] = "what Shift shows over the answer rw.border.cross",
        ["id:rw.border.stay.hint"] = "what Shift shows over the answer rw.border.stay",
        ["id:rw.new-game.where"] = "asked once after a new party is made, when a mod has a map of its own; each place is a line below it",
        ["id:rw.new-game.home"] = "an answer to Where does the adventure begin?: the map the game has always had",
        ["id:rw.places.arrived"] = "the party enters a place a mod added to the travel map: $place is its name (a village, a cave, a castle)",
        ["id:rw.quests.word.some-days"] = "stands before the word days in a card's text when there is no number to give (some days)",
        ["id:rw.quests.word.item"] = "a part of a promised reward, one thing in the middle of a sentence: $item is its name as the item lists write it (the English puts a or an before it and begins it small)",
        ["id:rw.quests.word.items"] = "a part of a promised reward, several of a thing in the middle of a sentence: $item is its name as the item lists write it, $count how many (2 and more; the English writes it in letters and the name in the plural)",
        ["id:rw.quests.word.measure"] = "a part of a promised reward, one of an alchemist's component or potion: $item is its name as the item lists write it",
        ["id:rw.quests.word.measures"] = "a part of a promised reward, several of an alchemist's component or potion: $item is its name, $count how many (2 and more)",
        ["id:rw.quests.word.standing"] = "a part of a promised reward: the people of $place think better of the party",
        ["id:rw.docks.no-ship"] = "at the docks, when the party asks for a passage to a mod's map that cannot be reached; it has paid nothing. $place is the harbour with its land's name in brackets",
        ["id:rw.save.map.no-file"] = InTheHarbourNote,
        ["id:rw.save.map.file-not-read"] = InTheHarbourNote,
        ["id:rw.save.map.file-newer"] = InTheHarbourNote,
        ["id:rw.save.map.file-of-another"] = InTheHarbourNote,
        ["id:rw.save.map.mod-off"] = InTheHarbourNote,
        ["id:rw.save.map.gone"] = InTheHarbourNote,
        ["id:rw.save.map.not-usable"] = InTheHarbourNote,
        ["id:rw.save.map.rules"] = InTheHarbourNote,
        ["id:rw.save.saved-over"] = "a game played with mods that a program without mods, the 1992 game, has saved over since; $mods the mods' names and versions, at most three",
        ["id:rw.save.map.moved"] = "a game saved on a mod's map whose author has since taken the place away: $land is the map, $city the city of it nearest to the place",
        ["id:rw.lands.home"] = "the lands of the game itself, as a person of another land calls them; it stands in brackets after a city's name: Lübeck (Germany)",
        ["id:rw.lands.place"] = "a place of another land than the one the party is in: $place is its name, $land the land's (a mod's map, or rw.lands.home)",
        ["id:rw.map.town"] = "said of a town on a mod's map whose author wrote no description; it stands where the gate's card describes a city, "
            + "'Before you lies the walled city of X, a town of Y. It is ruled by ...'; $land is the map's name",
        ["id:rw.map.building.leader"] = BuildingNote,
        ["id:rw.map.building.ruler"] = BuildingNote,
        ["id:rw.map.building.square"] = BuildingNote,
        ["id:rw.map.building.townHall"] = BuildingNote,
        ["id:rw.map.building.fortress"] = BuildingNote,
        ["id:rw.map.building.cathedral"] = BuildingNote,
        ["id:rw.map.building.church"] = BuildingNote,
        ["id:rw.map.building.market"] = BuildingNote,
        ["id:rw.map.building.mint"] = BuildingNote,
        ["id:rw.map.building.slum"] = BuildingNote,
        ["id:rw.map.building.barracks"] = BuildingNote,
        ["id:rw.map.building.pawnshop"] = BuildingNote,
        ["id:rw.map.building.monastery"] = BuildingNote,
        ["id:rw.map.building.inn"] = BuildingNote,
        ["id:rw.map.building.university"] = BuildingNote,
        ["id:rw.story.no-sabbat.time"] = "said for $SabbatTime (a month and a day) on a mod's map that has no witches' sabbat: 'the next is on ...'",
        ["id:rw.story.no-sabbat.place"] = "said for $SabbatLocation (north of a city) on a mod's map that has no witches' sabbat: 'we will have our revenge ...'",
        ["id:rw.quests.word.list"] = "the parts of a promised reward but the last, two at a time: $a may be a list of such parts already",
        ["id:rw.quests.word.and"] = "the last part of a promised reward joined to those before it: $a may be a list of such parts already, $b is the last",
        ["id:rw.quests.word.spot"] = "where a mod's quest leads, a spot on the travel map: $ground is one of the texts spot-open to spot-road (in the forest), $walk one of spot-short to spot-days (two days north of Ulm)",
        ["id:rw.quests.word.spot-elsewhere"] = "where a mod's quest leads, a spot on the travel map of a land the party is not in: $land is the land's name, a mod's map or the text id:rw.lands.home",
        ["id:rw.quests.word.spot-short"] = "$way is one of the texts way-east to way-north-east, $place a city's name",
        ["id:rw.quests.word.spot-half-day"] = "$way is one of the texts way-east to way-north-east, $place a city's name",
        ["id:rw.quests.word.spot-day"] = "$way is one of the texts way-east to way-north-east, $place a city's name",
        ["id:rw.quests.word.spot-days"] = "$count is a whole number, 2 and more, which the English writes in letters; $way is one of the texts way-east to way-north-east, $place a city's name",
        ["id:rw.quests.word.way-east"] = "the way a spot lies from a city, in the texts spot-short to spot-days (as the seven after it)",
        ["id:rw.quests.heard-in"] = "where a telling was heard, over its words: $place is a city's or a place's name (the date is shown after it, apart)",
        ["id:rw.quests.lapsed"] = "one short word after a quest's line in the list when the game let it lapse (keep it short: the line is narrow)",
    };

    /// <summary>A note for translators on a text's placeholders (null: none needed).</summary>
    public static string? OwnNote(string id) => OwnNotes.GetValueOrDefault(id);

    /// <summary>The words of one of the rewrite's own notices (null for any other id): they need no EXE.</summary>
    public static string? OwnWords(GameText text) => text is not null && Own.TryGetValue(text.Id, out var own) ? own(text) : null;

    /// <summary>The ids of the rewrite's own notices (for tests: every one has words).</summary>
    public static IReadOnlyCollection<string> OwnIds => Own.Keys;

    /// <summary>The message's text; an id it does not know comes back as the id itself (never an empty string).</summary>
    public string Text(GameMessage message) => Text(new GameText(message.Id, message.Args));

    /// <summary>The text's words; <see cref="GameText.None"/> is "", an id it does not know comes back as the id itself.</summary>
    public string Text(GameText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        switch (text.Id)
        {
            case "":
                return "";
            case GameMessageIds.SkillChanged:
                return _words.Text(OriginalWords.SkillNames, text.Number("skill")) + exe.String(ChangedFrom) + Number(text, "from") +
                    exe.String(To) + Number(text, "to");
            case GameTextIds.ChanceRange:
                return exe.String(ChanceOfSuccessIs) + Chance(text, "low") + exe.String(ChanceTo) + Chance(text, "high");
            case GameTextIds.HintChance:
                var chance = text.Number("chance");
                return exe.String(TheChanceOfSuccessIs) + (text.Number("basic") != 0
                    ? Percent(chance)
                    : chance != 0 ? _words.GradeWord(chance / 20) : exe.String(Hopeless));
        }
        if (Own.TryGetValue(text.Id, out var own))
        {
            return own(text);
        }
        if (Exe(text.Id) is not { } words)
        {
            return text.Id;
        }
        // a format string of the original with its arguments "0", "1", ... (the screens' sprintf sentences): printed as the original prints it
        return text.Args.Count == 0 ? words : OriginalFormat.Format(words, Positional(text));
    }

    private static object[] Positional(GameText text)
    {
        var args = new object[text.Args.Count];
        for (var k = 0; k < args.Length; k++)
        {
            args[k] = text.Args.TryGetValue(k.ToString(CultureInfo.InvariantCulture), out var v)
                ? v
                : throw new ArgumentException($"{text.Id}: argument {k} missing (a format's arguments are \"0\", \"1\", ...)", nameof(text));
        }
        return args;
    }

    // exe:DS:XXXX or exe:SSSS:XXXX (a far segment, 290E): the zero-terminated string there
    private string? Exe(string id) => _words.ExeOrNull(id);

    // a value of chance-line: "N%" at Basic, else the grade word (the argument is then the word's index)
    private string Chance(GameText text, string name) =>
        text.Number("basic") != 0 ? Percent(text.Number(name)) : _words.GradeWord(text.Number(name));

    private static string Percent(int value) => value.ToString(CultureInfo.InvariantCulture) + "%";

    private static string Number(GameText text, string name) => text.Number(name).ToString(CultureInfo.InvariantCulture);
}
