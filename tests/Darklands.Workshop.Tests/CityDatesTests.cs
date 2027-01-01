using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// A city state that comes by the calendar (docs/MODS.md "City states", <c>dates</c> and <c>in</c>): the edits, and the row of the state's
/// form that makes them, so that nobody has to write mod.json for it.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class CityDatesTests
{
    private const string Id = "aFair";

    private static JsonObject Day(int day, int month) => new() { ["day"] = day, ["month"] = month };

    // a mod with one state, changed step by step; every step must be one the game reads
    private sealed class OneState
    {
        public JsonObject Story { get; private set; } = StoryWays.NewCityState([], "A fair").Story!;

        public JsonObject State => StoryWays.CityState(Story, Id)!;

        public string Dates => State["dates"]!.ToJsonString();

        public void Do(StoryEdit edit)
        {
            Assert.Null(edit.Refused);
            Story = edit.Story!;
            var alone = new JsonObject { ["version"] = "1.0", ["cityStates"] = Story["cityStates"]!.DeepClone() };
            Assert.Empty(ModFolder.Parse("", "mod", alone.ToJsonString()).Problems);
        }
    }

    [Fact]
    public void TheDaysAndThePlacesAreMadeChangedAndTakenOut()
    {
        var mod = new OneState();
        mod.Do(StoryWays.StartCityDates(mod.Story, Id, "city:12"));
        Assert.Equal("""{"title":"A fair","dates":[{"from":{"day":1,"month":5},"until":{"day":1,"month":6}}],"in":["city:12"]}""", mod.State.ToJsonString());

        mod.Do(StoryWays.SetCitySpanDay(mod.Story, Id, 0, "until", Day(24, 9)));
        mod.Do(StoryWays.SetCitySpanYear(mod.Story, Id, 0, 1410));
        Assert.Equal("""[{"from":{"day":1,"month":5,"year":1410},"until":{"day":24,"month":9}}]""", mod.Dates);
        // another first day keeps the year; the end may then lie in the next one
        mod.Do(StoryWays.SetCitySpanDay(mod.Story, Id, 0, "from", Day(1, 12)));
        mod.Do(StoryWays.SetCitySpanDay(mod.Story, Id, 0, "until", Day(1, 3)));
        Assert.Equal("""[{"from":{"day":1,"month":12,"year":1410},"until":{"day":1,"month":3}}]""", mod.Dates);
        mod.Do(StoryWays.SetCitySpanDays(mod.Story, Id, 0, 4));
        mod.Do(StoryWays.SetCitySpanDay(mod.Story, Id, 0, "from", new JsonObject { ["easter"] = -2 }));
        Assert.Equal("""[{"from":{"easter":-2,"year":1410},"days":4}]""", mod.Dates);
        mod.Do(StoryWays.SetCitySpanYear(mod.Story, Id, 0, null));

        mod.Do(StoryWays.AddCitySpan(mod.Story, Id));
        mod.Do(StoryWays.AddCityStatePlace(mod.Story, Id, "city:40"));
        mod.Do(StoryWays.AddCityStatePlace(mod.Story, Id, "city:12"));
        Assert.Equal(["city:40", "city:12"], StoryWays.CityStatePlaces(mod.State));
        mod.Do(StoryWays.RemoveCityStatePlace(mod.Story, Id, "city:40"));
        Assert.NotNull(StoryWays.RemoveCityStatePlace(mod.Story, Id, "city:12").Refused);

        // what the game would not read is refused in its words; the last span takes the places along
        Assert.Contains("begins and ends on the same day", StoryWays.SetCitySpanDay(mod.Story, Id, 1, "until", Day(1, 5)).Refused, StringComparison.Ordinal);
        Assert.NotNull(StoryWays.SetCitySpanDays(mod.Story, Id, 1, 366).Refused);
        mod.Do(StoryWays.RemoveCitySpan(mod.Story, Id, 0));
        mod.Do(StoryWays.RemoveCitySpan(mod.Story, Id, 0));
        Assert.Equal("""{"title":"A fair"}""", mod.State.ToJsonString());
        for (var i = 0; i < CityStateDates.MaxSpans; i++)
        {
            mod.Do(i == 0 ? StoryWays.StartCityDates(mod.Story, Id, "city:12") : StoryWays.AddCitySpan(mod.Story, Id));
        }
        Assert.NotNull(StoryWays.AddCitySpan(mod.Story, Id).Refused);
    }

    /// <summary>
    /// Both years written by hand say the same as the first alone, so a change of a day never has to move the second along.
    /// </summary>
    [Fact]
    public void TheYearOfTheLastDayIsNotNeeded()
    {
        foreach (var (from, until) in new[] { (Day(1, 5), Day(24, 9)), (Day(1, 12), Day(1, 3)) })
        {
            var (first, last) = (new EventDay.Fixed((int)from["day"]!, (int)from["month"]!), new EventDay.Fixed((int)until["day"]!, (int)until["month"]!));
            var next = last.Month < first.Month ? 1411 : 1410;
            Assert.Equal(new CityStateSpan(first, 1410, last, next, null).In(1410, null), new CityStateSpan(first, 1410, last, null, null).In(1410, null));
        }
        // written by hand, a place alone and its own notes stay
        var story = JsonNode.Parse("""
            {"cityStates":{"aFair":{"in":"northland:isle","dates":[{"//":"mine","from":{"day":1,"month":12,"year":1410},"until":{"day":1,"month":3,"year":1411}}]}}}
            """)!.AsObject();
        var edit = StoryWays.SetCitySpanDay(story, Id, 0, "from", Day(1, 2));
        Assert.Null(edit.Refused);
        Assert.Equal("""{"in":"northland:isle","dates":[{"//":"mine","from":{"day":1,"month":2,"year":1410},"until":{"day":1,"month":3}}]}""",
            StoryWays.CityState(edit.Story!, Id)!.ToJsonString());
    }

    /// <summary>
    /// The form has no reckoning of its own: the days it says, and writes when "until" becomes "for", are those the game plays, over New
    /// Year, with an Easter of the year after and on the day of a saint of the mod's own. Where a saint's day is not known, no number is made
    /// up.
    /// </summary>
    [Fact]
    public Task TheFormSaysTheDaysTheGamePlays() => MapsPageTests.OnNewMod("dl-city-days", async (shell, window, _) =>
    {
        await Task.CompletedTask.ConfigureAwait(true);
        var project = shell.Project!;
        var (saint, _) = project.AddNewSaint("Saint Test", 3);
        Assert.Null(project.SetNewSaintNumber(saint!.Id, "feastDay", 200));
        IEnumerable<T> All<T>() where T : Control => window.GetVisualDescendants().OfType<T>();
        void Show(string from, string until)
        {
            Assert.Null(project.EditStory(_ => new StoryEdit(JsonNode.Parse($$"""
                { "cityStates": { "{{Id}}": { "title": "A fair", "in": ["city:12"], "dates": [ { "from": {{from}}, "until": {{until}} } ] } } }
                """)!.AsObject(), null, "Days")));
            shell.Show(ShellPart.CitiesKey);
            shell.Records.ShowCityStates();
            GuideShots.Settle();
            if (!All<StackPanel>().Any(p => p.Tag as string == "state-days"))
            {
                GuideShots.ButtonOf(window, "A fair").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                GuideShots.Settle();
            }
        }
        IEnumerable<Avalonia.Visual> Line() => All<StackPanel>().Single(p => p.Tag as string == "state-days").GetVisualDescendants();
        string Said() => string.Join(" ", Line().OfType<TextBlock>().Select(t => t.Text));
        JsonObject Span() => StoryWays.CitySpans(StoryWays.CityState(project.Story, Id))[0];
        ComboBox List(string now) => Line().OfType<ComboBox>().First(c => c.SelectedItem as string == now);
        void Choose(string now, string then)
        {
            List(now).SelectedIndex = List(now).ItemsSource!.Cast<string>().ToList().IndexOf(then);
            GuideShots.Settle();
        }

        // Easter of 1401 was on 3 April, that of 1400 on 18 April
        Show("""{ "day": 11, "month": 11 }""", """{ "easter": 0 }""");
        Assert.Contains("143 days, 11 November to 2 April", Said(), StringComparison.Ordinal);
        Choose("until", "for");
        Assert.Equal(143, (int?)Span()["days"]);

        // a saint of the mod's own, on the 200th day: 19 July
        Show("""{ "day": 1, "month": 7 }""", $$"""{ "feast": "{{saint.Id}}" }""");
        Assert.Contains("18 days, 1 July to 18 July", Said(), StringComparison.Ordinal);
        Choose("until", "for");
        Assert.Equal(18, (int?)Span()["days"]);
        // one of a mod that is not here
        Show("""{ "day": 1, "month": 7 }""", """{ "feast": "another-mod:a-saint" }""");
        Assert.Contains("not known here", Said(), StringComparison.Ordinal);
        Assert.Equal(["until"], List("until").ItemsSource!.Cast<string>());

        // another way to say the day begins with the day it was, in its own year
        Show("""{ "day": 1, "month": 11, "year": 1409 }""", """{ "easter": 0 }""");
        Choose("around Easter", "the day");
        var easter = EventWords.DayAndMonth(EventDay.AroundEaster.EasterOf(1410));
        Assert.Equal(Day(easter.Day, easter.Month).ToJsonString(), Span()["until"]!.ToJsonString());

        // a year and a day after, said of every year
        Show("""{ "day": 1, "month": 5, "year": 1410 }""", """{ "day": 1, "month": 5, "year": 1411 }""");
        Assert.Contains("365 days, 1 May to 30 April", Said(), StringComparison.Ordinal);
        Choose("only once", "every year");
        Assert.Equal("""{"from":{"day":1,"month":5},"days":365}""", Span().ToJsonString());

        // both years and a saint's day, the last before the first: the check's words and no number, also none to go over to
        Show("""{ "day": 15, "month": 9, "year": 1410 }""", $$"""{ "feast": "{{saint.Id}}", "year": 1410 }""");
        Assert.Contains("This ends before it begins.", Said(), StringComparison.Ordinal);
        Assert.DoesNotContain("included", Said(), StringComparison.Ordinal);
        Assert.Equal(["until"], List("until").ItemsSource!.Cast<string>());
        Show("""{ "day": 15, "month": 5, "year": 1410 }""", $$"""{ "feast": "{{saint.Id}}", "year": 1411 }""");
        Assert.Contains("430 days, 15 May 1410 to 18 July 1411, the last one included.", Said(), StringComparison.Ordinal);
        // written by hand without a last day: no number is made up
        Show("""{ "day": 1, "month": 2 }""", "null");
        Assert.Contains("The last day is not written", Said(), StringComparison.Ordinal);
        Assert.DoesNotContain("included", Said(), StringComparison.Ordinal);
    });

    /// <summary>
    /// Days over several years are made with the two boxes of the years, and stay as long when a day or the first year is changed; a year
    /// that says no more than the first such day is not written.
    /// </summary>
    [Fact]
    public Task TheFormMakesSpansOfSeveralYears() => MapsPageTests.OnNewMod("dl-city-years", async (shell, window, _) =>
    {
        await Task.CompletedTask.ConfigureAwait(true);
        var project = shell.Project!;
        IEnumerable<Avalonia.Visual> Line() =>
            window.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Tag as string == "state-days").GetVisualDescendants();
        string Said() => string.Join(" ", Line().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text));
        string Span() => StoryWays.CitySpans(StoryWays.CityState(project.Story, Id))[0].ToJsonString();
        List<TextBox> Years() => [.. Line().OfType<TextBox>().Where(b => b.Text?.Length == 4)];
        void Year(int box, string year)
        {
            var typed = Years()[box];
            typed.Focus();
            typed.Text = year;
            typed.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Enter });
            GuideShots.Settle();
        }
        void Click(int button, int day)
        {
            var open = Line().OfType<Button>().Where(b => b.Tag as string == "state-day").ElementAt(button);
            Assert.IsType<DayCalendar>(((Flyout)open.Flyout!).Content).Children.OfType<Panel>().Last().Children.OfType<Button>().ElementAt(day - 1)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            GuideShots.Settle();
        }
        void Choose(string now, string then)
        {
            var list = Line().OfType<ComboBox>().First(c => c.SelectedItem as string == now);
            list.SelectedIndex = list.ItemsSource!.Cast<string>().ToList().IndexOf(then);
            GuideShots.Settle();
        }
        Assert.Null(project.EditStory(_ => new StoryEdit(JsonNode.Parse($$"""
            { "cityStates": { "{{Id}}": { "title": "A siege", "in": ["city:12"],
                "dates": [ { "from": { "day": 1, "month": 9 }, "until": { "day": 26, "month": 6 } } ] } } }
            """)!.AsObject(), null, "Days")));
        shell.Show(ShellPart.CitiesKey);
        shell.Records.ShowCityStates();
        GuideShots.Settle();

        // once: over New Year, so into the next year, which need not be written
        Choose("every year", "only once");
        Assert.Equal(["1401", "1402"], Years().Select(y => y.Text));
        Assert.Equal("""{"from":{"day":1,"month":9,"year":1401},"until":{"day":26,"month":6}}""", Span());
        Year(1, "1404");
        Assert.Equal("""{"from":{"day":1,"month":9,"year":1401},"until":{"day":26,"month":6,"year":1404}}""", Span());
        Assert.Contains("1028 days, 1 September 1401 to 25 June 1404, the last one included.", Said(), StringComparison.Ordinal);
        // more than a year is no number of days
        Assert.Equal(["until"], Line().OfType<ComboBox>().First(c => c.SelectedItem as string == "until").ItemsSource!.Cast<string>());
        var shots = new GuideShots();
        shots.Save(window, "4d-dates-years");

        // another day, first or last, and another first year: as many years as before
        Click(1, 20);
        Click(0, 5);
        Assert.Equal("""{"from":{"day":5,"month":9,"year":1401},"until":{"day":20,"month":6,"year":1404}}""", Span());
        Year(0, "1410");
        Assert.Equal("""{"from":{"day":5,"month":9,"year":1410},"until":{"day":20,"month":6,"year":1413}}""", Span());
        Year(1, "1600");
        Assert.Contains("to 19 June 1600", Said(), StringComparison.Ordinal);
        // a last year before the first is not taken; the first such day is said without its year
        Year(1, "1409");
        Assert.Equal("1600", Years()[1].Text);
        Year(1, "1411");
        Assert.Equal("""{"from":{"day":5,"month":9,"year":1410},"until":{"day":20,"month":6}}""", Span());
        Assert.Contains("288 days, 5 September to 19 June, the last one included.", Said(), StringComparison.Ordinal);
        Year(1, "1412");
        // the last such day there is cannot be later than 1600
        Year(0, "1600");
        Assert.Equal("""{"from":{"day":5,"month":9,"year":1600},"until":{"day":20,"month":6}}""", Span());
        Assert.Equal("1600", Assert.Single(Years()).Text);
        Year(0, "1401");
        Year(1, "1404");
        // a first year so late that the last one would be after 1600: the last stops there
        Year(0, "1598");
        Assert.Equal("""{"from":{"day":5,"month":9,"year":1598},"until":{"day":20,"month":6,"year":1600}}""", Span());
        Choose("only once", "every year");
        Assert.Equal("""{"from":{"day":5,"month":9},"until":{"day":20,"month":6}}""", Span());

        // the days of a saint or around Easter, in both years
        project.EditStory(_ => new StoryEdit(JsonNode.Parse($$"""
            { "cityStates": { "{{Id}}": { "title": "A siege", "in": ["city:12"],
                "dates": [ { "from": { "easter": 0, "year": 1401 }, "until": { "feast": "another-mod:a-saint", "year": 1404 } } ] } } }
            """)!.AsObject(), null, "Days"));
        shell.Records.ShowCityStates();
        GuideShots.Settle();
        Assert.Equal(["1401", "1404"], Years().Select(y => y.Text));
        Year(0, "1402");
        Assert.Equal("""{"from":{"easter":0,"year":1402},"until":{"feast":"another-mod:a-saint","year":1405}}""", Span());
        project.Save();
        Assert.Empty(ModFolder.From(ModFolders.Read(project.Folder)).Problems);
    });

    [Theory]
    [InlineData(1280)]
    [InlineData(900)]
    public Task TheFormMakesThem(int width) => MapsPageTests.OnNewMod("dl-city-dates", async (shell, window, author) =>
    {
        var (_, town, _) = await MapsPageStoryTests.WithMap(shell, author);
        var project = shell.Project!;
        shell.Show(ShellPart.CitiesKey);
        GuideShots.Settle();
        void Press(Button button)
        {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            GuideShots.Settle();
        }
        IEnumerable<T> All<T>(string? tag = null) where T : Control => window.GetVisualDescendants().OfType<T>().Where(c => tag is null || c.Tag as string == tag);
        List<string> Texts() => [.. All<TextBlock>().Select(t => t.Text ?? "")];
        void Choose(string now, string then)
        {
            var list = All<ComboBox>().First(c => c.SelectedItem as string == now);
            list.SelectedIndex = list.ItemsSource!.Cast<string>().ToList().IndexOf(then);
            GuideShots.Settle();
        }
        void Pick(string value)
        {
            Assert.IsType<PlaceChoice>(All<Button>("state-place-pick").Single()).Choose(value);
            GuideShots.Settle();
        }
        JsonObject State() => StoryWays.CityState(project.Story, Id)!;
        string Dates() => State()["dates"]!.ToJsonString();

        Press(GuideShots.ButtonOf(window, "A fair"));
        Assert.Contains(Texts(), t => t.Contains("or let it come by the calendar", StringComparison.Ordinal));

        // the first place, on the mod's own map, brings the first days with it, in one step of the undo
        Pick($"northland:{town.Id}");
        Assert.Equal($"""["northland:{town.Id}"]""", State()["in"]!.ToJsonString());
        Assert.Contains("31 days, 1 May to 31 May, the last one included.", Texts());
        Assert.Contains(Texts(), t => t.StartsWith(town.Name, StringComparison.Ordinal) && t.EndsWith(", The Northland", StringComparison.Ordinal));
        project.Undo();
        Assert.False(State().ContainsKey("in") || State().ContainsKey("dates"));
        project.Redo();
        shell.Records.ShowCityStates();
        GuideShots.Settle();
        Pick("city:12");
        Assert.Equal(2, All<Border>("state-place").Count());

        // the day is clicked on the calendar
        var until = All<Button>("state-day").Last();
        var calendar = Assert.IsType<DayCalendar>(((Flyout)until.Flyout!).Content);
        Assert.Equal(6, calendar.MonthShown);
        calendar.Children.OfType<Panel>().Last().Children.OfType<Button>().ElementAt(23).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        GuideShots.Settle();
        Assert.Equal("""[{"from":{"day":1,"month":5},"until":{"day":24,"month":6}}]""", Dates());

        // for a number of days, the same as before, and back; a year of its own
        Choose("until", "for");
        Assert.Equal("""[{"from":{"day":1,"month":5},"days":54}]""", Dates());
        Choose("for", "until");
        Assert.Equal("""[{"from":{"day":1,"month":5},"until":{"day":24,"month":6}}]""", Dates());
        Choose("every year", "only once");
        Assert.Equal("""[{"from":{"day":1,"month":5,"year":1401},"until":{"day":24,"month":6}}]""", Dates());

        // a second time of the year, by a saint's day and by Easter
        Press(GuideShots.ButtonOf(window, "+ More days…"));
        Assert.Equal(2, StoryWays.CitySpans(State()).Count);
        Press(All<StackPanel>("state-days").First().GetVisualDescendants().OfType<Button>().Last());
        Choose("the day", "the day of a saint");
        Assert.StartsWith("saint:", (string?)StoryWays.CitySpans(State())[0]["from"]!["feast"], StringComparison.Ordinal);
        Choose("the day of a saint", "around Easter");
        Choose("the day", "around Easter");
        Assert.Equal("""[{"from":{"easter":0},"until":{"easter":1}}]""", Dates());
        Choose("Easter Monday", "another day …");
        Assert.Equal("""[{"from":{"easter":0},"until":{"easter":10}}]""", Dates());
        Assert.Contains(Texts(), t => t.StartsWith("The days move with Easter. In 1400: 10 days, ", StringComparison.Ordinal));
        Press(GuideShots.ButtonOf(window, "+ More days…"));
        var shots = new GuideShots();
        if (shots.On)
        {
            GuideShots.Reveal(window, "By the calendar", top: true);
            GuideShots.Settle();
            shots.Save(window, $"4d-dates-form-{width}");
            var day = All<Button>("state-day").First();
            day.Flyout!.ShowAt(day);
            GuideShots.Settle();
            shots.Save(window, $"4d-dates-calendar-{width}");
            day.Flyout.Hide();
        }

        // saved, the game reads it and knows both places
        project.Save();
        var read = ModFolder.From(ModFolders.Read(project.Folder));
        Assert.Empty(read.Problems);
        var dates = Assert.Single(read.CityStates).Dates!;
        Assert.Equal((2, 2), (dates.Spans.Count, dates.Places.Count));
    }, width);
}
