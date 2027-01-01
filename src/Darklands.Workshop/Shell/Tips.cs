using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Shell;

/// <summary>
/// The Workshop's tooltips, all in one place so a translation can follow them later: what each button, menu entry, sidebar part,
/// tab and status item does, what it changes, and, when it is greyed, why. Every tip is one or two plain sentences, with the shortcut
/// where there is one; file names appear only with "Show file names" on (<see cref="FileNames"/>).
/// </summary>
/// <remarks>
/// The buttons made by <see cref="WorkshopTheme.Ghost"/>, <see cref="WorkshopTheme.Primary"/>, <see cref="WorkshopTheme.Outline"/>
/// and <see cref="ShellUi.Link"/> find their tip here by the words on them (<see cref="Give"/>); the controls whose tip changes with
/// the mod (the toolbar, the sidebar, the tabs) ask for it by name.
/// </remarks>
// Not in the original: the Workshop's own help.
internal static class Tips
{
    /// <summary>"Show file names" is on: a tip may name the files it writes (WSUI-4).</summary>
    public static bool FileNames { get; set; }

    private const string NoMod = "Open or make a mod first (on the start page, or in the … menu).";

    // ---- the toolbar ----

    /// <summary>Save: what it writes, or why there is nothing to write.</summary>
    public static string Save(bool mod, bool dirty) => !mod
        ? "Writes a mod's changes into its folder. " + NoMod
        : dirty
            ? "Writes your changes into the mod's files in its folder. Nothing in the game's own files changes. (Ctrl+S)"
            : "Nothing to save: the mod's files already hold every change. Saving again changes nothing. (Ctrl+S)";

    /// <summary>Undo: the change it takes back, or why there is none.</summary>
    public static string Undo(bool mod, string? last) => !mod
        ? "Takes back your last change to a mod. " + NoMod
        : last is not null
            ? $"Takes back your last change: {last}. (Ctrl+Z; Ctrl+Y makes it again.)"
            : "Nothing to undo yet: every change you make to this mod can be taken back here, one at a time. (Ctrl+Z)";

    /// <summary>Check.</summary>
    public static string Check(bool mod) => mod
        ? "Saves the mod, then runs the game's own check on it. What the game would refuse is listed in the Problems panel at the bottom."
        : "Runs the game's own check on a mod. " + NoMod;

    /// <summary>Try in the game: where it starts the game, or why it is greyed.</summary>
    public static string Try(bool mod, bool pageHasTry, string? whyNot = null) => !mod
        ? "Starts the game with a mod, where you choose. " + NoMod
        : pageHasTry
            ? "Saves the mod, then starts the game with it at the place this page tries: a shop, a battle, a church, the alchemy bench, a card from one of its pages (on the story map, the card you choose). Your own saved games are not touched."
            : whyNot ?? "This page has nothing to try in the game: choose a record under Changes to the game, one of the mod's new things, or a card of the mod.";

    /// <summary>Pack to share.</summary>
    public static string Pack(bool mod) => mod
        ? "Saves and checks the mod, then makes one zip file of it beside its folder, ready to give to other players. A mod with mistakes is not packed."
            + (FileNames ? " The zip is named <id>-<version>.zip." : "")
        : "Packs a mod into one file to share. " + NoMod;

    public const string More = "More: make or open another mod, redo, copy the texts for translators, show the file names, the game's cards, the guide, report a problem, or go back to the start page.";

    // ---- the "…" menu ----

    public const string MenuNewMod = "Makes a new, empty mod in its own folder: you give it a name, and its folder name is proposed from it.";
    public const string MenuOpenMod = "Opens a mod folder you made or copied. The mod open now is closed; changes not saved are asked about first.";

    public static string MenuRedo(string? next) => next is not null
        ? $"Makes again the change you last undid: {next}. (Ctrl+Y)"
        : "Nothing to redo: Redo makes again a change you took back with Undo. (Ctrl+Y)";

    public static string MenuAbout(bool mod) => mod
        ? "Shows the Overview with the mod's name, version, description, authors and licence, as players see them."
        : "Shows what a mod says about itself. " + NoMod;

    public static string MenuCopyKeys(bool mod) => mod
        ? "Copies every text of the mod's cards in English, ready for a translator to fill in. Nothing in the mod changes."
        : "Copies the texts of a mod's cards for translators. " + NoMod;

