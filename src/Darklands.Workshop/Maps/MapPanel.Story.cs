using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Maps;

/// <content>
/// What of the panel belongs to the mod's story rather than to the map's own file: which cards the party meets on coming to a town or place,
/// when the ships sail, which of the game's own quests run here; and the small map the player sees with F6.
/// </content>
// Not in the original: the Workshop's page of maps.
internal sealed partial class MapPanel
{
    // ---- on coming to a town or place ----

    // the cards shown on coming here, in the order the game asks them, and last the place itself, which is shown when none of them is
    private Control Arrivals(OwnSpot spot)
    {
        var body = new StackPanel { Spacing = 6 };
        body.Children.Add(Title("On coming here"));
        var here = spot.Id is { } id ? StoryWays.ArrivalsAt(_project.Story, $"{map.Id}:{id}", _project.Id) : [];
        var itself = spot.IsTown ? "the town itself: its gate, or its docks for one who comes by ship" : "the place itself";
        if (here.Count == 0)
        {
            body.Children.Add(Line($"The party finds {itself}."));
        }
        // the first card that is shown whatever happens: those after it are never asked
        int? always = here.TakeWhile(a => a.Arrival["if"] is not null).Count() is var before && before < here.Count ? before : null;
        for (var i = 0; i < here.Count; i++)
        {
            body.Children.Add(Arrival(here[i].Index, here[i].Arrival, turn: i, of: here.Count));
            if (i > always)
            {
                body.Children.Add(Words("Never shown: a card above it has no condition, so that one is always shown.", 12.5, WorkshopTheme.Warn));
            }
        }
        if (here.Count > 0)
        {
            body.Children.Add(Line(always is null ? $"When none of them holds, the party finds {itself}."
                : $"A card without a condition is always shown. The party finds {(spot.IsTown ? "the town" : "the place")} itself only if a card leads there."));
        }
        var more = new WrapPanel { ItemSpacing = 6, LineSpacing = 4 };
        var cards = Cards();
        if (cards.Count > 0)
        {
            more.Children.Add(Tips.Set(new SearchPick(cards, "", here.Count == 0 ? "+ Show a card of mine…" : "+ Another card…",
                value => page.AddArrival(spot, I(value)), optional: true) { MinWidth = 0 }, "One of the mod's cards, shown when the party comes here from the road or by ship."));
        }
        var make = WorkshopTheme.Outline(new TextBlock { Text = "+ A new card", FontSize = 13 });
        make.Click += (_, _) => page.MakeArrivalCard(spot);
        more.Children.Add(Tips.Set(make, "Adds a card to the mod that is shown when the party comes here, and opens it in the card editor."));
        body.Children.Add(more);
        return body;
    }

    // "[366 The sea wind] open the card ↑ ↓ ✕", and its condition under it
    private Control Arrival(int index, JsonObject arrival, int turn, int of)
    {
        var card = CardPhrases.Int(arrival["card"]);
        var line = new WrapPanel { ItemSpacing = 6, LineSpacing = 2 };
        line.Children.Add(new SearchPick(Cards(), card is { } now ? N(now) : "", "Choose a card…",
            value => page.EditStory(s => StoryWays.SetArrival(s, index, "card", JsonValue.Create(I(value))))) { MinWidth = 0, MaxWidth = 230 });
        if (card is { } shown)
        {
            line.Children.Add(ShellUi.Link("open", () => page.OpenCard?.Invoke(shown), "Opens the card in the card editor."));
        }
        void Tool(string sign, string tip, Action click, bool can = true)
        {
            var button = WorkshopTheme.NoGroundWhenOff(WorkshopTheme.Ghost(new TextBlock { Text = sign, FontSize = 13 }, tip));
            button.IsEnabled = can;
            button.Click += (_, _) => click();
            line.Children.Add(button);
        }
        if (of > 1)
        {
            Tool("↑", "Asks it before the one above.", () => page.EditStory(s => StoryWays.MoveArrival(s, index, -1, _project.Id)), turn > 0);
            Tool("↓", "Asks it after the one below.", () => page.EditStory(s => StoryWays.MoveArrival(s, index, 1, _project.Id)), turn < of - 1);
        }
        Tool("✕", "The card is not shown here any more. Ctrl+Z puts it back.", () => page.EditStory(s => StoryWays.RemoveArrival(s, index)));
        return new StackPanel
        {
            Spacing = 2,
            Children =
            {
                line,
                Condition(() => ((_project.Story["arrivals"] as JsonArray)?.ElementAtOrDefault(index) as JsonObject)?["if"], "Only if…", "Adds a condition: the card is shown only while it holds; else the next one, or the place itself.",
                    value => _project.EditStory(s => StoryWays.SetCondition(s, "arrivals", index, value))),
            },
        };
    }

