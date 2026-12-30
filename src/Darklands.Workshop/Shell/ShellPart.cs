using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Simulation.Mods;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Shell;

/// <summary>
/// One part of a mod in the shell's sidebar (WSUI-2; the review's §4.1): its key (how the shell, the problems and the tests name it),
/// its group heading, its words and icon, and the count beside it. The parts of a mod: Overview; Story (Cards, Quests and state, On
/// the road and at gates, City states); New in this mod (Places, Maps, Items, Saints, Enemy types, Potions); Changes to the game (one per
/// kind of record); Pictures and sounds. Without a mod (the game's records, read only) only the game's cards and records.
/// </summary>
/// <param name="Key">"overview", "cards", "state", "road", "cities", "new:item", "kind:enemy", "pictures", "sounds".</param>
/// <param name="Group">The heading the part is listed under ("" for the Overview, which has none).</param>
/// <param name="Count">The number beside it ("" for none): what the mod holds, or "8 changed" for a kind it changes.</param>
/// <param name="Changed">The part holds changes of the mod (a gold count).</param>
internal sealed record ShellPart(string Key, string Group, string Words, string Icon, string Count = "", bool Changed = false)
{
    public const string OverviewKey = "overview";
    public const string CardsKey = "cards";
    public const string StateKey = "state";
    public const string RoadKey = "road";
    public const string CitiesKey = "cities";

    /// <summary>The title of the page of the states cities and villages may be in, in the sidebar and everywhere else.</summary>
    public const string CitiesTitle = "City states";

    /// <summary>The road part's one title, in the sidebar, the problems panel, the page's heading and the guide (the newcomers' trip 4: it was named three ways).</summary>
    public const string RoadTitle = "On the road, at gates";

    /// <summary>The page of the maps the mod adds, each a world of its own (docs/MODS.md "A map of your own").</summary>
    public const string MapsKey = "maps";
    public const string PicturesKey = "pictures";
    public const string SoundsKey = "sounds";

    public const string StoryGroup = "Story";
    public const string NewGroup = "New in this mod";
    public const string ChangesGroup = "Changes to the game";
    public const string MediaGroup = "Pictures and sounds";
    public const string GameGroup = "The game";

    /// <summary>The key of a kind's part under Changes to the game ("kind:item").</summary>
    public static string KindKey(string word) => "kind:" + word;

    /// <summary>The key of the mod's new things of a kind ("new:item"), null for a kind a mod adds none of (cities, templates).</summary>
    public static string? NewKeyOf(string word) => NewThings.FirstOrDefault(n => n.Word == word) is { Word.Length: > 0 } n ? "new:" + n.Word : null;

    /// <summary>The kinds of things a mod adds, with their sidebar words and icons: places, items, saints, enemy types, potions.</summary>
    public static readonly IReadOnlyList<(string Word, string Words, string Icon, NewThing Thing)> NewThings =
    [
        ("place", "Places", "pin", NewThing.Places),
        ("item", "Items", "sword", NewThing.Items),
        ("saint", "Saints", "person", NewThing.Saints),
        ("enemy", "Enemy types", "shield", NewThing.EnemyTypes),
        ("formula", "Potions", "flask", NewThing.Potions),
    ];

    /// <summary>The kind of record a part shows (a "kind:" or "new:" part), or null.</summary>
    public RecordKind? Kind => Key.StartsWith("kind:", StringComparison.Ordinal) || Key.StartsWith("new:", StringComparison.Ordinal)
        ? RecordCatalogue.Kind(Key[(Key.IndexOf(':', StringComparison.Ordinal) + 1)..]) : null;

    /// <summary>The mod's new things a "new:" part lists, or null.</summary>
    public NewThing? Thing => Key.StartsWith("new:", StringComparison.Ordinal) ? NewThings.First(n => "new:" + n.Word == Key).Thing : null;

