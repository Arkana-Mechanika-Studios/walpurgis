using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Core;

namespace Darklands.Persistence;

/// <summary>What the running game tells the save folder about its mods (null on a <see cref="SaveFolder"/>: none, Classic).</summary>
public sealed class SaveMods
{
    /// <summary>The mods loaded now, with a card registered.</summary>
    public IReadOnlyList<ModMark> Active { get; init; } = [];

    /// <summary>
    /// The game's card (0..365) the original save format names for a mod's new card, null when no mod has that number.
    /// Called only for numbers above <see cref="OriginalSaves.LastOriginalCard"/>.
    /// </summary>
    public Func<int, int?> SavedCardOf { get; init; } = _ => null;

    /// <summary>True when a card of that number can run now (a mod's new card read back from a companion file).</summary>
    public Func<int, bool> HasCard { get; init; } = number => number <= OriginalSaves.LastOriginalCard;

    /// <summary>
    /// A mod's new card as the companion file names it, its mod and its number in the mod.json, whatever number it runs under now
    /// (CardRegistry.IdOf); null for any other number.
    /// </summary>
    public Func<int, (string Mod, int Card)?> CardId { get; init; } = _ => null;

    /// <summary>The number a mod's new card runs under now, null when it is not played (CardRegistry.NumberOf).</summary>
    public Func<string, int, int?> CardNumber { get; init; } = (_, _) => null;

    /// <summary>
    /// A card number for the companion file: a mod's new card as <c>"wayside-shrine:366"</c>, as two mods may both have a card 366 and run
    /// them under other numbers the next time; a game card as its number.
    /// </summary>
    internal JsonNode CardToJson(int number) =>
        CardId(number) is var (mod, card) ? JsonValue.Create(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{mod}:{card}")) : JsonValue.Create(number);

    /// <summary>
    /// The number a card of the companion file runs under now, or null when it cannot run. A plain number above the game's cards was written
    /// before 1.3.0-rc2, when no two mods played together had the same: it is the card of whichever mod the game was saved with
    /// (<paramref name="savedWith"/>) has it.
    /// </summary>
    internal int? CardFromJson(JsonNode? saved, IReadOnlyList<string> savedWith)
    {
        if (saved is not JsonValue value)
        {
            return null;
        }
        if (value.TryGetValue<string>(out var id))
        {
            return id.Split(':') is [var mod, var own]
                && int.TryParse(own, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var card) ? CardNumber(mod, card) : null;
        }
        if (!value.TryGetValue<int>(out var number))
        {
            return null;
        }
        if (number <= OriginalSaves.LastOriginalCard)
        {
            return number;
        }
        return savedWith.Select(mod => CardNumber(mod, number)).FirstOrDefault(n => n is not null)
            // a card no mod.json holds (a new place's plain page) goes by its number alone
            ?? (HasCard(number) && CardId(number) is null ? number : null);
    }

    /// <summary>The kinds of record each loaded mod changes ("item", "city"), by mod id: the companion file records them.</summary>
    public IReadOnlyList<(string Mod, IReadOnlyList<string> Kinds)> Records { get; init; } = [];

    /// <summary>The values each loaded mod declares in its <c>state</c>, by mod id (a mod that declares none is not listed).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<ModStateDeclaration>> State { get; init; } = new Dictionary<string, IReadOnlyList<ModStateDeclaration>>();

    /// <summary>The quests each loaded mod declares, by mod id (release 1.3 V6; a mod that declares none is not listed).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<ModQuestDeclaration>> Quests { get; init; } = new Dictionary<string, IReadOnlyList<ModQuestDeclaration>>();

    /// <summary>The loaded mods' new items (release 1.3 step R5): a save writes their stand-ins, a load puts them back (<see cref="NewItemSaves"/>).</summary>
    public IReadOnlyList<SavedNewItem> NewItems { get; init; } = [];

    /// <summary>The loaded mods' new enemy types, which a mod's dungeon may hold (<see cref="DungeonSaves"/>).</summary>
    public IReadOnlyList<SavedNewEnemy> NewEnemies { get; init; } = [];

    /// <summary>
    /// The loaded mods' new saints (release 1.3 step R5b): a save takes them out of the .SAV and lists who knows them, a load makes them
    /// known again (<see cref="NewSaintSaves"/>).
    /// </summary>
    public IReadOnlyList<SavedNewSaint> NewSaints { get; init; } = [];

    /// <summary>
    /// The loaded mods' new potions (release 1.3 step R5c): a save lists the new formulae the characters know and writes a brew under way
    /// as its base's, a load makes them the new potions' again (<see cref="NewFormulaSaves"/>). The potions themselves are new items.
    /// </summary>
    public IReadOnlyList<SavedNewPotion> NewPotions { get; init; } = [];

    /// <summary>
    /// The loaded mods' new places (docs/MODS.md "New places") in the order of their numbers: a load puts them after the game's 414, a save
    /// keeps them out of the .SAV (<see cref="NewPlaceSaves"/>).
    /// </summary>
    public IReadOnlyList<Core.World.NewPlace> NewPlaces { get; init; } = [];

    /// <summary>
    /// The loaded mods' own maps, by their full names (<c>my-mod:northland</c>): the files of each, read when a saved game that remembers it
    /// is loaded. What cannot be read throws, and the game goes on at home (<see cref="MapSaves"/>).
    /// </summary>
    public IReadOnlyDictionary<string, Func<Core.Lands.LandFiles>> Maps { get; init; } = new Dictionary<string, Func<Core.Lands.LandFiles>>();

    // the names of their places, for the parts of the file that speak of places of a map from elsewhere
    internal MapPlaces MapPlaces => _mapPlaces ??= new(name =>
    {
        try
        {
            return Maps.TryGetValue(name, out var files) ? files().Data.Map : null;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return null;
        }
    });

    private MapPlaces? _mapPlaces;
}

/// <summary>What a saved game's companion file changed while it loaded, and what it could not do.</summary>
/// <param name="MissingMods">Mods the game was saved with that are not loaded now: it goes on without them, at the game's cards the save names.</param>
/// <param name="Problem">Why the companion file was not used (unreadable, or it belongs to an earlier save of that name), else null.</param>
/// <param name="StateNotes">The mods' saved values that were dropped (a mod updated since: the name is no longer declared, or is now
/// of another kind or scope), one line each for the log; empty when none.</param>
public sealed record ModdedLoad(IReadOnlyList<ModMark> MissingMods, string? Problem, IReadOnlyList<string>? StateNotes = null)
{
    public static readonly ModdedLoad None = new([], null);

    /// <summary>
    /// The places mods loaded now that the game was not started with (release 1.3 R6): a saved game keeps its own places, so theirs
    /// reach new games only; the player is told once as the game loads.
    /// </summary>
    public IReadOnlyList<string> PlacesLater { get; init; } = [];

    /// <summary>The lines of <see cref="StateNotes"/> (none when null).</summary>
    public IReadOnlyList<string> Notes => StateNotes ?? [];