    private List<HelpOption> Cards() =>
        [.. _project.ModCardList.Where(c => c.Number >= CardWords.FirstNewCard).Select(c => new HelpOption(N(c.Number), $"{N(c.Number)}  {c.Display(40)}"))];

    // a condition as the card editor's phrases; without that editor (a test of the page alone) only its text
    private Control Condition(Func<JsonNode?> now, string add, string tip, Func<JsonNode?, string?> write) => page.ConditionOf?.Invoke(new(now, add, tip, value =>
        {
            var refused = write(value);
            page.StoryChanged(refused);
            return refused;
        }, page.Say)) ?? Words(now()?.ToJsonString() ?? "", 12.5, WorkshopTheme.Muted);

    // ---- when the ships sail ----

    // "The ships sail from the first day." or "… only once this holds:", every condition as phrases
    private void Passages(StackPanel body)
    {
        var passages = StoryWays.PassagesTo(_project.Story, map.Id, _project.Id);
        var (ships, borders) = (MapEdits.CrossingsOf(map).Any(), page.BordersHere.Count > 0);
        if (passages.Count == 0 && !ships && !borders)
        {
            return;
        }
        var tip = !borders ? "Until it holds, the docks at home have no line for this map, and the player sees no ship to it."
            : ships ? "Until it holds, the docks at home have no line for this map, and a border to it is plain land without a mark."
            : "Until it holds, a border to this map is plain land without a mark, and the party walks over it.";
        var (open, once) = !borders ? ("The ships sail from the first day.", "The ships sail only once this holds:")
            : ships ? ("The ships sail and the borders are open from the first day.", "The ships sail and the borders open only once this holds:")
            : ("The way over the border is open from the first day.", "The way over the border opens only once this holds:");
        string? Add(JsonNode? value) => value is null ? null : _project.EditStory(s => StoryWays.AddPassage(s, map.Id, value));
        body.Children.Add(Line(passages.Count == 0 ? open : once));
        for (var i = 0; i < passages.Count; i++)
        {
            var index = passages[i].Index;
            if (i > 0)
            {
                body.Children.Add(Line("or once this holds:"));
            }
            body.Children.Add(Condition(() => StoryWays.PassagesTo(_project.Story, map.Id, _project.Id)
                .FirstOrDefault(p => p.Index == index).Passage?["if"], "Add a condition", tip, value => _project.EditStory(s => StoryWays.SetPassage(s, index, value))));
        }
        body.Children.Add(Condition(() => null, passages.Count == 0 ? "Only once…" : "or once…",
            passages.Count == 0 ? tip : "Another way to open the passage: one that holds is enough.", Add));
        if (passages.Count > 0)
        {
            body.Children.Add(Words("A land the party has been to stays open, and the way home is never closed.", 12.5, WorkshopTheme.Muted));
        }
        if (!ships)
        {
            return;
        }
        // the crossing itself is one of the game's voyages: there is nothing to set
        body.Children.Add(Words("A crossing is like any voyage of the game: its fare, its days at sea and its dangers are the game's own.", 12.5, WorkshopTheme.Muted));
        foreach (var home in MapEdits.CrossingsOf(map).Where(c => c.Home is not null).Select(c => c.Home!.Value).Distinct().Take(MostHarboursTried))
        {
            var start = Small($"Try the crossing from {page.HomeName(home)}", "play", () => page.Say(page.TryCrossing(home)),
                $"Saves and checks the mod, then starts the game at the docks of {page.HomeName(home)}, by day"
                    + $"{(passages.Count > 0 ? ", with what your condition asks for set" : "")}: take the ship there.");
            start.IsEnabled = page.TryWhyNot is null;
            ToolTip.SetShowOnDisabled(start, true);
            start.HorizontalAlignment = HorizontalAlignment.Left;
            body.Children.Add(start);
            if (page.SailingDay(() => page.CrossingScenario(home).Scenario) is { } day)
            {
                body.Children.Add(Words($"In {page.HomeName(home)} it is {day}, when the ship sails, unless you choose a day.", 12.5, WorkshopTheme.Muted));
            }
        }
    }

