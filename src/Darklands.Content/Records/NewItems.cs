using System.Globalization;
using System.Text;
using System.Text.Json;
using Darklands.Content.Formats.World;

namespace Darklands.Content.Records;

/// <summary>
/// A new item a mod adds (release 1.3 step R5; STANDIN-1, KINDS-Q1; design note DESIGN-kinds-shops-saints-2026-12-18.md §2), as its
/// <c>records/items.json</c> writes it beside its changes to the game's items:
/// <code>"wayside-shrine:pilgrim-badge": { "kind": "trinket", "name": "Pilgrim's badge", "shortName": "Badge", "value": 8, "notTraded": true }</code>
/// </summary>
/// <remarks>
/// <para>
/// The item says what it is by its <see cref="Kind"/> (and for a weapon, ammunition, armour or a shield its category). The kind fixes
/// the item's type and kind bits, so the game's rules treat it as an item of that kind (the weapon's skill, the armour's slot, a light,
/// a mount); and the plain game item a saved game holds in its place, <see cref="StandIn"/>, since the 1992 format has room only for
/// the game's 200 items (<see cref="ItemKinds"/>). The mod sets its name and short name, and may set its value, weight, default
/// quality, rarity and whether shops trade it; a field it leaves out takes the plain item's (the short name: the name's first ten
/// letters).
/// </para>
/// <para>
/// A mod written for 1.3.0-rc1 names the game item instead, <c>"standIn": "item:60"</c> (KINDS-Q1): it is read exactly as then (the
/// item is that game item under another name, and saved games hold that item), and its kind is read from that item's type and bits.
/// The Workshop, saving such a mod, writes the kind and keeps <c>"standIn"</c> when it is not the kind's plain item, so the saved
/// games keep the item they already hold.
/// </para>
/// <para>Not in the original: the 1.3 mods' new items.</para>
/// </remarks>
/// <param name="Id">The item's id, <c>&lt;mod&gt;:&lt;name&gt;</c> (mod spec §5).</param>
/// <param name="StandIn">The game item a saved game holds in its place, whose record (type, kind bits, trade byte) the item copies: the
/// kind's plain item, or the game item an older mod names.</param>
/// <param name="Name">The item's name, in the mod's language (20 letters at most); a language pack translates it by <see cref="NewItems.NameKey"/>.</param>
/// <param name="ShortName">The short name (10 letters at most), or null for the name's first ten letters.</param>
/// <param name="Value">The base price, or null for the plain item's.</param>
/// <param name="Weight">The weight of one, or null for the plain item's.</param>
/// <param name="Quality">The default quality, or null for the plain item's.</param>
/// <param name="Rarity">How rarely shops stock it, or null for the plain item's.</param>
/// <param name="NotTraded">Shops neither sell nor buy it (bit 0x80 of the trade byte), or null for the plain item's.</param>
public sealed record NewItem(string Id, int StandIn, string Name, string? ShortName = null, int? Value = null, int? Weight = null,
    int? Quality = null, int? Rarity = null, bool? NotTraded = null)
{
    /// <summary>
    /// What the item is (STANDIN-1): its kind and category. Read from the file's <c>"kind"</c>, or for an older mod's record with
    /// <c>"standIn"</c> only from that game item; null only for a record made in code without one (a new potion's item).
    /// </summary>
    public ItemKind? Kind { get; init; }

    /// <summary>Whether the file must name <see cref="StandIn"/>: it is not the plain item of the item's kind (an older mod's choice).</summary>
    public bool KeepsStandIn => Kind?.Row is not { } row || row.PlainItem != StandIn;

    /// <summary>
    /// A new weapon's own combat numbers (KINDS-Q2, KINDS-W1: all required for a weapon written with a kind), or null: it fights with the
    /// tables of its type (an older mod's weapon named after a game weapon, which fights as that weapon).
    /// </summary>
    public NewWeapon? Weapon { get; init; }

    /// <summary>A new armour's own protection, 0 to 9 (KINDS-Q2, KINDS-W1), or null: the armour table's of its type (an older mod's armour).</summary>
    public int? Protection { get; init; }

    /// <summary>The game weapon whose battle animation a new weapon borrows (KINDS-W5: one of its category), or null: its plain item's.</summary>
    public int? Animation { get; init; }

    /// <summary>Where shops sell it (SHOPS-1), or null: no shop sells it.</summary>
    public Core.Items.ShopOffer? Shops { get; init; }

    /// <summary>A new item of <paramref name="kind"/>: its plain item is what a saved game holds.</summary>
    public static NewItem OfKind(string id, ItemKind kind, string name) =>
        new(id, (ItemKinds.Find(kind) ?? throw new ArgumentException($"no such kind: {kind}", nameof(kind))).PlainItem, name) { Kind = kind };

    /// <summary>The mod that adds it (<c>wayside-shrine</c> of <c>wayside-shrine:pilgrim-badge</c>).</summary>
    public string ModId => Id[..Id.IndexOf(':', StringComparison.Ordinal)];

    /// <summary>The item's own name in its id (<c>pilgrim-badge</c>).</summary>
    public string LocalName => Id[(Id.IndexOf(':', StringComparison.Ordinal) + 1)..];

    /// <summary>The short name the game shows: <see cref="ShortName"/>, or the name's first ten letters.</summary>
    public string ShownShortName => ShortName ?? (Name.Length <= NewItems.ShortNameLength ? Name : Name[..NewItems.ShortNameLength]);
}