    public const string MenuFileNames = "Shows, under every label, the name each field has in the mod's files (for people who edit those files by hand). Click again to hide them.";
    public const string MenuDeveloper = "Developer mode: the game's cards also show their research details (numbers in hex, text file names, source places, statuses) and the research map; the card editor shows numbers in hex and pages as written. Click again for plain words only.";
    /// <summary>The words of the entry that opens the game's cards (menus and start page): the list, and the map developer mode adds.</summary>
    public static string GameCardsWords(bool developer) => developer ? GameCardsWithMap : GameCardsList;

    private const string GameCardsList = "The game's cards, a list to search", GameCardsWithMap = "The game's cards, a list and a map";

    /// <summary>What that entry opens, for its tip.</summary>
    public static string MenuGameCards(bool developer) =>
        "Opens a list of every card of the game, with a search: what each card is, where the game shows it and where it leads. "
        + (developer ? "The map of which card leads to which is under Graph. " : "")
        + "Read only: nothing in the game or the mod changes.";

    public const string MenuGuide = "Opens the Workshop guide (how to make a mod, step by step) in your web browser.";
    public const string MenuReport = "Gathers what is needed to report a problem into one zip file for you to attach to a report form. Nothing is sent by itself.";
    public const string MenuStart = "Goes back to the start page. Changes not saved are asked about first.";

    // ---- the sidebar and the Overview's list of parts ----

    /// <summary>A part of the sidebar (or the Overview's list of what the mod holds).</summary>
    public static string Part(ShellPart part)
    {
        var read = part.Group == ShellPart.GameGroup;
        var counted = part.Count.Length > 0 ? $" It holds {part.Count} now." : "";
        if (part.Key.StartsWith("new:", StringComparison.Ordinal))
        {
            return part.Key[4..] switch
            {
                "item" => "The items this mod adds to the game: each one behaves like one of the game's items, under its own name and numbers.",
                "saint" => "The saints this mod adds: each one prays like one of the game's saints or has help of its own, with its own name, feast day and numbers.",
                "enemy" => "The enemy types this mod adds: each one fights like one of the game's types, with its own name and numbers.",
                "formula" => "The potions this mod adds: each one is brewed like one of the game's potions, with its own name and formulae.",
                "place" => "The places this mod adds to the travel map: villages, castles, caves, towns made of your cards.",
                _ => $"The {part.Words.ToLowerInvariant()} this mod adds.",
            } + counted;
        }
        if (part.Key.StartsWith("kind:", StringComparison.Ordinal))
        {
            var what = part.Words.ToLowerInvariant();
            return read
                ? $"The game's {what}, with every number, read only. Open or make a mod to change them."
                : $"The game's {what}: pick one and change its numbers. The mod keeps only what you change; the game's own files stay as they are."
                    + (part.Count.Length > 0 ? $" In this mod: {part.Count}." : "");
        }
        return part.Key switch
        {
            ShellPart.OverviewKey => "What the mod holds, what is left to do before sharing it, and its name, version and description.",
            ShellPart.CardsKey => read
                ? "Every card of the game as a map of which leads to which. Read only."
                : "The mod's cards: the story pages it adds, each as a graph of its pages, with its texts, choices and where each leads, to change." + counted,
            ShellPart.StateKey => "The mod's quests and the values its cards remember, and how they stand in the games you saved while trying the mod."
                + (part.Count.Length > 0 ? $" Quests · values: {part.Count}." : ""),
            ShellPart.RoadKey => "The encounters the mod adds on the road and the lines it adds at city gates and other places, each with a Try." + counted,
            ShellPart.CitiesKey => "The states a city or village may be in while the mod's story runs, as a siege or a fair: what is different there, with a picture of each menu to change." + counted,
            ShellPart.MapsKey => "The maps this mod adds, each a land of its own with its towns and places, beside the game's: shown as the player will see them, with a Try." + counted,
            ShellPart.PicturesKey => "The mod's own pictures, shown as the game will draw them, and a way to import new ones." + counted,
            ShellPart.SoundsKey => "The mod's own music and sounds, with where its cards play them, and a way to import new ones." + counted,
            _ => read ? $"The game's {part.Words.ToLowerInvariant()}, read only." : $"Shows {part.Words.ToLowerInvariant()}." + counted,
        };
    }

    // ---- a record's page ----