    // a map with many crossings needs no button for each
    private const int MostHarboursTried = 3;

    // ---- the game's own quests ----

    // each quest: its word in mod.json, what is said of it, and the kind of place it needs
    private static readonly (string Word, string Words, string? Kind)[] GameQuestLines =
    [
        ("dragons", "Dragons come", "dragon-lair"),
        ("robberKnights", "Robber knights give trouble", "robber-castle"),
        ("mines", "There is trouble in the mines", "mine"),
        ("wildHunt", "The Wild Hunt rides", null),
        ("errands", "Merchants, lords and others have errands", null),
    ];

    private void Quests(StackPanel body)
    {
        foreach (var (word, words, kind) in GameQuestLines)
        {
            var on = Runs(word);
            var under = !on ? "switched off by you" : kind is null ? "" : Count(kind) is > 0 and var count ? Counted.Of(count, MapWords.Kind(kind), Plural(kind))
                : $"not yet: the map has no {MapWords.Kind(kind)}";
            var row = QuestRow(word, words, under);
            if (on && kind is not null && Count(kind) == 0)
            {
                row.Children.Add(PutDown(kind));
            }
            body.Children.Add(row);
        }
        MainStory(body);
    }

    // the main story needs three kinds of places at once, and a fourth afterwards
    private void MainStory(StackPanel body)
    {
        const string Stone = "devils-stone";
        var on = Runs("sabbat");
        var missing = MapInfo.StoryKinds.Where(k => Count(k) == 0).ToList();
        body.Children.Add(QuestRow("sabbat", "The game's main story", on ? missing.Count == 0 ? "it runs" : "it does not run yet" : "switched off by you"));
        if (!on)
        {
            return;
        }
        var needs = new StackPanel { Spacing = 2, Margin = new Thickness(28, 0, 0, 0) };
        foreach (var kind in MapInfo.StoryKinds.Append(Stone))
        {
            var line = new WrapPanel { ItemSpacing = 6 };
            var there = Count(kind);
            var words = Words(there > 0 ? $"✓ {Counted.Of(there, MapWords.Kind(kind), Plural(kind))}" : $"– no {MapWords.Kind(kind)}",
                12.5, there > 0 ? WorkshopTheme.Text : WorkshopTheme.Muted);
            words.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(words);
            if (there == 0)
            {
                line.Children.Add(PutDown(kind));
            }
            needs.Children.Add(line);
        }
        needs.Children.Add(Words(Count(Stone) > 0 ? "Afterwards the fortress and the castle move to a devil's stone."
            : "It needs the first three. With a devil's stone the fortress and the castle come back there afterwards; without one they do not.", 12.5, WorkshopTheme.Muted));
        needs.Children.Add(Words("The player sees none of these places until the story opens them.", 12.5, WorkshopTheme.Muted));
        body.Children.Add(needs);
    }

    // a tick, what the quest is, and what the map has for it
    private WrapPanel QuestRow(string word, string words, string under)
    {
        var row = new WrapPanel { ItemSpacing = 6 };
        var tick = new CheckBox { Content = Words(words, 13), IsChecked = Runs(word), MinHeight = 24, Padding = new Thickness(6, 0) };
        Avalonia.Automation.AutomationProperties.SetName(tick, words);
        tick.IsCheckedChanged += (_, _) =>
        {
            var on = tick.IsChecked == true;
            MapsPage.Later(() => page.EditStory(s => StoryWays.SwitchQuest(s, map.Id, word, on)));
        };
        row.Children.Add(Tips.Set(tick, "Unticked, it does not begin on this map, although its places are there. What the party brings along goes on."));
        var said = Words(under, 12.5, WorkshopTheme.Muted);
        said.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(said);
        return row;
    }

    private Button PutDown(string kind) =>
        Small("Put one on the map", "pin", () => page.Begin(kind),
            $"Takes {MapWords.AKind(kind)} in hand: click its square on the map, or go there with the arrows and press Enter.");

    // the quests that run are not written; only the word false switches one off
    private bool Runs(string word) => (_project.MapEntry(map.Id)?["gameQuests"] as JsonObject)?[word]?.ToString() != "false";

