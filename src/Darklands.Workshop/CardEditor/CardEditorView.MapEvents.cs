using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Content;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The card's spots on the travel map ("+ At a spot on the map", MAP-EVENTS-1): each is a sentence (how near, when, how likely, how
/// often), the whole map with the spot and its circle to click on, a tick for the mark the player sees, and its own Try, which stands
/// the party a few steps beside the spot. Written into mod.json's "mapEvents" (docs/MODS.md "Map events").
/// </summary>
// Not in the original: the Workshop's card editor.
internal sealed partial class CardEditorView
{
    // the map shown or folded by hand, by the event's id; a card's only spot shows its map at once
    private readonly Dictionary<string, bool> _spotMapShown = new(StringComparer.Ordinal);

    // the maps drawn last, by the event's id: the form is drawn anew at every change, and its new map looks where the old one did
    private readonly Dictionary<string, WorldMapPicker> _spotPickers = new(StringComparer.Ordinal);

    // the game's map with the mod's own places on it, kept until they change
    private (string Places, GameData Game)? _spotGame;

    /// <summary>The map of the spot with this id, as the form shows it now, or null (the tests).</summary>
    internal WorldMapPicker? SpotPicker(string id) => _spotPickers.GetValueOrDefault(id);

    /// <summary>The game's data whose places are the mod's: what the spots stand among.</summary>
    internal GameData SpotGame()
    {
        var changes = ModPlaces.Of(_project.Patches).ToList();
        if (changes.Count == 0)
        {
            return _project.Game;
        }
        var places = string.Join(";", changes);
        if (_spotGame is not { } kept || kept.Places != places)
        {
            _spotGame = kept = (places, _project.Layered);
        }
        return kept.Game;
    }

    // "+ At a spot on the map": the card gets a spot at once, on free land near the Try's city, to move on the map
    private Button AddMapEventButton(int card) => Small("+ At a spot on the map", "Makes this card come up when the party walks to a spot of the travel map: you pick the spot on the map.", () => AddMapEvent(card));

    /// <summary>Adds a spot on the map for card <paramref name="card"/>, on free land near the Try's city (its button, and the tests).</summary>
    internal string? AddMapEvent(int card)
    {
        var (column, row) = FreeSpot();
        return EditStory(s => StoryWays.AddMapEvent(s, card, column, row, _project.UsedBefore(UsedIds.MapEvents)));
    }

    // free land a few squares from the Try's city, which the party can walk to
    private (int Column, int Row) FreeSpot()
    {
        var squares = SpotWords.Squares(SpotGame());
        var (column, row) = squares.OutsideCity(_tryCity);
        return squares.Circle(column, row, 6)
            .Where(s => !MapSquares.Within(column, row, s.Column, s.Row, 3) && squares.IsFit(s.Column, s.Row, squares.MainLand))
            .OrderBy(s => Math.Abs(s.Column - column) * 4 + Math.Abs(s.Row - row)).Append(squares.MainLand).First();
    }

    /// <summary>Shows or folds the map of the spot with this id (its button, and the tests).</summary>
    internal void ShowSpotMap(string id, bool shown)
    {
        _spotMapShown[id] = shown;
        Refresh();
    }

