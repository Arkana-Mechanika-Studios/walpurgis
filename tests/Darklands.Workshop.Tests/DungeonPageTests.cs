using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The card editor's Dungeon page (docs/MODS.md "Dungeons"): added from the palette it is one the game reads; its form's changes write
/// what the game reads and leave out what it takes anyway; its example is built by the game's own builders from the player's files. With
/// DARKLANDS_DUNGEON_SHOTS set, pictures of the board and the form are saved there.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class DungeonPageTests
{
    private static JsonObject New() => DungeonForm.New("enemy:7");

    [Fact]
    public void WhatTheGameTakesAnywayIsLeftOut()
    {
        var dungeon = New();
        foreach (var (key, usual, other) in new (string, JsonNode, JsonNode)[] { ("size", "small", "large"), ("guard", "some", "many"), ("usualLoot", true, false), ("newEachTime", false, true) })
        {
            var changed = DungeonForm.With(dungeon, key, other);
            Assert.True(JsonNode.DeepEquals(other, changed[key]), key);
            Assert.False(DungeonForm.With(changed, key, usual).ContainsKey(key), key);
        }
        Assert.True(JsonNode.DeepEquals(New(), dungeon));
        var leader = new JsonObject { ["enemy"] = "enemy:9" };
        var anywhere = DungeonForm.ChangeLeader(leader, "waits", "anywhere");
        Assert.Equal("anywhere", (string?)anywhere["waits"]);
        Assert.True(JsonNode.DeepEquals(leader, DungeonForm.ChangeLeader(anywhere, "waits", "deep")));
    }

    [Fact]
    public void TheObjectFollowsTheChestsAndTheLeader()
    {
        var dungeon = DungeonForm.With(DungeonForm.With(New(), "leader", new JsonObject { ["enemy"] = "enemy:7" }), "object", new JsonObject { ["item"] = "item:58" });
        Assert.False(DungeonForm.ObjectOnLeader(dungeon));
        // a small mine has no chests: the leader takes it
        var mine = DungeonForm.With(dungeon, "kind", "mine");
        Assert.False(DungeonForm.HasChests(mine));
        Assert.True(DungeonForm.ObjectOnLeader(mine));
        // the leader taken out of a larger one: it lies in a chest again
        Assert.False(DungeonForm.ObjectOnLeader(DungeonForm.With(DungeonForm.With(mine, "size", "large"), "leader", null)));
    }

    [Fact]
    public void ADungeonIsSaidInPlainWords()
    {
        var dungeon = DungeonForm.With(DungeonForm.With(New(), "leader", new JsonObject { ["enemy"] = "enemy:9" }), "object", new JsonObject { ["item"] = "item:58" });
        string? Name(string id) => id switch { "enemy:7" => "Robbers", "enemy:9" => "a Knight", _ => "a Book" };
        Assert.Equal("a small castle held by Robbers, led by a Knight, with a Book to find", DungeonForm.Words(dungeon, Name));
        Assert.StartsWith("It is won when the leader is beaten and the party has the object.", DungeonForm.WonWhen(dungeon), StringComparison.Ordinal);
        Assert.StartsWith("It is won when no foe is left in it.", DungeonForm.WonWhen(New()), StringComparison.Ordinal);
    }

    [Fact]
    public void TheBoardShowsItsFourWays()
    {
        var card = CardEdits.AddPageOf(new JsonObject { ["number"] = 400, ["pages"] = new JsonArray() }, "dungeon", "enemy:7").Card!;
        var box = Assert.Single(StoryBoard.Of(ModCard.Of(card)).Boxes);
        Assert.Equal((BoardKind.Dungeon, "Dungeon"), (box.Kind, box.Tag));
        Assert.Equal([("won", false), ("fled", false), ("beaten", false), ("surrendered", true)], box.Rows.Select(r => (r.Field, r.Implied)));
    }

    [Fact]
    public async Task ADungeonIsAddedFilledInAndItsExampleBuilt()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_DUNGEON_SHOTS");
        await GuideShots.InTemp("dl-dungeon-page", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, 1500, 1500);
                void Shot(string name, string? from = null)
                {
                    GuideShots.Settle();
                    GuideShots.Reveal(window, from ?? "Title (for you only)", top: true);
                    if (shots is { Length: > 0 })
                    {
                        Directory.CreateDirectory(shots);
                        window.CaptureRenderedFrame()?.Save(Path.Combine(shots, name + ".png"));
                    }
                }
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(ShellPart.CardsKey);
                    var editor = Assert.IsType<CardEditorView>(shell.Page);
                    editor.Show(366);
                    var project = editor.Project;
                    ModPage Page() => project.ModCardOf(366)!.Pages[^1];
                    string? Set(string key, JsonNode? value) => editor.Edit(c => CardEdits.SetPart(c, Page().Index, null, "dungeon", DungeonForm.With((JsonObject)Page().Json["dungeon"]!, key, value), key));

                    // added from the palette: the game reads it, and an example is there at once
                    Assert.Null(editor.AddPage("dungeon", 900, 900));
                    Assert.Equal(PageKind.Dungeon, Page().Kind);
                    Assert.Empty(editor.Problems);
                    Assert.InRange(editor.Built(Page()).Example!.Floors.Count, 2, 3);
                    Shot("form-1-new");

                    // filled in: a leader, the mod's own object, treasure, a larger castle
                    Assert.Null(Set("leader", new JsonObject { ["enemy"] = "enemy:12", ["quality"] = 5 }));
                    Assert.Null(Set("object", new JsonObject { ["item"] = "wayside-shrine:pilgrim-badge" }));
                    Assert.Null(Set("loot", new JsonArray(new JsonObject { ["item"] = "item:58", ["count"] = 2 })));
                    Assert.Null(Set("size", "medium"));
                    Assert.Empty(editor.Problems);
                    var (castle, words) = editor.Built(Page());
                    Assert.Equal(4, castle!.Floors.Count);
                    Assert.StartsWith("4 floors, ", words, StringComparison.Ordinal);
                    Assert.Single(castle.Floors, f => f.Words.Contains("the leader", StringComparison.Ordinal));
                    Assert.Single(castle.Floors, f => f.Words.Contains(", the object in ", StringComparison.Ordinal));
                    Shot("form-2-castle");
                    Shot("form-2-castle-example", "Something to find");
                    // a leader deep inside is not met on the floor of the way in
                    Assert.DoesNotContain("the leader", castle.Floors[0].Words, StringComparison.Ordinal);
                    new GuideShots().SavePart(window, "An example", "05-dungeon-example");

                    // another example has other rooms; kept for every game, it is written, and the next one replaces it
                    editor.AnotherExample(Page());
                    Assert.Equal(2, editor.ExampleShown(Page()));
                    Assert.False(Same(castle, editor.Built(Page()).Example!));
                    Assert.Null(Page().Json["dungeon"]!["example"]);
                    Assert.Null(Set("example", editor.ExampleShown(Page())));
                    editor.AnotherExample(Page());
                    Assert.Equal(3, (int)Page().Json["dungeon"]!["example"]!);

                    // a small mine: no chests, so the object is the leader's; then a large one
                    Assert.Null(Set("size", "small"));
                    Assert.Null(Set("kind", "mine"));
                    Assert.Empty(editor.Problems);
                    Assert.Contains(editor.Built(Page()).Example!.Floors, f => f.Words.Contains("the leader with the object", StringComparison.Ordinal));
                    Shot("form-3-small-mine");
                    Shot("form-3-small-mine-example", "Something to find");
                    Assert.Null(Set("size", "large"));
                    Assert.Equal(8, editor.Built(Page()).Example!.Floors.Count);
                    Shot("form-4-large-mine");
                    Shot("form-4-large-mine-example", "Something to find");

                    // the whole form stands in the drawer, the figures of its foes drawn
                    Assert.Contains(window.GetVisualDescendants().OfType<Button>(), b => (b.Content as TextBlock)?.Text == "Another example");
                    Assert.NotNull(project.DungeonBench().Figure(7, 0xFF000000));

                    // saved, the Workshop's check knows it
                    shell.Save();
                    Assert.Contains(project.CardUses(), l => l.Contains("a large mine: ", StringComparison.Ordinal));
                    Assert.DoesNotContain(project.CardNotes(), n => n.Message.Contains("no way to build", StringComparison.Ordinal));
                    Assert.Single(project.CardDungeons());

                    // a mistake is said, not thrown: a small mine with its leader taken out and an object to find
                    Set("size", "small");
                    Set("leader", null);
                    Assert.NotEmpty(editor.Problems);
                    Assert.Null(editor.Built(Page()).Example);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    private static bool Same(DungeonExample a, DungeonExample b) =>
        a.Floors.Count == b.Floors.Count && a.Floors.Zip(b.Floors).All(p => p.First.Plan.Pixels.AsSpan().SequenceEqual(p.Second.Plan.Pixels));
}
