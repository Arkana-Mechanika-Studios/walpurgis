using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Core.Rules;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's new items (release 1.3; STANDIN-1, KINDS-Q2, SHOPS-1; design note DESIGN-kinds-shops-saints-2026-12-18.md §2.6,
/// §3.4, §4.7), under New in this mod › Items. A new item says what it is, its kind (and for a weapon, ammunition, armour or a shield
/// its category): the kind decides how the game treats it and the plain game item a saved game holds in its place, so the game loads
/// without the mod. A weapon has its own fighting numbers (a block of boxes with their ranges, started from a game weapon of its kind)
/// and may borrow a game weapon's animation; an armour its protection. Shops may sell it, always or by the game's chance, at the kinds
/// of shop that deal in its kind (the others greyed, with the reason), in some cities. An item made the older way, as a copy of a game
/// item (its stand-in), keeps it, and the page says so. Try starts the game with the first member carrying the item, at a city's gate
/// or one of the mod's cards; and opens the load screen on the Try's saved games with the mod or without it.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    // the fields of a new item typed in a box, with their labels
    private static readonly IReadOnlyList<(string Field, string Label)> NewItemBoxes =
    [
        (NewItems.NameField, "Name"),
        (NewItems.ShortNameField, "Short name"),
        (NewItems.ValueField, "Value"),
        (NewItems.WeightField, "Weight"),
        (NewItems.QualityField, "Quality"),
        (NewItems.RarityField, "Rarity"),
    ];

    // a weapon's numbers with their labels, in the file's order
    private static readonly IReadOnlyList<(string Field, string Label)> WeaponBoxes =
    [
        (NewWeapon.HandsField, "Hands"),
        (NewWeapon.BlowTimeField, "Blow time"),
        (NewWeapon.DamageField, "Damage"),
        (NewWeapon.PenetrationField, "Penetration"),
        (NewWeapon.LeastSkillField, "Least skill"),
        (NewWeapon.LeastStrengthField, "Least strength"),
        (NewWeapon.FullStrengthField, "Full strength"),
        (NewWeapon.ReloadField, "Reload"),
    ];

    /// <summary>
    /// The item a new item stood in as before kinds (the older way): item 60, the trinket's plain item, which the game and its cards
    /// never test by number. The tests add items the older way with it; the form adds them by kind, a trinket first.
    /// </summary>
    internal const int DefaultStandIn = 60;

    /// <summary>The kind the add form proposes: a trinket, the plain kind no rule of the game tests (rough spot 4 of the 1.3 dry run).</summary>
    internal static readonly ItemKind DefaultKind = new(ItemKinds.Trinket);

    // the kind bits that make an item worn or carried in a battle, as the game's own item list sets them (every armour has 0x40, metal,
    //   or 0x04000000, the others; every shield 0x80) and the arrows, quarrels and balls (0x40000, 0x100000, 0x200000); the weapons'
    //   and the mounts' bits are the rules' own (Darklands.Core.Items.ItemFlags)
    private const uint ArmourBits = 0x0400_0040;
    private const uint ShieldBits = 0x0000_0080;
    private const uint AmmunitionBits = 0x0034_0000;

    /// <summary>
    /// What a stand-in makes a new item made the older way, in words, from the stand-in's kind bits: a hand weapon, a missile weapon,
    /// ammunition, armour, a shield, a mount, or an ordinary item.
    /// </summary>
    internal static string StandInWords(Darklands.Content.Formats.World.DarklandItemDefinition item)
    {
        var bits = ItemKinds.BitsOf(item);
        var name = item.Name.Length > 0 ? item.Name : $"item {item.Code.ToString(CultureInfo.InvariantCulture)}";
        var what = (bits & Darklands.Core.Items.ItemFlags.HandWeapon) != 0 ? "a hand weapon"
            : (bits & Darklands.Core.Items.ItemFlags.MissileWeapon) != 0 ? "a missile weapon"
            : (bits & AmmunitionBits) != 0 ? "ammunition"
            : (bits & ArmourBits) != 0 ? "armour"
            : (bits & ShieldBits) != 0 ? "a shield"
            : (bits & Darklands.Core.Items.ItemFlags.Mount) != 0 ? "a mount"
            : "an ordinary item, no weapon, armour, shield or mount";
        return $"Made the older way, as a copy of {name}, {what}: saved games hold {name} in its place, so it is kept.";
    }

    /// <summary>What a kind makes a new item, in words: the kind's own (the slot, the skill) and the game item a saved game holds.</summary>
    internal static string KindWords(ItemKind kind) =>
        kind.Row is { } row ? $"The kind decides what the new item is and does: {row.Words}." : "";

    // the choices of "not traded"
    private static readonly string[] TradeChoices = ["as its kind", "traded", "not traded"];

    // the choices of "Sold in shops", in the order of the list
    private static readonly string[] StockChoices = ["Not sold", "Always in stock", "By chance"];

    /// <summary>
    /// Adds a new item to the mod, named <paramref name="name"/>, of <paramref name="kind"/>, and shows the items again (the tests and
    /// Add). Returns why it was refused (the check's words), or null.
    /// </summary>
    internal string? AddNewItem(string name, ItemKind kind)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        return Added(project.AddNewItem(name, kind), $"a {kind}");
    }

    /// <summary>
    /// Adds a new item the older way, standing in as game item <paramref name="standIn"/> (KINDS-Q1: it gets that item's kind and
    /// numbers, and saved games hold that item), and shows the items again (the tests). Returns why it was refused, or null.
    /// </summary>
    internal string? AddNewItem(string name, int standIn)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        var standInName = standIn >= 0 && standIn < project.Game.World.Items.Items.Count ? project.Game.World.Items.Items[standIn].Name : "";
        return Added(project.AddNewItem(name, standIn), $"standing in as item:{standIn.ToString(CultureInfo.InvariantCulture)} ({standInName}): it is and does what that item is and does");
    }

    private string? Added((NewItem? Item, string? Refused) added, string what)
    {
        var (item, refused) = added;
        Say([refused is null ? ($"Added the new item {item!.Id}, {what}.", WorkshopTheme.Ok) : ("Not added: " + refused, WorkshopTheme.Bad)]);
        ModHasChanged();
        if (refused is null)
        {
            ShowSelected();
        }
        return refused;
    }

    /// <summary>
    /// Sets a field of a new item to the text typed (empty: the kind's, or none). Besides the file's fields: the kind as
    /// "weapon/edged", "startFrom" with a game item, and the parts of "shops" (<see cref="RecordsProject.ShopsStockField"/> …).
    /// Returns why it was refused, or null (the tests and the boxes).
    /// </summary>
    internal string? SetNewItemField(string id, string field, string text)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        var refused = project.SetNewItem(id, field, text);
        ModHasChanged();
        return refused;
    }

    /// <summary>Saves the mod, checks it, and starts the game with the first member carrying a new item (the tests and Try). Returns what happened.</summary>
    internal string TryNewItem(string id, int card, int city) => Try(() => RecordsTry.NewItem(id, card, city, Project!.Id));

    /// <summary>
    /// Saves the mod, checks it, and starts the game inside the shop that sells new item <paramref name="id"/> in city <paramref name="city"/>
    /// (<paramref name="shop"/>: its number in <see cref="RecordsTry.Shops"/>' shop table), the first member carrying one too (the tests and Try).
    /// </summary>
    internal string TryNewItemInShop(string id, int city, int shop) =>
        Try(() => RecordsTry.NewItemInShop(id, city, RecordsTry.Shops.First(s => s.Shop == shop), Project!.Layered, Project.Id));

    /// <summary>Saves the mod, checks it, and opens the game's load screen on the Try's saved games, with the mod or without it (the tests and Try).</summary>
    internal string TrySavedGames(bool withMod)
    {
        if (withMod)
        {
            return Try(() => RecordsTry.SavedGames(Project!.Id, withMod: true));
        }
        if (Project is not { } project)
        {
            return "";
        }
        Save();
        var said = RecordsTry.Start(RecordsTry.SavedGames(project.Id, withMod: false), project.Folder, _gameFolder, withMod: false);
        Say([(said, said.StartsWith("The game starts", StringComparison.Ordinal) ? WorkshopTheme.Ok : WorkshopTheme.Bad)]);
        return said;
    }

    // the add form: what a new item is, a name, its kind (said in words), Add; and the saved-game Try
    private Control NewItemsPanel()
    {
        var project = Project!;
        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(Words("A new item says what it is: its kind, and for a weapon, ammunition, armour or a shield its category. The kind "
            + "decides how the game treats it, and a saved game holds the kind's plain game item in its place, with the new item in its "
            + "companion file, so the game loads without the mod and brings the item back with it. A weapon fights with its own numbers, "
            + "an armour protects with its own; shops may sell it. The game numbers new items from 200 on, in load order (55 in all at most); "
            + "the mod's cards give them (\"giveItem\" with the item's id) and test them (\"has\").", 11.5, WorkshopTheme.Muted));
        foreach (var item in project.AddedItems)
        {
            body.Children.Add(NewItemBlock(item));
        }

        var name = new TextBox { Watermark = "Name, like Pilgrim's badge", Width = 200, Padding = new Thickness(6, 3) };
        ToolTip.SetTip(name, "The new item's name, as the game shows it.");
        var kind = KindList(DefaultKind);
        var kindSays = Words(KindWords(DefaultKind), 11.5, WorkshopTheme.Muted);
        kind.SelectionChanged += (_, _) => kindSays.Text = KindWords(KindAt(kind.SelectedIndex));
        var add = WorkshopTheme.Outline(new TextBlock { Text = "Add a new item" });
        var why = Words("", 11, WorkshopTheme.Bad);
        add.Click += (_, _) =>
        {
            if (AddNewItem(name.Text ?? "", KindAt(kind.SelectedIndex)) is { } refused)
            {
                why.Text = refused;
            }
        };
        body.Children.Add(Row(name, Words("Kind:", 12.5), kind, add));
        body.Children.Add(kindSays);
        body.Children.Add(why);

        var without = WorkshopTheme.Outline(new TextBlock { Text = "Load a saved game without the mod" });
        var with = WorkshopTheme.Outline(new TextBlock { Text = "…with the mod" });
        without.Click += (_, _) => TrySavedGames(withMod: false);
        with.Click += (_, _) => TrySavedGames(withMod: true);
        body.Children.Add(Words("Try a saved game: carry a new item (Try below an item), save the game, then open the game's load screen on the "
            + "Try's saved games without the mod (the kind's plain item is in the pack) and with it (the new item is back).", 11.5, WorkshopTheme.Muted));
        body.Children.Add(Row(without, with));
        return Panel("New items", body, $"{project.AddedItems.Count} of the mod");
    }

    // one new item: its id and kind, its fields in boxes (empty: the kind's plain item's), traded or not, its fighting numbers, the
    //   shops that sell it, a way out, and its Try
    private Border NewItemBlock(NewItem item)
    {
        var project = Project!;
        var game = project.Game.Original.World.Items.Items;
        var saved = game[item.StandIn];
        var why = Words("", 11, WorkshopTheme.Bad);
        var kind = KindList(item.Kind ?? DefaultKind);
        kind.SelectionChanged += (_, _) =>
        {
            var chosen = KindAt(kind.SelectedIndex);
            if (chosen != item.Kind)
            {
                if (SetNewItemField(item.Id, NewItems.KindField, KindText(chosen)) is { } refused)
                {
                    why.Text = refused;
                    return;
                }
                ShowSelected();
            }
        };
        var remove = WorkshopTheme.Ghost(new TextBlock { Text = "Remove", FontSize = 11.5 }, "Takes the item out of the mod; saved games that hold it keep its plain item");
        remove.Click += (_, _) =>
        {
            project.RemoveNewItem(item.Id);
            Say([($"Removed the new item {item.Id}.", WorkshopTheme.Muted)]);
            ModHasChanged();
            ShowSelected();
        };

        var fields = FieldGrid();
        var standInValues = new Dictionary<string, string>
        {
            [NewItems.NameField] = "",
            [NewItems.ShortNameField] = $"the name's first {NewItems.ShortNameLength.ToString(CultureInfo.InvariantCulture)} letters",
            [NewItems.ValueField] = $"{saved.Name}'s: {saved.Value.ToString(CultureInfo.InvariantCulture)}",
            [NewItems.WeightField] = $"{saved.Name}'s: {saved.Weight.ToString(CultureInfo.InvariantCulture)}",
            [NewItems.QualityField] = $"{saved.Name}'s: {saved.Quality.ToString(CultureInfo.InvariantCulture)}; {FieldLabels.ItemHint(NewItems.QualityField)}",
            [NewItems.RarityField] = $"{saved.Name}'s: {saved.Rarity.ToString(CultureInfo.InvariantCulture)}; {FieldLabels.ItemHint(NewItems.RarityField)}",
        };
        foreach (var (field, label) in NewItemBoxes)
        {
            var text = field switch
            {
                NewItems.NameField => item.Name,
                NewItems.ShortNameField => item.ShortName,
                NewItems.ValueField => item.Value?.ToString(CultureInfo.InvariantCulture),
                NewItems.WeightField => item.Weight?.ToString(CultureInfo.InvariantCulture),
                NewItems.QualityField => item.Quality?.ToString(CultureInfo.InvariantCulture),
                _ => item.Rarity?.ToString(CultureInfo.InvariantCulture),
            };
            var tip = field == NewItems.NameField ? $"The item's name, {NewItems.NameLength.ToString(CultureInfo.InvariantCulture)} letters at most; press Enter"
                : $"Press Enter; empty: {saved.Name}'s, the item a saved game holds in its place";
            AddField(fields, label, NumberBox(item.Id, field, label, text, field == NewItems.NameField ? "" : saved.Name + "'s", tip, why), standInValues[field]);
        }
        var trade = new ComboBox { ItemsSource = TradeChoices, SelectedIndex = item.NotTraded switch { null => 0, false => 1, true => 2 }, Width = 200 };
        ToolTip.SetTip(trade, "Whether shops buy and sell the item: as its kind's plain item, always, or never (a quest item).");
        trade.SelectionChanged += (_, _) =>
        {
            var refused = SetNewItemField(item.Id, NewItems.NotTradedField, trade.SelectedIndex switch { 1 => "false", 2 => "true", _ => "" });
            why.Text = refused ?? "";
            if (refused is null)
            {
                ShowSelected();
            }
        };
        AddField(fields, "Trade", trade, saved.Flags[4] >= 0x80 ? $"{saved.Name} is not traded" : $"{saved.Name} is traded");

        var children = new List<Control>
        {
            Row(new TextBlock { Text = item.Name, FontSize = 14, FontWeight = Avalonia.Media.FontWeight.SemiBold }, Code(item.Id, 11), Words("Kind:", 12.5), kind, remove),
            Words(item.Kind is { } k ? KindWords(k) : "", 11.5, WorkshopTheme.Muted),
        };
        if (item.KeepsStandIn)
        {
            children.Add(Tips.Set(Words(StandInWords(saved), 11.5, WorkshopTheme.Muted), Tips.NewItemStandIn));
        }
        children.Add(fields);
        if (FightingBlock(item, why) is { } fighting)
        {
            children.Add(fighting);
        }
        children.Add(ShopsBlock(item, why));
        children.Add(why);

        children.Add(NewItemTry(item));

        var stack = new StackPanel { Spacing = 6 };
        foreach (var child in children)
        {
            stack.Children.Add(child);
        }
        return new Border
        {
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8),
            Child = stack,
        };
    }

    /// <summary>
    /// The Try of a new item: carry it to the shop that sells it, the city's gate or one of the mod's cards, with the chips of the cities
    /// whose shops sell it. The item's block shows it, and so does the toolbar's "Try in the game" while the item is shown (trip 12: the
    /// toolbar's Try lacked "Carry it there").
    /// </summary>
    private Control NewItemTry(NewItem item)
    {
        var project = Project!;
        var children = new List<Control>();
        // Try: carrying it at a city's gate, or at one of the mod's cards
        var cities = RecordCatalogue.Kind("city")!.Rows(_data);
        var city = CityChoice(cities);
        ToolTip.SetTip(city, "The city whose gate (or the mod's card in it) the Try starts at.");
        // where shops sell it in this game (ROUGH-4), when it is sold at all
        GameData? layered = null;
        IReadOnlyList<(int City, int Shop)> sold = [];
        string? said = null;
        if (item.Shops is not null && item.NotTraded != true && project.Layered is { } withMod && withMod.NewItemCode(item.Id) is { } code)
        {
            layered = withMod;
            sold = RecordsTry.SoldIn(withMod, code);
            (var suggested, _, said) = RecordsTry.Suggest(withMod, sold, city.City, 1);
            city.City = suggested;
        }
        // where the Try starts: the shop that sells it (when one does), the city's gate, or one of the mod's cards (trip 11)
        var starts = new List<(string Words, int? Card)>();
        if (sold.Count > 0)
        {
            starts.Add(("the shop that sells it", null));
        }
        starts.Add(("the city gate", RecordsTry.CityGate));
        starts.AddRange(project.Declared().Cards.Where(n => n != RecordsTry.CityGate).Select(n => ($"the mod's card {n.ToString(CultureInfo.InvariantCulture)}", (int?)n)));
        var card = new ComboBox { ItemsSource = starts.Select(s => s.Words).ToList(), SelectedIndex = 0, MinWidth = 160 };
        ToolTip.SetTip(card, "Where the Try starts: the shop that sells the item (when a city's shop does), the city's gate, or one of the mod's cards.");
        var carry = WorkshopTheme.Outline(new TextBlock());
        // what the button will do, said on it: the shop it opens in, or the place it starts at
        (int City, int Shop)? ShopStart() => starts[Math.Max(0, card.SelectedIndex)].Card is null && sold.Count > 0
            ? sold.Cast<(int City, int Shop)?>().FirstOrDefault(s => s!.Value.City == city.City) ?? sold[0] : null;
        void ShowStart()
        {
            var words = ShopStart() is { } shopStart && layered is not null
                ? $"Carry it to {RecordsTry.ShopName(shopStart.Shop)} of {RecordsTry.CityName(layered, shopStart.City)}"
                : $"Carry it to the {(starts[Math.Max(0, card.SelectedIndex)].Card == RecordsTry.CityGate ? "gate" : "card")} of {RecordsTry.CityName(project.Layered, city.City)}";
            ((TextBlock)carry.Content!).Text = words;
            Tips.Set(carry, ShopStart() is null ? "Saves the mod, then starts the game with the first member carrying this item, at the place chosen."
                : "Saves the mod, then starts the game inside the shop that sells this item in the city chosen, the first member carrying one too. If the city's shops do not sell it, the first city that does is used.");
        }
        card.SelectionChanged += (_, _) => ShowStart();
        city.SelectionChanged += (_, _) => ShowStart();
        carry.Click += (_, _) =>
        {
            if (ShopStart() is { } at)
            {
                TryNewItemInShop(item.Id, at.City, at.Shop);
            }
            else
            {
                TryNewItem(item.Id, starts[Math.Max(0, card.SelectedIndex)].Card ?? RecordsTry.CityGate, city.City);
            }
        };
        ShowStart();
        children.Add(Row(Words("Try: the first member carries it at", 12, WorkshopTheme.Muted), card, Words("of", 12, WorkshopTheme.Muted), city, carry));
        // the chips only choose the city: nothing starts until the button is pressed (trip 11)
        if (layered is not null && item.Shops is not null && layered.NewItemCode(item.Id) is { } soldCode)
        {
            children.Add(SoldInLine(layered, soldCode, true, sold, said, (c, _) => city.City = c));
            if (sold.Count > 0)
            {
                children.Add(Words("A city only chooses where the Try starts; press the button above to start it.", 11.5, WorkshopTheme.Muted));
            }
        }
        var stack = new StackPanel { Spacing = 6 };
        foreach (var child in children)
        {
            stack.Children.Add(child);
        }
        return stack;
    }

    // a weapon's fighting numbers (KINDS-Q2, design §3.4): Start from a game weapon of its kind, the eight boxes with their ranges, the
    //   animation; an armour's protection; a shield or ammunition says why it has none; null for the other kinds
    private Control? FightingBlock(NewItem item, TextBlock why)
    {
        if (item.Kind is not { } kind || kind.Kind is not (ItemKinds.Weapon or ItemKinds.Armour or ItemKinds.Shield or ItemKinds.Ammunition))
        {
            return null;
        }
        var project = Project!;
        var game = project.Game.Original.World.Items.Items;
        var body = new StackPanel { Spacing = 4 };
        if (kind.Kind is ItemKinds.Shield or ItemKinds.Ammunition)
        {
            body.Children.Add(Words(kind.Kind == ItemKinds.Shield
                ? "A shield blocks by its size and its quality, as the game's own shields: it has no numbers of its own."
                : "Ammunition has no numbers of its own: the weapon that shoots it decides the damage, as with the game's own.", 11.5, WorkshopTheme.Muted));
            return Section("Fighting", body);
        }
        // the game items of its kind, to start from
        var same = Enumerable.Range(0, NewItems.FirstCode).Where(c => c < game.Count && game[c].Name.Length > 0 && ItemKinds.OfRecord(game[c]) == kind).ToList();
        var startFrom = new ComboBox { ItemsSource = same.Select(c => game[c].Name).ToList(), MinWidth = 200, PlaceholderText = "a game item of its kind" };
        ToolTip.SetTip(startFrom, Tips.StartFrom);
        startFrom.SelectionChanged += (_, _) =>
        {
            if (startFrom.SelectedIndex >= 0)
            {
                var refused = SetNewItemField(item.Id, RecordsProject.StartFromField, same[startFrom.SelectedIndex].ToString(CultureInfo.InvariantCulture));
                why.Text = refused ?? "";
                if (refused is null)
                {
                    ShowSelected();
                }
            }
        };
        body.Children.Add(Row(Words("Start from", 12.5), startFrom));
        var grid = FieldGrid();
        if (kind.Kind == ItemKinds.Armour)
        {
            var range = NewWeapon.Range(NewWeapon.ProtectionField, false);
            AddField(grid, "Protection", NumberBox(item.Id, NewWeapon.ProtectionField, "Protection", item.Protection?.ToString(CultureInfo.InvariantCulture), "",
                Tips.WeaponNumber(NewWeapon.ProtectionField, range.Why), why), range.Why);
            body.Children.Add(grid);
            return Section("Fighting", body);
        }
        var missile = ItemKinds.IsMissile(kind);
        foreach (var (field, label) in WeaponBoxes)
        {
            if (field == NewWeapon.ReloadField && !missile)
            {
                continue;
            }
            var range = NewWeapon.Range(field, missile, item.Weapon?.LeastStrength ?? 1);
            AddField(grid, label, NumberBox(item.Id, field, label, item.Weapon?.Get(field)?.ToString(CultureInfo.InvariantCulture), "",
                Tips.WeaponNumber(field, range.Why), why), range.Why);
        }
        // the animation: its kind's own, or a game weapon's of its category
        var animations = new List<int?> { null };
        animations.AddRange(same.Where(c => game[c].Type != game[item.StandIn].Type).Select(c => (int?)c));
        var animation = new ComboBox
        {
            ItemsSource = animations.Select(c => c is { } code ? game[code].Name : "its kind's own").ToList(),
            SelectedIndex = Math.Max(0, animations.IndexOf(item.Animation)),
            Width = 200,
        };
        ToolTip.SetTip(animation, Tips.Animation);
        animation.SelectionChanged += (_, _) =>
        {
            var chosen = animation.SelectedIndex > 0 ? animations[animation.SelectedIndex] : null;
            why.Text = SetNewItemField(item.Id, NewWeapon.AnimationField, chosen?.ToString(CultureInfo.InvariantCulture) ?? "") ?? "";
        };
        AddField(grid, "Animation", animation, $"{game[item.StandIn].Name}'s by default");
        body.Children.Add(grid);
        return Section("Fighting", body);
    }

    // the shops that sell it (SHOPS-1, design §4.7): not sold, always in stock or by chance; the kinds of shop that deal in its kind
    //   (the others greyed, with the reason); only in some cities; under "by chance" the chance in a small, a middling and a large city
    private Control ShopsBlock(NewItem item, TextBlock why)
    {
        var project = Project!;
        var body = new StackPanel { Spacing = 4 };
        var stock = new ComboBox { ItemsSource = StockChoices, SelectedIndex = item.Shops is not { } s ? 0 : s.Always ? 1 : 2, Width = 200 };
        ToolTip.SetTip(stock, Tips.ShopsStock);
        stock.SelectionChanged += (_, _) =>
        {
            var refused = SetNewItemField(item.Id, RecordsProject.ShopsStockField, stock.SelectedIndex switch { 1 => NewShops.Always, 2 => NewShops.Chance, _ => "" });
            why.Text = refused ?? "";
            if (refused is null)
            {
                ShowSelected();
            }
        };
        body.Children.Add(Row(Words("Sold in shops", 12.5), stock));
        if (item.NotTraded == true)
        {
            body.Children.Add(Words("An item not traded is sold in no shop: set Trade first.", 11.5, WorkshopTheme.Muted));
        }
        if (item.Shops is not { } offer)
        {
            return Section("Shops", body);
        }
        var dealing = project.Dealing(item);
        var what = item.Kind is { } kind ? (kind.Row?.Words ?? kind.ToString()).Split(" (", 2)[0] : "this kind of item";
        var boxes = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var (shopKind, words, _, _) in ShopKinds.All)
        {
            var deals = dealing.Contains(shopKind);
            var box = new CheckBox { Content = ShopLabel(shopKind), IsChecked = offer.At.Contains(shopKind), IsEnabled = deals, Margin = new Thickness(0, 0, 12, 0) };
            Tips.Set(box, Tips.ShopKind(shopKind, words, deals, what));
            box.IsCheckedChanged += (_, _) =>
            {
                var at = ShopKinds.Kinds.Where(k => k == shopKind ? box.IsChecked == true : offer.At.Contains(k));
                var refused = SetNewItemField(item.Id, RecordsProject.ShopsAtField, string.Join(",", at));
                why.Text = refused ?? "";
                if (refused is null)
                {
                    ShowSelected();
                }
            };
            boxes.Children.Add(box);
        }
        body.Children.Add(boxes);
        // "by chance" ticks every kind of shop that deals in the item when it is chosen: said, so the ticks are not a surprise (trip 10)
        if (dealing.Count > 0 && dealing.All(offer.At.Contains) && offer.At.All(dealing.Contains))
        {
            body.Children.Add(Words(AllTickedWords, 11.5, WorkshopTheme.Muted));
        }
        var cities = NumberBox(item.Id, RecordsProject.ShopsCitiesField, "Only in these cities",
            string.Join(", ", offer.Cities.Select(c => c.ToString(CultureInfo.InvariantCulture))), "every city", Tips.ShopCities, why);
        var cityNames = RecordCatalogue.Kind("city")!.Rows(_data);
        var named = string.Join(", ", offer.Cities.Select(c => c < cityNames.Count ? cityNames[c].Title : c.ToString(CultureInfo.InvariantCulture)));
        body.Children.Add(Row(Words("Only in these cities", 12.5), cities, Words(named, 11, WorkshopTheme.Faint)));
        if (!offer.Always)
        {
            var saved = project.Game.Original.World.Items.Items[item.StandIn];
            var rarity = item.Rarity ?? saved.Rarity;
            var offered = ((sbyte)(item.Quality ?? saved.Quality) + 25) / 2;
            string Chance(int size) => Trading.StockChanceOf(size - 1, rarity, offered).ToString(CultureInfo.InvariantCulture) + " %";
            body.Children.Add(Tips.Set(Words($"Chance a shop has it: a small city (size 3) {Chance(3)}, a middling city (5) {Chance(5)}, a large city (8) {Chance(8)}; "
                + $"outside cities {Chance(2)}. The same answer on every visit of a game.", 11.5, WorkshopTheme.Muted), Tips.StockChance));
        }
        return Section("Shops", body);
    }

    /// <summary>What is said under the shop kinds while every kind that deals in the item is ticked (as choosing a way to sell it ticks them).</summary>
    internal const string AllTickedWords = "Every kind of shop that deals in this kind of item is ticked for you. Untick the ones that should not sell it.";

    /// <summary>
    /// A kind of shop in plain words, as the Shops tick boxes label it ("Artificers' guild" for <c>artificer</c>): the ids the file
    /// writes (<c>arms-outfitter</c>) stay in the file and in the tips.
    /// </summary>
    internal static string ShopLabel(string kind) => kind switch
    {
        "blacksmith" => "Blacksmiths' guild, village smithy",
        "swordsmith" => "Swordsmiths' guild",
        "armourer" => "Armourers' guild",
        "bowyer" => "Bowyers' guild",
        "artificer" => "Artificers' guild",
        "clothmaker" => "Clothmakers' guild",
        "merchant" => "Marketplace merchants",
        "arms-outfitter" => "Arms outfitter",
        "foreign-trader" => "Foreign traders",
        "pawnshop" => "Pawnshop",
        "stable" => "Stables",
        "castle" => "Castle armoury",
        "monastery" => "Monastery",
        "caravan" => "Road caravans",
        _ => kind,
    };

    // a titled part of an item's block
    private static Control Section(string title, Control body) => new StackPanel
    {
        Spacing = 4,
        Margin = new Thickness(0, 6, 0, 0),
        Children = { new TextBlock { Text = title, FontSize = 13, FontWeight = Avalonia.Media.FontWeight.SemiBold }, body },
    };

    private static Grid FieldGrid() => new() { ColumnDefinitions = new ColumnDefinitions("110,210,*") };

    // a row of a field grid: its label, its box, and in grey its default or range
    private static void AddField(Grid grid, string label, Control box, string hint)
    {
        var line = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        foreach (var (c, column) in new (Control, int)[] { (Words(label, 12.5), 0), (box, 1), (Words(hint, 11, WorkshopTheme.Faint), 2) })
        {
            Grid.SetColumn(c, column);
            Grid.SetRow(c, line);
            c.Margin = new Thickness(0, 2, 10, 2);
            c.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(c);
        }
    }

    // a box for one of a new item's fields: applied on Enter or leaving it; a refusal is said in the block's line and marked in red
    private TextBox NumberBox(string id, string field, string label, string? text, string watermark, string tip, TextBlock why)
    {
        var box = new TextBox { Text = text ?? "", Width = 200, Padding = new Thickness(6, 3), Watermark = watermark };
        ToolTip.SetTip(box, tip);
        var last = box.Text;
        var cue = EnterCue.Attach(box, () => last);
        void Apply()
        {
            if (box.Text == last)
            {
                return;
            }
            if (SetNewItemField(id, field, box.Text ?? "") is { } refused)
            {
                why.Text = $"{label}: {refused}";
                box.BorderBrush = B(WorkshopTheme.Bad);
                return;
            }
            last = box.Text;
            why.Text = "";
            box.BorderBrush = B(WorkshopTheme.Accent);
            cue();
        }
        box.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                Apply();
                e.Handled = true;
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        box.LostFocus += (_, _) => Apply();
        return box;
    }

    // the kinds and categories, in the table's order, said in words
    private static ComboBox KindList(ItemKind selected)
    {
        var list = new ComboBox { MinWidth = 260, MaxDropDownHeight = 420 };
        foreach (var row in ItemKinds.All)
        {
            list.Items.Add(new ComboBoxItem { Content = row.Kind.Category.Length > 0 ? $"{row.Kind.Kind} · {row.Kind.Category}" : row.Kind.Kind });
        }
        list.SelectedIndex = Math.Max(0, ItemKinds.All.ToList().FindIndex(r => r.Kind == selected));
        Tips.Set(list, Tips.NewItemKind);
        return list;
    }

    private static ItemKind KindAt(int index) => index >= 0 && index < ItemKinds.All.Count ? ItemKinds.All[index].Kind : DefaultKind;

    // the kind as SetNewItem takes it: "weapon/edged", "trinket"
    private static string KindText(ItemKind kind) => kind.Category.Length > 0 ? $"{kind.Kind}/{kind.Category}" : kind.Kind;
}
