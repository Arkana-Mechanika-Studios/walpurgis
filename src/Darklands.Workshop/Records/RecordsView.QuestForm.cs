using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Content.Records;
using Darklands.Presentation.Views;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// A quest's form on the Quests and state page (docs/MODS.md "Quest details"): its title, who gives it, where it leads, what it
/// promises, its deadline and its journal, each said in plain words with ticks and lists, and under them the quest as the game's
/// quest screen shows it. Every change is one key of the quest in mod.json and one step of the history (<see cref="QuestEdits"/>).
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    /// <summary>
    /// What near, medium and far mean, in days of walking. Measured on the game's map from every city: the quickest walk to each place
    /// of the band, day and night without a stop (QuestPlacesOnTheMapTests keeps these numbers true).
    /// </summary>
    internal const string DistanceHelp = "Near is about 2 to 6 days of walking, medium 7 to 15 days, far 15 to 30 days, without a stop and by the quickest way. "
        + "Give the player more days than that.";

    // the quest whose form is open (null: the first; "": none), the city the example starts in (first
    //   Wittenberg, in the middle of the map, with cities at every distance), and its draw
    private string? _openQuest;
    private int _exampleCity = 32;
    private uint _exampleSeed = 1;

    /// <summary>Opens the form of quest <paramref name="id"/>, the others folded (the tests, and a click on its heading).</summary>
    internal void OpenQuest(string id)
    {
        _openQuest = id;
        ShowModState();
    }

    // one row of the form: its name on the left, what is chosen on the right, a hint under it
    private static Grid FormRow(string label, params Control[] lines)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("130,*"), Margin = new Thickness(0, 6) };
        grid.Children.Add(new TextBlock { Text = label, FontSize = 13.5, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 5, 0, 0), VerticalAlignment = VerticalAlignment.Top });
        var body = new StackPanel { Spacing = 5 };
        body.Children.AddRange(lines);
        Grid.SetColumn(body, 1);
        grid.Children.Add(body);
        return grid;
    }

    // a line of the form: a round button or a tick, then words and boxes, wrapped when the page is narrow
    private static WrapPanel FormLine(params Control[] parts)
    {
        var line = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var part in parts)
        {
            part.Margin = new Thickness(0, 0, 8, 2);
            part.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(part);
        }
        return line;
    }

    private static TextBlock FormWords(string text) => new() { Text = text, FontSize = 13.5 };

    /// <summary>The quest's heading (a click opens or folds it) and, when it is open, its form.</summary>
    private StackPanel QuestForm(RecordsProject project, StoryWays.QuestDetail quest, bool open, TextBlock why, IReadOnlyList<QuestDeclaration> declared)
    {
        var json = QuestEdits.Quest(project.Story, quest.Id) ?? [];
        var words = QuestEdits.Words(quest.Id, json, project.NameOf);
        var form = new StackPanel { Spacing = 4 };
        var heading = WorkshopTheme.Ghost(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                WorkshopIcons.Make(open ? "chevron-down" : "chevron-right", 13),
                new TextBlock { Text = "Quest: " + (StoryWays.Quests(project.Story, project.NameOf).FirstOrDefault(q => q.Id == quest.Id)?.Title ?? quest.Title), FontSize = 16, FontWeight = FontWeight.SemiBold },
                Code(quest.Id),
            },
        });
        Tips.Set(heading, open ? "Folds this quest's form." : "Opens this quest's form.");
        heading.Click += (_, _) => OpenQuest(open ? "" : quest.Id);
        form.Children.Add(heading);
        if (!open)
        {
            return form;
        }
        // the word buttons put their word in the box of words used last: the title or a journal entry
        TextBox? last = null;
        TextBox Remembered(TextBox box)
        {
            box.GotFocus += (_, _) => last = box;
            return box;
        }
        void Edit(string key, JsonNode? value) => Change(project.EditStory(s => QuestEdits.Set(s, quest.Id, key, value)), why);
        void Reward(string part, JsonNode? value) => Change(project.EditStory(s => QuestEdits.SetReward(s, quest.Id, part, value)), why);

        var title = Remembered(QuestBox(quest.Title, "The quest's title, as the player's journal heads it. Press Enter to keep it.", 560, why,
            text => project.EditStory(s => StoryWays.SetQuestTitle(s, quest.Id, text)), quest.Title));
        var example = QuestExample.In(project.Layered, _exampleCity, _exampleSeed, project.Id, project.NameOnMaps);
        title.HorizontalAlignment = HorizontalAlignment.Left;
        form.Children.Add(FormRow("Title", title));
        form.Children.Add(GiverRow(json, Edit));
        form.Children.Add(FormRow("Where given", Words("Remembered by itself: the place the party is in when the quest starts (on the road, the nearest city).", 12.5, WorkshopTheme.Helper)));
        form.Children.Add(Rule());
        form.Children.Add(DestinationRow(project, quest.Id, json, declared, example, why, Edit));
        form.Children.Add(Rule());
        form.Children.Add(RewardRow(project, quest.Id, json, Reward));
        form.Children.Add(DeadlineRow(project, quest.Id, json, Edit, why));
        form.Children.Add(Rule());
        form.Children.Add(JournalRow(project, quest, words, why, Remembered, () => last));
        form.Children.Add(ExampleRow(project, quest.Id, declared, example));
        return form;
    }

    // ---- who gives it ----

    // the kinds of names the game draws (QuestGiver.Lists), in the order of the list
    private static readonly IReadOnlyList<(string Key, string Words)> GiverKinds =
    [
        ("merchant", "a merchant"), ("merchantWoman", "a merchant woman"), ("man", "a man"), ("woman", "a woman"),
        ("manFirstName", "a man, first name only"), ("womanFirstName", "a woman, first name only"),
    ];

    private static Grid GiverRow(JsonObject json, Action<string, JsonNode?> edit)
    {
        var giver = json["giver"] as JsonObject;
        var (typed, drawn) = (CardPhrases.Str(giver?["name"]), CardPhrases.Str(giver?["draw"]));
        var name = new TextBox { Text = typed ?? "", Watermark = "Brother Anselm", Width = 220, Padding = new Thickness(6, 3), MaxLength = QuestGiver.MaxNameLength };
        ToolTip.SetTip(name, "The name of who gives the quest, as the texts and the journal write it. Press Enter to keep it.");
        OnKept(name, () => typed ?? "", text => edit("giver", text.Length == 0 ? null : new JsonObject { ["name"] = text }));
        var kind = FormChoice(GiverKinds, drawn ?? "merchant", key => edit("giver", new JsonObject { ["draw"] = key }),
            "The game draws a name from its own lists when the quest starts, another one each time, and keeps it for this quest.");
        return FormRow("Who gives it",
            FormLine(Round("nobody in particular", giver is null, () => edit("giver", null))),
            FormLine(Round("a name I type", typed is not null, () => name.Focus()), name),
            FormLine(Round("a name from the game's lists", drawn is not null, () => edit("giver", new JsonObject { ["draw"] = GiverKinds[Math.Max(0, kind.SelectedIndex)].Key })), kind));
    }

    // ---- where to ----

    private static readonly IReadOnlyList<(string Key, string Words)> PlaceKinds =
        [("city", "city"), ("village", "village"), ("castle", "castle"), ("monastery", "monastery"), ("miningVillage", "mining village"), (QuestDestination.OwnPlace, "new place of this mod")];

    private static readonly IReadOnlyList<(string Key, string Words)> Distances =
        [("near", "near"), ("medium", "at a medium distance"), ("far", "far"), ("any", "anywhere")];

    private Grid DestinationRow(RecordsProject project, string id, JsonObject json, IReadOnlyList<QuestDeclaration> declared, QuestExample? example,
        TextBlock why, Action<string, JsonNode?> edit)
    {
        var destination = json["destination"] as JsonObject;
        var place = CardPhrases.Str(destination?["place"]);
        var maps = project.Lands();
        var random = (destination?["random"] as JsonArray)?.Select(CardPhrases.Str).OfType<string>().ToList();
        var places = project.QuestPlaces();
        var square = destination?["square"] is JsonArray { Count: 2 } at && CardPhrases.Int(at[0]) is { } column && CardPhrases.Int(at[1]) is { } row ? (column, row) : ((int Column, int Row)?)null;
        var randomSpot = CardPhrases.Str(destination?["random"]) == "spot";
        // the land the one spot is on, or is to be picked on
        var written = StoryWays.LandOfSpot(new JsonObject { ["at"] = destination?.DeepClone() }, maps);
        var land = _questLand is { } asked && asked.Quest == id ? asked.Land : written;
        // one map for the page, under the line whose button opened it
        var map = _questMap is { } open && open.Quest == id ? open.Spot : (bool?)null;
        void Map(bool spot)
        {
            (_questMap, _questPicker) = (map == spot ? null : (id, spot), null);
            ShowModState();
        }
        Button OnTheMap(bool spot, string tip)
        {
            var button = WorkshopTheme.Outline(new TextBlock { Text = map == spot ? "Hide the map" : "Pick on the map…", FontSize = 13 });
            button.Click += (_, _) => Map(spot);
            return Tips.Set(button, map == spot ? "Folds the map away." : tip);
        }
        Button pick = maps.Count > 0
            // a place of any land, with that land's map in the list itself
            ? new PlaceChoice(new PhraseSpot("place", places, maps, place ?? "") { Prompt = "Choose a place…", Needed = false }, QuestLands(project), value =>
                Avalonia.Threading.Dispatcher.UIThread.Post(() => Change(project.WithCode(value, picked =>
                    project.EditStory(s => QuestEdits.Set(s, id, "destination", new JsonObject { ["place"] = picked }))), why)))
            : new SearchPick(places, place ?? "", "Choose a place…", value =>
            {
                // a map open on the form goes to the place named
                _questPicker = null;
                edit("destination", new JsonObject { ["place"] = value });
            });
        Panel onePlace = FormLine([Round("this place", place is not null, () => pick.Flyout?.ShowAt(pick)), pick,
            .. maps.Count > 0 ? Array.Empty<Control>() : [OnTheMap(spot: false, "Opens the travel map: click the place.")]]);
        var ground = square is null && maps.Count == 0 ? null : GroundOfQuest(project, written);
        Panel oneSpot = FormLine([Round("this spot on the map", square is not null, () => Map(spot: true)),
            .. maps.Count == 0 ? Array.Empty<Control>() : [FormWords("of"), FormChoice([(PlaceLand.Home, "the game's lands"), .. maps.Select(m => (m.Id, m.Name))], land, chosen =>
            {
                // the spot on the other land is picked next: until then the quest leads where it did
                (_questLand, _questMap, _questPicker) = ((id, chosen), (id, true), null);
                ShowModState();
            }, "The land the spot is on: the game's own, or a map of this mod.")],
            FormWords(square is not var (c, r) ? "(none picked)" : land != written ? "(none picked there yet)" : ground?.Words(c, r) ?? $"column {c}, row {r}"),
            OnTheMap(spot: true, "Opens the travel map: click an empty spot, in a wood or on a hill, where the party has to go.")]);
        void SetRandom(IEnumerable<string> kinds, string distance) =>
            edit("destination", new JsonObject { ["random"] = new JsonArray([.. kinds.Select(k => JsonValue.Create(k))]), ["distance"] = distance });
        var distance = CardPhrases.Str(destination?["distance"]) ?? (random is null && !randomSpot ? "near" : "any");
        var parts = new List<Control> { Round("a random", random is not null, () => SetRandom(["city"], "near")) };
        // (the mod's own places are offered once it has one)
        foreach (var (key, words) in PlaceKinds.Where(k => k.Key != QuestDestination.OwnPlace || project.AddedPlaces.Count > 0 || random?.Contains(k.Key) == true))
        {
            parts.Add(Tick(words, random?.Contains(key) ?? key == "city", on =>
            {
                var kinds = PlaceKinds.Select(k => k.Key).Where(k => k == key ? on : random?.Contains(k) ?? k == "city").ToList();
                if (kinds.Count == 0)
                {
                    Change("Keep one kind of place ticked at least, or choose “nowhere special”.", why);
                    return;
                }
                SetRandom(kinds, distance);
            }, $"The game may choose a {words}."));
        }
        parts.Add(FormWords("that is"));
        parts.Add(FormChoice(Distances, randomSpot ? "near" : distance, key => SetRandom(random ?? ["city"], key), DistanceHelp));
        void SetRandomSpot(string far) => edit("destination", new JsonObject { ["random"] = "spot", ["distance"] = far });
        if (map is { } ofSpot)
        {
            // the map under the line it belongs to
            var line = ofSpot ? oneSpot : onePlace;
            Panel under = new StackPanel { Spacing = 4, Children = { line, QuestMap(project, ofSpot, places, place, land == written ? square : null, land, edit) } };
            if (ofSpot && destination is not null && (square is null || land != written))
            {
                under.Children.Insert(1, Words("The quest still leads where the filled button says. It leads to a spot here as soon as you click one.", 12.5, WorkshopTheme.Warn));
            }
            (onePlace, oneSpot) = ofSpot ? (onePlace, under) : (under, oneSpot);
        }
        var lines = new List<Control>
        {
            FormLine(Round("nowhere special", destination is null, () => edit("destination", null))),
            onePlace,
            FormLine([.. parts]),
            oneSpot,
            FormLine(Round("a random empty spot on the map", randomSpot, () => SetRandomSpot("near")), FormWords("that is"),
                FormChoice(Distances, randomSpot ? distance : "near", SetRandomSpot, DistanceHelp)),
            Words("Chosen when the quest starts, then it stays the same. " + (maps.Count == 0 ? "" : "A random place or spot is always in the land where the quest starts. ")
                + DistanceHelp, 12.5, WorkshopTheme.Helper),
        };
        if (random is not null && example is not null && declared.FirstOrDefault(q => q.Id == id)?.Destination is { } read)
        {
            var count = example.Places(read);
            var city = example.PlaceName(example.City);
            lines.Add(count == 0
                ? Words($"There is no such place to choose from when the quest starts in {city}: it would lead nowhere. Tick another kind, or another distance.", 12.5, WorkshopTheme.Warn)
                : Words($"{Num(count)} {(count == 1 ? "place" : "places")} to choose from when the quest starts in {city}. A destroyed or closed place, or one the party cannot walk to, is never chosen.",
                    12.5, WorkshopTheme.Helper));
        }
        if (randomSpot && example is not null)
        {
            var (count, near) = example.Spots(distance);
            var city = example.PlaceName(example.City);
            lines.Add(count == 0 ? Words($"There is no empty land to walk to when the quest starts in {city}: it would lead nowhere.", 12.5, WorkshopTheme.Warn)
                : near ? Words("Drawn anew in each game: empty land the party can walk to, never water, a city or a place, nor right beside one.", 12.5, WorkshopTheme.Helper)
                : Words($"No empty land lies at that distance when the quest starts in {city}: the spot is then taken as close to it as there is.", 12.5, WorkshopTheme.Warn));
        }
        if ((randomSpot || square is not null) && !EventAt(project, id, written, square))
        {
            lines.Add(Words("Nothing waits there yet: the party would arrive and see nothing. Open the card for that spot (Story › Cards), then Card settings › Where the player finds it › "
                + "+ At a spot on the map, and choose “the spot of” this quest in its sentence.", 12.5, WorkshopTheme.Warn));
        }
        return FormRow("Where to", [.. lines]);
    }

    // the land chosen for the spot of a quest while none is picked there yet
    private (string Quest, string Land)? _questLand;

    // the lands the places of the quests' forms are picked on, with the one looked at last
    private (RecordsProject Project, PlaceMaps Maps)? _questLands;

    private PlaceMaps QuestLands(RecordsProject project)
    {
        if (_questLands is not { } kept || kept.Project != project)
        {
            _questLands = kept = (project, new PlaceMaps(land => GroundOfQuest(project, land), project.NumberOf));
        }
        return kept.Maps;
    }

    // a land as the quests' forms show it: at home with the mod's changed and new places
    private static MapGround? GroundOfQuest(RecordsProject project, string land) => land == PlaceLand.Home
        ? MapGround.Of(project.Layered, name => OwnMapPicture.FileOf(project.Folder, project.Id, name))
        : project.GroundOf(land);

    // the map open on a quest's form (its quest; for a spot, or for a place), and where it looked last
    private (string Quest, bool Spot)? _questMap;
    private WorldMapPicker? _questPicker;

    /// <summary>The map of the quest's form as it shows now, or null (the tests).</summary>
    internal WorldMapPicker? QuestPicker => _questMap is null ? null : _questPicker;

    /// <summary>Opens the map of quest <paramref name="id"/>'s form, for a spot or for a place (its buttons, and the tests).</summary>
    internal void ShowQuestMap(string id, bool spot)
    {
        (_openQuest, _questMap, _questPicker) = (id, (id, spot), null);
        ShowModState();
    }

    // the whole travel map: a click on an empty spot of a land, or on a place of the game's
    private Control QuestMap(RecordsProject project, bool spot, IReadOnlyList<HelpOption> places, string? place, (int Column, int Row)? square, string land, Action<string, JsonNode?> edit)
    {
        if (GroundOfQuest(project, spot ? land : PlaceLand.Home) is not { } ground)
        {
            return Words($"The map “{land}” cannot be shown: the mod has no such map, or its land cannot be read.", 12.5, WorkshopTheme.Warn);
        }
        var all = ground.Places;
        // the places a quest can lead to, by number, with the value mod.json writes
        var values = places.Select(p => (Index: int.TryParse(p.Value[(p.Value.IndexOf(':', StringComparison.Ordinal) + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n
            : Core.World.NewPlaces.Find(all, p.Value) ?? -1, p.Value)).Where(p => p.Index >= 0).ToDictionary(p => p.Index, p => p.Value);
        const string noPlace = "no city, village, castle, monastery or mine is there: click on one";
        // after the click is done with: the form, and the map with it, is drawn anew
        void Keep(JsonObject destination) => Avalonia.Threading.Dispatcher.UIThread.Post(() => edit("destination", destination));
        int? standing = !spot && place is not null && values.FirstOrDefault(v => v.Value == place) is { Value: not null } now ? now.Key : null;
        var picked = standing is { } at ? (all[at].X, all[at].Y) : spot ? square : null;
        // (a map opens on its first town)
        var from = land == PlaceLand.Home || !spot ? all[_exampleCity] : ground.Shown.FirstOrDefault() ?? all[0];
        return _questPicker = new WorldMapPicker(ground, new MapPick
        {
            Picked = picked,
            Standing = standing is { } there ? all[there].Name : null,
            Check = spot ? (column, row) => ground.Squares.ForSpot(column, row) : (column, row) => ground.PlaceCheck(column, row, values.Keys, noPlace),
            Shaded = spot,
            OnPicked = (column, row) =>
            {
                if (spot)
                {
                    _questLand = null;
                    Keep(StoryWays.SpotAt(land, column, row) as JsonObject ?? new JsonObject { ["square"] = new JsonArray(column, row) });
                }
                else if (ground.PlaceAt(column, row, values.Keys) is { } near)
                {
                    Keep(new JsonObject { ["place"] = values[near.Index] });
                }
            },
            Looking = _questPicker?.View.Looking ?? (picked is var (x, y) ? (x, y, WorldMapView.Near) : (from.X, from.Y, WorldMapView.Near)),
            NonePicked = spot ? "No spot is picked here yet." : "No place is picked yet.",
            Hint = spot ? "Click the empty spot the quest leads to. Drag the map to move it, turn the wheel to zoom. Dark squares cannot be picked: water, a place or right beside one, or land the party cannot walk to."
                : "Click the city, village, castle, monastery or mine the quest leads to. Drag the map to move it, turn the wheel to zoom.",
            Height = 340,
        })
        {
            Land = land,
        };
    }

    // a card of the mod waits where the quest leads: at its destination, or at a square of its own with that spot in its circle
    private static bool EventAt(RecordsProject project, string quest, string land, (int Column, int Row)? square) =>
        (project.Story["mapEvents"] as JsonArray ?? []).OfType<JsonObject>().Any(e => CardPhrases.Str((e["at"] as JsonObject)?["quest"]) == quest
            || square is var (column, row) && StoryWays.LandOfSpot(e, project.Lands()) == land
            && (e["at"] as JsonArray ?? (e["at"] as JsonObject)?["square"]) is JsonArray { Count: 2 } at && CardPhrases.Int(at[0]) is { } c && CardPhrases.Int(at[1]) is { } r
            && MapSquares.Within(column, row, c, r, CardPhrases.Int(e["within"]) ?? 1));

    // ---- the reward and the deadline ----

    private static readonly IReadOnlyList<(string Key, string Words)> FamePrizes =
        [("1", "small (3)"), ("2", "middling (10)"), ("3", "good (25)"), ("4", "large (64)"), ("5", "great (200)")];

    private static Grid RewardRow(RecordsProject project, string id, JsonObject json, Action<string, JsonNode?> set)
    {
        var reward = json["reward"] as JsonObject;
        // an amount "from [5] to [10]": both boxes write the pair, the other end as the quest has it by then
        Control[] Amount(string part, (int From, int To) unset, int most)
        {
            var (from, to) = QuestEdits.Range(reward?[part]) ?? unset;
            (int From, int To) Now() => QuestEdits.Range(QuestEdits.Quest(project.Story, id)?["reward"]?[part]) ?? unset;
            return
            [
                FormNumber(from, (1, most), n => set(part, QuestEdits.RangeJson(n, Math.Max(n, Now().To)))),
                FormWords("to"),
                FormNumber(to, (1, most), n => set(part, QuestEdits.RangeJson(Math.Min(Now().From, n), n))),
            ];
        }
        var item = CardPhrases.Str(reward?["item"]);
        var pick = new SearchPick(project.PhraseNames().Items, item ?? "", "Choose an item…", value => set("item", JsonValue.Create(value)));
        var count = FormNumber(CardPhrases.Int(reward?["count"]) ?? 1, (1, ModFolder.MaxItemCount), n => set("count", n == 1 ? null : JsonValue.Create(n)));
        count.IsEnabled = item is not null;
        var fame = FormChoice(FamePrizes, CardPhrases.Str(reward?["fame"]) ?? "1", key => set("fame", JsonValue.Create(int.Parse(key, CultureInfo.InvariantCulture))),
            "How much fame the reward gives: the game's own five prizes.");
        var hidden = Tick("do not show the reward on the quest screen before it is paid", CardPhrases.Str(reward?["hidden"]) == "true",
            on => set("hidden", on ? JsonValue.Create(true) : null), "The quest screen shows the promised reward; tick this to keep it a surprise. Your cards' texts may still name it.");
        hidden.IsEnabled = reward is not null;
        return FormRow("Reward",
            FormLine([Tick("money, from", reward?.ContainsKey("florins") == true, on => set("florins", on ? QuestEdits.RangeJson(5, 10) : null), "Money, drawn between the two amounts when the quest starts."),
                .. Amount("florins", (5, 10), QuestReward.MaxFlorins), FormWords("florins")]),
            FormLine(Tick("an item", item is not null, on =>
            {
                // none is chosen for the modder: a tick opens the list
                if (on)
                {
                    pick.Flyout?.ShowAt(pick);
                }
                else
                {
                    set("item", null);
                }
            }, "One of the game's items, or of the mod's own."), pick, FormWords("×"), count),
            FormLine(Tick("fame", reward?.ContainsKey("fame") == true, on => set("fame", on ? JsonValue.Create(1) : null), "Fame for the party."), fame),
            FormLine([Tick("better standing, by", reward?.ContainsKey("reputation") == true, on => set("reputation", on ? QuestEdits.RangeJson(1, 3) : null),
                    "The party's standing rises in the place where the quest was given."),
                .. Amount("reputation", (1, 3), QuestReward.MaxReputation), FormWords("where the quest was given")]),
            FormLine(hidden),
            Words("Nothing is paid by itself: one of your cards pays it, with the effect “Pay the reward of a quest”. It is paid only once.", 12.5, WorkshopTheme.Helper));
    }

    private Grid DeadlineRow(RecordsProject project, string id, JsonObject json, Action<string, JsonNode?> edit, TextBlock why)
    {
        // the card that starts by itself when the time is up (an event of the mod: docs/MODS.md "Events on a date")
        var cards = project.ModCardList.Where(c => c.Number >= CardWords.FirstNewCard).ToList();
        var then = FormChoice([("", "nothing comes by itself"), .. cards.Select(c => (CardPhrases.N(c.Number), $"the card “{c.Display(40)}” starts"))],
            CardPhrases.Str(JsonValue.Create(StoryWays.DeadlineCard(project.Story, id))) ?? "",
            key => Change(project.EditStory(s => StoryWays.SetDeadlineCard(s, id, key.Length == 0 ? null : int.Parse(key, CultureInfo.InvariantCulture), project.UsedBefore(UsedIds.Events))), why),
            "The card that starts by itself when the deadline passes with the quest still under way, wherever the party is; its settings, Where the player finds it, say where it may start.");
        var time = json["expires"] as JsonObject;
        var days = CardPhrases.Int(time?["days"]);
        var hours = CardPhrases.Int(time?["hours"]);
        var unit = hours is null ? "days" : "hours";
        var number = FormNumber(days ?? hours ?? 30, hours is null ? (1, 365) : (1, QuestDeclaration.MaxDeadlineHours), n => edit("expires", new JsonObject { [unit] = n }));
        return FormRow("Deadline",
            FormLine(Tick("", time is not null, on => edit("expires", on ? new JsonObject { ["days"] = 30 } : null), "A time to do the quest in: once it is past, the quest is lost."), number, FormWords(unit)),
            FormLine(FormWords("When it passes,"), then),
            Words("Counted from the start of the quest. “Start a quest” uses it, unless that effect gives a deadline of its own.", 12.5, WorkshopTheme.Helper));
    }

    // ---- the journal and the example ----

    private Grid JournalRow(RecordsProject project, StoryWays.QuestDetail quest, IReadOnlyList<QuestWord> words, TextBlock why, Func<TextBox, TextBox> remembered, Func<TextBox?> last)
    {
        var lines = new List<Control>();
        TextBox? first = null;
        foreach (var entry in quest.Entries)
        {
            var box = remembered(QuestBox(entry.Text, "What the player's journal says at this step. Press Enter to keep it.", 560, why,
                value => project.EditStory(s => StoryWays.SetJournalText(s, quest.Id, entry.Name, value)), entry.Text));
            first ??= box;
            var name = Words(entry.Name, 12.5, WorkshopTheme.Muted);
            name.Width = 60;
            lines.Add(FormLine(name, box));
        }
        var put = new List<Control> { Words("Put in:", 12.5, WorkshopTheme.Muted) };
        Button Chip(QuestWord word)
        {
            var chip = WorkshopTheme.Outline(new TextBlock { Text = word.Button, FontSize = 12.5 });
            chip.Padding = new Thickness(8, 2);
            // the box of words keeps the keyboard, so what was typed there is not kept (and the page drawn again) before the word is in
            chip.Focusable = false;
            chip.Click += (_, _) =>
            {
                if ((last() ?? first) is { } box)
                {
                    // (what is typed in another box is kept first, which may draw the page again)
                    OpenBoxes.HandIn(this, but: box);
                    PutWord(OpenBoxes.Now(box), word.Word);
                }
            };
            return Tips.Set(chip, $"Puts {word.Word} where the cursor is, in the title or the journal entry you clicked last: the game writes {word.Says} in its place. The same buttons are beside a card's text.");
        }
        put.AddRange(words.Select(Chip));
        lines.Add(FormLine([.. put]));
        var all = StoryWays.Quests(project.Story, project.NameOf);
        // the words this quest does not have for want of a detail: named when its texts use one, else only as what could still be
        var texts = string.Join(' ', quest.Entries.Select(e => e.Text).Prepend(quest.Title));
        foreach (var word in CardWords.UsedVariables(texts))
        {
            if (CardWords.Missing(word, all) is var (lacking, lacks))
            {
                lines.Add(Words($"{word}: the quest “{lacking.Title}” {lacks}; until then the player sees the word as written.", 12.5, WorkshopTheme.Warn));
            }
        }
        if (all.FirstOrDefault(q => q.Id == quest.Id) is { } self && CardEditorView.MissingWords(self, "") is { } missing)
        {
            lines.Add(Words(missing, 12.5, WorkshopTheme.Helper));
        }
        // the other quests' words count here too
        foreach (var other in all.Where(q => q.Id != quest.Id))
        {
            lines.Add(FormLine([Words($"From “{other.Title}”:", 12.5, WorkshopTheme.Muted), .. other.Words.Select(Chip)]));
        }
        var add = WorkshopTheme.Ghost(new TextBlock { Text = "+ Add a journal entry" });
        add.HorizontalAlignment = HorizontalAlignment.Left;
        Tips.Set(add, "Adds a step to the journal, named step2, step3 …; a card's “Move a quest's journal on” chooses it by that name.");
        add.Click += (_, _) => Change(project.EditStory(s => StoryWays.AddJournalEntry(s, quest.Id)), why);
        lines.Add(add);
        return FormRow("Journal", [.. lines]);
    }

    /// <summary>Puts a $-word in a box of words where its cursor is (over what is selected), and leaves the keyboard there: Enter keeps it.</summary>
    internal static void PutWord(TextBox box, string word)
    {
        var text = box.Text ?? "";
        // a box never clicked has its cursor at its start: the word goes at the end there
        var (from, to) = box.IsFocused ? (Math.Min(box.SelectionStart, box.SelectionEnd), Math.Max(box.SelectionStart, box.SelectionEnd)) : (text.Length, text.Length);
        from = Math.Clamp(from, 0, text.Length);
        to = Math.Clamp(to, from, text.Length);
        box.Text = text[..from] + word + text[to..];
        box.Focus();
        box.CaretIndex = from + word.Length;
        box.SelectionStart = box.SelectionEnd = box.CaretIndex;
    }

    // the quest as the quest screen shows it, started in the city chosen; "Another example" draws other names and places
    private Grid ExampleRow(RecordsProject project, string id, IReadOnlyList<QuestDeclaration> declared, QuestExample? example)
    {
        var city = CityChoice(RecordCatalogue.Kind("city")!.Rows(_data), _exampleCity);
        city.SelectionChanged += (_, _) =>
        {
            if (city.City != _exampleCity)
            {
                _exampleCity = city.City;
                ShowModState();
            }
        };
        var again = WorkshopTheme.Outline(new TextBlock { Text = "Another example" });
        Tips.Set(again, "Draws the quest once more, as another game would: other names, another place, another amount.");
        again.Click += (_, _) =>
        {
            _exampleSeed++;
            ShowModState();
        };
        var controls = FormLine(FormWords("as if started in"), city, again);
        if (example is null || declared.FirstOrDefault(q => q.Id == id) is not { } quest || example.Page(quest, declared, CardPhrases.Str(project.Manifest()?["name"]) ?? project.Id) is not { } page)
        {
            return FormRow("In the game", Words("The example shows once the quest has a title and a journal entry the game can read.", 12.5, WorkshopTheme.Helper));
        }
        return FormRow("In the game", Words("An example, as the quest screen (Alt-J) shows it.", 12.5, WorkshopTheme.Helper), Parchment(page), controls);
    }

    // the quest screen's page in its colours: the red title, who gave it, where to, the reward, the journal
    private static Border Parchment(QuestRow row)
    {
        var (ink, red, brown) = (Color.Parse("#2b1a10"), Color.Parse("#a01818"), Color.Parse("#8a5a14"));
        TextBlock Line(string text, double size, Color colour, FontWeight weight = FontWeight.Normal) =>
            new() { Text = text, FontSize = size, Foreground = B(colour), FontWeight = weight, TextWrapping = TextWrapping.Wrap, FontFamily = new FontFamily("Georgia, serif") };
        var page = new StackPanel { Spacing = 8 };
        page.Children.Add(Line(row.Title, 19, red, FontWeight.Bold));
        foreach (var part in row.Page)
        {
            if (part.Heading is { } heading)
            {
                page.Children.Add(Line(heading + (part.Date is { } date ? $" ({date})" : ""), 14.5, brown));
            }
            if (part.Text.Length > 0)
            {
                page.Children.Add(Line(part.Text, 14.5, ink));
            }
        }
        return new Border
        {
            Background = B(Color.Parse("#f4e3d0")),
            BorderBrush = B(Color.Parse("#9a5a2c")),
            BorderThickness = new Thickness(6),
            Padding = new Thickness(18, 14),
            MaxWidth = 640,
            HorizontalAlignment = HorizontalAlignment.Left,
            MinWidth = 420,
            Child = page,
        };
    }

    // ---- the form's small parts ----

    // a round button: chosen as the quest stands; a click makes the choice
    internal static RadioButton Round(string words, bool chosen, Action choose)
    {
        // no group: the page is drawn again after a choice, and a choice that still waits for a name or a place must not look made
        var button = new RadioButton { Content = FormWords(words), IsChecked = chosen, MinHeight = 26, GroupName = Guid.NewGuid().ToString() };
        button.Click += (_, _) =>
        {
            button.IsChecked = chosen;
            if (!chosen)
            {
                choose();
            }
        };
        return button;
    }

    // a tick; a click says how it stands now
    private static CheckBox Tick(string words, bool on, Action<bool> set, string tip)
    {
        var box = new CheckBox { Content = words.Length == 0 ? null : FormWords(words), IsChecked = on, MinHeight = 26, MinWidth = 0 };
        box.Click += (_, _) =>
        {
            // drawn again as it is kept (a tick that opens a list is made by the choice in it)
            box.IsChecked = on;
            set(!on);
        };
        Tips.Set(box, tip);
        return box;
    }

    private static ComboBox FormChoice(IReadOnlyList<(string Key, string Words)> options, string chosen, Action<string> set, string tip)
    {
        var at = options.ToList().FindIndex(o => o.Key == chosen);
        var list = new ComboBox { ItemsSource = options.Select(o => o.Words).ToList(), SelectedIndex = at, FontSize = 13, Padding = new Thickness(8, 2), MinWidth = 90 };
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedIndex >= 0 && list.SelectedIndex != at)
            {
                set(options[list.SelectedIndex].Key);
            }
        };
        ToolTip.SetTip(list, tip);
        return list;
    }

    // a whole number, kept on Enter or on leaving the box; one the game would not take goes back to the number kept
    private static TextBox FormNumber(int value, (int Least, int Most) limit, Action<int> set)
    {
        var box = new TextBox { Text = Num(value), Width = 62, Padding = new Thickness(6, 3), FontSize = 13.5, HorizontalContentAlignment = HorizontalAlignment.Center };
        ToolTip.SetTip(box, $"A whole number, {Num(limit.Least)} to {Num(limit.Most)}. Press Enter to keep it.");
        OnKept(box, () => Num(value), text =>
        {
            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= limit.Least && n <= limit.Most)
            {
                set(n);
            }
            else
            {
                box.Text = Num(value);
                box.CaretIndex = box.Text.Length;
            }
        });
        return box;
    }

    // calls back with a box's text once it is changed and kept: on Enter, or on leaving the box
    internal static void OnKept(TextBox box, Func<string> kept, Action<string> keep)
    {
        box.VerticalContentAlignment = VerticalAlignment.Center;
        EnterCue.Attach(box, kept);
        var last = kept();
        void Apply()
        {
            // once for each text: Enter draws the page again, which takes the keyboard from this box and would keep the same text twice
            if ((box.Text ?? "").Trim() is var text && text != last)
            {
                last = text;
                keep(text);
            }
        }
        OpenBoxes.Keeps(box, Apply);
    }

    private static string Num(int n) => n.ToString(CultureInfo.InvariantCulture);
}