    /// <summary>A tab of a record's page.</summary>
    public static string Tab(string key, string heading) => key switch
    {
        FieldLabels.MainTab => "The numbers you will change most, in groups. Point at a ? for what each one does.",
        FieldLabels.WeaponsTab => "The weapons, armour and shield this type fights with, picked by name.",
        "sheet" => "The type's sheet as the battle's information screen shows it, and which of its variants the mod changes.",
        "figures" => "The pictures the battle draws for this type, and whether the mod draws its own.",
        "cards" => "The battles of the mod's cards that fight this type, each with a button to play it.",
        "screen" => "The formula as the alchemy screen shows it, with the chance of an alchemist to brew it.",
        "prayer" => "The saint's feast day and the chance of a prayer, as the prayer screen shows them.",
        "saint" => "The saint's name, words and prayer-screen picture, and the game saint it is on.",
        "help" => "What a prayer to the saint gives when it is heard: as its base, or help of its own made of the game saints' blocks.",
        "reach" => "Its feast day and the Divine Favor, Virtue and chance a prayer needs; without a base, all five are its own.",
        "all" => "Every field of the record, with its name in the mod's files, its range and when a change counts.",
        _ => $"Shows {heading.ToLowerInvariant()}.",
    };

    public const string Search = "Type a name or a number to narrow the list. Empty: the whole list.";

    public static string Filter(string key) => key == "changed"
        ? "Lists only the records this mod changes."
        : "Lists every record of this kind.";

    public static string ChangeMany(bool mod) => mod
        ? "Changes one field of every record listed at once, by a percentage. You see each value before and after, and nothing changes until you press Apply."
        : "Changes many records at once. " + NoMod;

    /// <summary>"New item…" and its kin: the form that adds one.</summary>
    public static string New(string add) =>
        $"Shows the form that adds a {add.TrimEnd('…').ToLowerInvariant()} to the mod. Nothing is added until you press its Add button.";

    /// <summary>A record in the list.</summary>
    public static string Row(string title, int changed) => changed > 0
        ? $"Shows {title}. The mod changes {changed} of its field{(changed == 1 ? "" : "s")}."
        : $"Shows {title} and its fields.";

    /// <summary>A field's "undo" link.</summary>
    public static string FieldUndo(string game) =>
        $"Puts back the game's value, {game}, for this field only. (Ctrl+Z takes back your changes one at a time.)";

    // ---- a new item's page (kinds, fighting numbers, shops: STANDIN-1, KINDS-Q2, SHOPS-1) ----

    public const string NewItemKind = "What the item is: its kind, and for a weapon, ammunition, armour or a shield its category. The kind decides how the "
        + "game treats it (its slot, its skill, the shops that deal in it) and the game item a saved game holds in its place, so the game loads without the mod.";

    public const string NewItemStandIn = "This item was made the older way, as a copy of a game item (its stand-in). Saved games hold that item in its "
        + "place, so it is kept; choosing another kind here makes it an item of that kind, held as the kind's plain item.";

    public const string StartFrom = "Copies the fighting numbers of a game item of this kind into the boxes, to change from there. Nothing else of the item changes.";

    /// <summary>A fighting number's box: what it does, and its range.</summary>
    public static string WeaponNumber(string field, string range) => field switch
    {
        "hands" => "One hand: the member may carry a shield. Two hands: no shield. ",
        "blowTime" => "How long a blow takes: higher is slower. The game's from the dagger's 25 to the pike's 140. ",
        "damage" => "The damage of a blow before armour, strength and potions. ",
        "penetration" => "How well a blow pierces armour, against the armour's protection. The game's weapons 1 to 7. ",
        "leastSkill" => "Below this skill the weapon fights worse. The game's weapons 7 to 30. ",
        "leastStrength" => "Below this Strength the weapon is too heavy: the member fights and aims worse. The game's weapons 10 to 24. ",
        "fullStrength" => "Above this Strength blows hit harder; 99: never. The game's weapons 27 to 35, or 99. ",
        "reload" => "How long a missile weapon takes to reload before the next aim. The game's missile weapons 38 to 195. ",
        _ => "How well the armour protects, against a blow's penetration. The game's armour 0 to 5: padded 1, chainmail 4, plate 5. ",
    } + $"Range: {range}. Press Enter.";