    /// <summary>
    /// The mods loaded now at another version, or with other files (content hash), than when the game was saved (mod spec §8): the
    /// game goes on with each as it is now, and the player is told.
    /// </summary>
    public IReadOnlyList<ChangedMod> ChangedMods { get; init; } = [];

    /// <summary>For a game saved on a mod's map: whether the party is there again, and if not why. Null for any other game.</summary>
    public MapLoaded? Map { get; init; }

    /// <summary>
    /// The mods the companion file names, when the saved game beside it is a later one than the file: the 1992 game, which knows no mods, has
    /// saved over it. What the mods remembered (quests, values, another land) is then not used, and the player is told. Else empty.
    /// </summary>
    public IReadOnlyList<ModMark> SavedOver { get; init; } = [];

    /// <summary>With a <see cref="Problem"/>: its kind, as the notice about a map needs it.</summary>
    internal LeftAbroad Fault { get; init; } = LeftAbroad.FileNotRead;
}

/// <summary>A mod of a saved game that is loaded now at another version or with other files: as saved, and as loaded now.</summary>
public sealed record ChangedMod(ModMark Saved, ModMark Now)
{
    /// <summary>The change in words, for the log: the versions, and the start of each content hash when only the files differ.</summary>
    public override string ToString() =>
        Saved.Version != Now.Version
            ? $"{Now.Name}: saved at version {Saved.Version}, loaded now at {Now.Version}"
            : $"{Now.Name} {Now.Version}: its files differ from when the game was saved (content hash {Short(Saved.Hash)} then, {Short(Now.Hash)} now)";

    /// <summary>The change in a few words for the notice the player reads: "The wayside shrine 1.3, now 1.3.0" (or "…, changed").</summary>
    public string NoticeLine => Saved.Version != Now.Version ? $"{Now.Name} {Saved.Version}, now {Now.Version}" : $"{Now.Name} {Now.Version}, changed";

    private static string Short(string hash) => hash.Length > 12 ? hash[..12] : hash;
}

/// <summary>
/// The companion file of a saved game with mods (SAVES\DKSAVEn.MODS.JSON beside DKSAVEn.SAV): which mods the game was saved
/// with and played with, the card numbers above 365 the .SAV could not hold, the kinds of record each mod changes (what was
/// different in the game when it was saved; the records themselves are the mod's, read again when the game is loaded with it), and
/// each mod's own state (<see cref="ModStates"/>: its flags, counters and dates, under its id). The .SAV itself stays in the original format and
/// names only the game's cards, so the original game (and the restoration without the mod) loads it. Since 1.3 it also holds the
/// game's quest journal (<see cref="QuestJournalSaves"/>, docs/QUESTS.md), so a game without mods writes one too once its journal
/// has an entry (no mods in it: the load screen does not mark it); a game with neither writes none: its rules are in the .SAV
/// (<see cref="RulesRecord"/>). Since 1.3.0-rc2 it also holds the names the player typed with a translation pack on
/// (<see cref="TypedNameSaves"/>, GitHub issue 20), so a game with typed names writes one too, likewise unmarked.
/// </summary>
/// <remarks>
/// New code (no original). The file carries the SHA-256 of its .SAV: when the .SAV was replaced since (the original game
/// deleted it and saved again under that name), the companion file is ignored. A build before 1.2 wrote a <c>rules</c> object here
/// for a while; no release shipped it, so it is neither written nor read (a file that has one loads as if it had not).
/// </remarks>
public static class ModdedSaves
{
    /// <summary>The companion file's ending, after the save's name less ".SAV".</summary>
    public const string Ending = ".MODS.JSON";

    /// <summary>The format of a file without a mod's map: any version of this program that knows companion files reads it.</summary>
    public const int Format = 1;

    /// <summary>
    /// The format of a file with <c>maps</c>, the newest this program reads. A version without maps would load the game as if the party had
    /// never been away, and its next save would lose the map: it refuses a newer format by its own rule and loads the plain saved game.
    /// </summary>
    public const int FormatWithMaps = 2;

    /// <summary>The mod spec's major version this program reads mods under, written as the companion file's <c>spec</c> (mod spec §8).</summary>
    public const int SpecVersion = 1;

    /// <summary>The mods each game being played has been played with (kept beside the game, not in its state: the state is the original's).</summary>
    private static readonly ConditionalWeakTable<GameState, List<ModMark>> Used = new();

    /// <summary>
    /// The mods this game has been played with: empty for a game of the game's own cards only (Classic). Not in the original
    /// save format: the companion file keeps it, so a game stays marked modded after the mod is gone.
    /// </summary>
    public static IReadOnlyList<ModMark> ModsUsed(GameState state) => Used.TryGetValue(state, out var marks) ? marks : [];

    /// <summary>Marks a game as played with these mods (each mod and version once).</summary>
    public static void MarkUsed(GameState state, IEnumerable<ModMark> marks)
    {
        foreach (var mark in marks)
        {
            var used = Used.GetValue(state, _ => []);
            if (!used.Any(m => m.Id == mark.Id && m.Version == mark.Version))
            {
                used.Add(mark);
            }
        }
    }

    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The companion file's name for a saved game's name ("DKSAVE3.SAV" gives "DKSAVE3.MODS.JSON").</summary>
    public static string CompanionOf(string savName)
    {
        var stem = savName.EndsWith(".sav", StringComparison.OrdinalIgnoreCase) ? savName[..^4] : savName;
        return (stem + Ending).ToUpperInvariant();
    }

    /// <summary>The four card numbers of a game as its header holds them: the card, the two remembered ones and the previous one.</summary>
    public static int[] CardsOf(GameState state) => [state.CurrentCard, state.SavedCard, state.SavedCard2, state.PreviousCard];

    private static readonly string[] CardKeys = ["current", "saved", "saved2", "previous"];

