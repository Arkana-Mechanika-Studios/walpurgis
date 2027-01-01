using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Formats.Exe;
using Darklands.Content.Records;
using Darklands.Core.Battles;
using Darklands.Core.Items;
using Darklands.Core.Rules;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// A mod being made on the Records page (release 1.3 step 2, beta): its folder, its mod.json, and the record fields it sets. The
/// page edits the values here; <see cref="Save"/> writes them into the mod's records/items.json, records/cities.json and
/// records/enemies.json, in the form the game reads (RecordPatchFiles). An enemy type's record changes every variant of its kind's
/// sheets, or the one it names (<see cref="Variant"/>). The mod's new items (release 1.3 R5: a game item, its stand-in, under the mod's
/// own name and fields) are kept beside the fields and written into the same items.json. It never writes into the game folder and never
/// copies a game file into the mod.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsProject
{
    // the fields the mod sets: (kind, record, field) → value
    private readonly Dictionary<(string Kind, int Index, string Field), long> _values = [];

    // the one variant an enemy type's record changes (absent: every variant of its kind)
    private readonly Dictionary<(string Kind, int Index), int> _variants = [];

    // the items the mod adds (release 1.3 R5), in its file's order
    private readonly List<NewItem> _newItems = [];

    private RecordsProject(string folder, GameData game)
    {
        Folder = folder;
        Game = game.Original;
    }

    /// <summary>The mod's folder (its name is the mod's id).</summary>
    public string Folder { get; }

    /// <summary>The mod's id: its folder's name.</summary>
    public string Id => Path.GetFileName(Path.TrimEndingDirectorySeparator(Folder));

    /// <summary>The game's records without mods: the values a field goes back to.</summary>
    public GameData Game { get; }

    /// <summary>The mod's name and version as its mod.json says them (the id when it has no name).</summary>
    public (string Name, string Version, string Description) About
    {
        get
        {
            var mod = ModFolder.From(ModFolders.Read(Folder));
            return (mod.Source.Name, mod.Source.Version, mod.Description);
        }
    }

    /// <summary>
    /// What the Overview lists to do before sharing about the mod's own words while they are a new mod's placeholders (they do not stop the mod): a
    /// description still the placeholder or empty, and no author. The packed README.txt begins with the description.
    /// </summary>
    public IReadOnlyList<string> AboutNotes()
    {
        var about = ModManifestAbout.Read(Folder);
        var notes = new List<string>();
        if (about.Description.Trim().Length == 0 || about.Description.Trim() == ModManifestAbout.PlaceholderDescription)
        {
            notes.Add("the mod's description is still to be written (About this mod, on the Overview): the packed README.txt begins with it");
        }
        if (about.Authors.Count == 0)
        {
            notes.Add("the mod names no author (About this mod, on the Overview)");
        }
        return notes;
    }

    /// <summary>What the mod's record files held when they were opened and could not be read (they are kept until saved over).</summary>
    public IReadOnlyList<RecordFinding> OpenFindings { get; private set; } = [];

    /// <summary>Opens a mod folder (one with a mod.json): the fields its record files set (those the check accepts).</summary>
    public static RecordsProject Open(string folder, GameData game)
    {
        var project = new RecordsProject(Path.GetFullPath(folder), game);
        // (before anything is read of them: what is written there from now on is another program's)
        project._texts = project.ReadTexts();
        var files = RecordPatchFiles.Read(project.Folder, project.Game, project.Id);
        // an older mod's weapon or armour named after a game item fights with that item's numbers: the page shows them, and saving
        //   writes them out (KINDS-Q1, KINDS-W1), so the item fights exactly as before
        project.Restore(project.StateOf(files));
        project.OpenFindings = files.Findings;
        project._toWrite.UnionWith(RecordPatchFiles.PatchableKinds
            .Where(k => k.Word == "item" && !files.NewItems.SequenceEqual(project._newItems)).Select(k => k.Word));
        // its cards, for the card editor (WORKSHOP-1)
        project.ReadCards();
        project.StartHistory();
        foreach (var kind in RecordPatchFiles.PatchableKinds)
        {
            project.NoteMistake(kind, files.Findings);
        }
        return project;
    }

    /// <summary>
    /// Makes a new mod in <paramref name="folder"/> (made if missing; an existing one must be empty: <see cref="NewFolderProblem"/>):
    /// a spec-1 mod.json (mod spec §3.1, release 1.3 L1) with its id (the folder's name, which must be one: 3 to 40 lowercase letters,
    /// digits or '-'), its name, version 1.0.0, a description to fill in (<see cref="ModManifestAbout.PlaceholderDescription"/>), no
    /// author or licence yet (the page's About sets them), the program versions it runs on (from 1.3 to before 2.0) and its
    /// kinds, none yet (what the pages add to the mod adds its kind: <see cref="ModManifestKinds"/>). The file is written with readable
    /// characters (">=1.3.0 &lt;2.0.0", not "\u003E=1.3.0 \u003C2.0.0").
    /// </summary>
    public static RecordsProject Create(string folder, string name, GameData game)
    {
        var id = Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)));
        if (!ModInfo.IsValidId(id))
        {
            throw new IOException($"\"{id}\" cannot be a mod's id, and a mod's folder is named as its id: choose a folder named with 3 to 40 lowercase letters, digits or '-' (as wayside-shrine)");
        }
        if (ModInfo.IsGamesOwnWord(id))
        {
            throw new IOException($"the word \"{id}\" is kept for the game itself, so no mod may have it as its id: name the folder otherwise (as {NewModDialog.ProposedId(id)})");
        }
        if (NewFolderProblem(folder) is { } problem)
        {
            throw new IOException(problem);
        }
        Directory.CreateDirectory(folder);
        var manifest = Path.Combine(folder, ModFolders.ManifestName);
        var json = new JsonObject
        {
            ["spec"] = ModInfo.LatestSpec,
            ["id"] = id,
            ["name"] = string.IsNullOrWhiteSpace(name) ? id : name.Trim(),
            ["version"] = "1.0.0",
            ["description"] = ModManifestAbout.PlaceholderDescription,
            ["authors"] = new JsonArray(),
            ["licence"] = "",
            ["engine"] = $">={ModOrder.FirstSpec1Release} <2.0.0",
            ["kinds"] = new JsonArray(),
        };
        File.WriteAllText(manifest, json.ToJsonString(ModManifestAbout.Written) + "\n");
        return Open(folder, game);
    }

    /// <summary>
    /// Why a new mod cannot be made in <paramref name="folder"/>, in words, or null: it may not exist yet or be empty. A folder that
    /// holds a mod.json is a mod already; one whose folders hold mod.json files is a folder of mods (the game's mods folder itself,
    /// whose mod.json would sit beside the other mods: rough spot 2 of the 1.3 dry run); any other file means the folder is someone's.
    /// </summary>
    public static string? NewFolderProblem(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }
        if (File.Exists(Path.Combine(folder, ModFolders.ManifestName)))
        {
            return $"{folder} already holds a mod: open it with Open mod… instead";
        }
        if (Directory.EnumerateDirectories(folder).Any(d => File.Exists(Path.Combine(d, ModFolders.ManifestName))))
        {
            return $"{folder} holds mods (it is a mods folder): a new mod goes in a folder of its own inside it";
        }
        if (Directory.EnumerateFileSystemEntries(folder).Any())
        {
            return $"{folder} is not empty: a new mod needs a new or empty folder";
        }
        return null;
    }

    /// <summary>The value the mod gives a field, or null when it leaves the game's.</summary>
    public long? Value(RecordKind kind, int index, RecordField field) =>
        _values.TryGetValue((kind.Word, index, field.Name), out var value) ? value : null;

    /// <summary>The game's own value of a field (read from the player's files): for an enemy, on the variant the record changes (the first for every variant).</summary>
    public long GameValue(RecordKind kind, int index, RecordField field) => kind.Read(Game, index, field, Variant(kind, index));

    /// <summary>The one variant of an enemy's kind the record changes (1 the first), or null: every variant (and every other kind).</summary>
    public int? Variant(RecordKind kind, int index) => _variants.TryGetValue((kind.Word, index), out var v) ? v : null;

    /// <summary>
    /// Makes an enemy type's record change one variant of its kind (1..its variants), or every variant (null). The values set stay,
    /// now made on that variant; one equal to the game's value there is left out. Refused, with the reason, for a variant the kind lacks.
    /// </summary>
    public string? SetVariant(RecordKind kind, int index, int? variant)
    {
        AboutToChange();
        if (variant is { } v && (kind.File?.Sheets is null || v < 1 || v > kind.Variants(Game, index)))
        {
            return kind.File?.Sheets is null ? $"the {kind.Title.ToLowerInvariant()} have no variants" : $"this enemy's kind has variants 1 to {kind.Variants(Game, index)}";
        }
        if (Variant(kind, index) == variant)
        {
            return null;
        }
        if (variant is { } chosen)
        {
            _variants[(kind.Word, index)] = chosen;
        }
        else
        {
            _variants.Remove((kind.Word, index));
        }
        foreach (var key in _values.Keys.Where(k => k.Kind == kind.Word && k.Index == index).ToList())
        {
            if (_values[key] == GameValue(kind, index, kind.Field(key.Field)!))
            {
                _values.Remove(key);
            }
        }
        Recorded(variant is { } one ? $"{kind.Title} {index}: changes variant {one}" : $"{kind.Title} {index}: changes every variant");
        return null;
    }

    /// <summary>
    /// Sets a field to <paramref name="value"/>, or back to the game's value (null, or the game's own value: the mod then leaves
    /// the field out). A value out of the field's range is refused with the reason.
    /// </summary>
    public string? Set(RecordKind kind, int index, RecordField field, long? value)
    {
        AboutToChange();
        var spot = field.Spot ?? throw new InvalidOperationException($"{field.Name} cannot be changed by a mod");
        if (value is { } v && (v < spot.Min || v > spot.Max))
        {
            return $"{field.Label} must be from {spot.Show(spot.Min)} to {spot.Show(spot.Max)}";
        }
        // an item on an enemy's sheet: one the game has, whose type the sheet can hold
        if (spot.IsItem && value is { } item && item >= 0 && RecordPatchFiles.ItemProblem(Game, (int)item) is { } problem)
        {
            return $"{field.Label}: {problem}";
        }
        var key = (kind.Word, index, field.Name);
        var before = _values.TryGetValue(key, out var old) ? old : (long?)null;
        if (value is null || value == GameValue(kind, index, field))
        {
            _values.Remove(key);
        }
        else
        {
            _values[key] = value.Value;
        }
        var after = _values.TryGetValue(key, out var now) ? now : (long?)null;
        if (before != after)
        {
            var game = GameValue(kind, index, field);
            Recorded($"{field.Label} {spot.Show(before ?? game)} → {spot.Show(after ?? game)}");
        }
        return null;
    }

    /// <summary>
    /// The game's records with the mod's changes laid over them, as the game will read them (the page's view of an enemy's sheet as
    /// the battle's information screen shows it). Not saved first: the values the page holds.
    /// </summary>
    public GameData Layered => GameData.With(Game.Files, [new ModRecords(Id, About.Name, About.Version, Patches) { NewItems = _newItems, NewEnemies = _newEnemies, NewSaints = _newSaints, NewPotions = _newPotions, NewPlaces = LaidPlaces }]);

    /// <summary>True when the mod sets any field of the record.</summary>
    public bool Changes(RecordKind kind, int index) => _values.Keys.Any(k => k.Kind == kind.Word && k.Index == index);

    /// <summary>
    /// A bulk change (design note, question 4): each record's field becomes its game value changed by <paramref name="percent"/>
    /// (rounded to a whole number, kept within the field's range). The file gets the resulting values, one per record. Returns
    /// how many records it changed.
    /// </summary>
    public int ChangeBy(RecordKind kind, IEnumerable<int> records, RecordField field, double percent)
    {
        var rows = PreviewChangeBy(kind, records, field, percent);
        // one step of the undo history for the whole change (WSUI-6)
        return InOneStep($"Change many: {field.Label} {Percent(percent)}% on {Counted.Of(rows.Count, "record")}", () =>
        {
            var changed = 0;
            foreach (var row in rows)
            {
                var before = Value(kind, row.Index, field);
                Set(kind, row.Index, field, row.New);
                changed += Value(kind, row.Index, field) != before ? 1 : 0;
            }
            return changed;
        });
    }

    /// <summary>
    /// What <see cref="ChangeBy"/> would do, record by record, without doing it (WSUI-5's preview): each record's value now (the
    /// mod's, else the game's), its game value, and the value it would get: the game's changed by <paramref name="percent"/>,
    /// rounded, kept within the field's range.
    /// </summary>
    public IReadOnlyList<(int Index, long Now, long Game, long New)> PreviewChangeBy(RecordKind kind, IEnumerable<int> records, RecordField field, double percent)
    {
        var spot = field.Spot!;
        return [.. records.Select(index =>
        {
            var game = GameValue(kind, index, field);
            var value = Math.Clamp((long)Math.Round(game * (1 + percent / 100), MidpointRounding.AwayFromZero), spot.Min, spot.Max);
            return (index, Value(kind, index, field) ?? game, game, value);
        })];
    }

    // "+10", "-25", "+2.5": a percentage as Change many says it
    private static string Percent(double percent) => percent.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);

    /// <summary>How many records of <paramref name="kind"/> the mod changes (the sidebar's "8 changed").</summary>
    public int ChangedRecords(RecordKind kind) => _values.Keys.Where(k => k.Kind == kind.Word).Select(k => k.Index).Distinct().Count();

    /// <summary>How many fields of record <paramref name="index"/> the mod changes (the list's "● 8 fields").</summary>
    public int ChangedFields(RecordKind kind, int index) => _values.Keys.Count(k => k.Kind == kind.Word && k.Index == index);

    /// <summary>The changes as patches, in kind, record and field order.</summary>
    public IReadOnlyList<RecordPatch> Patches => PatchesOf(Current());

    // a moment's changes as patches
    private static IReadOnlyList<RecordPatch> PatchesOf(RecordsState state) => [.. state.Values.Select(v => new RecordPatch(v.Key.Kind, v.Key.Index, v.Key.Field, v.Value)
        { Variant = state.Variants.TryGetValue((v.Key.Kind, v.Key.Index), out var variant) ? variant : null })
        .OrderBy(p => p.Kind, StringComparer.Ordinal).ThenBy(p => p.Index).ThenBy(p => p.Field, StringComparer.Ordinal)];

    /// <summary>The items the mod adds (release 1.3 R5), in its file's order: numbered 200 on in the game, in load order.</summary>
    public IReadOnlyList<NewItem> AddedItems => _newItems;

    /// <summary>
    /// Adds a new item of <paramref name="kind"/>, named <paramref name="name"/> (STANDIN-1): a saved game holds the kind's plain item;
    /// a weapon or armour starts with the plain item's fighting numbers, to change. Its id is the mod's id and the name in lower case
    /// with hyphens (<c>wayside-shrine:pilgrim-badge</c>), numbered when another has it. Returns the item, or why it was refused (the
    /// check's words): an item the game would not take is never added.
    /// </summary>
    public (NewItem? Item, string? Refused) AddNewItem(string name, ItemKind kind)
    {
        ArgumentNullException.ThrowIfNull(kind);
        return kind.Row is { } row ? AddNewItem(name, row.PlainItem, kind) : (null, $"no kind \"{kind}\"");
    }

    /// <summary>
    /// Adds a new item standing in as game item <paramref name="standIn"/> (the older way, KINDS-Q1: the item gets that item's kind and
    /// numbers, and saved games hold that item), named <paramref name="name"/>. Returns the item, or why it was refused.
    /// </summary>
    public (NewItem? Item, string? Refused) AddNewItem(string name, int standIn) => AddNewItem(name, standIn,
        standIn >= 0 && standIn < Game.Original.World.Items.Items.Count ? ItemKinds.OfStandIn(Game.Original.World.Items.Items[standIn]) : null);

    private (NewItem? Item, string? Refused) AddNewItem(string name, int standIn, ItemKind? kind)
    {
        AboutToChange();
        name = name.Trim();
        var plain = new string([.. name.ToLowerInvariant().Where(ch => ch is not ('\'' or '’')).Select(ch => char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) ? ch : '-')]);
        plain = string.Join('-', plain.Split('-', StringSplitOptions.RemoveEmptyEntries));
        if (plain.Length == 0 || !char.IsAsciiLetterLower(plain[0]))
        {
            plain = "item-" + plain;
        }
        var local = plain;
        for (var n = 2; _newItems.Any(i => i.LocalName == local); n++)
        {
            local = $"{plain}-{n.ToString(CultureInfo.InvariantCulture)}";
        }
        var item = WithStandInNumbers(new NewItem($"{Id}:{local}", standIn, name) { Kind = kind });
        if (NewItems.Problems(item) is { Count: > 0 } problems)
        {
            return (null, problems[0].Where + ": " + problems[0].Message);
        }
        if (_newItems.Count >= NewItems.MaxCount)
        {
            return (null, $"a mod adds {NewItems.MaxCount.ToString(CultureInfo.InvariantCulture)} new items at most");
        }
        _newItems.Add(item);
        Recorded($"New item {item.Name}");
        return (item, null);
    }

    /// <summary>
    /// Sets a field of new item <paramref name="id"/> to the text typed: the stand-in ("item:60" or 60), the name, the short name, a
    /// number for value, weight, quality and rarity, true or false for notTraded; empty: the stand-in's (for the stand-in and the name,
    /// which have none, refused). Returns why it was refused (the check's words), or null.
    /// </summary>
    public string? SetNewItem(string id, string field, string text)
    {
        AboutToChange();
        var at = _newItems.FindIndex(i => i.Id == id);
        if (at < 0)
        {
            return $"the mod adds no item {id}";
        }
        var item = _newItems[at];
        text = text.Trim();
        var empty = text.Length == 0;
        int? Number() => empty ? null : Parse(text) is { } v && v is >= int.MinValue and <= int.MaxValue ? (int)v : throw new FormatException();
        NewItem changed;
        try
        {
            changed = field switch
            {
                NewItems.StandInField when !empty => item with { StandIn = (int)(Parse(text.StartsWith("item:", StringComparison.Ordinal) ? text[5..] : text) ?? throw new FormatException()) },
                NewItems.NameField when !empty => item with { Name = text },
                NewItems.ShortNameField => item with { ShortName = empty ? null : text },
                NewItems.ValueField => item with { Value = Number() },
                NewItems.WeightField => item with { Weight = Number() },
                NewItems.QualityField => item with { Quality = Number() },
                NewItems.RarityField => item with { Rarity = Number() },
                NewItems.NotTradedField => item with { NotTraded = empty ? null : bool.Parse(text) },
                NewItems.KindField when !empty => OfKind(item, text),
                StartFromField when !empty => StartFrom(item, (int)(Parse(text.StartsWith("item:", StringComparison.Ordinal) ? text[5..] : text) ?? throw new FormatException())),
                NewWeapon.AnimationField => item with { Animation = empty ? null : (int)(Parse(text.StartsWith("item:", StringComparison.Ordinal) ? text[5..] : text) ?? throw new FormatException()) },
                NewWeapon.ProtectionField => item with { Protection = Number() },
                _ when NewWeapon.Fields.Contains(field) => item with { Weapon = (item.Weapon ?? new NewWeapon(1, 25, 1, 1, 0, 1, 1)).With(field, Number()) },
                ShopsStockField => item with { Shops = empty ? null : (item.Shops ?? new ShopOffer(false, Dealing(item), [])) with { Always = text == NewShops.Always } },
                ShopsAtField => item with { Shops = (item.Shops ?? new ShopOffer(false, [], [])) with { At = [.. Words(text)] } },
                ShopsCitiesField => item with { Shops = (item.Shops ?? new ShopOffer(false, Dealing(item), [])) with { Cities = [.. Words(text).Select(City)] } },
                NewItems.StandInField or NewItems.NameField or NewItems.KindField or StartFromField => throw new ArgumentException($"a new item needs its {field}"),
                _ => throw new ArgumentException($"a new item has no field \"{field}\""),
            };
        }
        catch (FormatException)
        {
            return field == NewItems.NotTradedField ? "type true or false" : field == ShopsCitiesField ? "name cities by number, as 3, 12" : "type a whole number";
        }
        catch (ArgumentException e)
        {
            return e.Message;
        }
        if (NewItems.Problems(changed) is { Count: > 0 } problems)
        {
            return problems[0].Message;
        }
        _newItems[at] = changed;
        Recorded($"{changed.Name}: {field}");
        return null;
    }

    /// <summary>The page's own words for SetNewItem: copy a game item's fighting numbers, and the three parts of "shops".</summary>
    public const string StartFromField = "startFrom", ShopsStockField = "shops.stock", ShopsAtField = "shops.at", ShopsCitiesField = "shops.cities";

    /// <summary>The game's weapon and armour tables (the executable's), whose numbers a new weapon or armour starts from.</summary>
    public CombatTables Tables => _tables ??= CombatTablesReader.Read(DarklandsExecutable.Load(Game.Files));

    private CombatTables? _tables;

    /// <summary>The numbers game item <paramref name="code"/> fights with, in a new weapon's words (the tables of its type).</summary>
    public NewWeapon WeaponNumbersOf(int code)
    {
        var record = Game.Original.World.Items.Items[code];
        return NewWeapon.FromTables(WeaponNumbers.FromTables(Tables, record.Type), ItemKinds.OfRecord(record) is { } kind && ItemKinds.IsMissile(kind));
    }

    /// <summary>The protection game armour <paramref name="code"/> gives (the armour table's of its type).</summary>
    public int ProtectionOf(int code) => Tables.ArmourValue(Game.Original.World.Items.Items[code].Type);

    /// <summary>The kinds of shop that deal in the item: in its save item's kind bits (the kind's plain item, or its stand-in).</summary>
    public IReadOnlyList<string> Dealing(NewItem item) => ShopKinds.Dealing(ItemKinds.BitsOf(Game.Original.World.Items.Items[item.StandIn]));

    // a weapon or armour without numbers of its own takes its save item's (the numbers it fought with anyway); other kinds none
    private NewItem WithStandInNumbers(NewItem item) => item.Kind?.Kind switch
    {
        ItemKinds.Weapon when item.Weapon is null => item with { Weapon = WeaponNumbersOf(item.StandIn) },
        ItemKinds.Armour when item.Protection is null => item with { Protection = ProtectionOf(item.StandIn) },
        _ => item,
    };

    // the item made another kind: its save item is the kind's plain item, its numbers the plain item's, its animation its own, and it
    //   keeps only the shops that deal in the new kind
    private NewItem OfKind(NewItem item, string text)
    {
        var parts = text.Split('/', 2);
        var kind = new ItemKind(parts[0], parts.Length > 1 ? parts[1] : "");
        if (kind.Row is not { } row)
        {
            throw new ArgumentException($"no kind \"{text}\": {ItemKinds.KindList}");
        }
        var changed = WithStandInNumbers(item with { Kind = kind, StandIn = row.PlainItem, Weapon = null, Protection = null, Animation = null });
        if (changed.Shops is { } shops)
        {
            var dealing = Dealing(changed);
            var at = shops.At.Where(dealing.Contains).ToList();
            changed = changed with { Shops = at.Count > 0 ? shops with { At = at } : dealing.Count > 0 ? shops with { At = dealing } : null };
        }
        return changed;
    }

    // a weapon's or armour's numbers copied from game item `code` (the page's "Start from", which lists the game items of the item's
    //   kind; design §3.4): the numbers, a weapon's animation (the game item's, when not its plain item's), and the value, weight and
    //   rarity the item leaves empty
    private NewItem StartFrom(NewItem item, int code)
    {
        var game = Game.Original.World.Items.Items[code];
        var copied = item.Kind?.Kind switch
        {
            ItemKinds.Weapon => item with { Weapon = WeaponNumbersOf(code), Animation = game.Type == Game.Original.World.Items.Items[item.StandIn].Type ? null : code },
            ItemKinds.Armour => item with { Protection = ProtectionOf(code) },
            _ => throw new ArgumentException("only a weapon or armour has fighting numbers to start from"),
        };
        return copied with { Value = item.Value ?? game.Value, Weight = item.Weight ?? game.Weight, Rarity = item.Rarity ?? game.Rarity };
    }

    // words typed in a list: "artificer, monastery" or "city:3 12"
    private static IEnumerable<string> Words(string text) =>
        text.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static int City(string word) =>
        int.TryParse(word.StartsWith("city:", StringComparison.Ordinal) ? word[5..] : word, NumberStyles.None, CultureInfo.InvariantCulture, out var city)
            ? city : throw new FormatException();

    /// <summary>
    /// Takes new item <paramref name="id"/> out of the mod (saved games that hold it keep its stand-in). Returns why not: the mod still names
    /// it, or has none; null: it is out.
    /// </summary>
    public string? RemoveNewItem(string id) => TakeOut(_newItems, i => i.Id == id, "item", "item", id, i => i.Name);

    // a new record taken out of its list, unless something in the mod names it (StoryNames.OfRecord): the game would then leave the mod out
    private string? TakeOut<T>(List<T> all, Predicate<T> isIt, string kind, string what, string id, Func<T, string> name)
    {
        AboutToChange();
        var at = all.FindIndex(isIt);
        if (at < 0)
        {
            return $"The mod has no new {what} “{id}”.";
        }
        if (CardEditor.StoryNames.OfRecord(kind, id, _story, _cards, _newSaints) is { Count: > 0 } named)
        {
            return $"The mod still names {(name(all[at]) is { Length: > 0 } called ? called : id)}, in {CardEditor.StoryNames.Listed(named)}. Change that first.";
        }
        all.RemoveAt(at);
        Recorded($"Removed the new {what} {id}");
        return null;
    }

    /// <summary>
    /// Writes the changes into the mod's record files (one per kind; a kind it no longer changes gets an empty file if it had one) and
    /// the cards, when they changed, into mod.json (the rest of it kept as written: ModCards.Write). A kind whose file says already what is
    /// held keeps it as it is, with its author's comments. What another program changed meanwhile is read first; what was changed there and
    /// here is not written over: it throws with the words why.
    /// </summary>
    public void Save()
    {
        AboutToChange();
        // (both refuse before anything is written)
        FilesMayBeWritten();
        MapsMayBeWritten();
        // (told by what was saved last: before any of it is written)
        GiveUpIds();
        // (the maps first: it is their files that are most often open in another program, and then nothing is written; and their tiles before
        //   their texts, which name the folder. When those cannot be written, the tiles are as they were)
        WriteTiles(DateTime.Now);
        try
        {
            WriteMaps();
        }
        catch (IOException)
        {
            TilesBack();
            throw;
        }
        var held = Current();
        foreach (var kind in RecordPatchFiles.PatchableKinds.Where(k => _toWrite.Contains(k.Word) || !SameKind(held, _disk, k)))
        {
            NotChangedSince(NameOf(kind));
            Wrote(NameOf(kind), WriteRecords(kind, held), state => WithKind(state, held, kind));
            _mistakes.Remove(NameOf(kind));
            _toWrite.Remove(kind.Word);
        }
        WriteCards();
        // a spec-1 mod.json names the kinds the mod now holds (records, once it changes one)
        var asKnown = ReadText(ModFolders.ManifestName) == _texts.GetValueOrDefault(ModFolders.ManifestName);
        ModManifestKinds.Sync(Folder, out var withKinds);
        if (asKnown && withKinds is not null)
        {
            Wrote(ModFolders.ManifestName, withKinds, state => state);
        }
        PutMapsAside(DateTime.Now);
        _unfinished = false;
        Saved();
        OpenFindings = [.. OpenFindings.Where(f => _mistakes.ContainsKey(f.File))];
    }

    // what was taken out of the files since the mod was opened, with its comments: an Undo brings both back
    private readonly KeptJson.TakenOut _takenOut = new();
    private readonly Dictionary<string, RecordFileText.TakenOut> _takenOutOf = new(StringComparer.Ordinal);

    // a kind's file with what was changed here. Where its author wrote in it, his comments and layout stay as they are; one that is as the
    //   Workshop wrote it is written by the Workshop again, in its own order. Returns its text
    private string? WriteRecords(RecordKind kind, RecordsState held)
    {
        var path = RecordPatchFiles.PathOf(Folder, kind);
        string Text(RecordsState state) => RecordPatchFiles.Text(kind, PatchesOf(state).Where(p => p.Kind == kind.Word), kind.Word == "item" ? state.Items : [],
            kind.Word == "enemy" ? state.Enemies : [], kind.Word == "saint" ? state.Saints : [], kind.Word == "formula" ? state.Potions : []);
        // (one read in an older form is written anew)
        if (!_toWrite.Contains(kind.Word) && _texts.GetValueOrDefault(NameOf(kind)) is { } there && there.ReplaceLineEndings("\n") != Text(_disk)
            && RecordFileText.Changed(there, Text(_disk), Text(held), TakenOutOf(kind)) is { } text)
        {
            var marked = File.ReadAllBytes(path).AsSpan().StartsWith(Encoding.UTF8.Preamble);
            File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: marked));
            var files = RecordPatchFiles.Read(Folder, Game, Id);
            if (files.Findings.All(f => f.File != NameOf(kind)) && SameKind(StateOf(files), held, kind))
            {
                return text;
            }
        }
        // (nor is it kept when it would not say what is held: it has a mistake that is to be written over)
        return RecordPatchFiles.Write(Folder, kind, Patches, _newItems, _newEnemies, _newSaints, _newPotions);

        RecordFileText.TakenOut TakenOutOf(RecordKind of) => _takenOutOf.TryGetValue(of.Word, out var taken) ? taken : _takenOutOf[of.Word] = new();
    }

    /// <summary>True when the mod's record files on disk read back as exactly the fields the page holds (and read without a finding).</summary>
    public bool SavedFilesMatch()
    {
        var files = RecordPatchFiles.Read(Folder, Game, Id);
        var (patches, findings, newItems) = files;
        return findings.Count == 0 && patches.OrderBy(p => p.Kind, StringComparer.Ordinal).ThenBy(p => p.Index).ThenBy(p => p.Field, StringComparer.Ordinal)
            .SequenceEqual(Patches) && newItems.SequenceEqual(_newItems) && SameEnemies(files.NewEnemies, _newEnemies)
            && SameSaints(files.NewSaints, _newSaints) && SamePotions(files.NewPotions, _newPotions) && SavedCardsMatch() && SavedMapsMatch();
    }

    /// <summary>
    /// The finding of a mod that holds nothing yet (no card, no record changed, nothing new): the game leaves it out. The Workshop
    /// shows it on the Overview as the first thing to do, not as a mistake of a mod just made.
    /// </summary>
    internal const string HoldsNothing = "the mod has no cards and changes no record: the game would not play it";

    /// <summary>
    /// The game's own check of the mod as it is on disk (save first): its mod.json, its id (a kind word is reserved, as are the
    /// words of the record ids) and its record files, as the game reads them when it starts with the mod. Empty: the game plays it.
    /// </summary>
    public IReadOnlyList<RecordFinding> Check()
    {
        var findings = new List<RecordFinding>();
        var mod = ModFolder.From(ModFolders.Read(Folder));
        // (what is wrong on a map of the mod's own is told below, at its place on the map)
        findings.AddRange(mod.Problems.Where(p => !SaysMapFinding(mod, p)).Select(p =>
            new RecordFinding(ModFolders.ManifestName, "", p.StartsWith(Id + ": ", StringComparison.Ordinal) ? p[(Id.Length + 2)..] : p)));
        if (RecordCatalogue.Kind(Id) is not null)
        {
            findings.Add(new RecordFinding(ModFolders.ManifestName, "", $"the folder's name \"{Id}\" is a kind of record, which no mod may take as its id; rename the folder"));
        }
        findings.AddRange(RecordPatchFiles.Read(Folder, Game, Id).Findings);
        // a card that names a new item the mod does not add (the game leaves such a mod out, unless another played mod adds it)
        foreach (var named in mod.NewItemsNamed.Where(n => ItemCodeAlone(n) is null))
        {
            findings.Add(new RecordFinding(ModFolders.ManifestName, named, "the cards name this new item, which the mod does not add: the game plays the mod only with a mod that adds it"));
        }
        // and a new enemy type (release 1.3 R5a)
        foreach (var named in mod.NewRecordsNamed.Where(n => n.Kind == "enemy" && _newEnemies.All(e => e.Id != n.Id)))
        {
            findings.Add(new RecordFinding(ModFolders.ManifestName, named.Id, "the cards name this new enemy type, which the mod does not add: the game plays the mod only with a mod that adds it"));
        }
        // and a new saint (release 1.3 R5b)
        foreach (var named in mod.NewRecordsNamed.Where(n => n.Kind == "saint" && _newSaints.All(s => s.Id != n.Id)))
        {
            findings.Add(new RecordFinding(ModFolders.ManifestName, named.Id, "the cards name this new saint, which the mod does not add: the game plays the mod only with a mod that adds it"));
        }
        // and a new potion's formula (release 1.3 R5c)
        foreach (var named in mod.NewRecordsNamed.Where(n => n.Kind == "formula" && FormulaAlone(n.Id) is null))
        {
            findings.Add(new RecordFinding(ModFolders.ManifestName, named.Id, "the cards name this new potion, which the mod does not add: the game plays the mod only with a mod that adds it"));
        }
        // and a new place (docs/MODS.md "New places"), and the squares the mod's own stand on
        foreach (var named in mod.NewRecordsNamed.Where(n => n.Kind == "place" && mod.Places.All(p => p.Id != n.Id)))
        {
            findings.Add(new RecordFinding(ModFolders.ManifestName, named.Id, MapOutNamed(named.Id)
                ?? "the story names this new place, which the mod does not add: the game plays the mod only with a mod that adds it"));
        }
        findings.AddRange(PlaceFindings(mod));
        findings.AddRange(SpotsAtHome(mod).Problems.Select(p => AtItsCard(mod, p)));
        findings.AddRange(SavedMapFindings().Where(f => f.Finding.IsProblem).Select(f => Darklands.Workshop.Maps.MapSteps.IsUnfinished(f.Finding) ? Unfinished(f) : OnMap(f)));
        if (findings.Count == 0 && mod.Cards.Count == 0 && !mod.HasDatedStates && mod.Places.Count == 0 && mod.Maps.Count == 0 && _values.Count == 0 && _newItems.Count == 0 && _newEnemies.Count == 0 && _newSaints.Count == 0 && _newPotions.Count == 0)
        {
            findings.Add(new RecordFinding(ModFolders.ManifestName, "", HoldsNothing));
        }
        return findings;
    }

    /// <summary>
    /// What the game reads the mod as (mod spec §3.1, §8): its spec, the kinds it holds, gameplay or cosmetic, its content hash, and
    /// the warnings only its author needs (an older mod.json, a kind named with nothing behind it, files the game does not read).
    /// </summary>
    public (int Spec, IReadOnlyList<string> Kinds, string Class, string Hash, IReadOnlyList<string> Warnings) Describe()
    {
        var mod = ModFolder.From(ModFolders.Read(Folder));
        // the game's check does not know the Workshop's own files (the card editor's layout) and says so; that is not news to a modder
        var warnings = mod.Warnings.Where(w => !SaysMapFinding(mod, w)
            && !CardEditor.EditorLayout.OwnFiles.Any(name => w.StartsWith($"{Id}: {name} is not a file or folder the game knows", StringComparison.Ordinal))).ToList();
        return (mod.Info.Spec, mod.Kinds, mod.IsGameplay ? "gameplay" : "cosmetic", ModLimits.ContentHash(Folder), warnings);
    }

    /// <summary>
    /// The check of the mod's own pictures and sounds (docs/MODS.md "Pictures", "sound"; the Pictures and Sounds pages): problems,
    /// which stop packing (the game would play the mod, but show a card's fallback picture or play nothing), and notes, which do not.
    /// </summary>
    public (IReadOnlyList<RecordFinding> Problems, IReadOnlyList<RecordFinding> Notes) CheckMedia() => MediaPage.ModMedia.Read(Folder).Check();

    /// <summary>
    /// The notes of the mod's cards (ModCardCheck): a take no <c>has</c> guards, a page that cannot be translated, a translation's
    /// missing or unused keys. They do not stop the mod or its packing.
    /// </summary>
    public IReadOnlyList<RecordFinding> CardNotes() => ModCardCheck.Notes(Cards(), Id, Folder, Layered);

    /// <summary>
    /// Two enemy types of the mod that fight with one kind and set a field of its sheets to different values (rough spot 8 of the 1.3
    /// dry run: Bandit's Strength 22 and Brigand's 30 passed the check). Both write the same sheets, so only one value can play: the
    /// later in the mod's file, the higher type number. One warning per field and kind, naming the types, their values and the one
    /// that plays. The game plays the mod; the modder probably meant something else.
    /// </summary>
    public IReadOnlyList<RecordFinding> SharedKindClashes()
    {
        var kind = RecordCatalogue.Kind("enemy")!;
        var enm = Game.FileBytes(kind.File!.GameFile);
        var names = Game.Enemies.Types;
        var findings = new List<RecordFinding>();
        // only the fields of the sheets (a type's own name, template and flags are its own); a variant set apart is its own sheet
        var sheetFields = kind.Fields.Where(f => f.Spot is not null).Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
        var clashes = Patches.Where(p => p.Kind == kind.Word && sheetFields.Contains(p.Field) && p.Index >= 0 && p.Index < names.Count)
            .GroupBy(p => (Sheet: EnemySheets.FirstTemplate(enm, p.Index), p.Variant, p.Field))
            .Where(g => g.Select(p => p.Value).Distinct().Count() > 1);
        foreach (var clash in clashes)
        {
            var label = kind.Field(clash.Key.Field)?.Label ?? clash.Key.Field;
            var plays = clash.OrderBy(p => p.Index).Last();
            var each = string.Join(", ", clash.OrderBy(p => p.Index).Select(p => $"{names[p.Index].Name} ({p.Index.ToString(CultureInfo.InvariantCulture)}) {p.Value.ToString(CultureInfo.InvariantCulture)}"));
            findings.Add(new RecordFinding(RecordPatchFiles.Folder + "/" + kind.File.PatchFile, $"enemy:{plays.Index.ToString(CultureInfo.InvariantCulture)}",
                $"{label}: {each}: these types fight with one kind and write the same sheets, so only {plays.Value.ToString(CultureInfo.InvariantCulture)} "
                + $"({names[plays.Index].Name}'s, the last in the file) plays for all of them; give them one value, or a variant each"));
        }
        return findings;
    }

    /// <summary>What the mod's cards give, take, test and teach, with the names from the player's files (shown only).</summary>
    public IReadOnlyList<string> CardUses() => ModCardCheck.Uses(Cards(), Layered);

    // the mod's cards, their new items and enemy types numbered as when the mod is played alone (items 200 on, its potions after its
    //   items; types 82 on; saints 136 on; formulae 66 on; in the order the mod adds them)
    private ModFolder Cards() => ModFolder.From(ModFolders.Read(Folder), NumberAlone);

    private int? NumberAlone(string kind, string id) => kind switch
    {
        "item" => ItemCodeAlone(id),
        "formula" => FormulaAlone(id),
        "enemy" => _newEnemies.FindIndex(e => e.Id == id) is >= 0 and var at ? NewEnemies.FirstType + at : null,
        "saint" => _newSaints.FindIndex(s => s.Id == id) is >= 0 and var at ? NewSaints.FirstNumber + at : null,
        "place" => PlaceAlone(id),
        _ => null,
    };

    /// <summary>The mod's state and quests as its mod.json declares them, and its cards' numbers (release 1.3 V6: State and quests).</summary>
    public (IReadOnlyList<StateValue> State, IReadOnlyList<QuestDeclaration> Quests, IReadOnlyList<int> Cards) Declared()
    {
        var mod = ModFolder.From(ModFolders.Read(Folder));
        return (ModCardCheck.OwnValues(mod), mod.Quests, [.. mod.Cards.Select(c => c.Number)]);
    }

    /// <summary>
    /// The mod's encounters on the road as they are saved (release 1.3 V7), with the check's lines about them (problems and warnings
    /// that name an encounter).
    /// </summary>
    public (IReadOnlyList<EncounterEntry> Encounters, IReadOnlyList<string> Notes) Encounters()
    {
        var mod = ModFolder.From(ModFolders.Read(Folder));
        return (mod.Encounters, [.. mod.Problems.Concat(mod.Warnings).Where(l => l.Contains(": encounter #", StringComparison.Ordinal))]);
    }

    /// <summary>
    /// The mod's events at spots of the travel map as they are saved (docs/MODS.md "Map events"), with the check's lines about them: how
    /// they are written, and whether the party can come to their squares on the map with the mod's own places.
    /// </summary>
    public (IReadOnlyList<MapEventEntry> Events, IReadOnlyList<string> Notes) MapEvents()
    {
        var mod = ModFolder.From(ModFolders.Read(Folder));
        var (refused, known) = SpotsAtHome(mod);
        // (those on a map of the mod's own are asked with the walk over it)
        var onMaps = SavedMapFindings().Select(f => $"{Id}: {f.Finding.Words}").Where(w => w.StartsWith($"{Id}: map event ", StringComparison.Ordinal));
        static bool OfASpot(string line) => line.Contains(": map event ", StringComparison.Ordinal) || line.Contains("leads to a spot on the map, and no map event", StringComparison.Ordinal);
        return (mod.MapEvents, [.. mod.Problems.Concat(mod.Warnings).Where(OfASpot), .. refused, .. known, .. onMaps]);
    }

    // what the game says of the squares of the saved events and quests in its own lands, with the mod's places on them, as when it reads the
    // mod (ModSet.Load); nothing while a place of the mod stands wrong, which is said first
    private (IReadOnlyList<string> Problems, IReadOnlyList<string> Warnings) SpotsAtHome(ModFolder mod)
    {
        if (mod.MapEvents.Count == 0 && !mod.Quests.Any(q => q.Destination?.Square is not null) || PlaceFindings(mod).Any())
        {
            return ([], []);
        }
        // a place with an "if" counts as closed: an event may wait on its square while it is not there
        var places = mod.Places.Select(p => p.If is null ? p : p with { ArrivalCard = Core.World.NewPlace.Closed }).ToList();
        return ModMapEvents.Check(mod.MapEvents, Laid([.. ModPlaces.Of(Patches)], places), mod.Quests);
    }

    // a line of those as a finding: at its event's card, which a click opens, or at the quest
    private RecordFinding AtItsCard(ModFolder mod, string line)
    {
        var words = line.StartsWith(Id + ": ", StringComparison.Ordinal) ? line[(Id.Length + 2)..] : line;
        var card = mod.MapEvents.FirstOrDefault(e => words.StartsWith($"map event \"{e.Id}\":", StringComparison.Ordinal))?.Card;
        return new RecordFinding(ModFolders.ManifestName, card is int number ? $"card {number.ToString(CultureInfo.InvariantCulture)}" : "", words);
    }

    /// <summary>What the check knows of the squares of the mod's events in the game's lands that keeps no mod from being played.</summary>
    public IReadOnlyList<RecordFinding> SpotWarnings()
    {
        var mod = ModFolder.From(ModFolders.Read(Folder));
        return [.. SpotsAtHome(mod).Warnings.Select(w => AtItsCard(mod, w))];
    }

    /// <summary>The mod's events on a date as they are saved (docs/MODS.md "Events on a date"), with the check's lines about them.</summary>
    public (IReadOnlyList<EventEntry> Events, IReadOnlyList<string> Notes) Events()
    {
        var mod = ModFolder.From(ModFolders.Read(Folder));
        return (mod.Events, [.. mod.Problems.Concat(mod.Warnings).Where(l => l.Contains(": event ", StringComparison.Ordinal))]);
    }

    /// <summary>
    /// The mod's lines on the game's menus as they are saved (release 1.3 V8), with the check's lines about them (problems and
    /// warnings that name an attachment, or a line left out).
    /// </summary>
    public (IReadOnlyList<AttachmentEntry> Attachments, IReadOnlyList<string> Notes) Attachments()
    {
        var mod = ModFolder.From(ModFolders.Read(Folder));
        return (mod.Attachments, [.. mod.Problems.Concat(mod.Warnings)
            .Where(l => l.Contains(": attachment #", StringComparison.Ordinal) || l.Contains(": its line on the ", StringComparison.Ordinal))]);
    }

    /// <summary>The battles of the mod's cards as they are saved (release 1.3 V5): card, page, the battle and where its results lead.</summary>
    public IReadOnlyList<(int Card, string Page, DataBattle Battle, BattleResults Results)> CardBattles() =>
        //   (read with the mod's new records numbered, so a band of a new enemy type holds its number: release 1.3 R5a)
        [.. Cards().Cards.SelectMany(card => card.Pages.Where(p => p.Battle is not null)
            .Select(p => (card.Number, p.Id, p.Battle!, p.Results!)))];

    /// <summary>The dungeons of the mod's cards as they are saved (docs/MODS.md "Dungeons"): card, page, and the dungeon.</summary>
    public IReadOnlyList<(int Card, string Page, DataDungeon Dungeon)> CardDungeons() =>
        [.. Cards().Cards.SelectMany(card => card.Pages.Where(p => p.Dungeon is not null).Select(p => (card.Number, p.Id, p.Dungeon!)))];

    /// <summary>The English template of the mod's text keys, to paste into a translation's .ftl file (Copy keys).</summary>
    public string TextKeyTemplate() => ModCardCheck.KeyTemplate(ModFolder.From(ModFolders.Read(Folder)), _newItems, _newEnemies, _newSaints, _newPotions);

    /// <summary>
    /// The changes in words, one line each: with the game's values ("item:20 value: 100 → 150") for the page, which reads them from
    /// the player's files; without them ("item:20 value: 150") for the README a packed mod carries, which never holds a game value.
    /// </summary>
    public IReadOnlyList<string> ChangeList(bool withGameValues = true)
    {
        var lines = new List<string>();
        foreach (var patch in Patches)
        {
            var kind = RecordCatalogue.Kind(patch.Kind)!;
            var field = kind.Field(patch.Field)!;
            var spot = field.Spot!;
            var id = patch.Variant is { } variant ? $"{patch.Id} variant {variant.ToString(CultureInfo.InvariantCulture)}" : patch.Id;
            lines.Add(withGameValues ? $"{id} {field.Name}: {spot.Show(GameValue(kind, patch.Index, field))} → {spot.Show(patch.Value)}"
                : $"{id} {field.Name}: {spot.Show(patch.Value)}");
        }
        // the new items: the mod's own record, and on the page the game item each stands in for (named from the player's files)
        foreach (var item in _newItems)
        {
            lines.Add(withGameValues ? $"new item {NewItems.Text(item)}, standing in for {Game.World.Items.Items[item.StandIn].Name}"
                : $"new item {NewItems.Text(item)}");
        }
        // the new enemy types: the mod's own record, and on the page the game type each copies
        foreach (var enemy in _newEnemies)
        {
            lines.Add(withGameValues ? $"new enemy type {NewEnemies.Text(enemy)}, a copy of {Game.Enemies.Types[enemy.Base].Name}"
                : $"new enemy type {NewEnemies.Text(enemy)}");
        }
        // the new saints: the mod's own record, and on the page the game saint whose prayer each has, or its help of its own (SAINTS-1)
        foreach (var saint in _newSaints)
        {
            var help = saint.Help is null ? $"praying as {Game.World.Items.Saints[saint.Base].FullName}"
                : saint.HasBase ? $"with help of its own, on {Game.World.Items.Saints[saint.Base].FullName}" : "with help of its own and no base";
            lines.Add(withGameValues ? $"new saint {NewSaints.Text(saint)}, {help}" : $"new saint {NewSaints.Text(saint)}");
        }
        // the new potions: the mod's own record, and on the page the game potion whose effect each has
        foreach (var potion in _newPotions)
        {
            lines.Add(withGameValues ? $"new potion {NewPotions.Text(potion)}, as {Game.World.Items.Items[potion.Base].Name}"
                : $"new potion {NewPotions.Text(potion)}");
        }
        return lines;
    }

    /// <summary>
    /// Packs the mod as it is saved (spec §12): runs the check, and writes <c>&lt;id&gt;-&lt;version&gt;.zip</c> into <paramref name="into"/>
    /// with one top folder <c>&lt;id&gt;/</c>, every file of the mod's folder (but the card editor's layout, which only the Workshop reads:
    /// EditorLayout), a README.txt (the mod's description and its changes; the mod's own README.txt when it has one) and CONTENTS.sha256 (the
    /// SHA-256 of every other file). Refused, with the findings, when the check finds anything (also a picture or sound of the mod that
    /// cannot be used). The zip holds only the mod's own work: the numbers the mod sets, never a game file, name or value.
    /// </summary>
    public (string? Zip, IReadOnlyList<RecordFinding> Findings) Pack(string into)
    {
        // the game's check, then the media's: a picture or sound a card names must be usable before the mod is shared
        var findings = Check().Concat(CheckMedia().Problems).ToList();
        if (findings.Count > 0)
        {
            return (null, findings);
        }
        var (name, version, description) = About;
        var zip = Path.Combine(into, $"{Id}-{(version.Length > 0 ? version : "1.0")}.zip");
        Directory.CreateDirectory(into);
        var files = Directory.EnumerateFiles(Folder, "*", SearchOption.AllDirectories)
            .Select(f => (Full: f, Name: Path.GetRelativePath(Folder, f).Replace('\\', '/')))
            .Where(f => f.Name is not "CONTENTS.sha256" && !CardEditor.EditorLayout.OwnFiles.Contains(f.Name) && !string.Equals(Path.GetFullPath(f.Full), Path.GetFullPath(zip), StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f.Name, StringComparer.Ordinal)
            .ToList();
        var entries = files.Select(f => (f.Name, Bytes: File.ReadAllBytes(f.Full))).ToList();
        if (!entries.Any(e => string.Equals(e.Name, "README.txt", StringComparison.OrdinalIgnoreCase)))
        {
            entries.Add(("README.txt", Encoding.UTF8.GetBytes(Readme(name, version, description))));
        }
        var contents = new StringBuilder();
        foreach (var (entry, bytes) in entries.OrderBy(e => e.Name, StringComparer.Ordinal))
        {
            contents.Append(Convert.ToHexStringLower(SHA256.HashData(bytes))).Append("  ").Append(Id).Append('/').Append(entry).Append('\n');
        }
        entries.Add(("CONTENTS.sha256", Encoding.UTF8.GetBytes(contents.ToString())));
        var temporary = zip + ".tmp";
        try
        {
            // (one left behind by a Pack that was ended is written over)
            using (var archive = new ZipArchive(File.Create(temporary), ZipArchiveMode.Create))
            {
                foreach (var (entry, bytes) in entries)
                {
                    using var stream = archive.CreateEntry($"{Id}/{entry}", CompressionLevel.Optimal).Open();
                    stream.Write(bytes);
                }
            }
            File.Move(temporary, zip, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // the older zip is open in another program, or there is no room: nothing half made stays beside the mod
            TryDelete(temporary);
            throw;
        }
        return (zip, []);
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // it is written over the next time
        }
    }

    // the README a packed mod carries when it has none of its own
    private string Readme(string name, string version, string description)
    {
        var text = new StringBuilder();
        text.Append(name).Append(version.Length > 0 ? " " + version : "").Append('\n').Append('\n');
        text.Append(description).Append('\n').Append('\n');
        // the launcher's Mods tab first (rough spots D and 17 of the 1.3 dry run: the README spoke only of --mod)
        text.Append("A mod for Walpurgis (Darklands). To play it, drop this zip on the launcher's window (it is copied into the mods folder and ")
            .Append("ticked), or unzip it into the mods folder next to the program and tick ").Append(name).Append(" in the launcher's Mods tab. ")
            .Append("On the command line: --mod ").Append(Id).Append(" (docs/MODS.md).\n");
        var changes = ChangeList(withGameValues: false);
        if (changes.Count > 0)
        {
            text.Append('\n').Append("The fields it sets (docs/modding/RECORDS.md names them):\n");
            foreach (var line in changes)
            {
                text.Append("  ").Append(line).Append('\n');
            }
        }
        return text.ToString();
    }

    /// <summary>The value a field's text box holds: a whole number, or 0x… for bits; null when it is neither.</summary>
    public static long? Parse(string text)
    {
        text = text.Trim();
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return long.TryParse(text[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var bits) ? bits : null;
        }
        return long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : null;
    }
}