    // the kinds as the game's reader has them, which is what the check counts; while the map has mistakes, as the file has them
    private int Count(string kind) => map.Sound is { } sound ? sound.Places.Count(p => p.Kind.Word == kind) : map.Spots.Count(s => s.Kind == kind);

    private static string Plural(string kind) => kind switch
    {
        "robber-castle" => "robber knights' castles",
        "sabbat-site" => "sites of the witches' sabbat",
        "templar-fortress" => "fortresses of the Templars",
        "last-castle" => "castles of the main story's end",
        _ => MapWords.Kind(kind) + "s",
    };

    // ---- the small map ----

    private void SmallMap(StackPanel body)
    {
        var land = map.Land!;
        var named = CardPhrases.Str(map.Json?["smallMap"]);
        RgbaImage? own = null;
        if (map.Pictures.SmallMap is { } picture)
        {
            try
            {
                own = PngCodec.Read(picture);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                // the check says what is wrong with it; the program then draws the land itself, as below
            }
        }
        if (page.SmallMaps is { } preview)
        {
            var shown = new Image
            {
                Source = Bitmap(preview.Draw(map, own, page.SizeOf)), Width = 240, Height = 240, HorizontalAlignment = HorizontalAlignment.Left,
            };
            RenderOptions.SetBitmapInterpolationMode(shown, BitmapInterpolationMode.HighQuality);
            Avalonia.Automation.AutomationProperties.SetName(shown, "The small map as the player sees it");
            body.Children.Add(shown);
        }
        var ways = new WrapPanel { ItemSpacing = 12 };
        var drawn = RecordsView.Round("drawn by the game", named is null, () => page.Edit(m => MapEdits.SmallMap(m, null)));
        var mine = RecordsView.Round("a picture of my own", named is not null, () => _ = ChoosePicture());
        (drawn.IsEnabled, mine.IsEnabled) = (CanChange, CanChange);
        ways.Children.Add(Tips.Set(drawn, "The game draws the land from its squares, with a dot for each town."));
        ways.Children.Add(Tips.Set(mine, "A PNG picture whose edges are the edges of the land. The game puts the towns' dots on it."));
        body.Children.Add(ways);
        var (width, height) = SmallMapPreview.GoodSize(land);
        if (named is not null)
        {
            var line = new WrapPanel { ItemSpacing = 8 };
            var name = Words(own is null ? $"{named} cannot be shown, so the game draws the land itself." : $"{named}, {N(own.Width)} by {N(own.Height)}", 12.5,
                own is null ? WorkshopTheme.Warn : WorkshopTheme.Muted);
            name.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(name);
            line.Children.Add(Small("Another…", "folder", () => _ = ChoosePicture(), "Takes another PNG picture from your disk."));
            body.Children.Add(line);
        }
        Findings(body, findings.Where(f => f.Topic == MapTopic.SmallMap));
        body.Children.Add(Words($"A good size for a picture of yours is {N(width)} by {N(height)}. "
            + $"Drop a PNG file here, or draw on a sheet with your coast:", 12.5, WorkshopTheme.Muted));
        var sheet = Small("Save a sheet to draw on…", "save", () => _ = SaveSheet(),
            "Saves an empty picture of the good size with the coast of your land in thin lines. Draw on it in any picture program, then choose it here.");
        sheet.IsEnabled = true;
        sheet.HorizontalAlignment = HorizontalAlignment.Left;
        body.Children.Add(sheet);
        if (CanChange)
        {
            OwnMapPicture.TakeDrops(body, file => page.BringSmallMap(file));
        }
    }

    private async Task ChoosePicture()
    {
        if (TopLevel.GetTopLevel(page)?.StorageProvider is { } storage && await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = $"A picture of {map.Name}", AllowMultiple = false, FileTypeFilter = [new FilePickerFileType("PNG pictures") { Patterns = ["*.png"] }],
        }) is [var file, ..] && file.TryGetLocalPath() is { } path)
        {
            page.BringSmallMap(path);
        }
    }

    private async Task SaveSheet()
    {
        if (TopLevel.GetTopLevel(page)?.StorageProvider is { } storage && await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save a sheet to draw on", SuggestedFileName = $"{map.Id}-small-map.png", DefaultExtension = "png",
            FileTypeChoices = [new FilePickerFileType("PNG pictures") { Patterns = ["*.png"] }],
        }) is { } file && file.TryGetLocalPath() is { } path)
        {
            page.SaveSheet(path);
        }
    }
}