    /// <summary>The companion file's text for a game just saved as <paramref name="sav"/> under <paramref name="savName"/>.</summary>
    /// <param name="cards">The game's real card numbers (<see cref="CardsOf"/>), those above 365 included.</param>
    /// <param name="active">The mods loaded now.</param>
    /// <param name="records">The kinds of record each loaded mod changes (a mod that changes none is not listed).</param>
    /// <param name="declared">The values each loaded mod declares (<see cref="SaveMods.State"/>), written beside its state.</param>
    /// <param name="items">Where the .SAV holds a stand-in for a new item (<see cref="NewItemSaves"/>), written as <c>items</c>.</param>
    /// <param name="saints">The new saints the characters know (<see cref="NewSaintSaves"/>), written as <c>saints</c> with those of mods not loaded now.</param>
    /// <param name="formulae">The new formulae the characters know (<see cref="NewFormulaSaves"/>), written as <c>formulae</c> with those of mods not loaded now.</param>
    /// <param name="brews">The brews of new potions under way, which the .SAV holds as their bases' (<see cref="NewFormulaSaves"/>), written as <c>brews</c>.</param>
    /// <param name="mods">What the mods' dungeons are written with (<see cref="DungeonSaves"/>), as <c>dungeon</c> and in <c>state</c>.</param>
    /// <param name="maps">The mods' maps the game remembers (<see cref="MapSaves"/>), or null: none.</param>
    /// <param name="names">The names of the maps' places; null when the game remembers no map.</param>
    /// <param name="events">The game's events as the .SAV was written from them; null: as they are now (a save in a battle has emptied the table).</param>
    internal static string Write(GameState state, byte[] sav, string savName, int[] cards, IReadOnlyList<ModMark> active,
        IReadOnlyList<(string Mod, IReadOnlyList<string> Kinds)>? records = null,
        IReadOnlyDictionary<string, IReadOnlyList<ModStateDeclaration>>? declared = null, IReadOnlyList<StoodIn>? items = null,
        IReadOnlyList<KnownNewSaint>? saints = null, IReadOnlyList<KnownNewFormula>? formulae = null, IReadOnlyList<BrewOfNewPotion>? brews = null, SaveMods? mods = null,
        JsonObject? maps = null, MapPlaces? names = null, IReadOnlyList<Core.Events.TimedEvent>? events = null)
    {
        names ??= MapPlaces.Of(state);
        var header = SaveFile.Parse(sav).Header;
        var saved = new JsonObject();
        var real = new JsonObject();
        var cardIds = mods ?? new SaveMods();
        for (var i = 0; i < CardKeys.Length; i++)
        {
            real[CardKeys[i]] = cardIds.CardToJson(cards[i]);
            saved[CardKeys[i]] = (int)RecordBytes.Word(header, OriginalSaves.CardFieldOffsets[i]);
        }
        // a mark's content hash (mod spec §8, release 1.3 L1) only when known, so a mod not read from a folder writes as before
        static JsonArray MarksToJson(IEnumerable<ModMark> marks) =>
            new(marks.Select(m =>
            {
                var mark = new JsonObject { ["id"] = m.Id, ["name"] = m.Name, ["version"] = m.Version };
                if (m.Hash.Length > 0)
                {
                    mark["hash"] = m.Hash;
                }
                return (JsonNode)mark;
            }).ToArray());
        var file = new JsonObject
        {
            ["format"] = maps is null ? Format : FormatWithMaps,
            // the mod spec's major version the mods were read under (mod spec §8, release 1.3 L1)
            ["spec"] = SpecVersion,
            ["modded"] = active.Count > 0 || ModsUsed(state).Count > 0,
            ["note"] = active.Count > 0 || ModsUsed(state).Count > 0
                ? "Written by Walpurgis beside a game saved with mods. The .SAV is in the original format and names only the game's own cards (savedAs); this file keeps the mods' card numbers (cards)."
                : HasJournal(state) || !TypedNameSaves.Has(state)
                    ? "Written by Walpurgis beside a saved game: its quest journal (journal). The .SAV is in the original format; no mod was played."
                    : "Written by Walpurgis beside a saved game: the names as typed (names). The .SAV is in the original format; no mod was played.",
            ["save"] = savName.ToUpperInvariant(),
            ["sha256"] = Convert.ToHexString(SHA256.HashData(sav)),
            ["mods"] = MarksToJson(active),
            ["playedWith"] = MarksToJson(ModsUsed(state)),
            ["cards"] = real,
            ["savedAs"] = saved,
        };
        // the kinds of record the mods change, by mod (only when one does: a card mod's companion file stays as before)
        if (records is { Count: > 0 })
        {
            var changed = new JsonObject();
            foreach (var (mod, kinds) in records)
            {
                changed[mod] = new JsonArray(kinds.Select(k => (JsonNode)JsonValue.Create(k)!).ToArray());
            }
            file["records"] = changed;
        }
        // the new items the .SAV holds as their stand-ins (release 1.3 R5; only when there is one)
        if (items is { Count: > 0 })
        {
            file["items"] = NewItemSaves.ToJson(items);
        }
        // the new saints the characters know (release 1.3 R5b; only when one does, or a mod not loaded now had one)
        if (NewSaintSaves.ToJson(state, saints ?? [], active) is { Count: > 0 } known)
        {
            file["saints"] = known;
        }
        // the new formulae the characters know, and the brews of new potions under way (release 1.3 R5c; only when there is one)
        if (NewFormulaSaves.KnownToJson(state, formulae ?? [], active) is { Count: > 0 } knownFormulae)
        {
            file["formulae"] = knownFormulae;
        }
        if (brews is { Count: > 0 })
        {
            file["brews"] = NewFormulaSaves.BrewsToJson(brews);
        }
        // the mods' own state (only when a mod holds a value: a card mod without state writes the file as before)
        if (StateToJson(state, active, declared, mods, names) is { Count: > 0 } kept)
        {
            file["state"] = kept;
        }
        // what the game remembers of the mods' new places, and whether the party is in one (only when there is something)
        if (NewPlaceSaves.ToJson(state, mods?.NewItems ?? [], mods?.NewPotions ?? [], events ?? state.Events.OfTheGame) is { Count: > 0 } newPlaces)
        {
            file["newPlaces"] = newPlaces;
        }
        // a game saved in the cards a mod's encounter on the road started (release 1.3 V7): back on the map, the party is in the wilderness
        if (ModStates.EncounterUnderWay(state))
        {
            file["encounterUnderWay"] = true;
        }
        // a game saved in the cards of a mod's event on a date: the menu the event came before, to go back to as it was
        if (ModStates.Interrupted(state) is { } menu)
        {
            file["interrupted"] = new JsonObject { ["card"] = cardIds.CardToJson(menu.Card), ["previous"] = cardIds.CardToJson(menu.Previous) };
            // the card a mod's new place opens with, whatever number it has when the game is loaded
            if (NewPlaceSaves.OpensThePlace(state, menu.Card))
            {
                file["interrupted"]!["arrival"] = true;
            }
        }
        // a game saved on a later page of a mod's card: the card goes on there, and what it has done is not done again
        if (ModStates.PageShown(state) is { } page)
        {
            file["cardPage"] = new JsonObject
            {
                ["mod"] = page.Mod, ["card"] = cardIds.CardToJson(page.Card), ["page"] = page.Page, ["fought"] = page.Fought, ["chosen"] = page.Chosen,
                ["item"] = mods?.NewItems.FirstOrDefault(n => n.Code == page.Item) is { } added ? added.Id : page.Item,
            };
        }
        // a game saved inside a mod's dungeon: the card and page that take its result
        if (DungeonSaves.VisitToJson(state, mods) is { } dungeon)
        {
            file["dungeon"] = dungeon;
        }
        // the mods whose places the game was started with, and the places leading to a mod's new card, which the .SAV holds as the
        // card's savesAs (release 1.3 R6; only when there is one)
        if (ModStates.PlacesFrom(state) is { Count: > 0 } placesFrom)
        {
            file["placesFrom"] = new JsonArray([.. placesFrom.Select(m => (JsonNode)JsonValue.Create(m)!)]);
        }
        if (PlaceCardsToJson(state, cardIds) is { Count: > 0 } placeCards)
        {
            file["placeCards"] = placeCards;
        }
        // the names the player typed with a translation pack on, beside the stand-ins the .SAV holds (GitHub issue 20; only when there is one)
        if (TypedNameSaves.ToJson(state) is { Count: > 0 } typed)
        {
            file["names"] = typed;
        }
        // the quest journal: the quests the party has heard of, in the cards' words (decision QUESTS-2; only when there is one)
        if (QuestJournals.Find(state) is { Entries.Count: > 0 } journal)
        {
            journal.Follow(state);
            file["journal"] = QuestJournalSaves.ToJson(journal, names);
        }
        // the mods' maps the party is on or has been to (docs/SAVES.md "A second map"; only when there is one)
        if (maps is not null)
        {
            file["maps"] = maps;
        }
        return file.ToJsonString(IndentedJson);
    }

