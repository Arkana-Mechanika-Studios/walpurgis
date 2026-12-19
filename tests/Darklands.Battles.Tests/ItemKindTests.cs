using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Formats.Exe;
using Darklands.Content.Records;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Persistence;
using Darklands.Presentation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// A new item's kind (STANDIN-1, KINDS-Q1, KINDS-Q5, KINDS-W2; design note DESIGN-kinds-shops-saints-2026-12-18.md §2.7): the table of
/// kinds and their plain items against the game's own list; reading <c>"kind"</c> with each category; an older mod's <c>"standIn"</c>
/// read exactly as in rc1; the two agreeing or not; and saved games that bring an item back from the item it was saved as.
/// </summary>
public sealed class ItemKindTests
{
    /// <summary>A new mod folder with a bare mod.json and its records/items.json.</summary>
    private static string Mod(string id, string items)
    {
        var folder = Path.Combine(TempCopies.Create("darklands-item-kind-mod-"), id);
        Directory.CreateDirectory(Path.Combine(folder, RecordPatchFiles.Folder));
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), $$"""{ "name": "{{id}}", "version": "1" }""");
        File.WriteAllText(Path.Combine(folder, RecordPatchFiles.Folder, "items.json"), items);
        return folder;
    }

    /// <summary>
    /// Every kind and category maps to one plain item, whose type and kind bits in the game's list are the table's; none is an item the
    /// game tests by number, nor item 0 (the watch's card), nor shares its type with a relic or an empty slot, but the short bow (as
    /// the game's own St. Hubert's Bow shares it); a weapon category's skill is the one the battle reads for the plain type.
    /// </summary>
    [Fact]
    public void EachKindsPlainItemHasTheKindsTypeAndBitsAndIsNeverTestedByNumber()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var list = GameData.For(files).World.Items.Items;
        var tables = CombatTablesReader.Read(DarklandsExecutable.Load(files));
        Assert.Equal(ItemKinds.All.Count, ItemKinds.All.Select(r => r.PlainItem).Distinct().Count());
        Assert.Equal(9, ItemKinds.Kinds.Count);
        var skills = new Dictionary<string, int> { ["edged"] = 0, ["impact"] = 1, ["flail"] = 2, ["polearm"] = 3, ["thrown"] = 4, ["bow"] = 5, ["crossbow"] = 6, ["handgun"] = 6 };
        foreach (var row in ItemKinds.All)
        {
            var plain = list[row.PlainItem];
            var bits = (uint)(plain.Flags[0] | plain.Flags[1] << 8 | plain.Flags[2] << 16) | (uint)plain.Flags[3] << 24;
            Assert.Equal((row.Type, row.Bits), (plain.Type, bits));
            Assert.Null(NewItems.StandInProblem(row.PlainItem));
            Assert.NotEqual(0, row.PlainItem);
            // the kind read back from the plain item is the row's own (an older mod naming that item gets the same kind)
            Assert.Equal(row.Kind, ItemKinds.OfStandIn(plain));
            var sharers = Enumerable.Range(150, 50).Where(c => list[c].Type == row.Type).ToList();
            if (row.Kind == new ItemKind(ItemKinds.Weapon, "bow"))
            {
                // the short bow's type is St. Hubert's Bow's too, as in the game itself
                Assert.All(sharers, c => Assert.InRange(c, 150, 171));
            }
            else
            {
                Assert.Empty(sharers);
            }
            if (row.Kind.Kind == ItemKinds.Weapon)
            {
                Assert.Equal(skills[row.Kind.Category], tables.SkillCategory(row.Type));
            }
        }
    }

    /// <summary>Each kind and category written in a mod's file is read as itself, with its plain item, and written back the same.</summary>
    [Theory]
    [InlineData("""{ "kind": "trinket" }""", "trinket", "", 60)]
    [InlineData("""{ "kind": "tool" }""", "tool", "", 63)]
    [InlineData("""{ "kind": "light" }""", "light", "", 57)]
    [InlineData("""{ "kind": "instrument" }""", "instrument", "", 66)]
    [InlineData("""{ "kind": "mount" }""", "mount", "", 71)]
    [InlineData("""{ "kind": "weapon", "category": "edged", "hands": 1, "blowTime": 50, "damage": 7, "penetration": 2, "leastSkill": 10, "leastStrength": 12, "fullStrength": 30 }""", "weapon", "edged", 7)]
    [InlineData("""{ "kind": "weapon", "category": "handgun", "hands": 2, "blowTime": 0, "damage": 12, "penetration": 6, "leastSkill": 10, "leastStrength": 12, "fullStrength": 99, "reload": 180 }""", "weapon", "handgun", 31)]
    [InlineData("""{ "kind": "ammunition", "category": "quarrel" }""", "ammunition", "quarrel", 34)]
    [InlineData("""{ "kind": "armour", "wornOn": "body", "metal": true, "protection": 4 }""", "armour", "body-metal", 41)]
    [InlineData("""{ "kind": "armour", "wornOn": "limbs", "protection": 1 }""", "armour", "limbs", 46)]
    [InlineData("""{ "kind": "shield", "size": "large" }""", "shield", "large", 56)]
    public void AKindIsReadWithItsPlainItemAndWrittenBack(string fields, string kind, string category, int plain)
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        var record = fields[..^1] + ", \"name\": \"Thing\" }";
        var mod = Mod("m", $$"""{ "m:thing": {{record}} }""");
        var read = RecordPatchFiles.Read(mod, game, "m");
        Assert.Empty(read.Findings);
        var item = Assert.Single(read.NewItems);
        Assert.Equal((new ItemKind(kind, category), plain, false), (item.Kind, item.StandIn, item.KeepsStandIn));
        RecordPatchFiles.Write(mod, RecordCatalogue.Kind("item")!, read.Patches, read.NewItems);
        Assert.DoesNotContain("standIn", File.ReadAllText(Path.Combine(mod, RecordPatchFiles.Folder, "items.json")), StringComparison.Ordinal);
        Assert.Equal(read.NewItems, RecordPatchFiles.Read(mod, game, "m").NewItems);
    }

    /// <summary>What the kind fields refuse, with the reason in words.</summary>
    [Theory]
    [InlineData("""{ "kind": "potion", "name": "T" }""", "m:t kind", "must be one of trinket")]
    [InlineData("""{ "kind": "weapon", "name": "T" }""", "m:t category", "is missing: a weapon's category is edged")]
    [InlineData("""{ "kind": "weapon", "category": "sword", "name": "T" }""", "m:t category", "is not one")]
    [InlineData("""{ "kind": "armour", "name": "T" }""", "m:t wornOn", "is worn on the \"body\" or the \"limbs\"")]
    [InlineData("""{ "kind": "armour", "wornOn": "body", "metal": 1, "name": "T" }""", "m:t metal", "must be true")]
    [InlineData("""{ "kind": "shield", "name": "T" }""", "m:t size", "a shield's size is small, medium or large")]
    [InlineData("""{ "kind": "trinket", "category": "edged", "name": "T" }""", "m:t category", "a trinket has no category")]
    [InlineData("""{ "kind": "weapon", "category": "edged", "size": "small", "name": "T" }""", "m:t size", "its own is \"category\"")]
    [InlineData("""{ "kind": "trinket", "metal": true, "name": "T" }""", "m:t metal", "only armour is metal")]
    [InlineData("""{ "category": "edged", "standIn": "item:60", "name": "T" }""", "m:t category", "goes with \"kind\"")]
    [InlineData("""{ "name": "T" }""", "m:t", "says not what it is")]
    [InlineData("""{ "kind": "trinket", "name": "T", "kinds": 1 }""", "m:t kinds", "a new item's kind sets its type")]
    [InlineData("""{ "kind": "trinket", "name": "T", "unnamed1": 1 }""", "m:t unnamed1", "a new item's kind sets its type")]
    [InlineData("""{ "kind": "weapon", "category": "edged", "standIn": "item:60", "name": "T" }""", "m:t standIn", "is Iron Spike, a trinket")]
    public void TheKindFieldsRefuseWhatTheyCannotBe(string record, string where, string why)
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        var read = RecordPatchFiles.Read(Mod("m", $$"""{ "m:t": {{record}} }"""), game, "m");
        Assert.Empty(read.NewItems);
        Assert.Contains(read.Findings, f => f.Where == where && f.Message.Contains(why, StringComparison.Ordinal));
    }

    /// <summary>
    /// A new weapon's and armour's own fighting numbers (KINDS-Q2, KINDS-W1, KINDS-W3, KINDS-W4, KINDS-W5): read and written back, and
    /// what they refuse, with the reason in words.
    /// </summary>
    [Theory]
    [InlineData("""{ "kind": "weapon", "category": "edged", "name": "T" }""", "m:t hands", "is missing: a new weapon or armour gives all its fighting numbers")]
    [InlineData("""{ "kind": "weapon", "category": "edged", "name": "T", "hands": 1, "blowTime": 10, "damage": 7, "penetration": 2, "leastSkill": 10, "leastStrength": 12, "fullStrength": 30 }""", "m:t blowTime", "from 25 (the dagger's, the quickest) to 200")]
    [InlineData("""{ "kind": "weapon", "category": "edged", "name": "T", "hands": 3, "blowTime": 50, "damage": 7, "penetration": 2, "leastSkill": 10, "leastStrength": 12, "fullStrength": 30 }""", "m:t hands", "1 (one hand")]
    [InlineData("""{ "kind": "weapon", "category": "edged", "name": "T", "hands": 1, "blowTime": 50, "damage": 21, "penetration": 2, "leastSkill": 10, "leastStrength": 12, "fullStrength": 30 }""", "m:t damage", "from 1 to 20")]
    [InlineData("""{ "kind": "weapon", "category": "edged", "name": "T", "hands": 1, "blowTime": 50, "damage": 7, "penetration": 0, "leastSkill": 10, "leastStrength": 12, "fullStrength": 30 }""", "m:t penetration", "from 1 to 9")]
    [InlineData("""{ "kind": "weapon", "category": "edged", "name": "T", "hands": 1, "blowTime": 50, "damage": 7, "penetration": 2, "leastSkill": 10, "leastStrength": 12, "fullStrength": 11 }""", "m:t fullStrength", "from the least strength, 12, to 99")]
    [InlineData("""{ "kind": "weapon", "category": "edged", "name": "T", "hands": 1, "blowTime": 50, "damage": 7, "penetration": 2, "leastSkill": 10, "leastStrength": 12, "fullStrength": 30, "reload": 40 }""", "m:t reload", "only a missile weapon reloads")]
    [InlineData("""{ "kind": "weapon", "category": "bow", "name": "T", "hands": 1, "blowTime": 50, "damage": 7, "penetration": 2, "leastSkill": 10, "leastStrength": 12, "fullStrength": 30 }""", "m:t reload", "is missing")]
    [InlineData("""{ "kind": "weapon", "category": "thrown", "name": "T", "hands": 2, "blowTime": 50, "damage": 7, "penetration": 2, "leastSkill": 10, "leastStrength": 12, "fullStrength": 30, "reload": 40 }""", "m:t hands", "a thrown weapon is held in one hand")]
    [InlineData("""{ "kind": "weapon", "category": "edged", "name": "T", "hands": 1, "blowTime": 50, "damage": 7, "penetration": 2, "leastSkill": 10, "leastStrength": 12, "fullStrength": 30, "animation": "item:14" }""", "m:t animation", "must be a game weapon of the same category")]
    [InlineData("""{ "kind": "weapon", "category": "edged", "name": "T", "hands": 1, "blowTime": 50, "damage": 7, "penetration": 2, "leastSkill": 10, "leastStrength": 12, "fullStrength": 30, "animation": "sword" }""", "m:t animation", "by its id")]
    [InlineData("""{ "kind": "shield", "size": "small", "name": "T", "damage": 3 }""", "m:t damage", "a shield blocks by its size and quality")]
    [InlineData("""{ "kind": "ammunition", "category": "arrow", "name": "T", "damage": 3 }""", "m:t damage", "the weapon that shoots it decides the damage")]
    [InlineData("""{ "kind": "armour", "wornOn": "body", "name": "T" }""", "m:t protection", "is missing")]
    [InlineData("""{ "kind": "armour", "wornOn": "body", "name": "T", "protection": 10 }""", "m:t protection", "from 0 to 9")]
    [InlineData("""{ "kind": "trinket", "name": "T", "protection": 1 }""", "m:t protection", "only armour has")]
    public void TheFightingNumbersRefuseWhatTheyCannotBe(string record, string where, string why) => TheKindFieldsRefuseWhatTheyCannotBe(record, where, why);

    /// <summary>A new item's "shops" (SHOPS-1, KINDS-Q4): what it refuses, with the reason in words.</summary>
    [Theory]
    [InlineData("""{ "kind": "trinket", "name": "T", "notTraded": true, "shops": { "stock": "always" } }""", "m:t shops", "goes not with \"notTraded\"")]
    [InlineData("""{ "kind": "trinket", "name": "T", "shops": { "at": [ "merchant" ] } }""", "m:t shops stock", "is missing")]
    [InlineData("""{ "kind": "trinket", "name": "T", "shops": { "stock": "sometimes" } }""", "m:t shops stock", "must be \"always\"")]
    [InlineData("""{ "kind": "trinket", "name": "T", "shops": { "stock": "always", "at": [] } }""", "m:t shops at", "must list one kind of shop or more")]
    [InlineData("""{ "kind": "trinket", "name": "T", "shops": { "stock": "always", "at": [ "inn" ] } }""", "m:t shops at", "\"inn\" is not a kind of shop")]
    [InlineData("""{ "kind": "trinket", "name": "T", "shops": { "stock": "always", "at": [ "blacksmith" ] } }""", "m:t shops at", "a blacksmith does not deal in this kind of item; the shops that do: merchant")]
    [InlineData("""{ "kind": "armour", "wornOn": "body", "metal": true, "protection": 4, "name": "T", "shops": { "stock": "always", "at": [ "clothmaker" ] } }""", "m:t shops at", "a clothmaker does not deal")]
    [InlineData("""{ "kind": "trinket", "name": "T", "shops": { "stock": "always", "cities": [ "city:92" ] } }""", "m:t shops cities", "is not a city")]
    [InlineData("""{ "kind": "trinket", "name": "T", "shops": { "stock": "always", "days": 3 } }""", "m:t shops days", "has no part")]
    public void TheShopsRefuseWhatTheyCannotBe(string record, string where, string why) => TheKindFieldsRefuseWhatTheyCannotBe(record, where, why);

    /// <summary>A new item's "shops" is read (all dealing shops when "at" is left out) and written back the same.</summary>
    [Fact]
    public void TheShopsAreReadAndWrittenBack()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        var mod = Mod("m", """
            { "m:staff": { "kind": "weapon", "category": "polearm", "name": "Staff", "hands": 2, "blowTime": 45, "damage": 5, "penetration": 1,
                "leastSkill": 8, "leastStrength": 14, "fullStrength": 30, "shops": { "stock": "chance", "at": [ "artificer", "monastery" ], "cities": [ "city:3" ] } },
              "m:lamp": { "kind": "light", "name": "Lamp", "shops": { "stock": "always" } } }
            """);
        var read = RecordPatchFiles.Read(mod, game, "m");
        Assert.Empty(read.Findings);
        Assert.Equal(new Core.Items.ShopOffer(false, ["artificer", "monastery"], [3]), read.NewItems[0].Shops);
        Assert.Equal(Core.Rules.ShopKinds.Dealing(ItemKinds.All.Single(r => r.Kind.Kind == "light").Bits), read.NewItems[1].Shops!.At);
        RecordPatchFiles.Write(mod, RecordCatalogue.Kind("item")!, read.Patches, read.NewItems);
        Assert.Equal(read.NewItems, RecordPatchFiles.Read(mod, game, "m").NewItems);
    }

    /// <summary>
    /// The numbers are read with the item, written back the same, and given to the rules beside the item's record (its id, its own
    /// numbers in the tables' terms, the borrowed animation's type); an older mod's weapon with a stand-in alone has none and fights as
    /// its stand-in.
    /// </summary>
    [Fact]
    public void ANewWeaponsNumbersAreReadWrittenBackAndGivenToTheRules()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var mod = Mod("m", """
            { "m:sword": { "kind": "weapon", "category": "edged", "name": "Sword", "hands": 1, "blowTime": 50, "damage": 7, "penetration": 2, "leastSkill": 10, "leastStrength": 12, "fullStrength": 30, "animation": "item:3" },
              "m:mail": { "kind": "armour", "wornOn": "body", "metal": true, "name": "Mail", "protection": 6 },
              "m:old": { "standIn": "item:3", "name": "Old" } }
            """);
        var read = RecordPatchFiles.Read(mod, game, "m");
        Assert.Empty(read.Findings);
        var sword = read.NewItems[0];
        Assert.Equal(new NewWeapon(1, 50, 7, 2, 10, 12, 30), sword.Weapon);
        Assert.Equal(3, sword.Animation);
        Assert.Equal(6, read.NewItems[1].Protection);
        Assert.Null(read.NewItems[2].Weapon);
        RecordPatchFiles.Write(mod, RecordCatalogue.Kind("item")!, read.Patches, read.NewItems);
        Assert.Equal(read.NewItems, RecordPatchFiles.Read(mod, game, "m").NewItems);

        var played = GameData.With(files, [new ModRecords("m", "M", "1", read.Patches) { NewItems = read.NewItems }]);
        var definitions = played.World.ItemDefinitions;
        Assert.Equal(new Core.Items.NewItemRules("m:sword")
        {
            Weapon = new Core.Battles.WeaponNumbers(50, 0x12, 7, 10, 12, 30, 0), AnimationType = game.World.Items.Items[3].Type,
        }, definitions[200].NewItem);
        Assert.Equal((sbyte)6, definitions[201].NewItem!.Protection);
        Assert.Equal(new Core.Items.NewItemRules("m:old"), definitions[202].NewItem);
        // the game's items carry none
        Assert.All(definitions.Take(200), d => Assert.Null(d.NewItem));
    }

    /// <summary>
    /// KINDS-Q1: an older mod's record with "standIn" alone (every game item a new item may stand in for) is placed in the item list as
    /// the same 46 bytes as rc1 placed it (the stand-in's record under the mod's name and fields), and gets the stand-in's kind; a record
    /// with a kind and a stand-in of that kind keeps the stand-in (saved games keep holding it), and the writer keeps it.
    /// </summary>
    [Fact]
    public void AnOlderModsStandInIsPlacedAsBeforeAndGetsItsKind()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var original = game.FileBytes("DARKLAND.LST");
        var allowed = Enumerable.Range(0, NewItems.FirstCode).Where(c => NewItems.StandInProblem(c) is null).ToList();
        var mod = Mod("m", "{ " + string.Join(", ", allowed.Take(NewItems.MaxCount).Select(c =>
            $$"""
            "m:t{{c}}": { "standIn": "item:{{c}}", "name": "Thing {{c}}", "value": 77 }
            """)) + " }");
        var read = RecordPatchFiles.Read(mod, game, "m");
        Assert.Empty(read.Findings);
        var placed = NewItems.AddTo(original, NewItems.Place([new ModRecords("m", "", "", []) { NewItems = read.NewItems }]));
        for (var i = 0; i < read.NewItems.Count; i++)
        {
            var item = read.NewItems[i];
            Assert.NotNull(item.Kind);
            Assert.Equal(ItemKinds.OfStandIn(game.World.Items.Items[item.StandIn]), item.Kind);
            // rc1's record: the stand-in's bytes, the mod's name, short name and value over them
            var expected = original.AsSpan(3 + item.StandIn * 46, 46).ToArray();
            Array.Clear(expected, 0, 30);
            Core.GameTextCodec.Encode(item.Name).CopyTo(expected, 0);
            Core.GameTextCodec.Encode(item.ShownShortName).AsSpan(0, Math.Min(10, item.ShownShortName.Length)).ToArray().CopyTo(expected, 20);
            expected[0x2C] = 77;
            expected[0x2D] = 0;
            Assert.Equal(expected, placed.AsSpan(3 + (200 + i) * 46, 46).ToArray());
        }

        // a kind and a stand-in that agree: the stand-in is kept, in the item and in the file the Workshop writes
        var both = Mod("b", """{ "b:sword": { "kind": "weapon", "category": "edged", "standIn": "item:3", "name": "Sword", "hands": 1, "blowTime": 50, "damage": 7, "penetration": 2, "leastSkill": 10, "leastStrength": 12, "fullStrength": 30 } }""");
        var agreed = Assert.Single(RecordPatchFiles.Read(both, game, "b").NewItems);
        Assert.Equal((3, true), (agreed.StandIn, agreed.KeepsStandIn));
        Assert.Contains("\"standIn\": \"item:3\"", NewItems.Text(agreed), StringComparison.Ordinal);
        // an rc1 record (the badge, stand-in item 60) written again: the kind, and no stand-in (it is the trinket's plain item)
        var badge = Assert.Single(RecordPatchFiles.Read(Mod("w", """{ "w:badge": { "standIn": "item:60", "name": "Badge" } }"""), game, "w").NewItems);
        Assert.Equal("\"w:badge\": { \"kind\": \"trinket\", \"name\": \"Badge\" }", NewItems.Text(badge));
    }

    /// <summary>
    /// A save whose companion file says the item was saved as another game item (a mod that changed the item's kind between versions,
    /// or an rc1 stand-in) brings it back from that item, with its type and weight now; a place holding something else stays as it is.
    /// </summary>
    [Fact]
    public void ASavedItemComesBackFromTheItemItWasSavedAs()
    {
        var state = new GameState(new Core.Randomness.MscRandom(1));
        var member = new Character { Status = CharacterStatus.Able };
        state.Roster.Characters.Add(member);
        // saved by an older version as a long sword (item 3, type 1); the item is now an edged weapon kept as the dagger (item 7, type 5)
        member.Pack[0] = new ItemStack(3, 1, 30, 1, 6);
        member.Pack[1] = new ItemStack(60, 101, 25, 1, 1);
        member.Pack.Stacks = 2;
        var items = new[] { new SavedNewItem(200, "m:sword", 7, 1, 7) { Type = 5 } };
        var saved = new JsonArray(
            new JsonObject { ["in"] = "character", ["at"] = new JsonArray(0, 0), ["item"] = "m:sword", ["standIn"] = 3 },
            new JsonObject { ["in"] = "character", ["at"] = new JsonArray(0, 1), ["item"] = "m:sword", ["standIn"] = 3 });
        var notes = new List<string>();
        Assert.Equal(1, NewItemSaves.Restore(saved, state, items, notes));
        Assert.Equal(new ItemStack(200, 5, 30, 1, 7), member.Pack[0]);
        Assert.Equal(new ItemStack(60, 101, 25, 1, 1), member.Pack[1]);
        Assert.Contains(notes, n => n.Contains("now of another kind", StringComparison.Ordinal));
        Assert.Contains(notes, n => n.Contains("is no longer item 3 there", StringComparison.Ordinal));

        // an entry without its own "standIn" (none is written so) falls back to the item's plain item
        member.Pack[1] = new ItemStack(7, 5, 25, 1, 1);
        Assert.Equal(1, NewItemSaves.Restore(new JsonArray(new JsonObject { ["in"] = "character", ["at"] = new JsonArray(0, 1), ["item"] = "m:sword" }), state, items, []));
        Assert.Equal(200, member.Pack[1].Code);
    }

    /// <summary>
    /// An equipped new item keeps its number through a save (KINDS-Q2): the companion file lists it by slot, and a game saved before
    /// slots were listed (rc1) finds it by the one new item of the slot's type and quality in the pack; a game item's slot stays a game
    /// item's.
    /// </summary>
    [Fact]
    public void AnEquippedNewItemIsEquippedAgainAfterASave()
    {
        var state = new GameState(new Core.Randomness.MscRandom(1));
        var member = new Character { Status = CharacterStatus.Able };
        state.Roster.Characters.Add(member);
        member.Pack[0] = new ItemStack(7, 5, 25, 1, 1);
        member.Pack[1] = new ItemStack(200, 5, 30, 1, 3);
        member.Pack[2] = new ItemStack(201, 68, 25, 1, 9);
        member.Pack.Stacks = 3;
        member.Weapon = new EquippedItem(5, 30, 200);
        member.VitalArmor = new EquippedItem(68, 25, 201);
        member.Shield = new EquippedItem(5, 25);
        var items = new[] { new SavedNewItem(200, "m:sword", 7, 3, 7) { Type = 5 }, new SavedNewItem(201, "m:mail", 37, 9, 37) { Type = 68 } };
        var places = new List<StoodIn>();
        NewItemSaves.EquippedIn(state, items, places);
        Assert.Equal(2, places.Count);
        var json = NewItemSaves.ToJson(places);

        // the slots as the .SAV keeps them: type and quality
        member.Weapon = new EquippedItem(5, 30);
        member.VitalArmor = new EquippedItem(68, 25);
        NewItemSaves.Restore(json, state, items, []);
        Assert.Equal(new EquippedItem(5, 30, 200), member.Weapon);
        Assert.Equal(new EquippedItem(68, 25, 201), member.VitalArmor);
        Assert.Equal(new EquippedItem(5, 25), member.Shield);

        // rc1: no slot listed; the one new item of the slot's type and quality in the pack
        member.Weapon = new EquippedItem(5, 30);
        member.VitalArmor = new EquippedItem(68, 25);
        NewItemSaves.Restore(new JsonArray(), state, items, []);
        Assert.Equal(new EquippedItem(5, 30, 200), member.Weapon);
        Assert.Equal(new EquippedItem(68, 25, 201), member.VitalArmor);
        Assert.Equal(new EquippedItem(5, 25), member.Shield);
    }
}
