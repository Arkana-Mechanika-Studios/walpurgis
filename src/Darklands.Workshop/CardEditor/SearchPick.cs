using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Workshop.RecordsPage;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// A list to pick one name from when the list is long (trip 7 of the guide's writer: the game's items are hundreds, and the mod's own
/// stood at the end of them): a button that says what is picked (or "Choose an item…" while nothing is) and opens a panel with a
/// search box and the names under it. The mod's own things come first under "This mod", then the game's; typing narrows both. Nothing is
/// picked for the modder: until a name is chosen the button says so.
/// </summary>
// Not in the original: the Workshop's card editor.
internal sealed class SearchPick : Button
{
    /// <summary>The suffix the card editor's name lists put after the mod's own things ("Pilgrim's staff (this mod)").</summary>
    public const string ThisModSuffix = " (this mod)";

    /// <summary>The heading over the mod's own things.</summary>
    public const string ThisModHeading = "This mod";

    /// <summary>The heading over the game's.</summary>
    public const string GameHeading = "The game's";

    private readonly IReadOnlyList<HelpOption> _options;
    private readonly Action<string> _picked;
    private readonly string _prompt;
    private readonly TextBox _search = new() { Watermark = "Search by name…", MinWidth = 280 };
    private readonly ListBox _list = new() { MaxHeight = 360, MinWidth = 280 };
    private readonly Flyout _flyout = new();
    private readonly TextBlock _words = new() { VerticalAlignment = VerticalAlignment.Center };

    /// <summary>The picker over <paramref name="options"/>, <paramref name="selected"/> (its value, "" for none) chosen now.</summary>
    /// <param name="options">The names: each a value mod.json writes and the words it is shown as.</param>
    /// <param name="selected">The value picked now, or "" when none is.</param>
    /// <param name="prompt">What the button says while none is picked ("Choose an item…").</param>
    /// <param name="picked">Called with the value of the name the modder picks.</param>
    /// <param name="optional">Nothing need be picked: the prompt is not lit as something still missing.</param>
    public SearchPick(IReadOnlyList<HelpOption> options, string selected, string prompt, Action<string> picked, bool optional = false)
    {
        _options = [.. options.Where(o => o.Value.Length > 0)];
        _picked = picked;
        _prompt = prompt;
        Selected = selected;
        var chosen = _options.FirstOrDefault(o => o.Value == selected);
        _words.Text = selected.Length == 0 ? prompt : chosen?.Words ?? selected;
        _words.Foreground = B(selected.Length == 0 && !optional ? WorkshopTheme.Warn : WorkshopTheme.Text);
        Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _words, WorkshopIcons.Make("chevron-down", 12) } };
        Padding = new Thickness(8, 2);
        MinWidth = 180;
        HorizontalContentAlignment = HorizontalAlignment.Left;
        FontSize = 13;
        Background = B(WorkshopTheme.Raised);
        BorderBrush = B(WorkshopTheme.Line2);
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(6);
        ToolTip.SetTip(this, "Opens the list: type part of a name to find it. The mod's own things are first.");
        _search.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty)
            {
                Fill();
            }
        };
        _list.SelectionChanged += (_, _) =>
        {
            if (_list.SelectedItem is ListBoxItem { Tag: string value })
            {
                Choose(value);
            }
        };
        _flyout.Content = new StackPanel { Spacing = 6, Children = { _search, _list } };
        _flyout.Placement = Avalonia.Controls.PlacementMode.BottomEdgeAlignedLeft;
        Flyout = _flyout;
        Fill();
    }

    /// <summary>The value picked now ("" when none is).</summary>
    public string Selected { get; private set; }

    /// <summary>What the button says: the name picked, or the prompt while none is.</summary>
    public string Shown => _words.Text ?? "";

    /// <summary>The prompt the button shows while nothing is picked.</summary>
    public string Prompt => _prompt;

    /// <summary>The list as shown now, in order: the headings and the names.</summary>
    public IReadOnlyList<string> Entries => [.. _list.Items.OfType<ListBoxItem>().Select(i => i.Content?.ToString() ?? "")];

    /// <summary>Types <paramref name="text"/> in the search box (the tests).</summary>
    public void Search(string text) => _search.Text = text;

    /// <summary>Picks the name of value <paramref name="value"/> and closes the list (a click on a name, and the tests).</summary>
    public void Choose(string value)
    {
        _flyout.Hide();
        if (value != Selected)
        {
            Selected = value;
            _picked(value);
        }
    }

    // the names that hold what is typed, the mod's own under their heading first, then the game's
    private void Fill()
    {
        var typed = (_search.Text ?? "").Trim();
        var matching = _options.Where(o => typed.Length == 0 || o.Words.Contains(typed, StringComparison.OrdinalIgnoreCase)).ToList();
        var own = matching.Where(o => o.Words.EndsWith(ThisModSuffix, StringComparison.Ordinal)).ToList();
        var game = matching.Except(own).ToList();
        _list.Items.Clear();
        void Group(string heading, IReadOnlyList<HelpOption> names)
        {
            if (names.Count == 0)
            {
                return;
            }
            _list.Items.Add(new ListBoxItem { Content = heading, IsEnabled = false, FontWeight = FontWeight.SemiBold, Foreground = B(WorkshopTheme.Helper), FontSize = 12 });
            foreach (var name in names)
            {
                _list.Items.Add(new ListBoxItem { Content = name.Words.EndsWith(ThisModSuffix, StringComparison.Ordinal) ? name.Words[..^ThisModSuffix.Length] : name.Words, Tag = name.Value });
            }
        }
        Group(ThisModHeading, own);
        Group(GameHeading, game);
        if (matching.Count == 0)
        {
            _list.Items.Add(new ListBoxItem { Content = "Nothing has that name.", IsEnabled = false });
        }
    }
}