    /// <summary>
    /// A game on a mod's map as its files would hold it, without writing any: the .SAV, the party in the harbour it sailed from, and the
    /// companion's <c>maps</c>. A battle under way is not in it (its battlefield is, as it was last written).
    /// </summary>
    public static (byte[] Sav, string Maps) OnAMapInMemory(GameState state, string comment, bool music, bool soundEffects, SaveMods? mods)
    {
        var names = MapPlaces.Of(state);
        var on = MapSaves.OnToJson(state, null, mods) ?? throw new ArgumentException("the game is at home", nameof(state));
        using var home = new Core.Lands.AsAtHome(state);
        var (sav, _) = OriginalSaves.Write(state, comment, music, soundEffects, savedCardOf: mods?.SavedCardOf);
        MapSaves.Mark(sav);
        return (sav, MapSaves.ToJson(state, home, on, mods, names)!.ToJsonString(IndentedJson));
    }

    /// <summary>Whether the game has a quest journal to keep in a companion file (decision QUESTS-Q11: written for a game without mods too).</summary>
    public static bool HasJournal(GameState state) => QuestJournals.Find(state) is { Entries.Count: > 0 };

    /// <summary>
    /// Whether a game without mods still writes a companion file: it has a quest journal (<see cref="HasJournal"/>) or names the player
    /// typed with a translation pack on (<see cref="TypedNameSaves.Has"/>).
    /// </summary>
    public static bool HasOwnRecords(GameState state) => HasJournal(state) || TypedNameSaves.Has(state) || MapSaves.Has(state);

    /// <summary>
    /// The places whose arrival or encounter card is a mod's new card (above 365), by place number: <c>{ "12": { "arrivalCard": "wayside-shrine:366" } }</c>.
    /// A game card that later writes the field replaces the number in play, so the entry is gone at the next save (R6 Q18).
    /// </summary>
    private static JsonObject PlaceCardsToJson(GameState state, SaveMods mods)
    {
        var all = new JsonObject();
        // (a mod's new place takes its card from the mod itself)
        foreach (var place in state.Locations.Take(state.GamePlaceCount))
        {
            var one = new JsonObject();
            if (place.ArrivalCard > OriginalSaves.LastOriginalCard)
            {
                one[ArrivalCardKey] = mods.CardToJson(place.ArrivalCard);
            }
            if (place.EncounterCard > OriginalSaves.LastOriginalCard)
            {
                one[EncounterCardKey] = mods.CardToJson(place.EncounterCard);
            }
            if (one.Count > 0)
            {
                all[place.Index.ToString(System.Globalization.CultureInfo.InvariantCulture)] = one;
            }
        }
        return all;
    }

    /// <summary>The mods loaded now that change places (release 1.3 R6) but are not among those the game was started with.</summary>
    public static IReadOnlyList<string> PlacesLater(SaveMods? mods, IReadOnlyCollection<string> placesFrom) =>
        [.. (mods?.Records ?? []).Where(r => r.Kinds.Contains("place") && !placesFrom.Contains(r.Mod)).Select(r => r.Mod)];

    /// <summary>The log line for a places mod the game was not started with.</summary>
    public static string PlacesLaterNote(string mod) => $"{mod}: its places reach new games only; this game was started without them and keeps the game's places";

    private const string ArrivalCardKey = "arrivalCard";
    private const string EncounterCardKey = "encounterCard";

    /// <summary>
    /// Puts back the places' new cards the companion file lists, where the card can run now (its mod is loaded); a place whose card
    /// cannot keeps the game card the .SAV holds, its savesAs. Returns a note for each one left so.
    /// </summary>
    private static void RestorePlaceCards(JsonObject placeCards, GameState state, Func<JsonNode?, int?> cardNow, List<string> notes)
    {
        foreach (var (key, value) in placeCards)
        {
            if (!int.TryParse(key, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index)
                || index < 0 || index >= state.Locations.Count || value is not JsonObject one)
            {
                continue;
            }
            var place = state.Locations[index];
            foreach (var field in new[] { ArrivalCardKey, EncounterCardKey })
            {
                if (one[field] is not { } named)
                {
                    continue;
                }
                if (cardNow(named) is { } card and > OriginalSaves.LastOriginalCard)
                {
                    if (field == ArrivalCardKey)
                    {
                        place.ArrivalCard = card;
                    }
                    else
                    {
                        place.EncounterCard = card;
                    }
                }
                else
                {
                    notes.Add($"place {index} ({place.Name}) led to card {named}, which no mod loaded now has: it shows card "
                        + $"{(field == ArrivalCardKey ? place.ArrivalCard : place.EncounterCard)} as the saved game holds");
                }
            }
        }
    }

