using Avalonia.Controls;
using Avalonia.Media;
using Darklands.Workshop.RecordsPage;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>Names under one heading of a <see cref="NameList"/>; no heading (null) for what stands before them all.</summary>
internal sealed record NameGroup(string? Heading, IReadOnlyList<HelpOption> Names);

/// <summary>
/// A search box and the names under it, in groups with a heading each: typing part of a name narrows them. What the panels of
/// <see cref="SearchPick"/> and <see cref="PlaceChoice"/> hold.
/// </summary>
// Not in the original: the Workshop's card editor.
internal sealed class NameList : StackPanel
{
    private readonly TextBox _search = new() { Watermark = "Search by name…", MinWidth = 280 };
    private readonly ListBox _list = new() { MaxHeight = 360, MinWidth = 280 };
    private readonly Action<string> _chosen;
    private readonly Func<string, IEnumerable<(string Words, Action Go)>>? _elsewhere;
    private IReadOnlyList<NameGroup> _groups;

    /// <summary>
    /// The list of <paramref name="groups"/>; <paramref name="chosen"/> gets the value of the name clicked. <paramref name="elsewhere"/>
    /// says, for what is typed, which names stand in another list than this one, and how a click goes there.
    /// </summary>
    public NameList(IReadOnlyList<NameGroup> groups, Action<string> chosen, Func<string, IEnumerable<(string Words, Action Go)>>? elsewhere = null)
    {
        (_groups, _chosen, _elsewhere) = (groups, chosen, elsewhere);
        Spacing = 6;
        Children.Add(_search);
        Children.Add(_list);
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
                _chosen(value);
            }
            else if (_list.SelectedItem is ListBoxItem { Tag: Action go })
            {
                go();
            }
        };
        Fill();
    }

    /// <summary>The list as shown now, in order: the headings and the names.</summary>
    public IReadOnlyList<string> Entries => [.. _list.Items.OfType<ListBoxItem>().Select(i => i.Content?.ToString() ?? "")];

    /// <summary>Types <paramref name="text"/> in the search box (the tests).</summary>
    public void Search(string text) => _search.Text = text;

    /// <summary>Other names in place of these; what is typed stays.</summary>
    public void Show(IReadOnlyList<NameGroup> groups)
    {
        _groups = groups;
        Fill();
    }

    /// <summary>The names of one list in two groups: the mod's own things first, then the game's.</summary>
    public static IReadOnlyList<NameGroup> OwnAndGame(IReadOnlyList<HelpOption> options)
    {
        var own = options.Where(o => o.Words.EndsWith(SearchPick.ThisModSuffix, StringComparison.Ordinal)).ToList();
        return [new(SearchPick.ThisModHeading, own), new(SearchPick.GameHeading, [.. options.Except(own)])];
    }

    // the names that hold what is typed, each group under its heading
    private void Fill()
    {
        var typed = (_search.Text ?? "").Trim();
        _list.Items.Clear();
        foreach (var (heading, names) in _groups)
        {
            var matching = names.Where(o => typed.Length == 0 || o.Words.Contains(typed, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matching.Count > 0 && heading is not null)
            {
                _list.Items.Add(new ListBoxItem { Content = heading, IsEnabled = false, FontWeight = FontWeight.SemiBold, Foreground = B(WorkshopTheme.Helper), FontSize = 12 });
            }
            foreach (var name in matching)
            {
                _list.Items.Add(new ListBoxItem
                {
                    Content = name.Words.EndsWith(SearchPick.ThisModSuffix, StringComparison.Ordinal) ? name.Words[..^SearchPick.ThisModSuffix.Length] : name.Words, Tag = name.Value,
                });
            }
        }
        var others = typed.Length > 0 && _elsewhere is not null ? _elsewhere(typed).ToList() : [];
        if (_list.Items.Count == 0)
        {
            _list.Items.Add(new ListBoxItem { Content = others.Count > 0 ? "Nothing has that name here." : "Nothing has that name.", IsEnabled = false });
        }
        foreach (var (words, go) in others)
        {
            _list.Items.Add(new ListBoxItem { Content = words, Tag = go, Foreground = B(WorkshopTheme.Accent) });
        }
    }
}
