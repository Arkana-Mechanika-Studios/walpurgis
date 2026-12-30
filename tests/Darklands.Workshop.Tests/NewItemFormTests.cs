using Avalonia.Headless;
using Darklands.Content.Records;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records page's new items (release 1.3; STANDIN-1, KINDS-Q2, SHOPS-1), drawn without a screen, on a copy of the example mod in a
/// temporary folder: the mod's pilgrim's badge is listed under the items, a trinket; a stand-in the game tests by number is refused
/// with the reason; a new item is added by kind, its fields set (and a value out of range refused), saved beside the badge and
/// checked; a new weapon is given its numbers (started from a game weapon, one changed, one out of range refused) and sold in shops
/// (a shop that does not deal in it refused); Try starts the game carrying it, and opens the load screen on the Try's saves without
/// the mod and with it. With DARKLANDS_WORKSHOP_RECORDS_SHOTS set, pictures of the forms are saved there. No game text is written here.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class NewItemFormTests
{
    private const string Badge = "wayside-shrine:pilgrim-badge";
    private const int IronSpike = 60;

    private static string SampleMod()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent;
        }
        return Path.Combine(folder!.FullName, "docs", "mods", "wayside-shrine");
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    /// <summary>The hints beside an item's quality and rarity say the chances the game's shop table gives; the other fields have none.</summary>
    [Fact]
    public void QualityAndRarityHaveHints()
    {
        Assert.Equal("most items have 25, relics and quest items up to 99", FieldLabels.ItemHint(NewItems.QualityField));
        Assert.Equal("0 is common, 12 a relic; a 4 is on sale 45 % of the time in a small city, 100 % in the largest", FieldLabels.ItemHint(NewItems.RarityField));
        Assert.Empty(FieldLabels.ItemHint(NewItems.ValueField));
    }

    [Fact]
    public async Task TheSamplesBadgeIsListedAndANewItemIsAddedCheckedAndTried()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-new-item-form").FullName;
        var folder = Path.Combine(root, "wayside-shrine");
        CopyFolder(SampleMod(), folder);
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        try
        {
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsView(files.Root) { Width = 1500, Height = 1500 };
                window.Show();
                window.OpenMod(folder);
                var project = window.Project!;
                // the sample's badge and staff, read from its records/items.json
                Assert.Equal(2, project.AddedItems.Count);
                var badge = project.AddedItems[0];
                Assert.Equal((new ItemKind(ItemKinds.Weapon, "polearm"), 22), (project.AddedItems[1].Kind, project.AddedItems[1].Animation));
                Assert.Equal(new NewItem(Badge, IronSpike, "Pilgrim's badge", "Badge", Value: 8, NotTraded: true) { Kind = new ItemKind(ItemKinds.Trinket) }, badge);
                window.ShowKind(RecordCatalogue.Kind("item")!);
                window.ShowRecord(IronSpike);
                if (shots is { Length: > 0 })
                {
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-14-game-item.png"));
                }
                // the mod's new items are a list of their own (release 1.3), the add form at its top
                window.ShowNew(NewThing.Items);
                window.ShowAdder();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                if (shots is { Length: > 0 })
                {
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-15-new-items.png"));
                }

                // a potion and an empty slot cannot be stand-ins; nor can a name too long for the item list
                Assert.Contains("potions", window.AddNewItem("Holy water", 95), StringComparison.Ordinal);
                Assert.Contains("an empty slot", window.AddNewItem("Holy water", 180), StringComparison.Ordinal);
                Assert.Contains("20 at most", window.AddNewItem("A name much longer than twenty", 20), StringComparison.Ordinal);
                Assert.Equal(2, project.AddedItems.Count);

                // a new item of a kind: its id from the name, its plain item the kind's, its fields set, a weight out of range refused
                Assert.Null(window.AddNewItem("Shrine token", new ItemKind(ItemKinds.Trinket)));
                var token = project.AddedItems[2];
                Assert.Equal(("wayside-shrine:shrine-token", IronSpike), (token.Id, token.StandIn));
                if (shots is { Length: > 0 })
                {
                    window.ShowNew(NewThing.Items);
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-16-new-trinket.png"));
                }
                Assert.Null(window.SetNewItemField(token.Id, NewItems.ValueField, "3"));
                Assert.Null(window.SetNewItemField(token.Id, NewItems.ShortNameField, "Token"));
                Assert.Contains("0 to 255", window.SetNewItemField(token.Id, NewItems.WeightField, "300"), StringComparison.Ordinal);
                Assert.Contains("cannot be a stand-in", window.SetNewItemField(token.Id, NewItems.StandInField, "item:64"), StringComparison.Ordinal);
                Assert.Null(window.SetNewItemField(token.Id, NewItems.NotTradedField, "true"));
                Assert.Equal(new NewItem("wayside-shrine:shrine-token", IronSpike, "Shrine token", "Token", Value: 3, NotTraded: true) { Kind = new ItemKind(ItemKinds.Trinket) },
                    project.AddedItems[2]);

                // a new weapon: started from a game weapon of its kind, a number changed, one out of range refused; sold by chance at the
                //   artificer (a clothmaker does not deal in polearms)
                Assert.Null(window.AddNewItem("Shrine staff", new ItemKind(ItemKinds.Weapon, "polearm")));
                var staff = project.AddedItems[3];
                Assert.Equal(21, staff.StandIn);
                Assert.Equal(project.WeaponNumbersOf(21), staff.Weapon);
                Assert.Null(window.SetNewItemField(staff.Id, RecordsProject.StartFromField, "22"));
                Assert.Equal(project.WeaponNumbersOf(22), project.AddedItems[3].Weapon);
                Assert.Null(window.SetNewItemField(staff.Id, NewWeapon.DamageField, "6"));
                Assert.Contains("from 1 to 20", window.SetNewItemField(staff.Id, NewWeapon.DamageField, "30"), StringComparison.Ordinal);
                Assert.Contains("only a missile weapon reloads", window.SetNewItemField(staff.Id, NewWeapon.ReloadField, "40"), StringComparison.Ordinal);
                Assert.Null(window.SetNewItemField(staff.Id, RecordsProject.ShopsStockField, NewShops.Chance));
                Assert.Contains("a clothmaker does not deal", window.SetNewItemField(staff.Id, RecordsProject.ShopsAtField, "artificer, clothmaker"), StringComparison.Ordinal);
                Assert.Null(window.SetNewItemField(staff.Id, RecordsProject.ShopsAtField, "artificer, monastery"));
                Assert.Null(window.SetNewItemField(staff.Id, RecordsProject.ShopsCitiesField, "3, 12"));
                staff = project.AddedItems[3];
                Assert.Equal(6, staff.Weapon!.Damage);
                Assert.Equal(new Darklands.Core.Items.ShopOffer(false, ["artificer", "monastery"], [3, 12]), staff.Shops);
                if (shots is { Length: > 0 })
                {
                    window.ShowNew(NewThing.Items);
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-17-new-weapon.png"));
                }
                // made another kind: its plain item, numbers and shops follow (body armour: its protection, no weapon numbers; the
                //   monastery kept, the artificer dropped: it deals in no armour)
                Assert.Null(window.SetNewItemField(staff.Id, NewItems.KindField, "armour/body"));
                Assert.Equal((37, (NewWeapon?)null, project.ProtectionOf(37)), (project.AddedItems[3].StandIn, project.AddedItems[3].Weapon, project.AddedItems[3].Protection));
                Assert.Equal(["monastery"], project.AddedItems[3].Shops!.At);
                Assert.Null(window.SetNewItemField(staff.Id, NewItems.KindField, "weapon/polearm"));
                Assert.Null(window.SetNewItemField(staff.Id, NewWeapon.DamageField, "6"));
                Assert.Null(window.SetNewItemField(staff.Id, RecordsProject.ShopsAtField, "artificer, monastery"));

                // saved beside the badge, read back as they are, and checked as the game checks them
                window.Save();
                Assert.True(project.SavedFilesMatch());
                Assert.Empty(window.RunCheck());
                var text = File.ReadAllText(Path.Combine(folder, "records", "items.json"));
                Assert.Contains($"\"{Badge}\"", text, StringComparison.Ordinal);
                var written = WrittenRecord.Of(text, "wayside-shrine:shrine-token");
                Assert.Equal(("trinket", "Shrine token"), ((string?)written["kind"], (string?)written["name"]));
                Assert.Contains("\"damage\": 6", text, StringComparison.Ordinal);
                Assert.Contains("\"stock\": \"chance\"", text, StringComparison.Ordinal);
                Assert.Contains(project.ChangeList(withGameValues: false), l => l.StartsWith("new item \"wayside-shrine:shrine-token\"", StringComparison.Ordinal));
                // the layer the page tries: item 200 the badge, 202 the token, each with its plain item's type; 203 the staff with its numbers
                var layered = project.Layered.World.Items.Items;
                Assert.Equal(("Pilgrim's badge", "Shrine token"), (layered[200].Name, layered[202].Name));
                Assert.Equal(layered[IronSpike].Type, layered[202].Type);
                Assert.Equal(6, project.Layered.World.ItemDefinitions[203].NewItem!.Weapon!.Value.Damage);
                // the translation template holds the new items' names
                Assert.Contains("mod-wayside-shrine-item-shrine-token-name = Shrine token", project.TextKeyTemplate(), StringComparison.Ordinal);

                // Try: the first member carries the token at the mod's shrine card of city 3
                Assert.StartsWith("The game starts", window.TryNewItem(token.Id, 366, 3), StringComparison.Ordinal);
                var arguments = Assert.Single(started).ArgumentList;
                Assert.Equal(folder, arguments[arguments.IndexOf("--mod") + 1]);
                var scenario = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(arguments[arguments.IndexOf("--scenario") + 1]), out var error)!;
                Assert.Null(error);
                Assert.Equal((366, 3, "wayside-shrine:shrine-token"), (scenario.Card, scenario.Place, scenario.Items!.Single().NewItem));

                // the Try's saved games: without the mod (no --mod, and --no-mods so the settings file's mods stay out), then with it
                started.Clear();
                Assert.StartsWith("The game starts", window.TrySavedGames(withMod: false), StringComparison.Ordinal);
                arguments = Assert.Single(started).ArgumentList;
                Assert.Contains("--no-mods", arguments);
                Assert.DoesNotContain("--mod", arguments);
                scenario = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(arguments[arguments.IndexOf("--scenario") + 1]), out error)!;
                Assert.Equal("LoadGameScreen", scenario.Screen);
                started.Clear();
                Assert.StartsWith("The game starts", window.TrySavedGames(withMod: true), StringComparison.Ordinal);
                Assert.Equal(folder, started.Single().ArgumentList[started.Single().ArgumentList.IndexOf("--mod") + 1]);

                // removed: the file no longer holds it
                Assert.True(project.RemoveNewItem(token.Id));
                Assert.True(project.RemoveNewItem(staff.Id));
                window.Save();
                Assert.DoesNotContain("shrine-token", File.ReadAllText(Path.Combine(folder, "records", "items.json")), StringComparison.Ordinal);
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            RecordsTry.StartProcessForTests = null;
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A card naming a new item the mod does not add is the Workshop check's finding (the game would not play the mod alone).</summary>
    [Fact]
    public void ACardNamingANewItemTheModDoesNotAddIsAFinding()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-new-item-check").FullName;
        try
        {
            var folder = Path.Combine(root, "wayside-shrine");
            CopyFolder(SampleMod(), folder);
            File.Delete(Path.Combine(folder, "records", "items.json"));
            var project = RecordsProject.Open(folder, Darklands.Content.GameData.For(files));
            Assert.Contains(project.Check(), f => f.Where == Badge && f.Message.Contains("which the mod does not add", StringComparison.Ordinal));
            // the uses of the cards still list (the item unnumbered, named "?")
            Assert.NotEmpty(project.CardUses());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