    /// <summary>
    /// The <c>state</c> object: for each loaded mod holding a value, its version, the kind and scope of each value it declares,
    /// the values that differ from their defaults (<c>game</c>; <c>places</c> by location number, a mod's new place by its id) and the hour each value set
    /// "for" a time ends (<c>until</c>, <see cref="ModStates.HourNumber"/>) and its started quests (<c>quests</c>); then the state of each mod not loaded now, as it was
    /// read (the user's choice, 2026-12-12: it comes back with the mod).
    /// </summary>
    private static JsonObject StateToJson(GameState state, IReadOnlyList<ModMark> active,
        IReadOnlyDictionary<string, IReadOnlyList<ModStateDeclaration>>? declared, SaveMods? mods, MapPlaces names)
    {
        var all = new JsonObject();
        var now = ModStates.HourNumber(state.Date);
        foreach (var (mod, values) in ModStates.All(state))
        {
            values.DropExpired(now);
            if (values.IsEmpty)
            {
                continue;
            }
            var version = active.FirstOrDefault(m => m.Id == mod)?.Version ?? values.Version;
            var kinds = new JsonObject();
            foreach (var d in declared?.GetValueOrDefault(mod) ?? [])
            {
                kinds[d.Name] = d.Word;
            }
            static JsonObject Values(IEnumerable<KeyValuePair<string, int>> pairs) =>
                new(pairs.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => KeyValuePair.Create(p.Key, (JsonNode?)JsonValue.Create(p.Value))));
            var one = new JsonObject
            {
                ["version"] = version,
                ["declared"] = kinds,
                ["game"] = Values(values.Game),
                ["places"] = new JsonObject(values.Places.Where(p => p.Value.Count > 0).OrderBy(p => p.Key)
                    .Select(p => KeyValuePair.Create(NewPlaceSaves.KeyOf(state, p.Key), (JsonNode?)Values(p.Value)))),
                ["until"] = Values(values.Until.Select(u => KeyValuePair.Create(UntilInFile(state, u.Key), u.Value))),
            };
            // its quests (release 1.3 V6): only when it started one, so a mod of values only writes its state as before
            if (values.Quests.Count > 0)
            {
                one["quests"] = QuestsToJson(state, values, names);
            }
            // when its encounters with a "notAgainDays" were last met, by card (release 1.3 V7): only once one was met
            if (values.EncountersMet.Count > 0)
            {
                one["encountersMet"] = new JsonObject(values.EncountersMet.OrderBy(m => m.Key)
                    .Select(m => KeyValuePair.Create(m.Key.ToString(System.Globalization.CultureInfo.InvariantCulture), (JsonNode?)JsonValue.Create(m.Value))));
            }
            // what its map events remember, by id: only once the party came to one
            if (values.MapEvents.Count > 0)
            {
                one["mapEvents"] = MapEventsToJson(values);
            }
            // what its events on a date remember: only for a mod that has some
            if (!values.Events.IsEmpty)
            {
                one["events"] = new JsonObject
                {
                    ["since"] = Values(values.Events.Since), ["due"] = Values(values.Events.Due), ["shown"] = Values(values.Events.Shown),
                };
            }
            // its dungeons as the party left them: only once it went into one
            if (values.Dungeons.Count > 0)
            {
                one["dungeons"] = DungeonSaves.ToJson(values, mods ?? new SaveMods());
            }
            // who is who among the people its cards let join the party, by the mark on the event that ends their time (Core's Companions)
            if (values.Companions.Count > 0)
            {
                one["companions"] = Values(values.Companions);
            }
            // the city states by the calendar a card ended before their day, by place, with the hour it did
            if (values.EndedStates.Count > 0)
            {
                one["endedStates"] = new JsonObject(values.EndedStates.OrderBy(s => s.Key, StringComparer.Ordinal)
                    .Select(s => KeyValuePair.Create(s.Key, (JsonNode?)Values(s.Value))));
            }
            // what its cards set for places of a map the party has not been to, as the map's own entry will have it (MapSaves)
            if (values.Ahead.Count > 0)
            {
                one["ahead"] = AheadToJson(values.Ahead);
            }
            all[mod] = one;
        }
        foreach (var (mod, json) in ModStates.Dormant(state))
        {
            if (!all.ContainsKey(mod) && active.All(m => m.Id != mod))
            {
                all[mod] = JsonNode.Parse(json);
            }
        }
        return all;
    }

