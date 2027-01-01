using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Darklands.Content;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;

namespace Darklands.Workshop.Tests;

/// <summary>
/// New in this mod › Places in the Workshop (docs/MODS.md "New places"): the edits of mod.json's <c>places</c>, the form with its map and
/// pictures, the lists that name a place, what the check says, and the Try beside it. With DARKLANDS_WORKSHOP_GUIDE_SHOTS set to a folder the
/// forms are saved there as pictures.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class NewPlaceFormTests
{
    [Fact]
    public void APlaceIsAddedChangedAndTakenOut()
    {
        var story = StoryWays.Of(null);
        JsonObject Do(StoryEdit edit)
        {
            Assert.Null(edit.Refused);
            return story = edit.Story!;
        }
        string Written() => story["places"]!.ToJsonString();
        Do(PlaceEdits.Add(story, " Old Mill ", "village", 152, 410, out var key));
        Assert.Equal("old-mill", key);
        Assert.Equal("""{"old-mill":{"name":"Old Mill","kind":"village","at":[152,410]}}""", Written());
        // the key is made from the name, once: a second mill and a name of figures get their own
        Do(PlaceEdits.Add(story, "Old Mill", "ruins", 152, 410, out var second));
        Do(PlaceEdits.Add(story, "7 Oaks", "cave", 10, 20, out var third));
        Assert.Equal(("old-mill-2", "place-7-oaks"), (second, third));
        Do(PlaceEdits.Remove(story, second, []));
        Do(PlaceEdits.Remove(story, third, []));
        Do(PlaceEdits.Set(story, key, "name", "New Mill"));
        Do(PlaceEdits.Set(story, key, "icon", 9));
        Assert.Equal(0, PlaceEdits.Of(story, "m")[0].Notice);
        Do(PlaceEdits.Set(story, key, "notice", 5));
        Assert.Equal(5, PlaceEdits.Of(story, "m")[0].Notice);
        Do(PlaceEdits.Set(story, key, "card", 366));
        Do(PlaceEdits.Set(story, key, "if", JsonNode.Parse("""{"state":"found"}""")));
        Assert.Equal("""{"old-mill":{"name":"New Mill","kind":"village","at":[152,410],"icon":9,"notice":5,"card":366,"if":{"state":"found"}}}""", Written());
        // another kind brings its own picture
        Do(PlaceEdits.Set(story, key, "kind", "castle"));
        Assert.Equal(NewPlaceKind.Of("castle")!.Icon, PlaceEdits.Of(story, "m")[0].Icon);
        foreach (var refused in new[]
        {
            PlaceEdits.Add(story, " ", "village", 1, 1, out _), PlaceEdits.Add(story, "A Town", "city", 1, 1, out _), PlaceEdits.Add(story, "A name longer than twenty letters", "village", 1, 1, out _), PlaceEdits.Set(story, key, "name", "The $he"),
            PlaceEdits.Set(story, key, "kind", "city"), PlaceEdits.Set(story, key, "notice", 21), PlaceEdits.Set(story, "none", "notice", 1), PlaceEdits.Remove(story, "none", []),
        })
        {
            Assert.NotNull(refused.Refused);
        }
        // the card is met on the map, and every list of ways says where
        var cards = new[] { ModCard.Of(new JsonObject { ["number"] = 366, ["pages"] = new JsonArray() }) };
        Assert.Equal(CardWords.TravelMap, StoryWays.SavesAsFollowing(story, 366, 2));
        Assert.Contains("arrives at New Mill", CardWords.FoundSentence(story, cards, 366), StringComparison.Ordinal);
        Assert.Contains("arriving at New Mill", ModCards.HowReached(story, cards, 366), StringComparison.Ordinal);
        Assert.Single(ModCards.WhereShown(story, cards, 366));
        Assert.Single(StoryMap.Of(cards, story, _ => null).Boxes, b => b.Key == StoryMap.PlacesKey);
        // not taken out while a quest or a card names it; the last one takes the list with it
        story["quests"] = JsonNode.Parse("""{"q":{"destination":{"place":"m:old-mill"}}}""");
        var card = JsonNode.Parse("""{"number":366,"pages":[{"if":"not at(m:old-mill) and flag"}]}""")!.AsObject();
        Assert.Equal(["card 366", "a quest (q)"], PlaceEdits.Named(story, [card], "m:old-mill"));
        Assert.Empty(PlaceEdits.Named(story, [card], "m:old"));
        Assert.Contains("a quest", PlaceEdits.Remove(story, key, ["a quest"]).Refused, StringComparison.Ordinal);
        Assert.False(PlaceEdits.Remove(story, key, []).Story!.ContainsKey("places"));
    }

    [Fact]
    public void ThePhrasesNameAModsPlace()
    {
        var names = PhraseNames.None with { OwnPlaces = [new("m:old-mill", "Old Mill (this mod)")] };
        foreach (var text in new[] { "at(m:old-mill)", "not at(m:old-mill)" })
        {
            var clause = Assert.Single(CardPhrases.Clauses(JsonValue.Create(text)));
            Assert.Contains(CardPhrases.ClausePieces(clause, true, names), p => p is HelpChoice { Selected: "m:old-mill" } c && c.Options.Any(o => o.Value == "m:old-mill"));
            Assert.Equal(text, CardPhrases.WriteCondition([clause]).Value!.ToString());
        }
        // a Try has no menu of the game's to start at there
        Assert.Null(CardPhrases.PlaceAsked(JsonValue.Create("at(m:old-mill)")));
        Assert.Equal(12, CardPhrases.PlaceAsked(JsonValue.Create("at(city:12)")));
    }

    /// <summary>Every icon the form offers is one a mod may use, and every kind's own is among them.</summary>
    [Fact]
    public void ThePicturesOfferedAreTheGamesOwn()
    {
        Assert.All(PlaceIcons.Offered, o => Assert.Contains(o.Icon, Darklands.Content.Records.PlaceRules.Icons));
        Assert.Equal(PlaceIcons.Offered.Count, PlaceIcons.Offered.Select(o => Terrain.PlaceIconCode(o.Icon)).Distinct().Count());
        Assert.All(NewPlaceKind.All, k => Assert.Contains(PlaceIcons.LooksLike(k.Icon), PlaceIcons.Offered.Select(o => o.Icon)));
        Assert.All(Darklands.Content.Records.PlaceRules.Icons, i => Assert.Contains(PlaceIcons.LooksLike(i), PlaceIcons.Offered.Select(o => o.Icon)));
    }

    /// <summary>The preview is the game's own drawing of the map there: the chosen picture shows, and winter turns the land white.</summary>
    [Fact]
    public async Task ThePreviewIsDrawnAsTheGameDrawsTheMap()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        await WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            var game = Darklands.Content.GameData.For(files);
            var squares = MapSquares.For(game);
            var preview = PlacePreview.From(files)!;
            var (column, row) = squares.FitSquares(squares.MainLand).First(s => s.Row > 200 && ModNewPlaces.Square(squares, s.Column, s.Row).Problem is null);
            uint[] With(int? icon, int month = 6) => preview.Draw(squares.Map.Data, icon is { } i
                ? [.. game.World.CreateLocations(), new Darklands.Core.World.Location { Index = 414, X = column, Y = row, Icon = i, ArrivalCard = 366 }] : game.World.CreateLocations(), column, row, month).Pixels;
            var bare = With(null);
            Assert.Equal(PlacePreview.Width * PlacePreview.Height, bare.Length);
            var changed = Enumerable.Range(0, bare.Length).Where(i => With(1)[i] != bare[i]).ToList();
            Assert.NotEmpty(changed);
            // only in the place's own cell, in the middle
            Assert.All(changed, i => Assert.True(Math.Abs(i % PlacePreview.Width - PlacePreview.Width / 2) <= 24 && Math.Abs(i / PlacePreview.Width - PlacePreview.Height / 2) <= 12));
            Assert.NotEqual(With(1), With(22));
            Assert.NotEqual(With(1), With(1, 1));
            // the name, below the picture, when the party beside it is near enough to read it
            uint[] Named(int notice) => preview.Draw(squares.Map.Data, [.. game.World.CreateLocations(), new Darklands.Core.World.Location
            {
                Index = 414, Name = "Old Mill", X = column, Y = row, Icon = 1, ArrivalCard = 366, NoticeRange = notice, ModPlace = new NewPlace("m:mill", "castle", "Old Mill", 1, column, row, notice, 366),
            }], column, row).Pixels;
            var (silent, named) = (Named(0), Named(3));
            Assert.Equal(With(1), silent);
            var letters = Enumerable.Range(0, silent.Length).Where(i => named[i] != silent[i]).ToList();
            Assert.NotEmpty(letters);
            Assert.All(letters, i => Assert.True(i / PlacePreview.Width > PlacePreview.Height / 2));
            // at the map's corners it is still a whole piece
            Assert.Equal(bare.Length, preview.Draw(squares.Map.Data, [], 0, 0).Pixels.Length);
            Assert.Equal(bare.Length, preview.Draw(squares.Map.Data, [], squares.Width - 1, squares.Height - 1).Pixels.Length);
            if (Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_GUIDE_SHOTS") is { Length: > 0 } shots)
            {
                foreach (var (icon, _) in PlaceIcons.Offered)
                {
                    Darklands.Workshop.CardsPage.CardsUi.Bitmap(new Darklands.Workshop.Cards.ArgbImage(PlacePreview.Width, PlacePreview.Height, With(icon))).Save(Path.Combine(shots, $"preview-{icon}.png"));
                }
            }
        }, CancellationToken.None);
    }

    /// <summary>
    /// A picture of the modder's own on the map (docs/MODS.md "A picture of your own on the map"): the form's two choices, a file brought into the
    /// mod, the mod's pictures to pick from, the preview at the place's square, the mark of a card's spot, and what the check says.
    /// </summary>
    [Fact]
    public async Task APictureOfTheModdersOwnStandsOnTheMap()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = new GuideShots();
        await GuideShots.InTemp("dl-own-picture", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            // a small round tower with a flag, drawn for this test
            string Png(string name, int width, int height, bool ground = false)
            {
                var argb = new uint[width * height];
                for (var i = 0; i < argb.Length; i++)
                {
                    var (x, y) = (i % width * 16 / width, i / width * 12 / height);
                    argb[i] = y is 0 or 1 && x is 8 or 9 or 10 ? 0xFFE03020 : x is 8 && y < 3 ? 0xFF202020 : x is >= 5 and <= 11 && y == 3 ? 0xFF2040C0 : x is >= 6 and <= 10 && y > 3 ? 0xFFF0E8D8 : ground ? 0xFF808080 : 0;
                }
                var path = Path.Combine(root, name);
                Darklands.Rendering.PngCodec.Write(new Darklands.Rendering.RgbaImage(width, height, argb), path);
                return path;
            }
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, 1500, 1300);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show("new:place");
                    var (records, project) = (shell.Records, shell.Project!);
                    Assert.Null(records.AddNewPlace("Old Mill", "village"));
                    GuideShots.Settle();
                    StoryPlace Place() => project.AddedPlaces[0];
                    RadioButton Choice(string words) => window.GetVisualDescendants().OfType<RadioButton>().Single(b => (b.Content as TextBlock)?.Text == words || b.Content as string == words);
                    void Click(Button button)
                    {
                        button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                        GuideShots.Settle();
                    }
                    bool Says(string words) => window.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains(words, StringComparison.Ordinal) == true);
                    int Icons() => window.GetVisualDescendants().OfType<ToggleButton>().Count(b => b.Tag is int);

                    // the game's icons first; the other choice offers no picture larger than the map takes, and changes nothing yet
                    Assert.True(Choice("one of the game's icons").IsChecked);
                    Assert.Equal(PlaceIcons.Offered.Count(), Icons());
                    Click(Choice("a picture of my own"));
                    Assert.True(Choice("a picture of my own").IsChecked);
                    Assert.Equal(0, Icons());
                    Assert.Empty(OwnMapPicture.InMod(folder, project.Id));
                    Assert.True(Says("16 by 12 pixels"));
                    Assert.False(Place().Json.ContainsKey("icon"));

                    // refused in words: too large, and no picture
                    Assert.Contains("at most 512x512", records.UseOwnPlacePicture("old-mill", Png("wide.png", 1280, 800)), StringComparison.Ordinal);
                    File.WriteAllText(Path.Combine(root, "notes.txt"), "x");
                    Assert.Contains("only PNG", records.UseOwnPlacePicture("old-mill", Path.Combine(root, "notes.txt")), StringComparison.Ordinal);
                    Assert.False(File.Exists(Path.Combine(folder, "pictures", "wide.png")));
                    // brought into the mod and shown at the place's square
                    Assert.Null(records.UseOwnPlacePicture("old-mill", Png("tower.png", 64, 48)));
                    GuideShots.Settle();
                    Assert.Equal("mod:wayside-shrine/pictures/tower.png", (string?)Place().Json["icon"]);
                    Assert.True(File.Exists(Path.Combine(folder, "pictures", "tower.png")));
                    Assert.Equal("mod:wayside-shrine/pictures/tower.png", Assert.Single(OwnMapPicture.InMod(folder, project.Id)).Name);
                    Assert.Equal(2, window.GetVisualDescendants().OfType<Border>().Count(b => b.Tag as string == "map-preview"));
                    GuideShots.Reveal(window, "a picture of my own", top: false);
                    shots.Save(window, "new-place-own-picture");
                    var near = records.NewPlacePicker!.View;
                    near.ZoomBy(2.5);
                    near.Look((Place().Square!.Value.Column + 2, Place().Square!.Value.Row + 3));
                    shots.Save(window, "new-place-own-picture-near");
                    near.ShowWhole();
                    shots.Save(window, "new-place-own-picture-far");

                    // another kind keeps it; the game's icons take it out again; the mod still holds the file to pick
                    Assert.Null(records.SetNewPlace("old-mill", "kind", JsonValue.Create("town")));
                    GuideShots.Settle();
                    Assert.NotNull(Place().Picture);
                    Click(Choice("one of the game's icons"));
                    Assert.False(Place().Json.ContainsKey("icon"));
                    Click(Choice("a picture of my own"));
                    Click(window.GetVisualDescendants().OfType<Button>().First(b => b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "tower.png")));
                    Assert.Equal("mod:wayside-shrine/pictures/tower.png", Place().Picture);

                    // a card's spot: the pennant, then a picture of the modder's own for its mark
                    shell.Show(ShellPart.CardsKey);
                    var editor = Assert.IsType<CardEditorView>(shell.Page);
                    var number = editor.NewCard();
                    editor.ShowSettings(true);
                    editor.ShowWhere(true);
                    GuideShots.Settle();
                    GuideShots.ButtonOf(window, "+ At a spot on the map").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    GuideShots.Settle();
                    var index = Assert.Single(StoryWays.MapEvents(project.Story, number)).Index;
                    JsonNode? Mark() => StoryWays.MapEvents(project.Story, number)[0].Event["mark"];
                    CheckBox Tick() => window.GetVisualDescendants().OfType<CheckBox>().Single(c => c.Content as string == "Show a mark on the player's travel map");
                    Tick().IsChecked = true;
                    GuideShots.Settle();
                    Assert.True(Choice("a small red pennant").IsChecked);
                    Assert.Single(window.GetVisualDescendants().OfType<Image>(), i => i.Tag as string == "mark-preview");
                    Click(Choice("a picture of my own"));
                    Assert.True((bool?)Mark());
                    Assert.NotNull(editor.UseOwnMark(index, Path.Combine(root, "wide.png")));
                    Assert.Null(editor.UseOwnMark(index, Png("block.png", 16, 12, ground: true)));
                    GuideShots.Settle();
                    Assert.Equal("mod:wayside-shrine/pictures/block.png", (string?)Mark());
                    Assert.True(Tick().IsChecked);
                    GuideShots.Reveal(window, "a picture of my own", top: false);
                    shots.Save(window, "spot-own-mark");

                    // the game reads both; the block is a note, a missing file a mistake
                    project.Save();
                    var mod = ModFolder.From(ModFolders.Read(folder));
                    Assert.Empty(mod.Problems);
                    Assert.Equal(["tower.png", "block.png"], mod.MapPictures.Select(p => Path.GetFileName(p.Path)));
                    var (problems, notes) = project.CheckMedia();
                    Assert.Empty(problems);
                    var note = Assert.Single(notes, n => n.File.EndsWith("block.png", StringComparison.Ordinal));
                    Assert.Contains("transparent", note.Message, StringComparison.Ordinal);
                    Assert.DoesNotContain(notes, n => n.File.EndsWith("tower.png", StringComparison.Ordinal));
                    File.Move(Path.Combine(folder, "pictures", "tower.png"), Path.Combine(root, "tower-kept.png"));
                    var missing = Assert.Single(project.CheckMedia().Problems);
                    Assert.Equal(("mod:wayside-shrine/pictures/tower.png", "the place Old Mill"), (missing.File, missing.Where));
                    shell.Show("new:place");
                    GuideShots.Settle();
                    Assert.True(Says("the map shows the game's own"));

                    // unticked, the mark is gone
                    Click(Choice("one of the game's icons"));
                    shell.Show(ShellPart.CardsKey);
                    Assert.Null(project.EditStory(s => StoryWays.SetMapEvent(s, index, "mark", JsonValue.Create(false)), number));
                    Assert.Null(Mark());
                    project.Save();
                    Assert.Empty(project.CheckMedia().Problems);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }

    [Fact]
    public async Task TheFormMakesAPlaceAndTriesIt()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = new GuideShots();
        await GuideShots.InTemp("dl-new-place", async root =>
        {
            var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "mods", "wayside-shrine"));
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var shell = GuideShots.Shell(files.Root, out var window, 1500, 1300);
                try
                {
                    shell.OpenMod(folder);
                    shell.Show("new:place");
                    var records = shell.Records;
                    var project = shell.Project!;
                    var squares = MapSquares.For(project.Game);
                    StoryPlace Place() => project.AddedPlaces[0];
                    records.ShowAdder();
                    GuideShots.Settle();
                    shots.Save(window, "new-place-add");
                    // a name the game's list cannot hold is refused; a good one is put on free land at once
                    Assert.NotNull(records.AddNewPlace("A name longer than twenty letters", "village"));
                    Assert.Null(records.AddNewPlace("Old Mill", "village"));
                    GuideShots.Settle();
                    Assert.Equal("wayside-shrine:old-mill", Place().Id);
                    Assert.Null(ModNewPlaces.Square(squares, Place().Square!.Value.Column, Place().Square!.Value.Row).Problem);

                    // a click on the map moves it, and the map stays where it was; the sea is refused in words
                    var picker = records.NewPlacePicker!;
                    var at = Place().Square!.Value;
                    var other = squares.FitSquares(squares.MainLand).First(s => MapSquares.Within(at.Column, at.Row, s.Column, s.Row, 6) && !MapSquares.Within(at.Column, at.Row, s.Column, s.Row, 4)
                        && ModNewPlaces.Square(squares, s.Column, s.Row).Problem is null);
                    Assert.True(picker.Choose(other.Column, other.Row));
                    GuideShots.Settle();
                    Assert.Equal(other, Place().Square);
                    Assert.NotSame(picker, records.NewPlacePicker);
                    Assert.False(records.NewPlacePicker!.Choose(2, 60));
                    Assert.Contains("Cannot be picked", records.NewPlacePicker.Said, StringComparison.Ordinal);
                    // a refused click never hides where the place stands
                    Assert.StartsWith("Picked: ", records.NewPlacePicker.Said, StringComparison.Ordinal);
                    Assert.Contains("\nYour click: The sea", records.NewPlacePicker.Said, StringComparison.Ordinal);
                    shots.Save(window, "new-place-form");

                    // the picture chosen among pictures; the kind's own is not written
                    ToggleButton Chip(int icon) => window.GetVisualDescendants().OfType<ToggleButton>().Single(b => b.Tag is int i && i == icon);
                    void Click(Button button)
                    {
                        button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                        GuideShots.Settle();
                    }
                    Assert.All(PlaceIcons.Offered, o => Assert.IsType<Image>(Chip(o.Icon).Content));
                    // beside it, the place on the real map in summer and in winter
                    Assert.Equal(2, window.GetVisualDescendants().OfType<Border>().Count(b => b.Tag as string == "map-preview"));

                    // its name is off until it is ticked; ticked, it proposes three squares and both pictures show it; unticked, nothing stays written
                    CheckBox NameTick() => window.GetVisualDescendants().OfType<CheckBox>().Single(c => (c.Content as TextBlock)?.Text == "shows on the travel map when the party is within");
                    byte[][] Previews() => [.. window.GetVisualDescendants().OfType<Border>().Where(b => b.Tag as string == "map-preview").Select(b =>
                    {
                        using var png = new MemoryStream();
                        ((Avalonia.Media.Imaging.Bitmap)((Image)b.Child!).Source!).Save(png);
                        return png.ToArray();
                    })];
                    void TickName()
                    {
                        NameTick().RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                        GuideShots.Settle();
                    }
                    var nameless = Previews();
                    Assert.False(NameTick().IsChecked);
                    Assert.False(Place().Json.ContainsKey("notice"));
                    TickName();
                    Assert.True(NameTick().IsChecked);
                    Assert.Equal(3, (int?)Place().Json["notice"]);
                    Assert.All(Previews().Zip(nameless), p => Assert.NotEqual(p.Second, p.First));
                    GuideShots.Reveal(window, "shows on the travel map when the party is within", top: false);
                    shots.Save(window, "new-place-form-named");
                    TickName();
                    Assert.False(NameTick().IsChecked);
                    Assert.False(Place().Json.ContainsKey("notice"));
                    Assert.Equal(nameless, Previews());

                    Click(Chip(9));
                    Assert.Equal(9, (int?)Place().Json["icon"]);
                    Click(Chip(PlaceIcons.LooksLike(Place().Kind.Icon)));
                    Assert.False(Place().Json.ContainsKey("icon"));

                    // a card made for it, opened in the card editor
                    var number = records.MakeArrivalCard(Place().Key);
                    GuideShots.Settle();
                    Assert.Equal((int?)number, Place().Card);
                    Assert.IsType<CardEditorView>(shell.Page);
                    Assert.Equal(CardWords.TravelMap, project.ModCardOf(number)!.SavesAs);

                    // its condition is written with the card editor's phrases on this very page
                    shell.Show("new:place");
                    GuideShots.Settle();
                    Assert.Null(project.EditStory(s => PlaceEdits.Set(s, "old-mill", "if", JsonValue.Create("quest.pilgrimage.active"))));
                    records.ShowNew(NewThing.Places);
                    GuideShots.Settle();
                    GuideShots.Reveal(window, "Only while this holds:", top: false);
                    shots.Save(window, "new-place-condition");

                    // a second place may share its square only when both have a condition
                    Assert.Null(records.AddNewPlace("Burnt Mill", "ruins"));
                    GuideShots.Settle();
                    Assert.False(records.NewPlacePicker!.Choose(other.Column, other.Row));
                    Assert.Null(records.SetNewPlace("burnt-mill", "if", JsonValue.Create("not quest.pilgrimage.active")));
                    GuideShots.Settle();
                    Assert.True(records.NewPlacePicker!.Choose(other.Column, other.Row));
                    GuideShots.Settle();
                    Assert.Equal(other, project.AddedPlaces[1].Square);
                    Assert.Null(records.RemoveNewPlace("burnt-mill"));

                    // the lists name it, the quest form draws it
                    Assert.Contains(project.PhraseNames().OwnPlaces, o => o.Value == "wayside-shrine:old-mill");
                    Assert.Contains(project.QuestPlaces(), o => o.Value == "wayside-shrine:old-mill");
                    var quest = ((JsonObject)project.Story["quests"]!).First(q => q.Value is JsonObject).Key;
                    Assert.Null(project.EditStory(s => QuestEdits.Set(s, quest, "destination", JsonNode.Parse("""{"place":"wayside-shrine:old-mill"}"""))));
                    shell.Show(ShellPart.StateKey);
                    GuideShots.Settle();
                    shots.Save(window, "new-place-quest");
                    Assert.Null(project.EditStory(s => QuestEdits.Set(s, quest, "destination", JsonNode.Parse("""{"random":["ownPlace"],"distance":"any"}"""))));
                    shell.Show(ShellPart.OverviewKey);
                    shell.Show(ShellPart.StateKey);
                    GuideShots.Settle();
                    Assert.Null(project.EditStory(s => QuestEdits.Set(s, quest, "destination", JsonNode.Parse("""{"place":"wayside-shrine:old-mill"}"""))));
                    // named by the quest, it is not taken out
                    Assert.Contains("a quest", records.RemoveNewPlace("old-mill"), StringComparison.Ordinal);

                    // the Try: the map, a few steps beside the place, its condition made to hold
                    var scenario = RecordsTry.NewPlace(squares, other.Column, other.Row, Place().Json["if"], 0, project.Id);
                    Assert.Equal(CardDispatcher.OverlandMap, scenario.Card);
                    Assert.False(MapSquares.Within(other.Column, other.Row, scenario.MapSquare![0], scenario.MapSquare[1], 1));
                    Assert.Equal(("pilgrimage", "active"), (Assert.Single(scenario.ModQuests!).Id, scenario.ModQuests![0].Status));

                    // saved, the game reads it, and the check has nothing to say of it
                    project.Save();
                    var mod = ModFolder.From(ModFolders.Read(folder));
                    Assert.Empty(mod.Problems);
                    Assert.Equal(("Old Mill", other.Column, other.Row, number), (mod.Places[0].Name, mod.Places[0].X, mod.Places[0].Y, mod.Places[0].ArrivalCard));
                    Assert.DoesNotContain(project.Check(), f => f.Message.Contains("old-mill", StringComparison.Ordinal));
                    // on the sea by hand: a mistake that a click takes to the place
                    Assert.Null(project.EditStory(s => PlaceEdits.Set(s, "old-mill", "at", new JsonArray(2, 60))));
                    project.Save();
                    var finding = Assert.Single(project.Check(), f => f.Message.Contains("old-mill", StringComparison.Ordinal));
                    Assert.Equal(("new:place", "wayside-shrine:old-mill"), (ProblemPlace.Of(finding, project.Id).Part, ProblemPlace.Of(finding, project.Id).NewId));
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        });
    }
}