    /// <summary>
    /// The sidebar's parts as the mod stands (null: no mod, the game's records read only), with their counts: what the mod holds
    /// (its cards, state values and quests, encounters and menu lines, new things, pictures and sounds) and how many records of
    /// each kind it changes.
    /// </summary>
    public static IReadOnlyList<ShellPart> Of(RecordsProject? project, ModContents? contents)
    {
        static string N(int n) => n == 0 ? "" : n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var kinds = RecordCatalogue.Kinds.Where(k => k.Word != "enemy-template").ToList();
        if (project is null)
        {
            var game = new List<ShellPart> { new(CardsKey, GameGroup, "Cards", "list") };
            game.AddRange(RecordCatalogue.Kinds.Select(k => new ShellPart(KindKey(k.Word), GameGroup, k.Title, IconOf(k.Word))));
            return game;
        }
        var c = contents ?? ModContents.Empty;
        var parts = new List<ShellPart>
        {
            new(OverviewKey, "", "Overview", "home"),
            // the cards as the card editor holds them, marked while changed and not saved
            new(CardsKey, StoryGroup, "Cards", "cards", N(project.ModCardList.Count), project.CardsChanged),
            new(StateKey, StoryGroup, "Quests and state", "book", c.Quests + c.Values == 0 ? "" : $"{c.Quests} · {c.Values}"),
            new(RoadKey, StoryGroup, RoadTitle, "road", N(c.Encounters)),
            new(CitiesKey, StoryGroup, CitiesTitle, "flag", N(CardEditor.StoryWays.CityStates(project.Story).Count)),
        };
        parts.AddRange(NewThings.Select(n => new ShellPart("new:" + n.Word, NewGroup, n.Words, n.Icon, N(n.Thing switch
        {
            NewThing.Items => project.AddedItems.Count,
            NewThing.Saints => project.AddedSaints.Count,
            NewThing.EnemyTypes => project.AddedEnemies.Count,
            NewThing.Places => project.AddedPlaces.Count,
            _ => project.AddedPotions.Count,
        }))));
        // a map of the mod's own is a world of places: after the places the mod adds to the game's map
        parts.Insert(parts.FindIndex(p => p.Key == "new:place") + 1, new ShellPart(MapsKey, NewGroup, "Maps", "map", N(project.MapIds.Count)));
        foreach (var kind in kinds.Where(k => k.CanPatch))
        {
            var changed = project.ChangedRecords(kind);
            parts.Add(new ShellPart(KindKey(kind.Word), ChangesGroup, kind.Title, IconOf(kind.Word), changed == 0 ? "" : $"{changed} changed", changed > 0));
        }
        parts.Add(new ShellPart(PicturesKey, MediaGroup, "Pictures", "image", N(c.Pictures)));
        parts.Add(new ShellPart(SoundsKey, MediaGroup, "Sounds", "music", N(c.Sounds)));
        return parts;
    }

    /// <summary>The icon of a kind of record in the sidebar.</summary>
    public static string IconOf(string word) => word switch
    {
        "item" => "sword",
        "city" => "castle",
        "place" => "pin",
        "formula" => "flask",
        "saint" => "person",
        "enemy" => "shield",
        _ => "list",
    };
}

/// <summary>What a mod holds besides its records, counted for the sidebar and the Overview (read from its folder).</summary>
internal sealed record ModContents(int Cards, int Quests, int Values, int Encounters, int Pictures, int Sounds)
{
    /// <summary>Nothing: a new mod.</summary>
    public static readonly ModContents Empty = new(0, 0, 0, 0, 0, 0);

    /// <summary>The states it declares for cities and villages.</summary>
    public int CityStates { get; init; }

    /// <summary>Counts what the mod's folder holds (its cards, quests and values, encounters and menu lines, pictures, sounds).</summary>
    public static ModContents Of(RecordsProject project)
    {
        try
        {
            var (state, quests, cards) = project.Declared();
            var media = MediaPage.ModMedia.Read(project.Folder);
            var mod = ModFolder.From(ModFolders.Read(project.Folder));
            return new ModContents(cards.Count, quests.Count, state.Count, mod.Encounters.Count + mod.MapEvents.Count + mod.Events.Count + project.Attachments().Attachments.Count,
                media.Pictures.Count, media.Sounds.Count) { CityStates = mod.CityStates.Count };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException)
        {
            // a mod's file half written by another program: the counts wait for the next look
            return Empty;
        }
    }

    /// <summary>The mod holds nothing yet: no cards, quests, values, encounters, city states, pictures or sounds.</summary>
    public bool IsEmpty => this == Empty;

    /// <summary>
    /// The mod holds nothing at all yet: no record changed, nothing new, nothing in its folder. The game would leave it out; the
    /// Workshop says so on the Overview as the first thing to do instead of as a mistake (the review: a new mod does not warn about
    /// itself).
    /// </summary>
    public static bool HoldsNothing(RecordsProject project) =>
        project.Patches.Count == 0 && project.AddedItems.Count + project.AddedEnemies.Count + project.AddedSaints.Count + project.AddedPotions.Count + project.AddedPlaces.Count + project.MapIds.Count == 0
        && Of(project).IsEmpty;
}
