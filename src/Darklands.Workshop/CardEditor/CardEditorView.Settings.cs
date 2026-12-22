using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Cards;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The card's own settings (the drawer a click on "Card settings" opens), in plain-language sections: its name in the list (the
/// editor-only title), its picture, where the player finds it (a sentence and the editor of the game's menu lines and encounters),
/// what a saved game does with it (a sentence and the choice of the game's card it reopens at), and, folded, "For experts": the card
/// number, its inner name, taking the card out of the mod, and in developer mode the card as written.
/// </summary>
internal sealed partial class CardEditorView
{
    // the parts of the settings opened (kept while the editor is open)
    private bool _savesOpen, _expertsOpen;

    /// <summary>The sentence under "Saved games" for the card shown (the tests).</summary>
    internal string? SavedGamesSentence => Current is { } card ? CardWords.SavedGamesSentence(card.SavesAs) : null;

    /// <summary>The line under "Saved games" saying why the place is the one it is (the tests).</summary>
    internal string? SavesFollowWords => Current is { } card ? StoryWays.SavesFollowWords(_project.Story, card.Number, card.SavesAs) : null;

    /// <summary>The sentence under "Where the player finds it" for the card shown (the tests).</summary>
    internal string? FoundSentence => Current is { } card ? CardWords.FoundSentence(_project.Manifest(), _project.ModCardList, card.Number) : null;

