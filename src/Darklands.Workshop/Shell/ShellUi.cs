using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Shell;

/// <summary>
/// The small pieces the shell's pages share (the review's §4.3): a "?" that shows help on hover, a one-line explanation with its
/// "?" in place of a paragraph, a problem's mark (red ✕, amber !, blue i), a pill, and a link-like button.
/// </summary>
// Not in the original: the Workshop's shell.
internal static class ShellUi
{
    /// <summary>
    /// A small "?" beside a label: on hover, the help in one or two sentences and a quieter line of details (the field's file name,
    /// its range, when a change counts).
    /// </summary>
    public static Control HelpMark(string help, string details = "")
    {
        var mark = new Border
        {
            Width = 16,
            Height = 16,
            CornerRadius = new CornerRadius(8),
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0),
            Cursor = new Cursor(StandardCursorType.Help),
            Child = new TextBlock { Text = "?", FontSize = 10.5, Foreground = B(WorkshopTheme.Helper), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        ToolTip.SetTip(mark, Tip(help, details));
        ToolTip.SetShowDelay(mark, 150);
        return mark;
    }

    /// <summary>A tooltip's content: the help, and under it the details in the monospace font, quieter.</summary>
    public static Control Tip(string help, string details = "")
    {
        var tip = new StackPanel { Spacing = 6, MaxWidth = 380, Children = { new TextBlock { Text = help, TextWrapping = TextWrapping.Wrap, FontSize = 13 } } };
        if (details.Length > 0)
        {
            tip.Children.Add(new TextBlock { Text = details, TextWrapping = TextWrapping.Wrap, FontFamily = Mono, FontSize = 12, Foreground = B(WorkshopTheme.Muted) });
        }
        return tip;
    }

    /// <summary>
    /// One line that says what a part or a form is, and a "?" with the rest (WSUI-3, the review's X5): the paragraphs of small grey
    /// text that opened the 1.3.0-beta.1 panels become this.
    /// </summary>
    public static Control Explained(string line, string more)
    {
        var words = Words(line, 13, WorkshopTheme.Muted);
        words.VerticalAlignment = VerticalAlignment.Center;
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var help = HelpMark(more);
        DockPanel.SetDock(help, Dock.Right);
        help.VerticalAlignment = VerticalAlignment.Top;
        row.Children.Add(help);
        row.Children.Add(words);
        return row;
    }

    /// <summary>The mark of a problem's level: a red ✕ for a mistake, an amber ! for a warning, a blue i for a note.</summary>
    public static Control LevelMark(MessageLevel level, double size = 16)
    {
        var (icon, colour) = level switch
        {
            MessageLevel.Mistake => ("x-circle", WorkshopTheme.Bad),
            MessageLevel.Warning => ("alert", WorkshopTheme.Warn),
            _ => ("info", WorkshopTheme.Info),
        };
        return WorkshopIcons.Make(icon, size, B(colour));
    }

    /// <summary>A pill: a small rounded count or state ("3 changes not saved", "changed: 8 fields").</summary>
    public static Border Pill(string text, Color colour) => new()
    {
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(8, 1),
        VerticalAlignment = VerticalAlignment.Center,
        Background = B(Color.FromArgb(0x26, colour.R, colour.G, colour.B)),
        BorderBrush = B(Color.FromArgb(0x70, colour.R, colour.G, colour.B)),
        BorderThickness = new Thickness(1),
        Child = new TextBlock { Text = text, FontSize = 12.5, Foreground = B(colour), VerticalAlignment = VerticalAlignment.Center },
    };

    /// <summary>Words that act as a link (the field's "undo", "Show"): the accent, no box.</summary>
    public static Button Link(string text, Action click, string? tip = null)
    {
        var link = new Button
        {
            Content = new TextBlock { Text = text, FontSize = 13, Foreground = B(WorkshopTheme.Accent) },
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(4, 1),
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        link.Click += (_, _) => click();
        if (tip is not null)
        {
            ToolTip.SetTip(link, tip);
        }
        return Tips.Give(link);
    }
}

/// <summary>
/// Tabs on a page (the review: a record's page in tabs instead of one long stack): a strip of tab headings, the chosen one underlined
/// in gold, over the pages. Every page stays in the page's controls (only the chosen one shown), so what a page holds can be found
/// and pressed whichever tab is chosen.
/// </summary>
internal sealed class PageTabs : DockPanel
{
    private readonly StackPanel _strip = new() { Orientation = Orientation.Horizontal, Spacing = 4 };
    private readonly Panel _pages = new();
    private readonly List<(string Key, ToggleButton Head, Control Page)> _tabs = [];
    private readonly Action<string>? _chosen;

    /// <summary>Tabs; <paramref name="chosen"/> is told the key of each tab chosen (the page remembers it for the next record).</summary>
    public PageTabs(Action<string>? chosen = null)
    {
        _chosen = chosen;
        var line = new Border
        {
            BorderBrush = B(WorkshopTheme.Line),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Margin = new Thickness(0, 4, 0, 16),
            Child = _strip,
        };
        SetDock(line, Dock.Top);
        Children.Add(line);
        Children.Add(_pages);
    }

    /// <summary>The key of the tab shown.</summary>
    public string Chosen { get; private set; } = "";

    /// <summary>The tabs' keys, in order (the tests).</summary>
    public IReadOnlyList<string> Keys => [.. _tabs.Select(t => t.Key)];

    /// <summary>The tabs' headings, in order (the tests).</summary>
    public IReadOnlyList<string> Headings => [.. _tabs.Select(t => ((TextBlock)t.Head.Content!).Text ?? "")];

    /// <summary>Adds a tab; the first added is shown until another is chosen.</summary>
    public void Add(string key, string heading, Control page)
    {
        var head = new ToggleButton
        {
            Content = new TextBlock { Text = heading, FontSize = 14 },
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0, 0, 0, 2),
            BorderBrush = Brushes.Transparent,
            CornerRadius = new CornerRadius(0),
            Padding = new Thickness(12, 8),
            Foreground = B(WorkshopTheme.Muted),
        };
        head.Click += (_, _) => Choose(key);
        Tips.Set(head, Tips.Tab(key, heading));
        _strip.Children.Add(head);
        page.IsVisible = false;
        _pages.Children.Add(page);
        _tabs.Add((key, head, page));
        if (_tabs.Count == 1)
        {
            Show(key);
        }
    }

    /// <summary>Shows the tab <paramref name="key"/> (nothing when there is none) and says so.</summary>
    public void Choose(string key)
    {
        if (_tabs.Any(t => t.Key == key))
        {
            Show(key);
            _chosen?.Invoke(key);
        }
    }

    /// <summary>Shows the tab <paramref name="key"/> if there is one, without saying so (the page's remembered tab).</summary>
    public void Show(string key)
    {
        if (_tabs.All(t => t.Key != key))
        {
            return;
        }
        Chosen = key;
        foreach (var (k, head, page) in _tabs)
        {
            var on = k == key;
            head.IsChecked = on;
            page.IsVisible = on;
            head.BorderBrush = on ? B(WorkshopTheme.Accent) : Brushes.Transparent;
            head.Foreground = B(on ? WorkshopTheme.Text : WorkshopTheme.Muted);
            ((TextBlock)head.Content!).FontWeight = on ? FontWeight.SemiBold : FontWeight.Normal;
        }
    }
}