/// <summary>A played mod's new item with the number the game knows it by (200 and up, in load order).</summary>
public sealed record PlacedNewItem(NewItem Item, int Code);

/// <summary>
/// The rules of new items (release 1.3 step R5): how many there may be, which game items may stand in for one, how a mod's file names
/// and checks one, and how the data layer adds them to its copy of the item list (DARKLAND.LST), so every reader sees them as items.
/// </summary>
/// <remarks>Not in the original: the 1.3 mods' new items.</remarks>
public static class NewItems
{
    /// <summary>The number of the first new item: the game's list has 200 items (0 to 199).</summary>
    public const int FirstCode = 200;

    /// <summary>
    /// The most new items all the played mods may add together (R5 question 4): the item list keeps its count in one byte, so it holds
    /// 255 items at most, numbered 0 to 254.
    /// </summary>
    public const int MaxCount = 255 - FirstCode;

    /// <summary>The longest name and short name, the item list's sizes.</summary>
    public const int NameLength = DarklandListDecoder.ItemNameSize, ShortNameLength = DarklandListDecoder.ItemShortNameSize;

    /// <summary>The fields of a new item's record in a mod's file.</summary>
    public const string StandInField = "standIn", NameField = "name", ShortNameField = "shortName", ValueField = "value",
        WeightField = "weight", QualityField = "quality", RarityField = "rarity", NotTradedField = "notTraded";

    /// <summary>The fields that say what a new item is (STANDIN-1): its kind, and the category of a weapon or ammunition, where an armour
    /// is worn and whether it is metal, a shield's size.</summary>
    public const string KindField = "kind", CategoryField = "category", WornOnField = "wornOn", MetalField = "metal", SizeField = "size";

    // the fields a new item's record may hold, in the order the Workshop writes them
    private static readonly string[] Fields =
        [KindField, CategoryField, WornOnField, MetalField, SizeField, StandInField, NameField, ShortNameField, ValueField, WeightField,
            QualityField, RarityField, NotTradedField, .. NewWeapon.Fields, NewWeapon.AnimationField, NewWeapon.ProtectionField, NewShops.Field];

    /// <summary>
    /// The game items no new item may stand in for (R5 question 2): the game or its cards test these by their number, and a new item,
    /// which has its own number, never does what they do; loaded without the mod, the stand-in would suddenly start doing it.
    /// </summary>
    public static readonly IReadOnlyList<(int First, int Last, string What)> NumberTested =
    [
        (15, 15, "the cards use it as a rope"),
        (59, 59, "the rope: the cards test its number"),
        (64, 64, "the lockpick: the doors and the cards test its number"),
        (67, 67, "the horse a card gives as a reward"),
        (72, 94, "alchemy ingredients: the brewing tests their numbers"),
        (95, 116, "potions: drinking and the formulae go by their numbers"),
        (120, 128, "the guilds' evidence papers: the cards test their numbers"),
        (129, 149, "quest items: the quests and the cards test their numbers"),
        (150, 171, "relics: the cathedrals and the battles go by their numbers"),
        (172, 199, "an empty slot of the item list"),
    ];