    // "Comes up when the party is within [1] squares of the spot, [at any time ▾], with a chance of [100] in 100, [once in a game ▾]"  ▶ ✕,
    //   the spot in words, its map, the mark's tick, "Only if…"
    private Control MapEventPhrase(ModCard card, int index, JsonObject spot)
    {
        var id = CardPhrases.Str(spot["id"]) ?? "";
        var within = CardPhrases.Int(spot["within"]) ?? 1;
        var when = CardPhrases.Str(spot["when"]) ?? "any";
        var chance = CardPhrases.Int(spot["chance"]) ?? 100;
        var days = CardPhrases.Int((spot["repeat"] as JsonObject)?["days"]);
        var at = SpotOf(spot);
        // where a quest leads, instead of a square: offered once a quest of the mod leads to a spot
        var quest = QuestOf(spot);
        var leading = _names.Quests.Where(q => q.LeadsToSpot || q.Id == quest).ToList();
        List<HelpPiece> pieces =
        [
            new HelpWords("Comes up when the party is within"),
            new HelpNumber("within", within, (0, MapEventEntry.MaxWithin)),
            new HelpWords("squares of"),
            leading.Count == 0 && quest is null ? new HelpWords("the spot")
                : new HelpChoice("at", [new("", "the spot I pick on the map"), .. leading.Select(q => new HelpOption(q.Id, $"the spot of “{q.Title}”"))], quest ?? ""),
            new HelpChoice("when", [new("any", "at any time"), new("day", "by day"), new("night", "by night")], when),
            new HelpWords("with a chance of"),
            new HelpNumber("chance", chance, (1, 100)),
            new HelpWords("in 100"),
            new HelpChoice("repeat", [new("once", "once in a game"), new("days", "again after")], days is null ? "once" : "days"),
        ];
        if (days is { } n)
        {
            pieces.Add(new HelpNumber("days", n, (1, MapEventEntry.MaxAgainDays)));
            pieces.Add(new HelpWords("days"));
        }
        string? Set(string field, JsonNode? value)
        {
            // a smaller circle must still hold a square the party can come to
            if (field == "within" && at is { } square && CardPhrases.Int(value) is >= 0 and <= MapEventEntry.MaxWithin and var nearer
                && SpotWords.Squares(SpotGame()).ForEvent(square.Column, square.Row, nearer).Problem is { } problem)
            {
                return $"The card could never come up: the spot is {problem}.";
            }
            if (field == "at")
            {
                return SetSpotAt(index, CardPhrases.Str(value) ?? "");
            }
            return EditStory(s => StoryWays.SetMapEvent(s, index, field, value));
        }
        var phrase = Phrase(pieces, Set,
            PhraseTools(("▶", "Try: saves, checks and starts the game on the travel map with the party a few steps beside the spot, at its hour, with the values, quests and items picked in Try from this page. Walk to the spot to meet the card.",
                    at is null && quest is null ? null : () => TryMapEvent(index)),
                ("✕", "Takes the spot out. Ctrl+Z puts it back.", () => EditStory(s => StoryWays.RemoveMapEvent(s, index)))));
        var whole = new StackPanel { Spacing = 4, Children = { phrase } };
        if (chance < 100)
        {
            whole.Children.Add(SpotNote("The dice are thrown once each time the party comes near. When the card does not come up, walk away from the spot and back: the dice are thrown again."));
        }
        if (quest is not null)
        {
            _spotPickers.Remove(id);
            whole.Children.Add(SpotNote("The spot: " + SpotInWords(spot) + ". The card waits there only while the quest is under way; a quest started anew has its spot, and this card, anew."));
        }
        else
        {
            AddSpotMap(whole, card, index, id, spot, at, within);
        }
        var ownMark = CardPhrases.Str(spot["mark"]) is { } named && ModFileNames.IsModName(named) ? named : null;
        var isMarked = ownMark is not null || CardPhrases.Bool(spot["mark"]);
        var mark = new CheckBox { Content = "Show a mark on the player's travel map", IsChecked = isMarked, FontSize = 13, Margin = new Thickness(18, 0, 0, 0) };
        Tips.Set(mark, "A small red pennant, or a picture of your own, stands at the spot while the card can come up there, so the player can find it. Without it the player finds the spot by what your texts say of it.");
        mark.IsCheckedChanged += (_, _) =>
        {
            var marked = mark.IsChecked == true;
            Dispatch(() => EditStory(s => StoryWays.SetMapEvent(s, index, "mark", JsonValue.Create(marked))));
        };
        whole.Children.Add(mark);
        if (isMarked)
        {
            whole.Children.Add(MarkChoice(index, id, ownMark, at));
        }
        whole.Children.Add(StoryCondition("mapEvents", index, spot["if"]));
        return whole;
    }

    // the spots (by their id) whose mark is to be a picture of the modder's own, none being chosen yet
    private readonly HashSet<string> _ownMarkAsked = [];

    // the travel map as the game draws it, for the picture of a mark; read once
    private (PlacePreview? Preview, bool Read) _markPreview;

