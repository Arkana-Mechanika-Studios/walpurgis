using System.Text.Json.Nodes;
using Avalonia.Threading;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>A mod.json written by hand that is JSON but not what the game reads: the Workshop's pages open all the same.</summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class MalformedModTests
{
    /// <summary>A text where a thing should stand: every page opens, and the check says it.</summary>
    [Theory]
    [InlineData("state", "{ \"seen\": \"flag\" }", "seen")]
    [InlineData("quests", "{ \"letter\": \"carry it\" }", "letter")]
    [InlineData("cityStates", "{ \"feast\": \"in Bremen\" }", "feast")]
    public Task AWordInPlaceOfAThingIsSaidByTheCheckAndThePagesOpen(string key, string value, string named) => WorkshopWindowTests.Session.Value.Dispatch(() =>
    {
        OutsideChangesTests.OnMod(project =>
        {
            Assert.Null(project.AddCard(CardEdits.NewCard(370, CardWords.TravelMap), "New card"));
            project.Save();
            OutsideChangesTests.Rewrite(project, r => r[key] = JsonNode.Parse(value));
            var shell = GuideShots.Shell(GameFolder.Files!.Root, out var window, 1280, 800);
            try
            {
                shell.OpenMod(project.Folder);
                foreach (var page in new[] { ShellPart.OverviewKey, ShellPart.CardsKey, ShellPart.StateKey, ShellPart.RoadKey, ShellPart.CitiesKey })
                {
                    shell.Show(page);
                    Dispatcher.UIThread.RunJobs();
                }
                Assert.Contains(shell.Check(), f => f.Message.Contains(named, StringComparison.Ordinal));
            }
            finally
            {
                window.Close();
            }
        });
        return true;
    }, CancellationToken.None);
}
