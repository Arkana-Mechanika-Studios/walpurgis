using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Cards;
using Darklands.Presentation;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Maps;

/// <content>
/// What the panel says of a border with another land: where it is and where it leads, how the player sees its square, and the small card that
/// asks there, drawn as the game draws it, with a field for each of its words. The card of the way back has the same fields below.
/// </content>
// Not in the original: the Workshop's page of maps.
internal sealed partial class MapPanel
{
    /// <summary>What the panel says of a border.</summary>
    public Control OfBorder(OwnBorder border)
    {
        var beyond = page.LandName(border.Beyond);
        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(Head($"Border with {beyond}", "the party crosses it on foot, and back", BorderSign()));
        Findings(body, page.FindingsOf(border));
        body.Children.Add(Line($"On this side: {Spot(map.Id, border.At)}."));
        if (page.ComesOutAt(map.Id, border.At) is { } here)
        {
            body.Children.Add(Words($"Who crosses to here comes out at {MapWords.Square(here)}, the yellow square.", 12.5, WorkshopTheme.Muted));
        }
        var hands = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        hands.Children.Add(Small("Move it", "pin", () => page.Hold(MapHoldKind.Spot),
            "Takes it in hand: click its new square, or go there with the arrows and press Enter. You can also drag its sign. (M)"));
        hands.Children.Add(Small("Take it out", "x", () => page.TakeOutBorder(border), "Takes the border out, on both sides. Ctrl+Z puts it back. (Delete)"));
        body.Children.Add(hands);
        if (map.Draft.Fixed is { } why)
        {
            body.Children.Add(Words(why, 13, WorkshopTheme.Warn));
        }
        body.Children.Add(OtherSide(border, beyond));
        body.Children.Add(Title("On the travel map"));
        body.Children.Add(Mark(border));
        body.Children.Add(Title($"What the player is asked here"));
        body.Children.Add(Words("The party stands before the border until the player chooses. Who stays is asked again once the party has left the square.", 12.5,
            WorkshopTheme.Muted));
        body.Children.Add(Card(border, border.CardWord, border.Beyond));
        body.Children.Add(new Expander
        {
            Header = new TextBlock { Text = $"On the way back, from {beyond}", FontSize = 13 }, HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = Card(border, border.OtherCardWord, map.Id), IsExpanded = page.WayBackOpen,
        });
        ((Expander)body.Children[^1]).PropertyChanged += (sender, e) =>
        {
            if (e.Property == Expander.IsExpandedProperty)
            {
                page.WayBackOpen = ((Expander)sender!).IsExpanded;
            }
        };
        body.Children.Add(Rule());
        body.Children.Add(TryBorder(border));
        return body;
    }

    /// <summary>The Try of a border: a few steps before it, on either side.</summary>
    public Control TryBorder(OwnBorder border)
    {
        var body = new StackPanel { Spacing = 8, MaxWidth = 330, HorizontalAlignment = HorizontalAlignment.Left };
        var why = page.TryWhyNot;
        var said = Words(why ?? "", 12.5, WorkshopTheme.Muted);
        said.IsVisible = why is not null;
        var buttons = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        void Start(string words, string land, bool beyond)
        {
            var button = beyond ? WorkshopTheme.Outline(new TextBlock { Text = words, FontSize = 13 }) : WorkshopTheme.Primary(WorkshopTheme.IconText("play", words, 14));
            button.IsEnabled = why is null;
            button.Click += (_, _) =>
            {
                said.Text = page.TryBorder(border, beyond);
                said.IsVisible = said.Text.Length > 0;
            };
            ToolTip.SetShowOnDisabled(button, true);
            buttons.Children.Add(Tips.Set(button, why ?? $"Saves and checks the mod, then starts the game on {land} with the party a few steps from the border.{(beyond ? "" : " (T)")}"));
        }
        Start("Try it from here", map.Name, beyond: false);
        if (!border.LeadsToAnotherMod)
        {
            Start("From the other side", page.LandName(border.Beyond), beyond: true);
        }
        body.Children.Add(buttons);
        body.Children.Add(Segmented([("day", "By day"), ("night", "At night")], page.Time.Night ? "night" : "day", key =>
        {
            page.Time = page.Time with { Night = key == "night" };
            // (the card above is drawn by day or by night)
            MapsPage.Later(page.ShowAgain);
        }, out _));
        body.Children.Add(Day());
        body.Children.Add(said);
        body.Children.Add(Words("A border needs the Fixed or the Restored rules: with Original or Faithful the game has only its own lands.", 12.5, WorkshopTheme.Muted));
        return body;
    }

