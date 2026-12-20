using System.IO.Compression;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// Two faults the guide's pictures showed: a new card's first page hidden under the card's picture tile, and the Check naming the
/// Workshop's own layout file as "not a file the game knows".
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class GuideFixesTests
{
    // the boxes of the board, where the tile is pinned: none at the height of the tile may be under it
    private static void AssertClearOfTheTile(Window window, string step)
    {
        GuideShots.Settle();
        var board = window.GetVisualDescendants().OfType<StoryBoardView>().First();
        var tile = board.PinnedArea!.Value;
        foreach (var (key, box) in board.BoxesInFrame())
        {
            if (box.Top < tile.Bottom && box.Bottom > 0)
            {
                Assert.True(box.Left >= tile.Right, $"{step}: {key} starts at {box.Left:0}, under the tile that ends at {tile.Right:0}");
            }
        }
    }

    [Fact]
    public async Task PagesStayClearOfThePictureTile_WhateverBringsAnotherIntoView() => await GuideShots.InTemp("dl-tile", async root =>
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            var shell = GuideShots.Shell(files.Root, out var window);
            try
            {
                shell.NewMod(Path.Combine(root, "mods", "tile"), "Tile");
                shell.Show(ShellPart.CardsKey);
                var editor = shell.CardEditor!;
                editor.NewCard();
                AssertClearOfTheTile(window, "a new card");
                // the drawer narrows the board and the page is brought into view
                editor.ShowPage("start");
                AssertClearOfTheTile(window, "the first page open");
                // a second page far to the right is brought into view: the whole board moves left, the first page must not go under the tile
                editor.AddPage("text", 300, 300);
                AssertClearOfTheTile(window, "a page added");
                editor.PickPicture(JsonValue.Create(145));
                AssertClearOfTheTile(window, "a picture chosen");
                editor.ShowSettings(true);
                editor.ShowSettings(false);
                shell.Check();
                AssertClearOfTheTile(window, "after Check");

                // a box saved at the board's very corner is clear in the first view of the card
                editor.MoveBox("page:start", 0, 0);
                editor.Show(shell.Project!.ModCardList[0].Number);
                AssertClearOfTheTile(window, "a box saved at the corner");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    });

    [Fact]
    public async Task CheckDoesNotNameTheWorkshopsOwnLayoutFile_AndPackLeavesItOut() => await GuideShots.InTemp("dl-own-files", async root =>
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            var shell = GuideShots.Shell(files.Root, out var window);
            try
            {
                var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
                shell.OpenMod(folder);
                shell.Show(ShellPart.CardsKey);
                shell.CardEditor!.MoveBox("page:shrine", 40, 300);
                shell.Save();
                var layout = Path.Combine(folder, EditorLayout.FileName);
                Assert.True(File.Exists(layout));
                // a file the game does not know that is not the Workshop's is still said
                File.WriteAllText(Path.Combine(folder, "notes-for-me.txt"), "mine");

                shell.Check();
                var notes = shell.ProblemsPanel.Problems.Select(p => p.Text).ToList();
                Assert.DoesNotContain(notes, n => n.Contains(EditorLayout.FileName, StringComparison.Ordinal));
                Assert.Contains(notes, n => n.Contains("notes-for-me.txt", StringComparison.Ordinal));

                // Pack to share leaves the layout out: the box places only matter on the modder's own screen
                File.Delete(Path.Combine(folder, "notes-for-me.txt"));
                var zip = shell.Pack(ask: true);
                Assert.NotNull(zip);
                using var archive = ZipFile.OpenRead(zip!);
                Assert.DoesNotContain(archive.Entries, e => e.FullName.EndsWith(EditorLayout.FileName, StringComparison.Ordinal));
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    });
}
