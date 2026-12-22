using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// A part taken out of a mod gives up its id for good: a saved game still remembers it, so nothing new may get it (<see cref="UsedIds"/>).
/// </summary>
public sealed class UsedIdsTests
{
    [Fact]
    public void TheIdOfAPartTakenOutOfASavedModIsNotGivenAgain()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var game = GameData.For(files);
        var folder = Path.Combine(Directory.CreateTempSubdirectory("dl-used-ids").FullName, "used-ids");
        try
        {
            var project = RecordsProject.Create(folder, "Used ids", game);
            var card = project.FreeCardNumber();
            Assert.Equal(366, card);
            Assert.Null(project.AddCard(CardEdits.NewCard(card, CardWords.TravelMap), "New card"));
            Assert.Equal(("card366", "card366", "old-mill", "plague"), AddAll(project));

            // never saved, so never played: the ids are free again
            TakeOutAll(project);
            Assert.Equal(("card366", "card366", "old-mill", "plague"), AddAll(project));

            // saved: they are not, neither before the next save nor after it, nor when the mod is opened again
            project.Save();
            TakeOutAll(project);
            Assert.Equal(("card366-2", "card366-2", "old-mill-2", "plague2"), AddAll(project));
            TakeOutAll(project);
            project.Save();
            project = RecordsProject.Open(folder, game);
            Assert.Equal(("card366-2", "card366-2", "old-mill-2", "plague2"), AddAll(project));
            TakeOutAll(project);

            // a card's number, by which a saved game also remembers its encounters
            Assert.Null(project.RemoveCard(card));
            Assert.Equal(367, project.FreeCardNumber());
            project.Save();
            Assert.Equal(367, RecordsProject.Open(folder, game).FreeCardNumber());

            // a part added, saved, and gone again with an Undo was in a game too
            Assert.Null(project.AddCard(CardEdits.NewCard(367, CardWords.TravelMap), "New card"));
            project.Save();
            project.Undo();
            project.Save();
            Assert.Equal(368, RecordsProject.Open(folder, game).FreeCardNumber());
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(folder)!, recursive: true);
        }
    }

    // an event on a date, one on the map, a place and a city state, as the pages add them; their ids
    private static (string Event, string MapEvent, string Place, string CityState) AddAll(RecordsProject project)
    {
        var place = "";
        Assert.Null(project.EditStory(s => StoryWays.AddEvent(s, 366, used: project.UsedBefore(UsedIds.Events))));
        Assert.Null(project.EditStory(s => StoryWays.AddMapEvent(s, 366, 100, 100, project.UsedBefore(UsedIds.MapEvents))));
        Assert.Null(project.EditStory(s => PlaceEdits.Add(s, "Old Mill", "village", 100, 100, out place, project.UsedBefore(UsedIds.Places))));
        Assert.Null(project.EditStory(s => StoryWays.NewCityState(s, "Plague", project.UsedBefore(UsedIds.CityStates))));
        string Id(string kind) => (string)((JsonArray)project.Story[kind]!)[^1]!["id"]!;
        return (Id("events"), Id("mapEvents"), place, StoryWays.CityStates(project.Story)[^1].Id);
    }

    private static void TakeOutAll(RecordsProject project)
    {
        Assert.Null(project.EditStory(s => StoryWays.RemoveEvent(s, 0)));
        Assert.Null(project.EditStory(s => StoryWays.RemoveMapEvent(s, 0)));
        Assert.Null(project.EditStory(s => PlaceEdits.Remove(s, project.AddedPlaces[0].Key, [])));
        Assert.Null(project.EditStory(s => StoryWays.RemoveCityState(s, project.ModCardList, StoryWays.CityStates(s)[0].Id)));
    }
}