    // the sign a border has on the map, for the head of the panel
    private static Border BorderSign() => new()
    {
        Width = 17, Height = 17, CornerRadius = new CornerRadius(3), BorderBrush = Brushes.White, BorderThickness = new Thickness(1.2), VerticalAlignment = VerticalAlignment.Center,
        Child = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M 4,3 L 12,6 L 4,9 Z M 3,3 L 4,3 L 4,13 L 3,13 Z"), Fill = B(Color.Parse("#d8281e")) },
    };

    // a square of a land in words: "woods, a short walk east of Seaham [40, 31]"
    private string Spot(string land, (int Column, int Row) at)
    {
        var words = _project.GroundOf(land)?.Words(at.Column, at.Row) ?? "";
        return (words.Length == 0 ? "" : char.ToLowerInvariant(words[0]) + words[1..] + " ") + MapWords.Square(at);
    }

    // where it leads, and the ways to see it there and to lead it elsewhere
    private Control OtherSide(OwnBorder border, string beyond)
    {
        var body = new StackPanel { Spacing = 6 };
        body.Children.Add(Title("On the other side"));
        if (border.Beyond.Length == 0)
        {
            body.Children.Add(Words("The file does not name the land there. Choose it with \"Another square…\".", 13, WorkshopTheme.Warn));
        }
        else if (border.BeyondAt is not { } there)
        {
            body.Children.Add(Words("The file names no square there.", 13, WorkshopTheme.Warn));
        }
        else if (border.LeadsToAnotherMod)
        {
            body.Children.Add(Line($"{MapWords.Square(there)} on {beyond}, a map of another mod: it is not at hand here. The border is open when that mod is played too."));
        }
        else
        {
            body.Children.Add(Line($"{char.ToUpperInvariant(beyond[0])}{beyond[1..]}: {Spot(border.Beyond, there)}."));
            if (page.ComesOutAt(border.Beyond, there) is { } out_)
            {
                body.Children.Add(Words($"There the party comes out at {MapWords.Square(out_)}.", 12.5, WorkshopTheme.Muted));
            }
        }
        var ways = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        if (_project.MapIds.Contains(border.Beyond))
        {
            var go = Small("Go there", "eye", () => page.GoBeyond(border), $"Shows {beyond}, with the border on it.");
            go.IsEnabled = true;
            ways.Children.Add(go);
        }
        ways.Children.Add(Small("Another square…", "pin", () => page.AskWhere(border.At, border), "Shows the map of the other land, to pick another square, or another land."));
        body.Children.Add(ways);
        return body;
    }

    // ---- the mark ----

