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

    private readonly Action<string> _picked;
    private readonly string _prompt;
    private readonly NameList _list;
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
        options = [.. options.Where(o => o.Value.Length > 0)];
        _picked = picked;
        _prompt = prompt;
        Selected = selected;
        var chosen = options.FirstOrDefault(o => o.Value == selected);
        _words.Text = selected.Length == 0 ? prompt : chosen?.Words ?? selected;
        _words.Foreground = B(selected.Length == 0 && !optional ? WorkshopTheme.Warn : WorkshopTheme.Text);
        MakeButton(this, _words);
        ToolTip.SetTip(this, "Opens the list: type part of a name to find it. The mod's own things are first.");
        _list = new NameList(NameList.OwnAndGame(options), Choose);
        _flyout.Content = _list;
        _flyout.Placement = Avalonia.Controls.PlacementMode.BottomEdgeAlignedLeft;
        Flyout = _flyout;
    }

    /// <summary>The look of a button that says what is picked and opens a list of names under it.</summary>
    internal static void MakeButton(Button button, TextBlock words)
    {
        button.Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { words, WorkshopIcons.Make("chevron-down", 12) } };
        button.Padding = new Thickness(8, 2);
        button.MinWidth = 180;
        button.HorizontalContentAlignment = HorizontalAlignment.Left;
        button.FontSize = 13;
        button.Background = B(WorkshopTheme.Raised);
        button.BorderBrush = B(WorkshopTheme.Line2);
        button.BorderThickness = new Thickness(1);
        button.CornerRadius = new CornerRadius(6);
    }

    /// <summary>The value picked now ("" when none is).</summary>
    public string Selected { get; private set; }

    /// <summary>What the button says: the name picked, or the prompt while none is.</summary>
    public string Shown => _words.Text ?? "";

    /// <summary>The prompt the button shows while nothing is picked.</summary>
    public string Prompt => _prompt;

    /// <summary>The list as shown now, in order: the headings and the names.</summary>
    public IReadOnlyList<string> Entries => _list.Entries;

    /// <summary>Types <paramref name="text"/> in the search box (the tests).</summary>
    public void Search(string text) => _list.Search(text);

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
}
