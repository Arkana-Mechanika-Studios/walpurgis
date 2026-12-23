using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Darklands.Simulation;
using Darklands.Workshop.CardsPage;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// Two promises of the mod window's words. The toolbar's Try in the game works on the pages of the mod's new enemy types and new
/// potions, with the same action as the Try at the foot of those pages, and is grey with its reason while the mod has none. The
/// entry of the game's cards says what it opens: a list to search, and the map too only in developer mode.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class ToolbarTryAndCardsMenuTests
{
    [Theory]
    [InlineData("new:enemy", "Fight a band")]
    [InlineData("new:formula", "Open the alchemy bench")]
    public async Task TheToolbarTriesTheNewEnemyTypeOrPotionShownAsItsPageDoes(string part, string button)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await StoryBoardViewTests.InTempFolder("dl-toolbar-try", async root =>
        {
            var scenarios = new List<string>();
            RecordsTry.StartProcessForTests = start =>
            {
                scenarios.Add(File.ReadAllText(start.ArgumentList[start.ArgumentList.IndexOf("--scenario") + 1]));
                return true;
            };
            try
            {
                await WorkshopWindowTests.Session.Value.Dispatch(() =>
                {
                    var shell = StoryBoardViewTests.Shell(files.Root, out var window);
                    try
                    {
                        shell.NewMod(Path.Combine(root, "mods", "try-mod"), "Try mod");
                        shell.Show(part);
                        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

                        // none yet: grey, and the tip says what is missing
                        var toolbar = GuideShots.ButtonOf(shell, "Try in the game");
                        Assert.False(toolbar.IsEnabled);
                        Assert.Null(shell.TryContent);
                        Assert.Contains("to try yet", Assert.IsType<string>(ToolTip.GetTip(toolbar)), StringComparison.Ordinal);

                        // one added and shown: the toolbar's Try starts the same scenario as the page's own button
                        var enemy = part == "new:enemy";
                        Assert.Null(enemy ? shell.Records.AddNewEnemy("Toll keeper", 7) : shell.Records.AddNewPotion("Pilgrim's sunfire", 101));
                        shell.Records.ShowNewThing(enemy ? shell.Project!.AddedEnemies[0].Id : shell.Project!.AddedPotions[0].Id);
                        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                        Assert.True(toolbar.IsEnabled);
                        Press(GuideShots.ButtonOf(shell.Records, button));
                        Press(GuideShots.ButtonOf(Assert.IsAssignableFrom<Control>(shell.TryContent), button));
                        Assert.Equal(2, scenarios.Count);
                        Assert.Equal(scenarios[0], scenarios[1]);
                        var scenario = GameScenario.FromJson(scenarios[1], out var error)!;
                        Assert.Null(error);
                        Assert.Equal(enemy ? "try-mod:toll-keeper" : "try-mod:pilgrims-sunfire", enemy ? scenario.Battle!.NewEnemy : scenario.NewPotion);
                    }
                    finally
                    {
                        window.Close();
                    }
                }, CancellationToken.None);
            }
            finally
            {
                RecordsTry.StartProcessForTests = null;
            }
        });
    }

    [Fact]
    public async Task TheEntryOfTheGamesCardsSaysAListAndTheMapOnlyInDeveloperMode()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await StoryBoardViewTests.InTempFolder("dl-cards-menu", async root =>
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = StoryBoardViewTests.Shell(files.Root, out var window);
                try
                {
                    foreach (var developer in new[] { false, true })
                    {
                        shell.DeveloperMode(developer);
                        var entry = shell.MoreMenu().Items.OfType<MenuItem>().Single(i => (i.Header as string ?? "").StartsWith("The game's cards", StringComparison.Ordinal));
                        var (words, tip) = ((string)entry.Header!, Assert.IsType<string>(ToolTip.GetTip(entry)));
                        Assert.Contains("list", words, StringComparison.Ordinal);
                        Assert.Equal(developer, words.Contains("map", StringComparison.Ordinal));
                        Assert.Equal(developer, tip.Contains("map", StringComparison.Ordinal));
                        entry.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                        Assert.IsType<CardsView>(shell.Page);

                        // the start page's button says the same
                        var start = new StartPage([], 0, files.Root, null) { Open = _ => { }, NewPack = () => { }, OpenFolder = () => { }, ChooseGame = () => { }, Link = _ => { }, OpenCards = () => { }, DeveloperMode = developer }.Build();
                        Assert.Contains(start.GetLogicalDescendants().OfType<TextBlock>(), t => t.Text == words);
                    }
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    private static void Press(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
}