    // whether the square is marked, with the pennant or a picture of the author's, and how it looks on the travel map
    private Control Mark(OwnBorder border)
    {
        var mark = border.Json["mark"];
        // true or false, or the name of a picture
        var yesOrNo = mark is JsonValue v && v.TryGetValue<bool>(out var on) ? on : (bool?)null;
        var picture = yesOrNo is null ? CardPhrases.Str(mark) : null;
        var none = yesOrNo == false;
        var own = picture is not null || page.OwnMarkAsked == (border.File, border.Index);
        void Set(JsonNode? value) => page.EditBorder(border, json => Put(json, "mark", value), "How a border is marked");
        var body = new StackPanel { Spacing = 4 };
        RadioButton Way(string words, bool chosen, Action choose)
        {
            var way = RecordsView.Round(words, chosen, () => MapsPage.Later(choose));
            way.IsEnabled = CanChange;
            return way;
        }
        var marked = new CheckBox { Content = Words("The border is marked", 13), IsChecked = own || !none, MinHeight = 24, IsEnabled = CanChange, Tag = "border-marked" };
        marked.IsCheckedChanged += (_, _) =>
        {
            var on = marked.IsChecked == true;
            MapsPage.Later(() =>
            {
                page.OwnMarkAsked = null;
                Set(on ? null : JsonValue.Create(false));
                page.ShowAgain();
            });
        };
        body.Children.Add(Tips.Set(marked, "Without a mark the square looks like the land around it, and the player finds the border by walking onto it."));
        if (own || !none)
        {
            body.Children.Add(Way("with a small red pennant", !own, () =>
            {
                page.OwnMarkAsked = null;
                Set(null);
                page.ShowAgain();
            }));
            body.Children.Add(Way("with a picture of my own", own, () =>
            {
                page.OwnMarkAsked = (border.File, border.Index);
                page.ShowAgain();
            }));
        }
        if (own && CanChange)
        {
            body.Children.Add(OwnMapPicture.Choice(_project.Folder, _project.Id, picture, name => Set(JsonValue.Create(name)), file =>
            {
                var (name, refused) = OwnMapPicture.Bring(_project.Folder, _project.Id, file);
                if (name is null)
                {
                    page.Say(refused!);
                    return;
                }
                Set(JsonValue.Create(name));
            }));
        }
        if (page.PlacePreview is { } preview && map.Ground is { } ground && map.Land!.Has(border.At.Column, border.At.Row))
        {
            var image = new Image
            {
                Source = preview.Picture(ground.Data, map.Places, border.At.Column, border.At.Row, fileOf: name => OwnMapPicture.FileOf(_project.Folder, _project.Id, name),
                    mark: none ? null : picture ?? "", ofAMod: true, tiles: map.Tiles),
                Width = PlacePreview.Width * 2.5, Height = PlacePreview.Height * 2.5, Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Left, Tag = "border-mark",
            };
            RenderOptions.SetBitmapInterpolationMode(image, Avalonia.Media.Imaging.BitmapInterpolationMode.None);
            AutomationProperties.SetName(image, "The square on the travel map as the player sees it");
            body.Children.Add(Words("The player sees it like this, on both sides:", 12.5, WorkshopTheme.Helper));
            body.Children.Add(image);
        }
        return body;
    }

    private static void Put(JsonObject json, string word, JsonNode? value)
    {
        if (value is null)
        {
            json.Remove(word);
        }
        else
        {
            json[word] = value.DeepClone();
        }
    }

    // ---- the card ----

    // the card as the player sees it, and a field for each of its words; empty, it is the program's own
    private Control Card(OwnBorder border, string word, string beyond)
    {
        var body = new StackPanel { Spacing = 8 };
        var card = border.Json[word] as JsonObject;
        var name = page.LandAsRead(beyond);
        if (page.CardPreview.DrawBorder(_project.Folder, _project.Id, card, name, page.Time.Night) is { } drawn)
        {
            const double Wide = 288;
            var image = new Image
            {
                Source = Bitmap(drawn), Width = Wide, Height = Wide * drawn.Height / drawn.Width, Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Left, Tag = word,
            };
            AutomationProperties.SetName(image, "The card as the player sees it");
            body.Children.Add(image);
        }
        // the two cards have the same fields: each its own name, by which the page finds the one the keyboard is in when the panel is made
        // anew
        string Named(string label) => word == border.CardWord ? label : label + ", on the way back";
        void Set(string part, JsonNode? value, string label) => page.EditBorder(border, json => MapEdits.PutCard(json, word, part, value), Named(label));
        Control Words_(string label, string part, string program, string tip)
        {
            var box = Box(Named(label), CardPhrases.Str(card?[part]) ?? "", CardPreview.Say(program, ("land", name)), text => Set(part, Written(text), label), tip);
            box.TextWrapping = TextWrapping.Wrap;
            return Field(label, box);
        }
        body.Children.Add(Words_("The words", "text", BorderQuestion.Text, "What the player reads at the border. $land is the name of the land beyond. Empty: the game's own words."));
        body.Children.Add(Words_("The line that crosses", "cross", BorderQuestion.Cross, "The party crosses with it. Empty: the game's own words."));
        body.Children.Add(Words_("The line that stays", "stay", BorderQuestion.Stay, "The party stays on this side with it. Empty: the game's own words."));
        body.Children.Add(Picture(card, Set, Named));
        return body;
    }