    // { "my-mod:northland": { "places": { "isle": { "met": 1 } }, "until": { "isle/met": 12336294 } } }
    private static JsonObject AheadToJson(IReadOnlyDictionary<ValueAhead, (int Value, int? Until)> ahead)
    {
        var maps = new JsonObject();
        foreach (var map in ahead.GroupBy(a => a.Key.Map).OrderBy(m => m.Key, StringComparer.Ordinal))
        {
            var one = new JsonObject
            {
                ["places"] = new JsonObject(map.GroupBy(a => a.Key.Place).OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => KeyValuePair.Create(p.Key,
                    (JsonNode?)new JsonObject(p.OrderBy(a => a.Key.Name, StringComparer.Ordinal).Select(a => KeyValuePair.Create(a.Key.Name, (JsonNode?)a.Value.Value)))))),
            };
            if (map.Where(a => a.Value.Until is not null).OrderBy(a => a.Key.Place, StringComparer.Ordinal).ThenBy(a => a.Key.Name, StringComparer.Ordinal).ToList() is { Count: > 0 } ends)
            {
                one["until"] = new JsonObject(ends.Select(a => KeyValuePair.Create($"{a.Key.Place}/{a.Key.Name}", (JsonNode?)a.Value.Until)));
            }
            maps[map.Key] = one;
        }
        return maps;
    }

    // the key of a value's end in the file: the game's, with a mod's new place by its id ("places/old-mill:mill/blessed")
    private static string UntilInFile(GameState state, string key) =>
        key.Split('/') is ["places", var place, var name] ? $"places/{NewPlaceSaves.KeyOf(state, int.Parse(place, System.Globalization.CultureInfo.InvariantCulture))}/{name}" : key;

    /// <summary>
    /// What a mod's map events remember, by id: <c>{ "met": hour, "resting": true }</c>, each only when it says something. The hour is a
    /// <see cref="ModStates.HourNumber"/>.
    /// </summary>
    private static JsonObject MapEventsToJson(ModState values)
    {
        var events = new JsonObject();
        foreach (var (id, memory) in values.MapEvents.OrderBy(e => e.Key, StringComparer.Ordinal))
        {
            var one = new JsonObject();
            if (memory.MetHour is { } met)
            {
                one["met"] = met;
            }
            if (memory.Resting)
            {
                one["resting"] = true;
            }
            events[id] = one;
        }
        return events;
    }

    // what the mod's events on a date remember; an hour that cannot be read is dropped, and an event the mod no longer has is forgotten
    //   when the game goes on (ModEvents)
    private static void EventsFromJson(ModEventMemory memory, JsonObject saved)
    {
        foreach (var (key, hours) in new[] { ("since", memory.Since), ("due", memory.Due), ("shown", memory.Shown) })
        {
            foreach (var (id, node) in saved[key] as JsonObject ?? [])
            {
                if (node is JsonValue value && value.TryGetValue<int>(out var hour))
                {
                    hours[id] = hour;
                }
            }
        }
    }

    // reads them back; one that cannot be read is dropped (the event can come up again), one the mod no longer has is kept and harmless
    private static void MapEventsFromJson(ModState values, JsonObject saved)
    {
        foreach (var (id, node) in saved)
        {
            if (node is JsonObject one)
            {
                int? met = one["met"] is JsonValue hour && hour.TryGetValue<int>(out var h) ? h : null;
                values.MapEvents[id] = new MapEventMemory(met, one["resting"]?.GetValueKind() == JsonValueKind.True);
            }
        }
    }

    /// <summary>
    /// A mod's started quests, by id: <c>{ "status": "active", "start": hour, "deadline": hour, "entries": ["asked", "one"] }</c>
    /// (no <c>deadline</c> when it has none). The hours are <see cref="ModStates.HourNumber"/>s; the entries are names, oldest first.
    /// </summary>
    private static JsonObject QuestsToJson(GameState state, ModState values, MapPlaces names)
    {
        var quests = new JsonObject();
        foreach (var (id, quest) in values.Quests.OrderBy(q => q.Key, StringComparer.Ordinal))
        {
            var one = new JsonObject { ["status"] = ModQuest.Word(quest.Status), ["start"] = quest.StartHour };
            if (quest.DeadlineHour is { } deadline)
            {
                one["deadline"] = deadline;
            }
            one["entries"] = new JsonArray(quest.Entries.Select(e => (JsonNode)JsonValue.Create(e)!).ToArray());
            // a quest with a giver, a destination or a reward (docs/MODS.md "Quest details"); any other is written as it always was
            if (quest.Details is { } details)
            {
                QuestDetailsJson.Write(one, details, state, names);
            }
            quests[id] = one;
        }
        return quests;
    }

    /// <summary>
    /// Reads one loaded mod's saved quests into the game (release 1.3 V6). A quest the mod no longer declares, or whose status cannot
    /// be read, is dropped with one line in <paramref name="notes"/>; so is an entry the quest no longer has (the others are kept).
    /// </summary>
    private static void QuestsFromJson(GameState state, ModState values, string mod, JsonObject saved, IReadOnlyList<ModQuestDeclaration> now, string version, MapPlaces names, List<string> notes)
    {
        foreach (var (id, node) in saved)
        {
            var declared = now.FirstOrDefault(q => q.Id == id);
            if (declared is null)
            {
                notes.Add($"{mod} {version}: the quest \"{id}\" is no longer declared; its saved progress is dropped");
                continue;
            }
            static int? Hour(JsonNode? n) => n?.GetValueKind() == JsonValueKind.Number && int.TryParse(n.ToJsonString(),
                System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var h) ? h : null;
            if (node is not JsonObject one || ModQuest.FromWord(one["status"]?.GetValueKind() == JsonValueKind.String ? (string?)one["status"] : null) is not { } status
                || Hour(one["start"]) is not { } start)
            {
                notes.Add($"{mod} {version}: the saved quest \"{id}\" cannot be read; it is dropped");
                continue;
            }
            var quest = new ModQuest { Status = status, StartHour = start, DeadlineHour = Hour(one["deadline"]), Details = QuestDetailsJson.Read(one, state, names) };
            if (one["destination"] is JsonObject { Count: > 0 } to && quest.Details?.Destination is null)
            {
                notes.Add($"{mod} {version}: the quest \"{id}\" led to {to.ToJsonString()}, which is not there any more; it leads nowhere now");
            }
            foreach (var entry in one["entries"] as JsonArray ?? [])
            {
                var name = entry?.GetValueKind() == JsonValueKind.String ? (string?)entry : null;
                if (name is not null && declared.Entries.Contains(name))
                {
                    quest.Reach(name);
                }
                else
                {
                    notes.Add($"{mod} {version}: the quest \"{id}\" no longer has the journal entry \"{name}\"; it is dropped from its journal");
                }
            }
            values.Quests[id] = quest;
        }
    }

    /// <summary>
    /// Reads one loaded mod's saved state into the game. A value is kept only when its name is still declared with the same kind
    /// and scope (else one line in <paramref name="notes"/>); a flag is kept as 1, a counter within its limits. Its quests are read
    /// against the quests it declares now (<see cref="QuestsFromJson"/>).
    /// </summary>
    private static void StateFromJson(GameState state, string mod, JsonObject saved, IReadOnlyList<ModStateDeclaration> now,
        IReadOnlyList<ModQuestDeclaration> quests, string version, MapPlaces names, List<string> notes)
    {
        var then = saved["declared"] as JsonObject ?? [];
        var values = ModStates.Of(state, mod);
        values.Version = version;
        var hour = ModStates.HourNumber(state.Date);
        var until = saved["until"] as JsonObject ?? [];
        QuestsFromJson(state, values, mod, saved["quests"] as JsonObject ?? [], quests, version, names, notes);
        // the hours its encounters were last met (release 1.3 V7); one that cannot be read is dropped (the encounter can be met at once)
        foreach (var (card, node) in saved["encountersMet"] as JsonObject ?? [])
        {
            if (int.TryParse(card, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number)
                && node?.GetValueKind() == JsonValueKind.Number && int.TryParse(node.ToJsonString(), System.Globalization.NumberStyles.AllowLeadingSign,
                    System.Globalization.CultureInfo.InvariantCulture, out var met))
            {
                values.EncountersMet[number] = met;
            }
        }
        MapEventsFromJson(values, saved["mapEvents"] as JsonObject ?? []);
        EventsFromJson(values.Events, saved["events"] as JsonObject ?? []);
        // the people its cards let join: whether anybody in the party still has the mark is asked as the game goes on (Core's Companions); a number below the
        //   first mark is one of the game's own hired members', whom no mod may take for its own
        foreach (var (who, node) in saved["companions"] as JsonObject ?? [])
        {
            if (node is JsonValue value && value.TryGetValue<int>(out var mark) && mark >= Core.Rules.Companions.FirstMark)
            {
                values.Companions[who] = mark;
            }
        }
        // the city states a card ended before their day; one the mod no longer has, or whose place is gone, ends nothing
        foreach (var (name, places) in saved["endedStates"] as JsonObject ?? [])
        {
            foreach (var (place, node) in places as JsonObject ?? [])
            {
                if (node is JsonValue value && value.TryGetValue<int>(out var when))
                {
                    if (!values.EndedStates.TryGetValue(name, out var ended))
                    {
                        values.EndedStates[name] = ended = [];
                    }
                    ended[place] = when;
                }
            }
        }
        // what was set for a map not visited yet: a value the mod no longer has, or has for something else, is dropped with a note as one of
        // a place is
        foreach (var (map, held) in saved["ahead"] as JsonObject ?? [])
        {
            foreach (var (place, set) in held?["places"] as JsonObject ?? [])
            {
                foreach (var (name, node) in set as JsonObject ?? [])
                {
                    if (node is not JsonValue value || !value.TryGetValue<int>(out var number)
                        || now.FirstOrDefault(d => d.Name == name) is not { PerPlace: true } declared
                        || (string?)then[name] is { } was && was != declared.Word)
                    {
                        notes.Add($"{mod} {version}: the saved value of \"{name}\" for {map}:{place} is no longer one the mod declares; it is dropped");
                        continue;
                    }
                    values.Ahead[new(map, place, name)] = (number, held?["until"]?[$"{place}/{name}"] is JsonValue end && end.TryGetValue<int>(out var last) ? last : null);
                }
            }
        }
        void Take(string name, int? place, JsonNode? node)
        {
            var declared = now.FirstOrDefault(d => d.Name == name);
            var was = (string?)then[name];
            if (node?.GetValueKind() != JsonValueKind.Number || !int.TryParse(node.ToJsonString(), System.Globalization.NumberStyles.AllowLeadingSign,
                System.Globalization.CultureInfo.InvariantCulture, out var value))
            {
                notes.Add($"{mod} {version}: the saved value of \"{name}\" is not a whole number; it is dropped");
                return;
            }
            if (declared is null)
            {
                notes.Add($"{mod} {version}: \"{name}\" is no longer declared; its saved value {value} is dropped");
                return;
            }
            if (declared.PerPlace != place.HasValue || was is not null && was != declared.Word)
            {
                notes.Add($"{mod} {version}: \"{name}\" is now a {declared.Word}{(was is null ? "" : $", not a {was}")}; its saved value {value} is dropped");
                return;
            }
            var end = until[UntilInFile(state, ModState.Key(name, place))] is { } u && u.GetValueKind() == JsonValueKind.Number ? (int?)(int)u : null;
            if (end is { } e && hour >= e)
            {
                return;
            }
            var kept = declared.Kind switch
            {
                "flag" => value != 0 ? 1 : 0,
                "counter" => Math.Clamp(value, -ModState.MaxCounter, ModState.MaxCounter),
                _ => Math.Max(0, value),
            };
            values.Write(name, place, kept, end);
        }
        foreach (var (name, node) in saved["game"] as JsonObject ?? [])
        {
            Take(name, null, node);
        }
        foreach (var (place, held) in saved["places"] as JsonObject ?? [])
        {
            if (NewPlaceSaves.FromKey(state, place) is not { } location || held is not JsonObject list)
            {
                notes.Add($"{mod} {version}: the saved place \"{place}\" is not one of the game's places, nor one a loaded mod adds; its values are dropped");
                continue;
            }
            foreach (var (name, node) in list)
            {
                Take(name, location, node);
            }
        }
    }

    /// <summary>
    /// Applies a companion file to a game just read from <paramref name="sav"/>: the game is marked with the mods it was played
    /// with, and the mods' card numbers come back where a loaded mod has the card. Never throws for a bad file: it then says why the file
    /// is not used (<see cref="ModdedLoad.Problem"/>), and <paramref name="state"/> may be half changed: the caller reads the game afresh.
    /// </summary>
    /// <param name="rules">The rules the game goes on with, which decide whether it may be on a mod's map; null when nobody recorded them.</param>
    public static ModdedLoad Apply(string json, byte[] sav, GameState state, SaveMods? mods, OriginalBehaviour? rules = null)
    {
        try
        {
            if (JsonNode.Parse(json) is not JsonObject file || file["format"]?.GetValueKind() != JsonValueKind.Number)
            {
                return new ModdedLoad([], "the companion file is not one this program writes; the game loads as a plain saved game");
            }
            if ((int)file["format"]! > FormatWithMaps)
            {
                return new ModdedLoad([], "the companion file was written by a newer version; the game loads as a plain saved game") { Fault = LeftAbroad.FileNewer };
            }
            if (!string.Equals((string?)file["sha256"], Convert.ToHexString(SHA256.HashData(sav)), StringComparison.OrdinalIgnoreCase))
            {
                return new ModdedLoad([], "the companion file belongs to an earlier game saved under this name; it is ignored")
                {
                    Fault = LeftAbroad.FileOfAnother, SavedOver = !RememberedByMods.Any(file.ContainsKey) ? []
                        : [.. MarksFromJson(file["mods"]).Concat(MarksFromJson(file["playedWith"])).DistinctBy(m => m.Id)],
                };
            }
            if (CompanionShape.Fault(file) is { } fault)
            {
                return new ModdedLoad([], $"the companion file is damaged ({fault}); the game loads as a plain saved game");
            }
            var savedWith = MarksFromJson(file["mods"]);
            MarkUsed(state, MarksFromJson(file["playedWith"]).Concat(savedWith));
            var active = mods?.Active ?? [];
            // a card the file names, by the number it runs under now (null: its mod is not played)
            var savedWithIds = savedWith.Select(m => m.Id).ToList();
            int? CardNow(JsonNode? saved) => (mods ?? new SaveMods()).CardFromJson(saved, savedWithIds);
            var missing = savedWith.Where(m => active.All(a => a.Id != m.Id)).ToList();
            // a mod at another version or with other files than when the game was saved: it goes on with the mod as it is now (mod spec §8)
            var changed = savedWith.Select(m => (Saved: m, Now: active.FirstOrDefault(a => a.Id == m.Id)))
                .Where(p => p.Now is not null && (p.Now.Version != p.Saved.Version || p.Saved.Hash.Length > 0 && p.Now.Hash.Length > 0 && p.Now.Hash != p.Saved.Hash))
                .Select(p => new ChangedMod(p.Saved, p.Now!)).ToList();
            var notes = new List<string>();
            // what the game remembers of the mods' new places (docs/MODS.md "New places")
            Action<IReadOnlyList<SavedNewItem>>? placesThings = null;
            if (file["newPlaces"] is JsonObject newPlaces)
            {
                placesThings = NewPlaceSaves.Restore(newPlaces, file["items"] as JsonArray, state, mods?.NewPotions ?? [], active, notes);
            }
            // each mod's own state: read back for a loaded mod, kept untouched for one not loaded now (written again by every save)
            foreach (var (mod, saved) in file["state"] as JsonObject ?? [])
            {
                if (saved is not JsonObject one)
                {
                    continue;
                }
                if (active.FirstOrDefault(m => m.Id == mod) is { } loaded)
                {
                    StateFromJson(state, mod, one, mods!.State.GetValueOrDefault(mod) ?? [], mods.Quests.GetValueOrDefault(mod) ?? [], loaded.Version, mods.MapPlaces, notes);
                    DungeonSaves.FromJson(ModStates.Of(state, mod), mod, one["dungeons"] as JsonObject ?? [], mods, notes);
                }
                else
                {
                    ModStates.KeepDormant(state, mod, one.ToJsonString());
                }
            }
            // the quest journal (decision QUESTS-2): the quests the party has heard of, whatever mods are loaded
            if (file["journal"] is { } journalNode && QuestJournalSaves.FromJson(journalNode, (mods ?? new SaveMods()).MapPlaces, notes) is { } journal)
            {
                QuestJournals.Set(state, journal);
                if (journal.Reopen(state) is > 0 and var opened)
                {
                    notes.Add($"the quest journal had {opened} quest(s) among the done ones that are still under way; they are open again");
                }
            }
            // the names the player typed, where the .SAV's records still hold their stand-ins (GitHub issue 20)
            TypedNameSaves.Restore(file["names"], state, notes);
            // saved in the cards of a mod's encounter on the road (release 1.3 V7): still under way
            ModStates.SetEncounterUnderWay(state, file["encounterUnderWay"]?.GetValueKind() == JsonValueKind.True);
            // the new items of the mods loaded now come back where the .SAV holds their stand-ins (release 1.3 R5); the others' are remembered
            if (file["items"] is JsonArray items)
            {
                NewItemSaves.Restore(items, state, mods?.NewItems ?? [], notes);
            }
            // now the stores may be laid out again: the things left in a mod's place whose store went while the mod was away
            placesThings?.Invoke(mods?.NewItems ?? []);
            // saved inside a mod's dungeon: its card still waits for the result
            DungeonSaves.RestoreVisit(file["dungeon"], state, mods, savedWithIds, notes);
            // the new saints the characters knew: known again for a mod loaded now, kept for one that is not (release 1.3 R5b)
            if (file["saints"] is JsonArray saints)
            {
                NewSaintSaves.Restore(saints, state, mods?.NewSaints ?? [], active, notes);
            }
            // the new formulae the characters knew, likewise, and the brews of new potions under way (release 1.3 R5c)
            if (file["formulae"] is JsonArray formulae)
            {
                NewFormulaSaves.RestoreKnown(formulae, state, mods?.NewPotions ?? [], active, notes);
            }
            if (file["brews"] is JsonArray brews)
            {
                NewFormulaSaves.RestoreBrews(brews, [.. Enumerable.Range(0, Core.Events.EventLog.Capacity).Select(i => state.Events[i])], mods?.NewPotions ?? [], active, notes);
            }
            // the places mods the game was started with; a places mod loaded now that it was not started with reaches new games only
            // (release 1.3 R6: a saved game keeps its own places)
            var placesFrom = file["placesFrom"] is JsonArray started ? started.Select(m => (string?)m).OfType<string>().ToList() : [];
            ModStates.SetPlacesFrom(state, placesFrom);
            var placesLater = PlacesLater(mods, placesFrom);
            notes.AddRange(placesLater.Select(PlacesLaterNote));
            if (file["placeCards"] is JsonObject placeCards)
            {
                RestorePlaceCards(placeCards, state, CardNow, notes);
            }
            if (file["cards"] is JsonObject cards)
            {
                var hasCard = mods?.HasCard ?? (n => n <= OriginalSaves.LastOriginalCard);
                // only a mod's new card (above 365) comes back from the file, and only when it can run now
                int? NewCardAt(string key) => CardNow(cards[key]) is { } card and > OriginalSaves.LastOriginalCard ? card : null;
                if (NewCardAt("current") is { } current)
                {
                    state.CurrentCard = current;
                    // in the cards of a mod's event on a date: the menu it came before; without the event's card there is nothing to go back from
                    if (file["interrupted"] is JsonObject menu)
                    {
                        // (the card of a mod not played now is the map, but for a new place's own, put right below)
                        ModStates.SetInterrupted(state, new InterruptedMenu(CardNow(menu["card"]) ?? OriginalSaves.MapCard, CardNow(menu["previous"]) ?? OriginalSaves.MapCard));
                    }
                }
                if (NewCardAt("saved") is { } saved)
                {
                    state.SavedCard = saved;
                }
                if (NewCardAt("saved2") is { } saved2)
                {
                    state.SavedCard2 = saved2;
                }
                if (NewCardAt("previous") is { } previous)
                {
                    state.PreviousCard = previous;
                }
                // saved in a mod's new place: back into it, on the card it was on, or beside it on the map without the mod
                if (file["newPlaces"] is JsonObject inPlace)
                {
                    NewPlaceSaves.RestoreParty(inPlace, state, CardNow(cards["current"]), hasCard, notes);
                    // the event came before the place's own arrival card: that card, as it is numbered now, is what "previous" leads back to
                    if (ModStates.Interrupted(state) is { } before && file["interrupted"]?["arrival"]?.GetValueKind() == JsonValueKind.True && state.Here?.ModPlace is { } place)
                    {
                        if (JsonNode.DeepEquals(cards["previous"], file["interrupted"]!["card"]))
                        {
                            state.PreviousCard = place.ArrivalCard;
                        }
                        ModStates.SetInterrupted(state, before with { Card = place.ArrivalCard });
                    }
                }
            }
            // last, the mods' maps: all that is the party's or home's is in its place, and the party goes back to the map it was on
            var map = file["maps"] is JsonObject maps ? MapSaves.Restore(maps, state, mods, savedWith, CardNow, rules, notes) : null;
            if (file["cardPage"] is JsonObject shown && CardNow(shown["card"]) == state.CurrentCard && (string?)shown["mod"] is { } whose
                && active.Any(m => whose.Length == 0 || m.Id == whose))
            {
                // (of a mod not played now nothing is noted: the card opens as it would on a first visit)
                // (an item no mod adds any more is named by none: 0 is no item a card gives)
                var item = shown["item"] is JsonValue named && named.TryGetValue<int>(out var code) ? code
                    : mods!.NewItems.FirstOrDefault(n => n.Id == (string?)shown["item"])?.Code ?? 0;
                ModStates.SetPageShown(state, new CardPage(whose, state.CurrentCard, (string?)shown["page"] ?? "",
                    shown["fought"]?.GetValueKind() == JsonValueKind.True, (int?)shown["chosen"] ?? 0, item));
            }
            return new ModdedLoad(missing, null, notes) { ChangedMods = changed, PlacesLater = placesLater, Map = map };
        }
        // (whatever a file nobody can foresee makes a reader do: the saved game itself is whole, and has to load)
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return new ModdedLoad([], $"the companion file cannot be read ({e.Message}); the game loads as a plain saved game");
        }
    }

    /// <summary>
    /// In a game played with mods that change items' type or weight (<paramref name="changed"/>: those items), the copies of the type
    /// and weight its members' pack stacks hold are refreshed from the items as the game knows them now (<see cref="GameState.Data"/>,
    /// the data layer with the mods), so the item behaves as the mod says (design note, question 5). Other items' copies, and every
    /// copy in a game without such a mod, stay as the .SAV holds them. Returns the number of stacks refreshed.
    /// </summary>
    // New code (no original): the divergence is registered where the game calls it, DarklandsGame.LoadSavedGame.
    public static int RefreshItemCopies(GameState state, IReadOnlySet<int> changed)
    {
        var refreshed = 0;
        if (changed.Count == 0)
        {
            return 0;
        }
        foreach (var member in state.Party.Slots)
        {
            var pack = member.Pack;
            for (var i = 0; i < pack.Count; i++)
            {
                var stack = pack[i];
                if (changed.Contains(stack.Code) && state.Item(stack.Code) is { } item && (stack.Type != item.Type || stack.Weight != item.Weight))
                {
                    pack[i] = stack with { Type = item.Type, Weight = item.Weight };
                    refreshed++;
                }
            }
        }
        return refreshed;
    }

    /// <summary>
    /// Whether <paramref name="json"/> is a companion file this program would use for <paramref name="sav"/>: readable, of a format it
    /// knows, carrying that very .SAV's SHA-256, and naming a mod. What the load screen marks (in the presets that draw clean). Never throws.
    /// </summary>
    public static bool IsCompanionOf(string json, byte[] sav)
    {
        try
        {
            if (JsonNode.Parse(json) is not JsonObject file || file["format"]?.GetValueKind() != JsonValueKind.Number || (int)file["format"]! > FormatWithMaps)
            {
                return false;
            }
            return string.Equals((string?)file["sha256"], Convert.ToHexString(SHA256.HashData(sav)), StringComparison.OrdinalIgnoreCase)
                && MarksFromJson(file["mods"]).Concat(MarksFromJson(file["playedWith"])).Any();
        }
        // (ArgumentException: a part that is there twice)
        catch (Exception e) when (e is InvalidOperationException or FormatException or JsonException or OverflowException or ArgumentException)
        {
            return false;
        }
    }

    // the parts of the file that only it has: without them nothing is lost with the file
    private static readonly string[] RememberedByMods = ["state", "maps", "newPlaces", "items", "saints", "formulae", "brews", "dungeon"];

    private static List<ModMark> MarksFromJson(JsonNode? list) =>
        list is JsonArray array
            ? array.OfType<JsonObject>()
                .Select(o => new ModMark((string?)o["id"] ?? "", (string?)o["name"] ?? (string?)o["id"] ?? "", (string?)o["version"] ?? "")
                {
                    Hash = (string?)o["hash"] ?? "",
                })
                .Where(m => m.Id.Length > 0)
                .ToList()
            : [];
}