    public const string Animation = "The battle picture the weapon is drawn with when it strikes: its kind's own, or one of the game's weapons of the same category.";

    public const string ShopsStock = "Whether shops sell it: not at all, always in stock at every visit, or by the game's own chance by city size and rarity. "
        + "Either way the answer is fixed for a whole game, as the game's own stock, and draws nothing from the game's dice.";

    /// <summary>A shop kind's box: where it stands, or why it is greyed.</summary>
    public static string ShopKind(string kind, string words, bool deals, string what) => deals
        ? $"Sold at {words}, when ticked."
        : $"A {kind} does not deal in {what}: the game's own shops of that kind never sell such an item, so this one may not either.";

    public const string ShopCities = "Only in these cities, by number (as 3, 12); empty: in every city. Shops outside cities (the village smithy and stable, a "
        + "castle, a monastery, a caravan) sell it when ticked, whatever this says. Press Enter.";

    /// <summary>A Try's list of cities (CityBox): listed by name.</summary>
    public const string TryCity = "The city the game starts in, for this Try. The cities are listed by name; type a letter to jump to it.";

    public const string StockChance = "The game's own chance that a shop stocks an item, by the city's size and the item's rarity (adjusted by its quality), "
        + "for a shop of quality 25. Raise the rarity to make it rarer.";

    // ---- a new saint's page (its help of its own: SAINTS-1, SAINTS-Q6, SAINTS-Q7) ----

    public const string SaintBase = "The game saint this one is on, its base. Praying as its base, a prayer to it does what a prayer to that saint does; "
        + "with help of its own, the base is only where it started from and the saint a saved game records. The number is the saint's in the game's list.";

    public const string SaintAsBase = "A prayer to this saint does what a prayer to its base does, under the base's own conditions. Its help of its own, "
        + "if it had one, is taken out (Ctrl+Z puts it back).";

    public const string SaintOwnHelp = "This saint has help of its own: a list of what the game's saints give, with your numbers. It starts as its base's "
        + "help written out, to change.";

    public const string SaintNoBase = "Without a base, the saint gives its own feast day, Divine Favor, Virtue and chance: all five are written in, starting "
        + "from its base's. It needs help of its own. Untick to give it a base again (the one chosen on The saint).";

    /// <summary>"Add help ▾": where it adds.</summary>
    public static string HelpAdd(HelpBranch branch) => branch switch
    {
        HelpBranch.Then => "Adds a block at the end of what the condition gives when it holds. Choose what kind in the list that opens.",
        HelpBranch.Else => "Adds a block at the end of what the condition gives otherwise. Choose what kind in the list that opens.",
        _ => "Adds a block at the end of the saint's help, with the numbers a game saint uses. Choose what kind in the list that opens.",
    };

    /// <summary>A kind of block in "Add help ▾".</summary>
    public static string HelpKind(string words) => $"Adds this block: {words.ToLowerInvariant()}, with typical numbers to change.";

    public const string HelpUp = "Moves the block up. The blocks are given, and draw the game's dice, in the order of the list.";
    public const string HelpDown = "Moves the block down. The blocks are given, and draw the game's dice, in the order of the list.";
    public const string HelpRemove = "Takes the block out of the help (a condition with all it holds). Ctrl+Z puts it back.";
    public const string HelpWrap = "Puts this block inside a new condition (if the member prayed for is a woman, to begin with), to give it only then, "
        + "and something else otherwise.";

    public const string HelpCondition = "What the condition asks, with the game's own tests. When it holds, the blocks under \"If\" are given; otherwise "
        + "those under \"Otherwise\". A prayer said for the whole party counts as not a woman, as in the game.";

    public const string HelpStartFromList = "A game saint whose help to start from. Its help is written out in blocks, the same as praying to it.";

    /// <summary>"Start from St. X's help".</summary>
    public static string HelpStartFrom(string saint) =>
        $"Replaces this saint's help with {saint}'s, written out in blocks, to change from there. Ctrl+Z puts the help back as it was.";

    public const string HelpChoiceTip = "Choose from the list. The help changes at once; Ctrl+Z takes it back.";

    /// <summary>A number box of a block: what it is, its range, how to set it.</summary>
    public static string HelpNumber((int Least, int Most)? limit, bool range) =>
        (range ? "The game draws a number from the first to the second. " : "")
        + (limit is { } l ? $"From {l.Least.ToString(System.Globalization.CultureInfo.InvariantCulture)} to {l.Most.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
            + (range ? ", the second above the first. " : ". ") : "")
        + "Press Enter; a value the game would not take is refused, with the reason.";