    // the picture behind the words: the game's own for a border, one of the game's others, or the author's
    private Control Picture(JsonObject? card, Action<string, JsonNode?, string> set, Func<string, string> named)
    {
        const string Label = "The picture of a border's card";
        var now = card?["picture"];
        var own = CardPhrases.Str(now) is { } file && file.StartsWith("mod:", StringComparison.Ordinal) ? file : null;
        var row = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        var choose = Small("Picture…", "image", () => { }, "Pictures of the mod and of the game to choose from.");
        var flyout = new Flyout { Placement = PlacementMode.LeftEdgeAlignedTop };
        flyout.Opening += (_, _) => flyout.Content ??= Pictures(now, value =>
        {
            flyout.Hide();
            MapsPage.Later(() => set("picture", value, Label));
        });
        choose.Flyout = flyout;
        AutomationProperties.SetName(choose, named("Picture…"));
        row.Children.Add(choose);
        if (now is not null)
        {
            var usual = Small("The usual one", "x", () => set("picture", null, Label), "Mountains far off by day, a dark wood by night.");
            AutomationProperties.SetName(usual, named("The usual one"));
            row.Children.Add(usual);
        }
        if (own is not null)
        {
            var light = new CheckBox { Content = Words("white words", 13), IsChecked = CardPhrases.Bool(card!["lightText"]), MinHeight = 24, IsEnabled = CanChange };
            AutomationProperties.SetName(light, named("white words"));
            light.IsCheckedChanged += (_, _) =>
            {
                var on = light.IsChecked == true;
                MapsPage.Later(() => set("lightText", on ? JsonValue.Create(true) : null, "White words on a border's card"));
            };
            row.Children.Add(Tips.Set(light, "White words read better on a dark picture, black ones on a light one."));
        }
        return row;
    }

    // the mod's pictures and the game's, as small pictures to click
    private ScrollViewer Pictures(JsonNode? now, Action<JsonNode> pick)
    {
        var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
        void Add(Darklands.Workshop.Cards.ArgbImage? drawn, string label, JsonNode value)
        {
            if (drawn is not null)
            {
                wrap.Children.Add(CardEditorView.PictureChip(new Image { Source = Bitmap(drawn), Width = 128, Height = 80, Stretch = Stretch.Uniform }, label,
                    $"Puts this picture behind the card: {label}.", JsonNode.DeepEquals(now, value), () => pick(value)));
            }
        }
        var folder = Path.Combine(_project.Folder, "pictures");
        foreach (var file in Directory.Exists(folder) ? Directory.GetFiles(folder, "*.png").Order(StringComparer.OrdinalIgnoreCase) : Enumerable.Empty<string>())
        {
            Add(page.CardPreview.OwnPictureFile(file, null, 128), Path.GetFileName(file), $"mod:{_project.Id}/pictures/{Path.GetFileName(file)}");
        }
        // some of the game's files have two numbers: the same picture, listed once
        foreach (var (_, number) in PictureNames.All.Select((name, number) => (name, number)).DistinctBy(p => p.name, StringComparer.OrdinalIgnoreCase))
        {
            Add(page.CardPreview.GamePicture(number, 128), CardEditorView.PictureLabel(number), number);
        }
        return new ScrollViewer { Content = wrap, Width = 440, MaxHeight = 420, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    }

    // ---- in the map's own panel ----

    // the borders in "Who can come here", each a click away, and the way to a new one
    private int BordersIn(StackPanel body)
    {
        var borders = page.BordersHere;
        foreach (var border in borders)
        {
            var line = new WrapPanel { ItemSpacing = 6 };
            var words = Words($"On foot from {page.LandName(border.Beyond)}, over the border", 13);
            words.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(words);
            line.Children.Add(ShellUi.Link($"at {MapWords.Square(border.At)}", () => page.ChooseBorder(border, centre: true), "Goes to the border on the map."));
            body.Children.Add(line);
        }
        var more = Small(borders.Count == 0 ? "A border to cross on foot…" : "Another border…", "plus", page.BeginBorder,
            "Takes a border with another land in hand: click its square on this map, then the square on the other side.");
        more.HorizontalAlignment = HorizontalAlignment.Left;
        body.Children.Add(more);
        return borders.Count;
    }
}