    /// <summary>Why game item <paramref name="code"/> may not stand in for a new item, or null when it may.</summary>
    public static string? StandInProblem(int code) =>
        code is < 0 or >= FirstCode
            ? $"must be one of the game's items, item:0 to item:{(FirstCode - 1).ToString(CultureInfo.InvariantCulture)}"
            : NumberTested.FirstOrDefault(g => code >= g.First && code <= g.Last) is { What: { } what } ? $"cannot be a stand-in: {what}" : null;

    /// <summary>
    /// Whether <paramref name="key"/> of a mod's items.json names a new item (an id of the mod's own, <c>&lt;mod&gt;:&lt;name&gt;</c>) rather
    /// than one of the game's (<c>item:42</c>).
    /// </summary>
    public static bool IsNewId(string key) => key.IndexOf(':', StringComparison.Ordinal) is > 0 and var colon && key[..colon] != "item";

    /// <summary>
    /// Whether <paramref name="name"/> may follow the mod's id in a new item's id: a lower-case letter, then lower-case letters, digits and
    /// <c>-</c> (so the name's text keys can be written in a Fluent file).
    /// </summary>
    public static bool IsPlainName(string name) =>
        name.Length > 0 && char.IsAsciiLetterLower(name[0]) && name.All(ch => char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) || ch == '-');

    /// <summary>The text key of a new item's name: <c>mod:wayside-shrine/item-pilgrim-badge-name</c> (Fluent: <c>mod-wayside-shrine-item-pilgrim-badge-name</c>).</summary>
    public static string NameKey(string id) => Key(id, "name");

    /// <summary>The text key of a new item's short name: <c>mod:wayside-shrine/item-pilgrim-badge-short</c>.</summary>
    public static string ShortNameKey(string id) => Key(id, "short");

    private static string Key(string id, string what)
    {
        var colon = id.IndexOf(':', StringComparison.Ordinal);
        return $"mod:{id[..colon]}/item-{id[(colon + 1)..]}-{what}";
    }

    /// <summary>
    /// Reads one new item's record of a mod's items.json (<paramref name="modId"/>: the mod whose file it is): the item, or null with a
    /// finding for every problem. <paramref name="gameItems"/> are the game's items as the files hold them, which an older mod's
    /// <c>"standIn"</c> names: its kind is read from that item, and a record with both a kind and a stand-in must agree (null: the
    /// Workshop's check of a record it wrote itself, which keeps the kind it has).
    /// </summary>
    internal static NewItem? Read(JsonProperty record, string modId, string file, List<RecordFinding> findings, DarklandList? gameItems = null)
    {
        var id = record.Name;
        var before = findings.Count;
        void Problem(string where, string message) => findings.Add(new RecordFinding(file, where.Length == 0 ? id : $"{id} {where}", message));
        var colon = id.IndexOf(':', StringComparison.Ordinal);
        if (id[..colon] != modId)
        {
            Problem("", $"a new item's id starts with the id of the mod that adds it: \"{modId}:{id[(colon + 1)..]}\"");
            return null;
        }
        if (!IsPlainName(id[(colon + 1)..]))
        {
            Problem("", "the name after the mod's id must start with a lower-case letter and hold only lower-case letters, digits and \"-\", "
                + $"as \"{modId}:pilgrim-badge\"");
            return null;
        }
        if (record.Value.ValueKind != JsonValueKind.Object)
        {
            Problem("", "must be an object of the new item's fields: { \"kind\": \"trinket\", \"name\": \"…\" }");
            return null;
        }
        var items = RecordCatalogue.Kind("item")!;
        int? standIn = null;
        string? name = null, shortName = null;
        int? value = null, weight = null, quality = null, rarity = null;
        bool? notTraded = null;
        foreach (var field in record.Value.EnumerateObject())
        {
            switch (field.Name)
            {
                case KindField or CategoryField or WornOnField or MetalField or SizeField:
                    // read together below: which of them a record needs depends on its kind
                    break;
                case NewWeapon.HandsField or NewWeapon.BlowTimeField or NewWeapon.DamageField or NewWeapon.PenetrationField or NewWeapon.LeastSkillField
                    or NewWeapon.LeastStrengthField or NewWeapon.FullStrengthField or NewWeapon.ReloadField or NewWeapon.AnimationField or NewWeapon.ProtectionField:
                    // the fighting numbers (KINDS-Q2), read together below by the item's kind
                    break;
                case NewShops.Field:
                    // read below, against the item's kind (SHOPS-1)
                    break;
                case StandInField:
                    standIn = StandIn(field.Value, out var standInProblem);
                    if (standInProblem is not null)
                    {
                        Problem(field.Name, standInProblem);
                    }
                    break;
                case NameField:
                    name = Words(field.Value, NameLength, out var nameProblem);
                    if (nameProblem is not null)
                    {
                        Problem(field.Name, nameProblem);
                    }
                    break;
                case ShortNameField:
                    shortName = Words(field.Value, ShortNameLength, out var shortProblem);
                    if (shortProblem is not null)
                    {
                        Problem(field.Name, shortProblem);
                    }
                    break;
                case ValueField or WeightField or QualityField or RarityField:
                    var spot = items.Field(field.Name)!.Spot!;
                    if (field.Value.ValueKind == JsonValueKind.Number && field.Value.TryGetInt64(out var number) && number >= spot.Min && number <= spot.Max)
                    {
                        var n = (int)number;
                        if (field.Name == ValueField)
                        {
                            value = n;
                        }
                        else if (field.Name == WeightField)
                        {
                            weight = n;
                        }
                        else if (field.Name == QualityField)
                        {
                            quality = n;
                        }
                        else
                        {
                            rarity = n;
                        }
                    }
                    else
                    {
                        Problem(field.Name, $"must be a whole number from {spot.Show(spot.Min)} to {spot.Show(spot.Max)}");
                    }
                    break;
                case NotTradedField:
                    if (field.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    {
                        notTraded = field.Value.GetBoolean();
                    }
                    else
                    {
                        Problem(field.Name, "must be true (shops neither sell nor buy it) or false");
                    }
                    break;
                case "type" or "kinds" or "tradeBits" or "unnamed1" or "unnamed2":
                    Problem(field.Name, "a new item's kind sets its type and kind bits, so the game's rules treat it as an item of that kind; "
                        + $"choose the kind wanted (\"kind\": {ItemKinds.KindList}; \"notTraded\" sets whether shops trade it)");
                    break;
                default:
                    Problem(field.Name, $"a new item has no field \"{field.Name}\"; its fields are {string.Join(", ", Fields.SkipLast(1))} and {Fields[^1]}");
                    break;
            }
        }
        var kind = ReadKind(record.Value, Problem);
        if (!record.Value.TryGetProperty(KindField, out _) && !record.Value.TryGetProperty(StandInField, out _))
        {
            Problem("", $"says not what it is: \"kind\": {ItemKinds.KindList} (a weapon, ammunition, armour or a shield also its category)");
        }
        // an older mod's stand-in (KINDS-Q1): its kind is the stand-in's; with a kind written as well, the two must agree
        if (standIn is { } named && gameItems?.Items is { } list && named < list.Count && ItemKinds.OfStandIn(list[named]) is { } standInKind)
        {
            if (kind is null && !record.Value.TryGetProperty(KindField, out _))
            {
                kind = standInKind;
            }
            else if (kind is not null && kind != standInKind)
            {
                Problem(StandInField, $"is {list[named].Name}, a {standInKind}; the item says it is a {kind}: leave \"standIn\" out "
                    + "(the kind's plain item is what saved games hold), or name a game item of that kind");
            }
        }
        if (!record.Value.TryGetProperty(NameField, out _))
        {
            Problem("", "has no name: \"name\": \"…\"");
        }
        // its own fighting numbers (KINDS-Q2): required for a weapon or armour that names its kind (KINDS-W1); an older mod's item named
        //   after a game weapon or armour fights as that item, unless it gives numbers of its own
        var (weapon, protection, animation) = NewWeapon.Read(record.Value, kind, record.Value.TryGetProperty(KindField, out _), gameItems, Problem);
        // the shops that sell it (SHOPS-1): those that deal in its kind bits, its stand-in's when it keeps one
        uint? bits = standIn is { } held && gameItems?.Items is { } heldList && held < heldList.Count ? ItemKinds.BitsOf(heldList[held])
            : kind?.Row?.Bits;
        var shops = NewShops.Read(record.Value, bits, notTraded == true, Problem);
        return findings.Count > before ? null
            : new NewItem(id, standIn ?? kind!.Row.PlainItem, name!, shortName, value, weight, quality, rarity, notTraded)
            {
                Kind = kind, Weapon = weapon, Protection = protection, Animation = animation, Shops = shops,
            };
    }

    /// <summary>
    /// The kind a record says (<c>"kind"</c> with its category, or where an armour is worn and whether it is metal, or a shield's size),
    /// or null with a problem; null without one when the record names no kind (an older mod's stand-in).
    /// </summary>
    private static ItemKind? ReadKind(JsonElement record, Action<string, string> problem)
    {
        string? Text(string field) => record.TryGetProperty(field, out var v) ? v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "\0" : null;
        var kind = Text(KindField);
        var category = Text(CategoryField);
        var wornOn = Text(WornOnField);
        var size = Text(SizeField);
        bool? metal = record.TryGetProperty(MetalField, out var m) ? m.ValueKind switch { JsonValueKind.True => true, JsonValueKind.False => false, _ => null } : false;
        if (kind is null)
        {
            foreach (var (field, present) in new[] { (CategoryField, category), (WornOnField, wornOn), (SizeField, size) })
            {
                if (present is not null)
                {
                    problem(field, "goes with \"kind\", which this record does not name");
                }
            }
            return null;
        }
        if (!ItemKinds.Kinds.Contains(kind))
        {
            problem(KindField, $"must be one of {ItemKinds.KindList}");
            return null;
        }
        // the fields a kind has, and those it may not have
        var allowed = kind switch
        {
            ItemKinds.Weapon or ItemKinds.Ammunition => CategoryField,
            ItemKinds.Armour => WornOnField,
            ItemKinds.Shield => SizeField,
            _ => null,
        };
        var bad = false;
        foreach (var (field, present) in new[] { (CategoryField, category), (WornOnField, wornOn), (SizeField, size) })
        {
            if (present is not null && field != allowed)
            {
                problem(field, allowed is null ? $"a {kind} has no {field}" : $"a {kind} has no {field}; its own is \"{allowed}\"");
                bad = true;
            }
        }
        if (record.TryGetProperty(MetalField, out _) && kind != ItemKinds.Armour)
        {
            problem(MetalField, "only armour is metal or not");
            bad = true;
        }
        if (metal is null)
        {
            problem(MetalField, "must be true (metal armour: scale, chainmail, plate) or false");
            bad = true;
        }
        if (bad)
        {
            return null;
        }
        switch (kind)
        {
            case ItemKinds.Weapon or ItemKinds.Ammunition:
                if (category is null || !ItemKinds.Categories(kind).Contains(category))
                {
                    problem(CategoryField, $"{(category is null ? "is missing" : "is not one")}: a {kind}'s category is {ItemKinds.CategoryList(kind)}");
                    return null;
                }
                return new ItemKind(kind, category);
            case ItemKinds.Armour:
                if (wornOn is not ("body" or "limbs"))
                {
                    problem(WornOnField, $"{(wornOn is null ? "is missing" : "is not one")}: armour is worn on the \"body\" or the \"limbs\"");
                    return null;
                }
                return new ItemKind(kind, metal == true ? wornOn + "-metal" : wornOn);
            case ItemKinds.Shield:
                if (size is null || !ItemKinds.Categories(kind).Contains(size))
                {
                    problem(SizeField, $"{(size is null ? "is missing" : "is not one")}: a shield's size is {ItemKinds.CategoryList(kind)}");
                    return null;
                }
                return new ItemKind(kind, size);
            default:
                return new ItemKind(kind);
        }
    }


    // the stand-in's number, or null with the problem
    private static int? StandIn(JsonElement value, out string? problem)
    {
        problem = null;
        if (value.ValueKind == JsonValueKind.String && value.GetString() is { } text && text.StartsWith("item:", StringComparison.Ordinal)
            && int.TryParse(text.AsSpan(5), NumberStyles.None, CultureInfo.InvariantCulture, out var code)
            && text.Length - 5 == code.ToString(CultureInfo.InvariantCulture).Length)
        {
            problem = StandInProblem(code);
            return problem is null ? code : null;
        }
        problem = "must be one of the game's items by its id, as \"item:60\"";
        return null;
    }

    /// <summary>A name in a mod's record: words the game can write, at most <paramref name="length"/> letters; or null with the problem.</summary>
    internal static string? Words(JsonElement value, int length, out string? problem)
    {
        problem = null;
        if (value.ValueKind != JsonValueKind.String || value.GetString() is not { } text || text.Trim().Length == 0)
        {
            problem = "must be words in quotes";
            return null;
        }
        if (text.Length > length)
        {
            problem = $"is {text.Length.ToString(CultureInfo.InvariantCulture)} letters long; the game holds {length.ToString(CultureInfo.InvariantCulture)} at most";
            return null;
        }
        if (text.FirstOrDefault(ch => char.IsControl(ch) || ch != '?' && Core.GameTextCodec.ToByte(ch) == Core.GameTextCodec.Unshowable) is var bad && bad != '\0')
        {
            problem = $"holds \"{bad}\", a letter the game cannot write (a language pack can show any letter: see docs/modding/DATA-MODS.md)";
            return null;
        }
        return text;
    }

    /// <summary>
    /// The played mods' new items with their numbers: 200 and up, in load order (the mods' order, then each mod's file order; a mod's new
    /// potions, step R5c, after its own new items). The caller keeps them within <see cref="MaxCount"/> (a mod whose items would pass it
    /// is not played).
    /// </summary>
    public static IReadOnlyList<PlacedNewItem> Place(IEnumerable<ModRecords> mods) =>
        [.. mods.SelectMany(m => m.ItemsAdded).Select((item, i) => new PlacedNewItem(item, FirstCode + i))];

    /// <summary>
    /// A copy of the item list (DARKLAND.LST, with the mods' changes to the game's items) with the new items added after the game's:
    /// each is its stand-in's record with the mod's name and fields written over it, and the count byte grows by their number. The
    /// saints' and formulae's names after the items are kept as they are.
    /// </summary>
    public static byte[] AddTo(byte[] list, IReadOnlyList<PlacedNewItem> items)
    {
        var count = list[0];
        if (count != FirstCode || count + items.Count > 255)
        {
            throw new InvalidDataException($"DARKLAND.LST has {count} items; new items need the game's 200, and 255 at most in all");
        }
        var itemsEnd = DarklandListDecoder.HeaderSize + count * DarklandListDecoder.ItemRecordSize;
        var copy = new byte[list.Length + items.Count * DarklandListDecoder.ItemRecordSize];
        list.AsSpan(0, itemsEnd).CopyTo(copy);
        copy[0] = (byte)(count + items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            var record = copy.AsSpan(itemsEnd + i * DarklandListDecoder.ItemRecordSize, DarklandListDecoder.ItemRecordSize);
            list.AsSpan(DarklandListDecoder.HeaderSize + items[i].Item.StandIn * DarklandListDecoder.ItemRecordSize, record.Length).CopyTo(record);
            Write(record, items[i].Item);
        }
        list.AsSpan(itemsEnd).CopyTo(copy.AsSpan(itemsEnd + items.Count * DarklandListDecoder.ItemRecordSize));
        return copy;
    }

    // the mod's fields over a copy of the stand-in's record (its type and kind bits stay)
    private static void Write(Span<byte> record, NewItem item)
    {
        WriteText(record[..NameLength], item.Name);
        WriteText(record.Slice(NameLength, ShortNameLength), item.ShownShortName);
        foreach (var (field, value) in new[] { (ValueField, item.Value), (WeightField, item.Weight), (QualityField, item.Quality), (RarityField, item.Rarity) })
        {
            if (value is { } v)
            {
                RecordCatalogue.Kind("item")!.Field(field)!.Spot!.Write(record, v);
            }
        }
        if (item.NotTraded is { } notTraded)
        {
            ref var trade = ref record[DarklandListDecoder.ItemFlagsOffset + 4];
            trade = (byte)(notTraded ? trade | 0x80 : trade & ~0x80);
        }
    }

    // a name in the list's bytes: the game's letters, zeros after it
    private static void WriteText(Span<byte> field, string text)
    {
        field.Clear();
        Core.GameTextCodec.Encode(text).AsSpan(0, Math.Min(text.Length, field.Length)).CopyTo(field);
    }

    /// <summary>
    /// What the check finds in one new item (the Workshop's fields, before they are saved): its record is read as the game reads the
    /// mod's items.json. Empty: the game takes it.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="gameItems">The game's items, which a kept stand-in must agree with (null: not compared).</param>
    public static IReadOnlyList<RecordFinding> Problems(NewItem item, DarklandList? gameItems = null)
    {
        ArgumentNullException.ThrowIfNull(item);
        var findings = new List<RecordFinding>();
        using var json = JsonDocument.Parse("{ " + Text(item) + " }");
        var colon = item.Id.IndexOf(':', StringComparison.Ordinal);
        Read(json.RootElement.EnumerateObject().First(), colon > 0 ? item.Id[..colon] : item.Id, "items.json", findings, gameItems);
        return findings;
    }

    /// <summary>
    /// A new item's record as the Workshop writes it in the mod's items.json: the fields it sets, in the order of the format. Its kind
    /// is written (KINDS-Q1: also for an older mod's item, whose kind was read from its stand-in), and <c>"standIn"</c> only when it is
    /// not the kind's plain item, so the saved games keep the item they already hold.
    /// </summary>
    public static string Text(NewItem item)
    {
        var fields = new List<string>();
        // an older mod's weapon or armour without numbers of its own is written as it was read, by its stand-in alone: with its kind
        //   written, its numbers would be required (the Workshop writes them out before it saves such an item)
        if (item.Kind is { } kind && !(item.KeepsStandIn && (kind.Kind == ItemKinds.Weapon && item.Weapon is null || kind.Kind == ItemKinds.Armour && item.Protection is null)))
        {
            fields.AddRange(KindText(kind));
        }
        if (item.KeepsStandIn)
        {
            fields.Add($"\"{StandInField}\": \"item:{item.StandIn.ToString(CultureInfo.InvariantCulture)}\"");
        }
        fields.Add($"\"{NameField}\": {Quoted(item.Name)}");
        if (item.ShortName is { } shortName)
        {
            fields.Add($"\"{ShortNameField}\": {Quoted(shortName)}");
        }
        void Number(string field, int? value)
        {
            if (value is { } v)
            {
                fields.Add($"\"{field}\": {v.ToString(CultureInfo.InvariantCulture)}");
            }
        }
        Number(ValueField, item.Value);
        Number(WeightField, item.Weight);
        Number(QualityField, item.Quality);
        Number(RarityField, item.Rarity);
        if (item.NotTraded is { } notTraded)
        {
            fields.Add($"\"{NotTradedField}\": {(notTraded ? "true" : "false")}");
        }
        // the fighting numbers (KINDS-Q2)
        if (item.Weapon is { } own)
        {
            fields.AddRange(own.Text());
        }
        if (item.Animation is { } borrowed)
        {
            fields.Add($"\"{NewWeapon.AnimationField}\": \"{ItemKinds.ItemId(borrowed)}\"");
        }
        Number(NewWeapon.ProtectionField, item.Protection);
        if (item.Shops is { } shops)
        {
            fields.Add(NewShops.Text(shops));
        }
        return $"{Quoted(item.Id)}: {{ {string.Join(", ", fields)} }}";
    }

    // a kind's fields as the file writes them: "kind", then the category, where an armour is worn and whether it is metal, or a size
    private static IEnumerable<string> KindText(ItemKind kind)
    {
        yield return $"\"{KindField}\": {Quoted(kind.Kind)}";
        switch (kind.Kind)
        {
            case ItemKinds.Weapon or ItemKinds.Ammunition:
                yield return $"\"{CategoryField}\": {Quoted(kind.Category)}";
                break;
            case ItemKinds.Armour:
                var metal = kind.Category.EndsWith("-metal", StringComparison.Ordinal);
                yield return $"\"{WornOnField}\": {Quoted(metal ? kind.Category[..^"-metal".Length] : kind.Category)}";
                yield return $"\"{MetalField}\": {(metal ? "true" : "false")}";
                break;
            case ItemKinds.Shield:
                yield return $"\"{SizeField}\": {Quoted(kind.Category)}";
                break;
        }
    }

    private static string Quoted(string text) => JsonSerializer.Serialize(text, QuoteOptions);

    private static readonly JsonSerializerOptions QuoteOptions = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The line a check finding gives when the played mods' new items would pass <see cref="MaxCount"/>.</summary>
    public static string TooMany(int before, int added) =>
        new StringBuilder("adds ").Append(added.ToString(CultureInfo.InvariantCulture)).Append(" new item(s), and the mods before it ")
            .Append(before.ToString(CultureInfo.InvariantCulture)).Append(": the played mods may add ")
            .Append(MaxCount.ToString(CultureInfo.InvariantCulture)).Append(" new items in all (the item list holds 255)").ToString();
}