    public const string HelpCities = "The cities by number, as 3, 12 (the names show beside). Press Enter.";

    /// <summary>One of the five numbers on "Who can reach it".</summary>
    public static string SaintNumber(string label, string range, bool hasBase) =>
        $"{label}: {range}. " + (hasBase ? "Empty: the base's. " : "Without a base the saint gives it. ") + "Press Enter.";

    // ---- the problems panel and the status bar ----

    public const string ProblemsHead = "Shows or hides the problems the last Check found: mistakes the game would refuse, warnings and notes. (F8)";

    /// <summary>The "Check again" link beside "Check ran at 14:06 · changes since" (WSUI-13).</summary>
    public const string CheckAgain = "The mod has changed since the last Check, so its problems may be out of date. Saves the mod and runs Check again.";

    /// <summary>The words "Check ran at 14:06" (WSUI-13).</summary>
    public const string CheckRanAt = "When Check last ran on this mod. The problems listed are what it found then.";

    public static string Problem(string where, bool canGo) => canGo
        ? $"Goes to the place of this problem: {where}."
        : "This problem is about the whole mod, not one place.";

    public const string StatusMessage = "The last thing the Workshop did or found.";
    public const string StatusCounts = "What the last Check found. Click to show the problems. (F8)";
    public const string StatusProblems = "Shows or hides the Problems panel. (F8)";
    public const string PlayMedia = "Plays it in your computer's own player; the Workshop has no sound of its own.";
    public const string StatusGame = "The game folder the Workshop reads the game's own numbers, pictures and texts from. It is never changed.";

    // ---- the start page ----

    /// <summary>A start-page button that reads the player's own game: its tip, or why it is greyed (no game folder chosen yet).</summary>
    public static string NeedsGame(string tip, bool game) => game
        ? tip
        : "Choose the game folder first (the button at the top): the Workshop reads your own copy of the game.";

    public const string ModDoor = "Make a mod: new things for the game, or changes to its numbers. Your mods live in their own folders; the game's files are never changed.";
    public const string TranslateDoor = "Translate the game: a language pack holds every text of the game in your language, and the Workshop shows each one as the game draws it.";
    public const string StartNewMap = "Makes a new mod with a land of your own: you give the mod a name, then say how the land begins. You paint it, or take one ready made.";
    public const string StartOpenMod = "Opens a mod folder you made or copied, to go on with it.";
    public const string Example = "Opens your own copy of this example mod, to look at and change. The example itself never changes.";
    public const string NewPack = "Starts a translation of the game into a language you choose: the Workshop makes its folder and opens it.";
    public const string OpenPack = "Opens a language pack folder you made or copied, to go on translating it.";
    public const string PlaySample = "Starts the game in this sample's language, at a church with a ready party. Your own saved games are not touched.";
    public const string StartFromSample = "Makes a pack of your own that starts as a copy of this sample, to go on from it. The sample stays as it is.";
    public const string GameRecords = "Shows the game's items, cities, places, formulae, saints and enemy types with every number. Read only: open a mod to change them.";
    public const string TranslatorGuide = "Opens the translator's guide in your web browser: step by step, for translators who are not programmers.";
    public const string ChooseGame = "Choose the folder where your copy of the game is installed. The Workshop only reads it.";
    public const string Releases = "Opens the releases page in your web browser, to download a newer game.";
    public const string Website = "Opens the project's website in your web browser.";
    public const string GitHub = "Opens the project on GitHub in your web browser: the source, the releases and problem reports.";
    public const string Discord = "Opens the project's Discord in your web browser: questions and help.";

    /// <summary>A mod listed on the start page.</summary>
    public static string RecentMod(string name, string folder, bool enabled) => !enabled
        ? NeedsGame("", false)
        : $"Opens the mod {name}." + (FileNames ? $" Its folder: {folder}" : "");

    /// <summary>A language pack listed on the start page.</summary>
    public static string Pack(string name, bool last) => last
        ? $"Goes on translating {name}, the pack you had open last. (Enter)"
        : $"Opens the pack {name}, to go on translating it.";

    // ---- the buttons, found by their words ----