    // the card's settings
    private Control SettingsDrawer()
    {
        if (Current is not { } card)
        {
            return ShellUi.Explained("No card chosen.", "Pick a card in the tabs, or start a new one.");
        }
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        title.Children.Add(new TextBlock { Text = "⚙ Card settings", FontSize = 18, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        if (card.Overrides)
        {
            title.Children.Add(ShellUi.Pill("replaces the game's card", WorkshopTheme.Warn));
        }
        var close = Small("✕", "Closes the drawer: the board takes the full width again.", CloseDrawer);
        var form = new StackPanel { Spacing = 12 };
        form.Children.Add(new DockPanel { Children = { Right(close), title } });
        form.Children.Add(Words("The card as a whole. Most mods never need to change these.", 12.5, WorkshopTheme.Muted));
        form.Children.Add(Block("Name in the list", TitleField(card), "The name this card has in the tabs. Only you see it: the game never reads it."));
        form.Children.Add(Block("Picture", PictureBlock(card)));
        form.Children.Add(Block("Music", MusicBlock(card), "The music that plays while this card is shown, in place of the game's piece."));
        form.Children.Add(Block("Where the player finds it", FoundBlock(card)));
        form.Children.Add(Block("Saved games", SavesBlock(card)));
        form.Children.Add(Experts(card));
        return form;
    }

    // a section of the settings: a heading and what it holds, in a box
    private static Control Block(string title, Control content, string? says = null)
    {
        var inside = new StackPanel { Spacing = 7, Children = { new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeight.SemiBold } } };
        if (says is not null)
        {
            inside.Children.Add(Words(says, 12.5, WorkshopTheme.Muted));
        }
        inside.Children.Add(content);
        return new Border
        {
            Background = B(WorkshopTheme.Raised),
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(12, 10),
            Child = inside,
        };
    }

    // ---- picture ----

    // the picture: a thumbnail of it as the game draws it (the mod's own or one of the game's), what it is in words, and "Choose a picture…"
    private Control PictureBlock(ModCard card)
    {
        var panel = new StackPanel { Spacing = 8 };
        if (PictureImage(card, 300) is { } thumb)
        {
            panel.Children.Add(new Border { CornerRadius = new CornerRadius(7), ClipToBounds = true, BorderBrush = B(WorkshopTheme.Line2), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left, Child = thumb });
        }
        var choose = WorkshopTheme.Outline(new TextBlock { Text = "Choose a picture…", FontSize = 13 });
        choose.Padding = new Thickness(10, 4);
        choose.Click += (_, _) => ShowPicker(true);
        Tips.Set(choose, "Opens the picker: thumbnails of the mod's own pictures and of the game's, and a button to use a picture of your own.");
        var line = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Children = { choose, new TextBlock { Text = PictureWords(card), FontSize = 12.5, Foreground = B(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center } },
        };
        if (card.Picture is JsonValue picture && picture.TryGetValue<string>(out var own) && OpenLink(own) is { } open)
        {
            line.Children.Add(open);
        }
        panel.Children.Add(line);
        return panel;
    }

    // the picture in words: "the mod's shrine.png", "the game's picture 4", "none"
    private string PictureWords(ModCard card) => card.Picture switch
    {
        null => "no picture (a blank card)",
        JsonValue v when v.TryGetValue<int>(out var n) => GamePictureWords(n),
        JsonValue v when v.TryGetValue<string>(out var s) && s.StartsWith("mod:", StringComparison.Ordinal) => "the mod's " + s[(s.LastIndexOf('/') + 1)..],
        var other => CardWords.Plain(other),
    };

    private string GamePictureWords(int number) => _developer() && number >= 0 && number < PictureNames.All.Length
        ? $"the game's picture {Num(number)} ({PictureNames.All[number]})"
        : $"the game's picture {Num(number)}";

    // ---- music ----

    /// <summary>The ten of the game's cards that silence the music as they open (docs/modding/AUDIO.md), by number: a card replacing one gets none.</summary>
    internal static readonly IReadOnlySet<int> SilentGameCards = new HashSet<int> { 0x03, 0x06, 0x08, 0x09, 0x0A, 0x16, 0x19, 0x73, 0x92, 0x115 };

    // the music: a choice among the mod's own sound files (the game reads no other here), "none" for the game's own, and what it needs
    private Control MusicBlock(ModCard card)
    {
        var files = _project.MusicFiles();
        var current = card.Json["music"] is JsonValue v && v.TryGetValue<string>(out var named) ? named : null;
        // a name written as before 1.3 (a path in the mod's folder) is shown as the file it is
        var shown = current is null ? null : files.FirstOrDefault(f => f.Value == current || f.Value.EndsWith("/" + current.TrimStart('/'), StringComparison.OrdinalIgnoreCase))?.Value ?? current;
        var options = new List<(string? Value, string Words)> { (null, "none: the game's own music") };
        options.AddRange(files.Select(f => ((string?)f.Value, f.Words)));
        if (shown is not null && options.All(o => o.Value != shown))
        {
            options.Add((shown, shown + " (file not found in the mod)"));
        }
        var box = new ComboBox { Width = 320, ItemsSource = options.Select(o => o.Words).ToList(), SelectedIndex = Math.Max(0, options.FindIndex(o => o.Value == shown)) };
        ToolTip.SetTip(box, "The music file of this mod that plays while the card is shown. The game reads only the mod's own files here (.ogg, .wav or .mid).");
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex >= 0 && options[box.SelectedIndex].Value != shown)
            {
                var chosen = options[box.SelectedIndex].Value;
                Dispatch(() => Edit(c => CardEdits.SetMusic(c, chosen)));
            }
        };
        var panel = new StackPanel { Spacing = 6, Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { box } } } };
        if (shown is not null && OpenLink(shown) is { } open)
        {
            ((StackPanel)panel.Children[0]).Children.Add(open);
        }
        panel.Children.Add(Words(files.Count == 0
            ? "The mod has no music yet: add a sound file on the Sounds page and it is listed here."
            : "Only the mod's own files can be named; the game's own pieces play on cards the mod does not give one.", 12, WorkshopTheme.Muted));
        if (card.Overrides && SilentGameCards.Contains(card.Number))
        {
            panel.Children.Add(Words("This game card silences the music as it opens, so music given to it stops at once.", 12, WorkshopTheme.Warn));
        }
        return panel;
    }

    // ---- where the player finds it ----

    // a sentence, "Change…" and, opened, the editor of the card's lines on the game's menus and its encounters on the road
    private Control FoundBlock(ModCard card) => WhereShown(card);

    // ---- saved games ----

    // "A game saved during this card reopens at …": the sentence, and "Change…" to pick the game's card it reopens at
    private Control SavesBlock(ModCard card)
    {
        var panel = new StackPanel { Spacing = 8, Children = { Words(CardWords.SavedGamesSentence(card.SavesAs), 12.5, WorkshopTheme.Muted) } };
        // why the place is the one it is: it follows the card's way in (trip 6), or was picked by hand
        panel.Children.Add(Words(SavesFollowWords ?? "", 12, WorkshopTheme.Helper));
        var change = Small(_savesOpen ? "Done" : "Change…", "Picks the game's card a saved game reopens at when it was saved during this card, so a game saved here still loads in the game without the mod. " + CardWords.SavesAsWhy, () =>
        {
            _savesOpen = !_savesOpen;
            Refresh();
        });
        change.BorderBrush = B(WorkshopTheme.Line2);
        change.BorderThickness = new Thickness(1);
        change.HorizontalAlignment = HorizontalAlignment.Left;
        panel.Children.Add(change);
        if (_savesOpen)
        {
            panel.Children.Add(SavesAsChoice(card));
        }
        return panel;
    }

    // the card saved games record: the travel map, the places' cards, or any of the game's by number
    private Control SavesAsChoice(ModCard card)
    {
        var known = CardWords.KnownGameCards.ToList();
        if (card.SavesAs is int s && known.All(k => k.Card != s))
        {
            known.Add((s, CardWords.GameCard(s)));
        }
        var box = new ComboBox { Width = 250, ItemsSource = known.Select(k => $"{Num(k.Card)} · {k.Words}").ToList() };
        box.SelectedIndex = known.FindIndex(k => k.Card == card.SavesAs);
        ToolTip.SetTip(box, "The game's card a saved game names in this card's place. " + CardWords.SavesAsWhy);
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex >= 0 && known[box.SelectedIndex].Card != card.SavesAs)
            {
                var chosen = known[box.SelectedIndex].Card;
                Dispatch(() => Edit(c => CardEdits.SetSavesAs(c, chosen)));
            }
        };
        var other = new NumericUpDown { Minimum = 0, Maximum = CardWords.FirstNewCard - 1, Increment = 1, FormatString = "0", Width = 90, ShowButtonSpinner = false, Watermark = "number" };
        ToolTip.SetTip(other, "Any other of the game's cards by its number, 0 to 365 (not 98, the end of the game). Press Enter.");
        other.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter && other.Value is decimal d)
            {
                Edit(c => CardEdits.SetSavesAs(c, (int)d));
            }
        };
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { box, other } };
    }

    // ---- for experts ----

    // folded: the card number and its inner name; opened, the name to change, taking the card out, all its texts, as written
    private Control Experts(ModCard card)
    {
        var toggle = WorkshopTheme.Ghost(new TextBlock
        {
            Text = $"{(_expertsOpen ? "▾" : "▸")} For experts: card number {Num(card.Number)}, inner name {card.Name}",
            FontSize = 12.5,
            Foreground = B(WorkshopTheme.Muted),
        });
        toggle.Padding = new Thickness(2, 4);
        toggle.HorizontalAlignment = HorizontalAlignment.Left;
        toggle.Click += (_, _) =>
        {
            _expertsOpen = !_expertsOpen;
            Refresh();
        };
        Tips.Set(toggle, "The card's number and the name the game files its texts under: the parts most mods never change. Click to show them.");
        var panel = new StackPanel { Spacing = 10, Children = { toggle } };
        if (!_expertsOpen)
        {
            return panel;
        }
        panel.Children.Add(Block("Inner name", InnerName(card), "The name the game files the card's texts under: 1 to 12 letters, digits or signs without spaces, none of the game's cards' names."));
        panel.Children.Add(Block("All the texts of this card", TextsView(card), "Every text of the card in order, its pages' and its choices', to read them as a whole."));
        if (_developer())
        {
            panel.Children.Add(Block("The card as written (developer mode)", JsonView(card), "The card as it is written in mod.json (with the changes not saved yet), read only."));
        }
        var remove = WorkshopTheme.Ghost(WorkshopTheme.IconText("x", "Remove this card", 14));
        remove.HorizontalAlignment = HorizontalAlignment.Left;
        remove.Click += (_, _) => RemoveCard();
        Tips.Set(remove, "Takes this card out of the mod. Refused while something still leads to it: a line at a place, an encounter, a spot on the map, a date, arriving at a city or a new place, or another card. Ctrl+Z puts it back.");
        panel.Children.Add(remove);
        return panel;
    }

    // the card's inner name
    private Control InnerName(ModCard card)
    {
        var name = new TextBox { Text = card.NameWritten ? card.Name : "", Watermark = card.Name, Width = 160, FontFamily = Mono, HorizontalAlignment = HorizontalAlignment.Left };
        ToolTip.SetTip(name, "The card's name in the game's texts and in saved games: 1 to 12 letters, digits or signs without spaces, none of the game's cards' names. Empty: " + card.Name + ". Press Enter.");
        void Rename()
        {
            var text = name.Text?.Trim() ?? "";
            if (text.Length > 0 && text != card.Name)
            {
                Edit(c => CardEdits.SetName(c, text));
            }
        }
        name.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                Rename();
            }
        };
        name.LostFocus += (_, _) => Rename();
        return name;
    }

    // every text of the card in order: each page's name, text and choices
    private Control TextsView(ModCard card)
    {
        var list = new StackPanel { Spacing = 12 };
        foreach (var page in card.Pages)
        {
            var block = new StackPanel { Spacing = 3 };
            block.Children.Add(new TextBlock { Text = $"{StoryBoard.TitleOf(page.Id)} · {StoryBoard.KindOf(page.Kind).Tag.ToLowerInvariant()}", FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = B(WorkshopTheme.Accent) });
            if (page.Text is { } text)
            {
                block.Children.Add(Words(text, 13.5));
            }
            else
            {
                block.Children.Add(Words(CardWords.Question(page, _project.NameOf) is { Length: > 0 } q ? "(no text: " + q + ")" : "(no text)", 13, WorkshopTheme.Helper));
            }
            foreach (var option in page.Options)
            {
                block.Children.Add(Words($"  {Num(option.Index + 1)}. {option.Text}", 13.5));
            }
            list.Children.Add(block);
        }
        return new ScrollViewer { MaxHeight = 300, Content = list };
    }

    // the card as written in mod.json (the editor's changes in it), read only
    private static Control JsonView(ModCard card) => new TextBox
    {
        Text = card.Json.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }),
        IsReadOnly = true,
        AcceptsReturn = true,
        FontFamily = Mono,
        FontSize = 12.5,
        TextWrapping = TextWrapping.NoWrap,
        MaxHeight = 320,
    };
}
