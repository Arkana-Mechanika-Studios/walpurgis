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
using Location = Darklands.Core.World.Location;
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

    // the land a spot is on, and its square: of one picked on the map, or of the place it names; null: no square is known (yet)
    private (string Land, int Column, int Row)? SquareOf(JsonObject spot)
    {
        if (SpotOf(spot) is var (column, row))
        {
            return (LandOf(spot), column, row);
        }
        if (PlaceNamed(spot) is not { } place || Places.Ground(LandOf(spot)) is not { } ground || Places.NumberOf(place, ground) is not int number)
        {
            return null;
        }
        return (LandOf(spot), ground.Places[number].X, ground.Places[number].Y);
    }

    // the land a spot is on: the game's own, or a map by its code
    private string LandOf(JsonObject spot) => StoryWays.LandOfSpot(spot, _names.Maps);

    // the town or place an event stands at by its name ("northland:isle", or { "place": "old-mill:mill" }), or null
    private static string? PlaceNamed(JsonObject spot) => spot["at"] is JsonValue at && at.TryGetValue<string>(out var word) ? word : CardPhrases.Str((spot["at"] as JsonObject)?["place"]);

    // the lands to choose from, in words
    private List<HelpOption> LandOptions() => [new(PlaceLand.Home, "the game's lands"), .. _names.Maps.Select(m => new HelpOption(m.Id, m.Name))];

    // the events (by their id) that are to stand at a town or place by its name, none being chosen yet
    private readonly HashSet<string> _spotPlaceAsked = [];

    // the value of the sentence's list for "a town or place"
    private const string AtAPlace = "~place";

    // "+ At a spot on the map": the card gets a spot at once, on free land near the Try's city, to move on the map
    private Button AddMapEventButton(int card) => Small("+ At a spot on the map", "Makes this card come up when the party walks to a spot of the travel map: you pick the spot on the map.", () => AddMapEvent(card));

    /// <summary>Adds a spot on the map for card <paramref name="card"/>, on free land near the Try's city (its button, and the tests).</summary>
    internal string? AddMapEvent(int card)
    {
        if (FreeSpot(PlaceLand.Home) is not var (column, row))
        {
            return null;
        }
        return EditStory(s => StoryWays.AddMapEvent(s, card, column, row, _project.UsedBefore(UsedIds.MapEvents)));
    }

    // free land a few squares from the Try's city, on a map from its first town, which the party can walk to; null: the land cannot be read
    private (int Column, int Row)? FreeSpot(string land)
    {
        if (Places.Ground(land) is not { } ground)
        {
            return null;
        }
        var squares = ground.Squares;
        var town = land == PlaceLand.Home ? _tryCity : ground.Shown.FirstOrDefault(p => p.Index < Location.CityCount)?.Index;
        var (column, row) = town is int near ? squares.OutsideCity(near) : squares.MainLand;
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
        // (a town or place it names is on no map of the form: the list and its own map pick it)
        var at = SpotOf(spot);
        var land = LandOf(spot);
        var place = PlaceNamed(spot);
        var byName = place is not null || _spotPlaceAsked.Contains(id);
        // where a quest leads, instead of a square: offered once a quest of the mod leads to a spot
        var quest = QuestOf(spot);
        var leading = _names.Quests.Where(q => q.LeadsToSpot || q.Id == quest).ToList();
        List<HelpPiece> pieces =
        [
            new HelpWords("Comes up when the party is within"),
            new HelpNumber("within", within, (0, MapEventEntry.MaxWithin)),
            new HelpWords("squares of"),
            .. WhereToMeet(leading, quest, place, byName, land),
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
                && Places.Ground(land)?.Squares.ForEvent(square.Column, square.Row, nearer).Problem is { } problem)
            {
                return $"The card could never come up: the spot is {problem}.";
            }
            if (field == "at" && CardPhrases.Str(value) == AtAPlace)
            {
                // which one is asked next: nothing is chosen for the modder
                _spotPlaceAsked.Add(id);
                Refresh();
                return null;
            }
            if (field is "at" or "~land" or AtAPlace)
            {
                _spotPlaceAsked.Remove(id);
                return field == "~land" ? SetSpotAt(index, "", CardPhrases.Str(value) ?? PlaceLand.Home)
                    : field == AtAPlace ? EditStory(s => StoryWays.SetMapEvent(s, index, "at", StoryWays.SpotAtPlace(CardPhrases.Str(value) ?? "", _names.Maps)))
                    : SetSpotAt(index, CardPhrases.Str(value) ?? "", land);
            }
            return EditStory(s => StoryWays.SetMapEvent(s, index, field, value));
        }
        var phrase = Phrase(pieces, Set,
            PhraseTools(("▶", "Try: saves, checks and starts the game on the travel map with the party a few steps beside the spot, at its hour, with the values, quests and items picked in Try from this page. Walk to the spot to meet the card.",
                    SquareOf(spot) is null && quest is null ? null : () => TryMapEvent(index)),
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
        else if (byName)
        {
            _spotPickers.Remove(id);
            whole.Children.Add(SpotNote(place is null ? "Choose the town or place in the sentence. Until then the card stays where it was."
                : SquareOf(spot) is null ? "No town or place of this name is there: choose another."
                : within == 0 ? "On the very square of a place its own card opens first, so the party never meets this one: let it come nearer than 1 square."
                : "The card comes up as the party walks near it, before it arrives. For a card on arriving choose “+ On coming to a place of a map”."));
        }
        else
        {
            AddSpotMap(whole, card, index, id, spot, land, at, within);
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
            whole.Children.Add(MarkChoice(index, id, ownMark, SquareOf(spot)));
        }
        whole.Children.Add(StoryCondition("mapEvents", index, spot["if"]));
        return whole;
    }

    // "[the spot I pick on the map ▾] in [the game's lands ▾]", "[a town or place ▾] [Isleham, The Northland ▾]", or the quest whose spot it
    // is
    private IEnumerable<HelpPiece> WhereToMeet(IReadOnlyList<QuestName> leading, string? quest, string? place, bool byName, string land)
    {
        var maps = _names.Maps.Count > 0;
        if (leading.Count == 0 && quest is null && !maps && !byName)
        {
            yield return new HelpWords("the spot");
            yield break;
        }
        yield return new HelpChoice("at", [new("", "the spot I pick on the map"), .. maps || byName ? [new HelpOption(AtAPlace, "a town or place")] : Array.Empty<HelpOption>(),
            .. leading.Select(q => new HelpOption(q.Id, $"the spot of “{q.Title}”"))], byName ? AtAPlace : quest ?? "");
        if (byName)
        {
            // (a place of the game's own cannot be named here: only a square there, and a new place of the mod)
            yield return new PhraseSpot(AtAPlace, _names.OwnPlaces, _names.Maps, place ?? "") { Note = "For a city or place of the game's own lands, pick the spot on the map beside it." };
        }
        else if (quest is null && maps)
        {
            yield return new HelpWords("in");
            yield return new HelpChoice("~land", LandOptions(), land);
        }
    }

    // the spots (by their id) whose mark is to be a picture of the modder's own, none being chosen yet
    private readonly HashSet<string> _ownMarkAsked = [];

    // the travel map as the game draws it, for the picture of a mark; read once
    private (PlacePreview? Preview, bool Read) _markPreview;

    // the mark: the game's pennant or a picture of the modder's own, and how it looks on the map at the spot
    private StackPanel MarkChoice(int index, string id, string? picture, (string Land, int Column, int Row)? at)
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
        if (at is var (land, column, row) && _markPreview.Preview is { } preview && _project.GroundOf(land) is { } ground)
        {
            var image = new Image
            {
                Source = preview.Picture(ground.Squares.Map.Data, ground.Places, column, row,
                    fileOf: name => OwnMapPicture.FileOf(_project.Folder, _project.Id, name), mark: picture ?? "", ofAMod: land != PlaceLand.Home,
                    tiles: _project.Maps.FirstOrDefault(m => m.Id == land)?.Tiles),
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
    /// Puts map event <paramref name="index"/> where quest <paramref name="quest"/> leads, or, for "", at a square of its own on a land
    /// (<paramref name="land"/>): free land near the Try's city, or a map's first town, to move on the map (the choices in the sentence, and
    /// the tests).
    /// </summary>
    internal string? SetSpotAt(int index, string quest, string land = PlaceLand.Home)
    {
        if (quest.Length > 0)
        {
            return EditStory(s => StoryWays.SetMapEvent(s, index, "at", new JsonObject { ["quest"] = quest }));
        }
        return FreeSpot(land) is var (column, row) ? EditStory(s => StoryWays.SetMapEvent(s, index, "at", StoryWays.SpotAt(land, column, row)))
            : "The land of this map cannot be read: mend it first (New in this mod › Maps).";
    }

    // the spot in words and its map, folded or open
    private void AddSpotMap(StackPanel whole, ModCard card, int index, string id, JsonObject spot, string land, (int Column, int Row)? at, int within)
    {
        if (Places.Ground(land) is not { } ground)
        {
            whole.Children.Add(SpotNote($"The map “{land}” cannot be shown: the mod has no such map, or its land cannot be read."));
            return;
        }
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
            whole.Children.Add(SpotMap(ground, land, index, id, at, within));
        }
        else
        {
            _spotPickers.Remove(id);
        }
    }

    // the whole map with the spot, its circle, and the mod's other spots outlined
    private Control SpotMap(MapGround ground, string land, int index, string id, (int Column, int Row)? at, int within)
    {
        // (a map of another land before it looked at other squares)
        var old = _spotPickers.GetValueOrDefault(id) is { } last && last.Land == land ? last : null;
        var hadFocus = old?.View.IsFocused == true;
        var others = (_project.Story["mapEvents"] as JsonArray ?? []).Where((_, i) => i != index).OfType<JsonObject>().Where(o => LandOf(o) == land).Select(SpotOf).OfType<(int Column, int Row)>()
            .Select(s => new MapMark(s.Column, s.Row, Colors.White, Filled: false)).ToList();
        var picker = new WorldMapPicker(ground, new MapPick
        {
            Picked = at,
            Within = within,
            Check = (column, row) => ground.Squares.ForEvent(column, row, within),
            // after the click is done with: the form, and the map with it, is drawn anew
            OnPicked = (column, row) => Dispatch(() => EditStory(s => StoryWays.SetMapEvent(s, index, "at", StoryWays.SpotAt(land, column, row)))),
            Marks = others,
            Looking = old?.View.Looking ?? (at is { } spot ? (spot.Column, spot.Row, WorldMapView.Near) : null),
            Hint = "Click where the card comes up. Drag the map to move it, turn the wheel to zoom. The circle: how near the party must come. Dark squares cannot be picked: the party never comes near them."
                + (others.Count > 0 ? " Outlined in white: the mod's other spots." : ""),
            Height = 340,
        })
        {
            Margin = new Thickness(18, 0, 0, 0), Land = land,
        };
        if (hadFocus)
        {
            picker.View.AttachedToVisualTree += (_, _) => picker.View.Focus();
        }
        _spotPickers[id] = picker;
        return picker;
    }

    // the square of an event as mod.json writes it, on whatever land, or null when it writes none
    private static (int Column, int Row)? SpotOf(JsonObject spot) =>
        (spot["at"] as JsonArray ?? (spot["at"] as JsonObject)?["square"]) is JsonArray { Count: 2 } at && CardPhrases.Int(at[0]) is { } column && CardPhrases.Int(at[1]) is { } row ? (column, row) : null;

    // the quest where an event stands ({ "quest": "delivery" }), or null
    private static string? QuestOf(JsonObject spot) => CardPhrases.Str((spot["at"] as JsonObject)?["quest"]);

    // the spot by its ground and the nearest city: "Woods, about a day north-east of Ulm"; or the quest that leads to it
    private string SpotInWords(JsonObject spot) => QuestOf(spot) is { } quest ? $"where the quest “{_names.Quests.FirstOrDefault(q => q.Id == quest)?.Title ?? quest}” leads"
        : SquareOf(spot) is var (land, column, row) && Places.Ground(land) is { } ground
            ? ground.Words(column, row) + (land == PlaceLand.Home ? "" : $" ({_names.Maps.FirstOrDefault(m => m.Id == land)?.Name ?? land})")
        : PlaceNamed(spot) ?? "none is picked yet";

    // the same without the land's name, where that stands over it
    private string SpotOnItsLand(JsonObject spot) => SquareOf(spot) is var (land, column, row) && Places.Ground(land) is { } ground ? ground.Words(column, row) : SpotInWords(spot);

    // the map of the mod a spot is on, or null: it is in the game's lands, or a quest leads to it
    private (string Id, string Name)? LandOfSpot(JsonObject spot) =>
        StoryWays.LandOfSpot(spot, _names.Maps) is var land && _names.Maps.FirstOrDefault(m => m.Id == land) is { } map ? (map.Id, map.Name) : null;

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
        var square = quest is null ? SquareOf(spot) : null;
        if (quest is not null && _project.StoryQuests().FirstOrDefault(q => q.Id == quest)?.Destination is { } leads
            && QuestExample.In(SpotGame(), _tryCity, QuestExample.NewSeed())?.SpotOf(leads) is var (map, c, r))
        {
            square = (map is null ? PlaceLand.Home : map[(map.LastIndexOf(':') + 1)..], c, r);
        }
        if (square is not var (land, column, row) || _project.GroundOf(land) is null)
        {
            Refused(quest is null ? "The game cannot be started from here." : $"The quest “{quest}” leads to no spot on the map now: choose one on the quest's form (Quests and state).");
            return;
        }
        var night = CardPhrases.Str(spot["when"]) == "night";
        var within = CardPhrases.Int(spot["within"]) ?? 1;
        _refused = Said(start(() =>
        {
            var there = RecordsTry.MapEventIn(_project, land, (column, row), within, night, _tryCity)!;
            var scenario = WithTryChoices(there, there.Place);
            return quest is null ? scenario : RecordsTry.Leading(scenario, _project.Id, quest, (column, row));
        }));
        Changed?.Invoke();
        Refresh();
    }
}
