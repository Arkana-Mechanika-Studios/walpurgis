using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Core.Time;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// A card's dates in the Workshop (docs/MODS.md "Events on a date"): the edits of mod.json's <c>events</c>, the form with its calendar, the
/// effect that brings a card later, the quest form's "When it passes", where the other pages say them, and the Try on the day. With
/// DARKLANDS_WORKSHOP_GUIDE_SHOTS set to a folder the forms are saved there as pictures.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class EventEditorTests
{
    [Fact]
    public void ADateIsAddedChangedAndTakenOut()
    {
        var story = StoryWays.Of(JsonNode.Parse("""{ "quests": { "debt": { "title": "A debt" } } }""") as JsonObject);
        void Do(StoryEdit edit)
        {
            Assert.Null(edit.Refused);
            story = edit.Story!;
        }
        string Event(int at = 0) => StoryWays.Events(story, 366)[at].Event.ToJsonString();
        void Set(string field, JsonNode? value) => Do(StoryWays.SetEvent(story, 0, field, value));
        Do(StoryWays.AddEvent(story, 366));
        Assert.Equal("""{"id":"card366","on":{"day":24,"month":6},"card":366}""", Event());
        Do(StoryWays.AddEvent(story, 366, asked: true));
        Assert.Equal("""{"id":"card366-2","card":366}""", Event(1));
        Set("~day", new JsonArray(3, 5));
        Set("hour", 20);
        Set("year", 1402);
        Set("where", "city");
        Set("~within", "days");
        Set("~withinNumber", 10);
        Do(StoryWays.SetCondition(story, "events", 0, "at(city:12)"));
        Assert.Equal("""{"id":"card366","on":{"day":3,"month":5,"hour":20,"year":1402},"card":366,"where":"city","within":{"days":10},"if":"at(city:12)"}""", Event());
        // from one kind of day to another the hour and the year stay
        Set("~kind", "easter");
        Set("easter", -2);
        Assert.Contains("""{"easter":-2,"hour":20,"year":1402}""", Event(), StringComparison.Ordinal);
        Assert.Equal("on Good Friday of 1402", EventWords.When(StoryWays.Events(story, 366)[0].Event));
        Set("~kind", "feast");
        Assert.Equal("on a saint's day still to choose", EventWords.When(StoryWays.Events(story, 366)[0].Event));
        Set("feast", "saint:22");
        // what the game takes without it is left out of the file
        Set("hour", EventEntry.DefaultHour);
        Set("year", 0);
        Set("where", "anywhere");
        Set("~within", "");
        Do(StoryWays.SetCondition(story, "events", 0, null));
        Assert.Equal("""{"id":"card366","card":366,"on":{"feast":"saint:22"}}""", Event());
        Set("~kind", "quest");
        Set("days", 5);
        Assert.Equal("""{"id":"card366","card":366,"after":{"quest":"debt","days":5}}""", Event());
        Assert.Equal("5 days after the quest “A debt” is started", EventWords.When(StoryWays.Events(story, 366)[0].Event, _ => "A debt"));
        Set("~kind", "deadline");
        Assert.Equal("""{"id":"card366","card":366,"deadline":"debt"}""", Event());
        Set("~kind", "asked");
        Assert.Equal("""{"id":"card366","card":366}""", Event());
        foreach (var refused in new[]
        {
            StoryWays.AddEvent(story, 40), StoryWays.SetEvent(story, 9, "where", "city"), StoryWays.SetEvent(story, 0, "~kind", "never"), StoryWays.SetEvent(story, 0, "hour", 24),
            StoryWays.SetEvent(story, 0, "year", 1700), StoryWays.SetEvent(story, 0, "easter", 71), StoryWays.SetEvent(story, 0, "where", "sea"), StoryWays.RemoveEvent(story, 9),
            StoryWays.SetEvent(StoryWays.AddEvent(new JsonObject(), 366).Story!, 0, "~kind", "quest"),
        })
        {
            Assert.NotNull(refused.Refused);
        }

        // the card is said to be found by its date, and saves a game on the map; what a quest's deadline brings is one of these events
        Set("~kind", "day");
        var cards = new[]
        {
            ModCard.Of(new JsonObject { ["number"] = 366, ["pages"] = new JsonArray() }),
            ModCard.Of((JsonObject)JsonNode.Parse("""{ "number": 367, "pages": [ { "id": "deal", "text": "x", "do": { "later": "card366-2", "in": { "days": 5 } }, "next": "back" } ] }""")!),
        };
        Assert.Equal(CardWords.TravelMap, StoryWays.SavesAsFollowing(story, 366, 2));
        Assert.Contains("It starts by itself on 24 June", CardWords.FoundSentence(story, cards, 366), StringComparison.Ordinal);
        Assert.Contains("on 24 June", ModCards.HowReached(story, cards, 366), StringComparison.Ordinal);
        Assert.Equal(2, ModCards.WhereShown(story, cards, 366).Count);
        var map = StoryMap.Of(cards, story, _ => null);
        // the date has its row in the box of the ways in; the one card 367 asks for has its arrow from card 367
        Assert.Equal(StoryMap.CardKey(366), Assert.Single(map.Boxes.Single(b => b.Key == StoryMap.DatesKey).Rows).LinkTo);
        var later = Assert.Single(map.Boxes.Single(b => b.Key == StoryMap.CardKey(367)).Rows, r => r.Field == "later");
        Assert.Equal(StoryMap.CardKey(366), later.LinkTo);
        Assert.Contains("5 days later", later.Label, StringComparison.Ordinal);
        Do(StoryWays.SetDeadlineCard(story, "debt", 367));
        Assert.Equal(367, StoryWays.DeadlineCard(story, "debt"));
        Do(StoryWays.SetDeadlineCard(story, "debt", 366));
        Assert.Equal(366, StoryWays.DeadlineCard(story, "debt"));
        Assert.Equal(3, StoryWays.AllEvents(story).Count);
        Do(StoryWays.SetDeadlineCard(story, "debt", null));
        Assert.Null(StoryWays.DeadlineCard(story, "debt"));
        Do(StoryWays.RemoveEvent(story, 0));
        Assert.Equal("""{"id":"card366-2","card":366}""", Event());
    }

    [Fact]
    public void TheEffectThatBringsACardLaterIsASentence()
    {
        var names = PhraseNames.None with { Later = [new("card366", "“The debt”"), new("card367", "“The fair”")] };
        Assert.NotNull(CardPhrases.AddEffect(null, "later", PhraseNames.None).Refused);
        var effects = CardPhrases.AddEffect(null, "later", names).Value;
        Assert.Equal("""{"later":"card366","in":{"days":7}}""", effects!.ToJsonString());
        var row = Assert.Single(CardPhrases.Rows(effects));
        effects = CardPhrases.ChangeEffect(effects, row, "later", "card367", names).Value;
        effects = CardPhrases.ChangeEffect(effects, row, "~inUnit", "hours", names).Value;
        effects = CardPhrases.ChangeEffect(effects, row, "~in", 12, names).Value;
        Assert.Equal("""{"later":"card367","in":{"hours":12}}""", effects!.ToJsonString());
        Assert.Equal("another card (“card367”) comes 12 hours later", Assert.Single(CardWords.Effects(effects)));
        // with its "in" it leaves nothing behind
        Assert.Null(CardPhrases.RemoveEffect(effects, row).Value);
        Assert.Equal("""{"cancelLater":"card366"}""", CardPhrases.AddEffect(null, "cancelLater", names).Value!.ToJsonString());
    }

    [Fact]
    public async Task TheFormPicksTheDayOnACalendarAndTriesIt()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = new GuideShots();
        await GuideShots.InTemp("dl-event", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, 1500, 1100);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show(ShellPart.CardsKey);
                    var editor = Assert.IsType<CardEditorView>(shell.Page);
                    var project = shell.Project!;
                    var first = project.ModCardList[0].Number;
                    var number = editor.NewCard();
                    editor.ShowSettings(true);
                    editor.ShowWhere(true);
                    GuideShots.Settle();
                    List<string> Texts() => [.. window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "")];
                    void Click(string words) => GuideShots.ButtonOf(window, words).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    void Do(string field, JsonNode? value)
                    {
                        Assert.Null(project.EditStory(s => StoryWays.SetEvent(s, 0, field, value), number));
                        editor.ShowWhere(true);
                        GuideShots.Settle();
                    }
                    Click("+ On a date");
                    GuideShots.Settle();
                    var id = (string)Assert.Single(StoryWays.Events(project.Story, number)).Event["id"]!;
                    Assert.Equal(CardWords.TravelMap, project.ModCardOf(number)!.SavesAs);

                    // another month looked at, and a day of it clicked
                    var calendar = window.GetVisualDescendants().OfType<DayCalendar>().Single();
                    Assert.Equal(6, calendar.MonthShown);
                    Click("Nov");
                    GuideShots.Settle();
                    var eleventh = calendar.GetVisualDescendants().OfType<Button>().Single(b => ((string)b.Content!).TrimEnd('·') == "11");
                    Assert.Contains("11 November", (string)ToolTip.GetTip(eleventh)!, StringComparison.Ordinal);
                    eleventh.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    GuideShots.Settle();
                    Assert.Equal("""{"day":11,"month":11}""", StoryWays.Events(project.Story, number)[0].Event["on"]!.ToJsonString());
                    Assert.Equal(11, window.GetVisualDescendants().OfType<DayCalendar>().Single().MonthShown);
                    Do("where", "city");
                    GuideShots.Reveal(window, "Starts by itself", top: true);
                    shots.Save(window, "card-on-a-date");

                    // the Try: that day, in the city, the event due
                    GameScenario? started = null;
                    editor.Tryer = scenario => { project.Save(); started = scenario(); return "The game starts: test."; };
                    editor.TryAt(12, null, false);
                    void Tries(int card, int? place, int? day, int? year, int hour)
                    {
                        started = null;
                        editor.TryEvent(id);
                        Assert.Equal((card, place, day, year, hour), (started!.Card, started.Place, started.DayOfYear, started.Year, started.Hour));
                        Assert.Equal(new ScenarioModEvent(project.Id, id), Assert.Single(started.ModEvents!));
                        Assert.Equal($"try-date-{id}.json", RecordsTry.FileName(started));
                    }
                    Tries(0x12, 12, 315, 1400, 6);
                    // by night the square's card of the night, in the one year it comes
                    Do("hour", 22);
                    Do("year", 1405);
                    Tries(0x19, 12, 315, 1405, 22);
                    // around Easter: the day of that year; on a saint's day: the game's own
                    Do("~kind", "easter");
                    Do("easter", 39);
                    Tries(0x19, 12, EventDay.AroundEaster.EasterOf(1405) + 39, 1405, 22);
                    Assert.Contains(Texts(), t => t.StartsWith("The day moves each year with Easter: 27 May 1400", StringComparison.Ordinal));
                    GuideShots.Reveal(window, "Starts by itself", top: true);
                    shots.Save(window, "card-around-easter");
                    Do("~kind", "feast");
                    Do("feast", "saint:22");
                    var feast = GameData.For(files).Saints[22].FeastDay;
                    Tries(0x19, 12, feast, 1405, 22);
                    Assert.Contains(Texts(), t => t.StartsWith($"In the game, that is {EventWords.Day(feast)}.", StringComparison.Ordinal));
                    // in a village: the nearest one with a square; on the road: beside the city, on the map
                    Do("where", "village");
                    editor.TryEvent(id);
                    Assert.Equal(0x85, started!.Card);
                    Assert.Equal(0x85, project.Game.World.CreateLocations()[started.Place!.Value].ArrivalCard);
                    Do("where", "road");
                    editor.TryEvent(id);
                    Assert.Equal(CardDispatcher.OverlandMap, started!.Card);
                    Assert.NotNull(started.MapSquare);

                    // the quest form: what its deadline brings; its Try has the quest past its time
                    var quest = project.StoryQuests()[0].Id;
                    Do("~kind", "deadline");
                    Do("where", "anywhere");
                    editor.TryEvent(id);
                    Assert.Equal((quest, "expired"), (started!.ModQuests!.Single().Id, started.ModQuests!.Single().Status));
                    Assert.Equal(number, StoryWays.DeadlineCard(project.Story, quest));

                    // the effect that brings the card later, from the list of the mod's cards; its event is made with it
                    editor.ShowSettings(false);
                    var page = project.ModCardOf(first)!.Pages.First(p => p.ShowsText);
                    editor.Show(first, page.Id);
                    Assert.Null(editor.AddLater(page, null, number));
                    GuideShots.Settle();
                    var asked = StoryWays.Events(project.Story, number)[1].Event;
                    Assert.Equal("asked", StoryWays.EventKind(asked));
                    var effect = CardPhrases.Objects(project.ModCardOf(first)!.Pages[page.Index].Json["do"])[^1];
                    Assert.Equal((string)asked["id"]!, (string)effect["later"]!);
                    Assert.Contains("The card", Texts());
                    GuideShots.Reveal(window, "When the page opens", top: true);
                    shots.Save(window, "a-card-later");

                    // saved, the game's own check finds nothing wrong, and the road page lists each with its Try
                    project.Save();
                    var mod = ModFolder.From(ModFolders.Read(folder));
                    Assert.Empty(mod.Problems);
                    Assert.Equal(2, mod.Events.Count);
                    shell.Show(ShellPart.RoadKey);
                    GuideShots.Settle();
                    Assert.Contains(Texts(), t => t.StartsWith($"card {number}: when the deadline of the quest “", StringComparison.Ordinal));
                    Assert.Contains($"card {number}: when another card asks for it", Texts());
                    GuideShots.Reveal(window, "On a date", top: true);
                    shots.Save(window, "dates-on-the-road-page");
                    shell.Show(ShellPart.StateKey);
                    shell.Records.OpenQuest(quest);
                    GuideShots.Settle();
                    GuideShots.Reveal(window, "Deadline", top: true);
                    shots.Save(window, "quest-deadline-brings-a-card");
                    shell.Show(ShellPart.CardsKey);
                    (shell.Page as CardEditorView)!.ShowMap();
                    GuideShots.Settle();
                    GuideShots.Fit(window);
                    shots.Save(window, "dates-on-the-story-map");
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    /// <summary>Every day of the game's year is on the calendar once, and Easter is right for the years of the game.</summary>
    [Fact]
    public void TheDaysHaveTheirNames()
    {
        for (var day = 1; day <= GameDate.DaysPerYear; day++)
        {
            var (d, m) = EventWords.DayAndMonth(day);
            Assert.Equal(day, new GameDate(0, (short)d, (short)(m - 1), 0).DayOfYear);
        }
        Assert.Equal("18 April", EventWords.Day(EventDay.AroundEaster.EasterOf(1400)));
        Assert.Equal("3 April", EventWords.Day(EventDay.AroundEaster.EasterOf(1401)));
    }
}
