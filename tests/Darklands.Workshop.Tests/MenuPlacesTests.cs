using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Darklands.Cards;
using Darklands.Content;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Shell;
using Location = Darklands.Core.World.Location;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The places whose menus take a mod's line, in the Workshop: the same list as the game's, each menu drawn as its card shows it, the
/// times each place offers, where a Try finds one, and the form of a line in the card editor (the chips, the note, the menu drawn). With
/// DARKLANDS_WORKSHOP_GUIDE_SHOTS set to a folder the form is saved there as pictures.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class MenuPlacesTests
{
    /// <summary>A card screen that notes what is shown until the first menu, and leaves there by its last open line.</summary>
    private sealed class FirstMenu : ICardScreen
    {
        public string Card = "", Picture = "";
        public int Menu = -1;

        public void Show(string cardName, string picture) => (Card, Picture) = Menu < 0 ? (cardName, picture) : (Card, Picture);

        public void ShowPicture(string picture) => Picture = Menu < 0 ? picture : Picture;

        public void Text(int block, TextFrame frame = TextFrame.OnPicture) { }

        public int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint = null)
        {
            Menu = block;
            throw new OperationCanceledException();
        }

        public void Post(Darklands.Core.GameMessage message) { }

        public void Tell(Darklands.Core.GameText message, int member = OptionHint.WholeParty) { }

        public void PassTime(int hours) { }
    }

    [Fact]
    public void TheWorkshopKnowsTheGamesPlacesAndTheirTimes()
    {
        Assert.Equal(WayIn.All.Select(w => w.Name).Order(), MenuPlaces.All.Select(p => p.Way).Order());
        Assert.All(MenuPlaces.All, p => Assert.Equal(p.Words, CardWords.WayWords(p.Way)));
        // the times offered are the ones the game's reader takes
        foreach (var way in WayIn.All)
        {
            foreach (var when in new[] { "day", "night" })
            {
                var mod = ModFolder.Parse("x", "m", $$"""
                    { "cards": [ { "number": 366, "savesAs": 2, "pages": [ { "text": "a", "next": "previous" } ] } ],
                      "attachments": [ { "at": "{{way.Name}}", "when": "{{when}}", "card": 366, "text": "...a" } ] }
                    """);
                Assert.Equal(MenuPlaces.Times(way).Any(t => t.When == when), mod.Attachments.Count == 1);
            }
        }
        Assert.Contains("thieves", MenuPlaces.NoteOf(MenuPlaces.Of("sideStreet")!, "night"), StringComparison.Ordinal);
        Assert.DoesNotContain("thieves", MenuPlaces.NoteOf(MenuPlaces.Of("sideStreet")!, "day"), StringComparison.Ordinal);
        Assert.Null(MenuPlaces.NoteOf(MenuPlaces.Of("inn")!, "any"));
    }

    [Fact]
    public void EachMenuIsDrawnFromTheFileThePictureAndTheTextItsCardShows()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var world = WorldData.Load(files);
        var preview = new CardPreview(files.Root);
        foreach (var way in WayIn.All)
        {
            var place = MenuPlaces.Of(way.Name)!;
            foreach (var night in way.Hours == WayHours.DayOnly ? new[] { false } : [false, true])
            {
                var state = NewGame.Quickstart(world, 7);
                state.Data = world;
                state.CurrentLocation = MenuPlaces.WhereToTry(place, 3, world);
                state.Date = state.Date with { Hour = (short)(night ? 23 : 12) };
                if (night && way.Name == "cityMonastery")
                {
                    // the monastery turns a famous and virtuous party away at night, before its menu
                    state.Party.Slots.ForEach(m => m[Darklands.Core.Characters.Skill.Virtue] = 0);
                }
                var screen = new FirstMenu();
                var card = night && way.NightCard is { } n ? n : way.DayCard;
                state.CurrentCard = card;
                var stopped = Record.Exception(() => new CardRegistry(typeof(CardTable).Assembly).Find(card)!.Run(new CardContext(state, world, screen)));
                Assert.True(stopped is OperationCanceledException, $"{way.Name}{(night ? " at night" : "")}: no menu in place {state.CurrentLocation}; {screen.Card} {screen.Picture}; {stopped}");
                var face = night ? place.Night : place.Day;
                Assert.Equal((way.Name, screen.Card, screen.Picture), (way.Name, face.File, face.Picture));
                // (castles and country monasteries have two texts of the same choices, by their lord and their number)
                Assert.True(screen.Menu == face.Block || way.Name is "castle" or "countryMonastery", $"{way.Name}: the menu is block {screen.Menu}");
                // and it can be drawn, a line of the mod at its end changing the picture
                var (one, words) = preview.DrawMenu(face, "...ask for the clockmaker.");
                Assert.True(one is not null, words);
                Assert.NotEqual(one!.Pixels, preview.DrawMenu(face, "...ask for somebody else.").Image!.Pixels);
            }
        }
    }

    [Fact]
    public void ATryStartsWhereThePlaceIs()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var world = WorldData.Load(files);
        var places = world.CreateLocations();
        foreach (var place in MenuPlaces.All)
        {
            for (var near = 0; near < Location.CityCount; near += 7)
            {
                var at = MenuPlaces.WhereToTry(place, near, world);
                if (place.Country)
                {
                    Assert.Equal(WayIn.Named(place.Way)!.DayCard, places[at].ArrivalCard);
                    continue;
                }
                Assert.InRange(at, 0, Location.CityCount - 1);
                Assert.True(place.Needs == 0 || ((CityContents)world.LoadCity(at).Contents & place.Needs) != 0);
                // the city chosen stays when it has the place
                Assert.True(at == near || ((CityContents)world.LoadCity(near).Contents & place.Needs) == 0);
            }
        }
    }

    [Fact]
    public async Task ALineIsPlacedByChipsWithItsNoteAndItsMenuDrawn()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = new GuideShots();
        await GuideShots.InTemp("dl-menu-places", async root =>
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
                    var number = editor.NewCard();
                    editor.ShowSettings(true);
                    editor.ShowWhere(true);
                    Assert.Null(editor.AddLineForTests("sideStreet"));
                    var (index, _) = Assert.Single(StoryWays.Lines(project.Story, number));
                    Assert.Null(project.EditStory(s => StoryWays.SetLine(s, index, "text", "...ask for the clockmaker's shop."), number));
                    Assert.Null(project.EditStory(s => StoryWays.SetLine(s, index, "when", "night"), number));
                    editor.ShowWhere(true);
                    GuideShots.Settle();
                    List<string> Texts() => [.. window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "")];
                    // the note of the place and time, and the menu of a card's only line drawn at once
                    Assert.Contains(Texts(), t => t.Contains("At night thieves may stop the party first", StringComparison.Ordinal));
                    Assert.Contains(Texts(), t => t.StartsWith("Your line is the last.", StringComparison.Ordinal));
                    GuideShots.Reveal(window, "A line on the menu of", top: true);
                    shots.Save(window, "line-on-a-menu");
                    // the chips in two groups; a click moves the line, and a time the place does not have goes back to one it has
                    var pick = window.GetVisualDescendants().OfType<Button>().First(b => b.Flyout is Flyout && b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "the side street"));
                    pick.Flyout!.ShowAt(pick);
                    GuideShots.Settle();
                    shots.Save(window, "line-on-a-menu-places");
                    var chips = ((Control)((Flyout)pick.Flyout!).Content!).GetVisualDescendants().OfType<ToggleButton>().ToList();
                    Assert.Equal(MenuPlaces.All.Count, chips.Count);
                    Assert.Equal("sideStreet", Assert.Single(chips, c => c.IsChecked == true).Tag);
                    chips.Single(c => (string?)c.Tag == "townHall").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    GuideShots.Settle();
                    var line = StoryWays.Lines(project.Story, number).Single().Line;
                    Assert.Equal(("townHall", "day"), ((string?)line["at"], (string?)line["when"]));
                    Assert.Contains(Texts(), t => t.Contains("It is shut at night.", StringComparison.Ordinal));
                    // a castle's line is tried at a castle, by night at ten
                    Assert.Null(project.EditStory(s => StoryWays.SetLine(s, index, "at", "castle"), number));
                    Assert.Null(project.EditStory(s => StoryWays.SetLine(s, index, "when", "night"), number));
                    GameScenario? started = null;
                    editor.Tryer = scenario => { started = scenario(); return "The game starts: test."; };
                    editor.TryLine("castle", night: true);
                    Assert.Equal((0xF2, 22), (started!.Card, started.Hour));
                    Assert.Equal(0xF2, project.Game.World.CreateLocations()[started.Place!.Value].ArrivalCard);
                    editor.ShowWhere(true);
                    GuideShots.Reveal(window, "A line on the menu of", top: true);
                    shots.Save(window, "line-on-a-castles-menu");
                    // folded away by its button
                    editor.ShowMenuOf(index, false);
                    GuideShots.Settle();
                    Assert.DoesNotContain(Texts(), t => t.StartsWith("Your line is the last.", StringComparison.Ordinal));
                    Assert.Contains("Show the menu", Texts());
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }
}