    // the mark: the game's pennant or a picture of the modder's own, and how it looks on the map at the spot
    private StackPanel MarkChoice(int index, string id, string? picture, (int Column, int Row)? at)
    {
        var own = picture is not null || _ownMarkAsked.Contains(id);
        var choice = new StackPanel { Spacing = 4, Margin = new Thickness(36, 0, 0, 0) };
        choice.Children.Add(RecordsView.Round("a small red pennant", !own, () =>
        {
            _ownMarkAsked.Remove(id);
            if (picture is null)
            {
                Dispatch(Refresh);
            }
            else
            {
                Dispatch(() => EditStory(s => StoryWays.SetMapEvent(s, index, "mark", JsonValue.Create(true))));
            }
        }));
        choice.Children.Add(RecordsView.Round("a picture of my own", own, () =>
        {
            _ownMarkAsked.Add(id);
            Dispatch(Refresh);
        }));
        if (own)
        {
            choice.Children.Add(OwnMapPicture.Choice(_project.Folder, _project.Id, picture, name => Dispatch(() => EditStory(s => StoryWays.SetMapEvent(s, index, "mark", JsonValue.Create(name)))),
                file => Dispatch(() => UseOwnMark(index, file))));
        }
        if (!_markPreview.Read)
        {
            _markPreview = (PlacePreview.From(_project.Game.Files), true);
        }
        if (at is var (column, row) && _markPreview.Preview is { } preview)
        {
            var map = _project.MapFor(null);
            var image = new Image
            {
                Source = preview.Picture(SpotWords.Squares(map).Map.Data, map.World.CreateLocations(), column, row, fileOf: name => OwnMapPicture.FileOf(_project.Folder, _project.Id, name), mark: picture ?? ""),
                Width = PlacePreview.Width * 3, Height = PlacePreview.Height * 3, Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Left, Tag = "mark-preview",
            };
            RenderOptions.SetBitmapInterpolationMode(image, Avalonia.Media.Imaging.BitmapInterpolationMode.None);
            choice.Children.Add(Words("On the travel map the player sees it like this (in the middle; the party stands beside it):", 12.5, WorkshopTheme.Helper));
            choice.Children.Add(image);
        }
        return choice;
    }

    /// <summary>
    /// Copies a PNG into the mod and makes it the mark of map event <paramref name="index"/> (the file chooser, a dropped file, and the
    /// tests). Returns why it was refused, or null.
    /// </summary>
    internal string? UseOwnMark(int index, string file)
    {
        var (name, why) = OwnMapPicture.Bring(_project.Folder, _project.Id, file);
        if (name is null)
        {
            _refused = why;
            Refresh();
            return why;
        }
        return EditStory(s => StoryWays.SetMapEvent(s, index, "mark", JsonValue.Create(name)));
    }

    /// <summary>
    /// Puts map event <paramref name="index"/> where quest <paramref name="quest"/> leads, or, for "", at a square of its own again: free land near the
    /// Try's city, to move on the map (the choice in the sentence, and the tests).
    /// </summary>
    internal string? SetSpotAt(int index, string quest)
    {
        if (quest.Length > 0)
        {
            return EditStory(s => StoryWays.SetMapEvent(s, index, "at", new JsonObject { ["quest"] = quest }));
        }
        var (column, row) = FreeSpot();
        return EditStory(s => StoryWays.SetMapEvent(s, index, "at", new JsonArray(column, row)));
    }

    // the spot in words and its map, folded or open
    private void AddSpotMap(StackPanel whole, ModCard card, int index, string id, JsonObject spot, (int Column, int Row)? at, int within)
    {
        var game = SpotGame();
        var squares = SpotWords.Squares(game);
        var shown = _spotMapShown.TryGetValue(id, out var chosen) ? chosen : StoryWays.MapEvents(_project.Story, card.Number).Count == 1;
        if (!shown)
        {
            // the map says the spot itself when it is open
            whole.Children.Add(SpotNote("The spot: " + SpotInWords(spot) + "."));
        }
        var toggle = Small(shown ? "Hide the map" : "Show the map", shown ? "Folds the map away." : "Shows the travel map, to see the spot or pick another.", () => ShowSpotMap(id, !shown));
        toggle.HorizontalAlignment = HorizontalAlignment.Left;
        toggle.Margin = new Thickness(18, 0, 0, 0);
        whole.Children.Add(toggle);
        if (shown)
        {
            whole.Children.Add(SpotMap(game, squares, index, id, at, within));
        }
        else
        {
            _spotPickers.Remove(id);
        }
    }