    private static readonly Dictionary<string, string> ByWords = new(StringComparer.Ordinal)
    {
        // the last Check's time on the Overview and the problems panel (WSUI-13)
        ["Check again"] = CheckAgain,
        // start page
        ["New mod…"] = MenuNewMod,
        ["Open a mod…"] = MenuOpenMod,
        ["New language pack…"] = "Starts a translation of the game into a language you choose: the Workshop makes its folder and opens it.",
        ["Open a pack…"] = "Opens a language pack folder you made or copied, to go on translating it.",
        [GameCardsList] = MenuGameCards(developer: false),
        [GameCardsWithMap] = MenuGameCards(developer: true),
        ["The game's records (read only)"] = "Shows the game's items, cities, places, formulae, saints and enemy types with every number. Read only: open a mod to change them.",
        ["Start from this sample"] = "Copies this sample pack into a new pack of your own, to go on from it. The sample stays as it is.",
        // the Overview, About, Change many, New mod
        ["Show them"] = "Opens the Problems panel at the bottom, with each mistake and where it is.",
        ["Go there"] = "Goes to the place this line is about.",
        ["Save these"] = "Writes the name, version, description, authors and licence into the mod's description file; its other lines stay as they are.",
        ["Apply"] = "Changes the field of every record in the table to its After value. One Ctrl+Z takes it all back.",
        ["Cancel"] = "Closes without changing anything.",
        ["Make the mod"] = "Makes the mod's folder with its description file, and opens it.",
        ["Browse…"] = "Chooses another folder for the new mod.",
        // a record's Try
        ["Fight a band"] = "Saves the mod, then starts the game in a battle on the road against a band of this type, the same band each time.",
        ["Visit a shop"] = "Saves the mod, then starts the game at one of this city's shops or at its gate: you choose which.",
        ["Visit the shop"] = "Saves the mod, then starts the game inside the shop chosen, in the city chosen.",
        ["Arrive in the city"] = "Saves the mod, then starts the game arriving at the gate of the city chosen.",
        ["New game at this place"] = "Saves the mod, then starts a new game standing at this place on the map.",
        ["Open the alchemy bench"] = "Saves the mod, then starts the game at the first member's alchemy bench, knowing the formula and carrying what it needs.",
        ["Pray at the church"] = "Saves the mod, then starts the game at a city's church with the first member praying to this saint.",
        ["Pray to it"] = "Saves the mod, then starts the game at a city's church with the first member knowing this saint and praying to it: you choose the city.",
        ["on its feast day"] = "Starts the Try on the saint's feast day, as the mod leaves it, where a prayer gives back half the Divine Favor in the Restored rules; unticked, on the day a Try starts on.",
        // a new saint's help (SAINTS-1)
        ["Prays as its base"] = SaintAsBase,
        ["Help of its own"] = SaintOwnHelp,
        ["Brew it"] = "Saves the mod, then starts the game at the alchemy bench to brew this formula.",
        ["Write the templates"] = "Writes the game's own pictures of this type into the mod's folder, one per animation, to draw over. A picture already there is never overwritten.",
        // the new things
        ["Add a new item"] = "Adds a new item of the kind chosen to the mod. You can rename it and change its numbers after.",
        ["Add a new enemy type"] = "Adds a new enemy type to the mod, copying the type chosen. You can rename it and change its numbers after.",
        ["Add a new saint"] = "Adds a new saint to the mod, on the saint chosen. You can rename it and change its feast day and numbers after.",
        ["Add a new potion"] = "Adds a new potion to the mod, on the potion chosen, with its formulae to start with. You can change them after.",
        ["Carry it there"] = "Saves the mod, then starts the game with the first member carrying this item, at the place chosen.",
        ["Load a saved game without the mod"] = "Starts the game without the mod at its load screen, on the games saved while trying it: what a player without the mod would see.",
        ["…with the mod"] = "Starts the game with the mod at its load screen, on the games saved while trying it.",
        ["Remove"] = "Takes this out of the mod. Ctrl+Z puts it back.",
        // the story parts
        ["Play the card"] = "Saves the mod, then starts the game on this card with the quest set as you chose.",
        ["Try it, by day"] = "Saves the mod, then starts the game on this encounter's card by day, as if it had just been met.",
        ["Try it, by night"] = "Saves the mod, then starts the game on this encounter's card by night, as if it had just been met.",
        ["Which sheet…"] = "Shows the sheet this record changes and which variants of the type it reaches.",
        // pictures and sounds
        ["Import a picture…"] = "Copies a picture file of yours into the mod's pictures folder. The file you chose is not moved or changed.",
        ["Import a sound…"] = "Copies a music or sound file of yours into the mod's sound folder. The file you chose is not moved or changed.",
        ["Play"] = "Starts the game with what is set here. Your own saved games are not touched.",
        ["Copy"] = "Copies the line a card needs to use this file, to paste into the card.",
        ["Rebuild"] = "Reads the game's cards again from your game folder and the card scripts.",
        // the cards map (read only)
        ["Show in the graph"] = "Shows this card on the map, among the cards that lead to it and the ones it leads to.",
        ["Play this card"] = "Starts the game on this card, with a party made for it. Your own saved games are not touched.",
        ["Play this branch…"] = "Starts the game on this card with the values that lead to the branch you choose.",
        ["Play at this block"] = "Starts the game on this card at this part of it.",
        ["Open the card"] = "Opens the page of the card picked on the map.",
        ["Around it"] = "Shows only the cards near the one picked: what leads to it and where it leads.",
        ["PNG…"] = "Saves the map as a picture, where you choose.",
        ["SVG…"] = "Saves the map as a drawing that stays sharp at any size, where you choose.",
        ["Save scenario…"] = "Saves this start (the card, the party and the values) to play again later.",
        ["Close"] = "Closes this window without changing anything.",
        ["Side by side with the original…"] = "Starts this scenario in this game and in the original game, side by side, to compare them.",
        ["Evaluate"] = "Works out which way each card would go with the values set here. Nothing in the game changes.",
        ["State from a saved game…"] = "Fills in the values from one of your saved games. The saved game is only read.",
        ["Markdown…"] = "Saves what was worked out as a text file, where you choose.",
        ["Graph image…"] = "Saves the map of what was worked out as a picture, where you choose.",
        ["Open the releases page"] = Releases,
        ["Choose the game folder…"] = ChooseGame,
    };

    // words that begin a button whose end changes ("Play card 367")
    private static readonly (string Start, string Tip)[] ByStart =
    [
        ("Play card ", "Saves the mod, then starts the game on this card of the mod, at the battle."),
        ("All ", "Lists every record of this kind."),
        ("Changed ", "Lists only the records this mod changes."),
        ("New ", "Shows the form that adds one to the mod. Nothing is added until you press its Add button."),
    ];

    /// <summary>The tip for a button by the words on it, or null.</summary>
    public static string? ForWords(string? words)
    {
        if (string.IsNullOrWhiteSpace(words))
        {
            return null;
        }
        if (ByWords.TryGetValue(words, out var tip))
        {
            return tip;
        }
        foreach (var (start, startTip) in ByStart)
        {
            if (words.StartsWith(start, StringComparison.Ordinal))
            {
                return startTip;
            }
        }
        return null;
    }

    /// <summary>
    /// Gives <paramref name="control"/> the tip its words call for, unless it has one, and lets a greyed control show its tip (the
    /// reason it is greyed).
    /// </summary>
    public static T Give<T>(T control) where T : Control
    {
        ToolTip.SetShowOnDisabled(control, true);
        if (ToolTip.GetTip(control) is null && ForWords(WordsOf(control)) is { } tip)
        {
            ToolTip.SetTip(control, tip);
        }
        return control;
    }

    /// <summary>Sets a tip, also shown while the control is greyed.</summary>
    public static T Set<T>(T control, string tip) where T : Control
    {
        ToolTip.SetShowOnDisabled(control, true);
        ToolTip.SetTip(control, tip);
        return control;
    }

    // the words on a button: its text, or the first text of its content (an icon and words)
    internal static string? WordsOf(Control control) => control switch
    {
        ContentControl { Content: string s } => s,
        ContentControl { Content: TextBlock t } => t.Text,
        ContentControl { Content: Panel p } => FirstText(p),
        MenuItem { Header: string h } => h,
        _ => null,
    };

    private static string? FirstText(Panel panel)
    {
        foreach (var child in panel.Children)
        {
            switch (child)
            {
                case TextBlock { Text: { Length: > 0 } text }:
                    return text;
                case Panel inner when FirstText(inner) is { } found:
                    return found;
            }
        }
        return null;
    }
}