    // the whole map with the spot, its circle, and the mod's other spots outlined
    private Control SpotMap(GameData game, MapSquares squares, int index, string id, (int Column, int Row)? at, int within)
    {
        var old = _spotPickers.GetValueOrDefault(id);
        var hadFocus = old?.View.IsFocused == true;
        var others = (_project.Story["mapEvents"] as JsonArray ?? []).Where((_, i) => i != index).OfType<JsonObject>().Select(SpotOf).OfType<(int Column, int Row)>()
            .Select(s => new MapMark(s.Column, s.Row, Colors.White, Filled: false)).ToList();
        var picker = new WorldMapPicker(game, new MapPick
        {
            Picked = at,
            Within = within,
            Check = (column, row) => squares.ForEvent(column, row, within),
            // after the click is done with: the form, and the map with it, is drawn anew
            OnPicked = (column, row) => Dispatch(() => EditStory(s => StoryWays.SetMapEvent(s, index, "at", new JsonArray(column, row)))),
            Marks = others,
            Looking = old?.View.Looking ?? (at is { } spot ? (spot.Column, spot.Row, 0.9) : null),
            Hint = "Click where the card comes up. Drag the map to move it, turn the wheel to zoom. The circle: how near the party must come. Dark squares cannot be picked: the party never comes near them."
                + (others.Count > 0 ? " Outlined in white: the mod's other spots." : ""),
            Height = 340,
        })
        {
            Margin = new Thickness(18, 0, 0, 0),
        };
        if (hadFocus)
        {
            picker.View.AttachedToVisualTree += (_, _) => picker.View.Focus();
        }
        _spotPickers[id] = picker;
        return picker;
    }

    // the square of an event as mod.json writes it, or null when it writes none
    private static (int Column, int Row)? SpotOf(JsonObject spot) =>
        spot["at"] is JsonArray { Count: 2 } at && CardPhrases.Int(at[0]) is { } column && CardPhrases.Int(at[1]) is { } row ? (column, row) : null;

    // the quest where an event stands ({ "quest": "delivery" }), or null
    private static string? QuestOf(JsonObject spot) => CardPhrases.Str((spot["at"] as JsonObject)?["quest"]);

    // the spot by its ground and the nearest city: "Woods, about a day north-east of Ulm"; or the quest that leads to it
    private string SpotInWords(JsonObject spot) => QuestOf(spot) is { } quest ? $"where the quest “{_names.Quests.FirstOrDefault(q => q.Id == quest)?.Title ?? quest}” leads"
        : SpotOf(spot) is { } s ? SpotWords.Of(SpotWords.Squares(SpotGame()), SpotGame(), s.Column, s.Row) : "none is picked yet";

    private static TextBlock SpotNote(string words)
    {
        var note = Words(words, 12, WorkshopTheme.Helper);
        note.Margin = new Thickness(18, 0, 0, 0);
        return note;
    }

    /// <summary>
    /// The Try of map event <paramref name="index"/>: the travel map with the party a few steps beside the spot, at the event's hour. One where a
    /// quest leads: the quest is under way, its spot drawn as if it had started in the Try's city.
    /// </summary>
    internal void TryMapEvent(int index)
    {
        void Refused(string why)
        {
            _refused = why;
            Refresh();
        }
        if (Tryer is not { } start || (_project.Story["mapEvents"] as JsonArray)?.ElementAtOrDefault(index) is not JsonObject spot)
        {
            Refused("The game cannot be started from here.");
            return;
        }
        var quest = QuestOf(spot);
        var square = quest is null ? SpotOf(spot)
            : _project.StoryQuests().FirstOrDefault(q => q.Id == quest)?.Destination is { } leads ? QuestExample.In(SpotGame(), _tryCity, QuestExample.NewSeed())?.SpotOf(leads) : null;
        if (square is not var (column, row))
        {
            Refused(quest is null ? "The game cannot be started from here." : $"The quest “{quest}” leads to no spot on the map now: choose one on the quest's form (Quests and state).");
            return;
        }
        var night = CardPhrases.Str(spot["when"]) == "night";
        var within = CardPhrases.Int(spot["within"]) ?? 1;
        _refused = Said(start(() =>
        {
            var scenario = WithTryChoices(RecordsTry.MapEvent(SpotWords.Squares(SpotGame()), column, row, within, night, _tryCity, _project.Id));
            return quest is null ? scenario : RecordsTry.Leading(scenario, _project.Id, quest, (column, row));
        }));
        Changed?.Invoke();
        Refresh();
    }
}
