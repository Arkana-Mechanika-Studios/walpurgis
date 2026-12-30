using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Shell;

/// <summary>
/// The problems panel at the bottom of the shell (WSUI-1; the review's §4.2): every mistake, warning and note of the mod's last
/// check, one line each with its mark, its words and where it is ("Enemy types › Bandit"); a click goes there. Folded, it is one
/// line with the counts; F8 or a click on its head opens and folds it. Nothing stacks at the top of a page any more.
/// </summary>
// Not in the original: the Workshop's shell.
internal sealed class ProblemsPanel : Border
{
    private readonly StackPanel _lines = new() { Spacing = 0 };
    private readonly TextBlock _counts = new() { FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _hint = new() { FontSize = 12.5, Foreground = B(WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center };
    private readonly ScrollViewer _list;
    private readonly ContentControl _chevron = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _ran = new() { FontSize = 12.5, Foreground = B(WorkshopTheme.Helper), VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _again;
    private IReadOnlyList<ShellMessage> _problems = [];
    private bool _checked;

    /// <summary>Raised with the problem clicked: the shell goes where it is.</summary>
    public event Action<ShellMessage>? GoTo;

    /// <summary>Raised by "Check again" (WSUI-13): the shell saves and checks the mod.</summary>
    public event Action? CheckAgain;

    public ProblemsPanel()
    {
        Background = B(WorkshopTheme.Side);
        BorderBrush = B(WorkshopTheme.Line);
        BorderThickness = new Thickness(0, 1, 0, 0);
        _list = new ScrollViewer { Content = _lines, MaxHeight = 220, IsVisible = false };
        Tips.Set(_ran, Tips.CheckRanAt);
        _again = ShellUi.Link("Check again", () => CheckAgain?.Invoke(), Tips.CheckAgain);
        _again.IsVisible = false;
        var head = new DockPanel { Height = 34, Margin = new Thickness(14, 0), Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand) };
        DockPanel.SetDock(_hint, Dock.Right);
        head.Children.Add(_hint);
        var said = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Children = { _chevron, new TextBlock { Text = "Problems", FontSize = 13.5, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center }, _counts, _ran, _again },
        };
        head.Children.Add(said);
        // in a narrow window the hint goes first, then when the check ran
        _ = new HeaderFit(head, path: null, [said, _hint], [[_hint], [_ran]]);
        head.PointerPressed += (_, _) => Toggle();
        Tips.Set(head, Tips.ProblemsHead);
        Child = new DockPanel { Children = { Top(head), _list } };
        Show([], false);
    }

    private int _onMap;

    /// <summary>
    /// How many towns and places the page of maps, while it is shown, has marked by itself: before the first Check the words tell the two apart.
    /// </summary>
    public int OnMap
    {
        set
        {
            if (value != _onMap)
            {
                _onMap = value;
                _counts.Text = CountWords;
            }
        }
    }

    /// <summary>The problems listed (the tests).</summary>
    public IReadOnlyList<ShellMessage> Problems => _problems;

    /// <summary>The list is open (not folded).</summary>
    public bool IsOpen => _list.IsVisible;

    /// <summary>The mistakes, warnings and notes counted (the status bar says them too).</summary>
    public (int Mistakes, int Warnings, int Notes) Counts =>
        (_problems.Count(p => p.Level == MessageLevel.Mistake), _problems.Count(p => p.Level == MessageLevel.Warning), _problems.Count(p => p.Level == MessageLevel.Note));

    /// <summary>The counts in words: "1 mistake · 2 warnings · 3 notes", "none" after a check that found nothing.</summary>
    public string CountWords
    {
        get
        {
            var (m, w, n) = Counts;
            if (m + w + n == 0)
            {
                return _checked ? "none: the last check found nothing"
                    : _onMap > 0
                        ? $"the mod is not checked yet; the page's own look at the map marks {Counted.Of(_onMap, "town or place", "towns and places")}"
                        : "not checked yet";
            }
            static string Of(int count, string word) => $"{count} {word}{(count == 1 ? "" : "s")}";
            return string.Join(" · ", new[] { (m, "mistake"), (w, "warning"), (n, "note") }.Where(c => c.Item1 > 0).Select(c => Of(c.Item1, c.Item2)));
        }
    }

    /// <summary>Opens or folds the list (F8, a click on the head).</summary>
    public void Toggle()
    {
        _list.IsVisible = !_list.IsVisible && _problems.Count > 0;
        Chevron();
    }

    /// <summary>Opens the list (a check that found problems).</summary>
    public void Open()
    {
        _list.IsVisible = _problems.Count > 0;
        Chevron();
    }

    /// <summary>
    /// Lists <paramref name="problems"/>, the worst first (mistakes, warnings, notes), each in the order the check said them;
    /// <paramref name="checkedOnce"/>: a check ran (an empty list then says "none").
    /// </summary>
    public void Show(IReadOnlyList<ShellMessage> problems, bool checkedOnce)
    {
        _checked = checkedOnce;
        _problems = [.. problems.OrderByDescending(p => p.Level == MessageLevel.Mistake).ThenByDescending(p => p.Level == MessageLevel.Warning)];
        _lines.Children.Clear();
        foreach (var problem in _problems)
        {
            _lines.Children.Add(Line(problem));
        }
        var (m, w, _) = Counts;
        _counts.Text = CountWords;
        _counts.Foreground = B(m > 0 ? WorkshopTheme.Bad : w > 0 ? WorkshopTheme.Warn : WorkshopTheme.Muted);
        _hint.Text = _problems.Count == 0 ? "" : "Click a problem to go there · F8";
        if (_problems.Count == 0)
        {
            _list.IsVisible = false;
        }
        Chevron();
    }

    /// <summary>The words of <see cref="ShowCheckTime"/> as shown (the tests): "Check ran at 14:06 · changes since:", or "".</summary>
    public string CheckTimeWords => _ran.Text ?? "";

    /// <summary>"Check again" is offered (the mod changed since the last Check).</summary>
    public bool OffersCheckAgain => _again.IsVisible;

    /// <summary>
    /// Says when Check last ran (<paramref name="at"/>, null before any: the counts then say "not checked yet"), and when the mod has
    /// changed since, offers "Check again" (WSUI-13).
    /// </summary>
    public void ShowCheckTime(DateTime? at, bool changedSince)
    {
        _ran.Text = CheckTime(at, changedSince);
        _again.IsVisible = at is not null && changedSince;
    }

    /// <summary>
    /// When Check last ran, in words: "" before any Check, "Check ran at 14:06", and "Check ran at 14:06 · changes since:" when the mod
    /// changed after it (the Overview and the problems panel say it alike; "Check again" follows the colon).
    /// </summary>
    public static string CheckTime(DateTime? at, bool changedSince) => at is not { } time ? ""
        : $"Check ran at {time.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture)}" + (changedSince ? " · changes since:" : "");

    private void Chevron() => _chevron.Content = WorkshopIcons.Make(_list.IsVisible ? "chevron-down" : "chevron-right", 14, B(WorkshopTheme.Muted));

    // one problem: its mark, its words, where it is; a click goes there
    private Control Line(ShellMessage problem)
    {
        var where = new TextBlock
        {
            Text = Where(problem),
            FontSize = 12.5,
            Foreground = B(WorkshopTheme.Helper),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 0, 0),
        };
        var words = new TextBlock { Text = problem.Text, FontSize = 13.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        var mark = ShellUi.LevelMark(problem.Level);
        mark.Margin = new Thickness(0, 0, 10, 0);
        var row = new DockPanel { Children = { Left(mark), Right(where), words } };
        var button = new Button
        {
            Content = row,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(14, 5),
            CornerRadius = new CornerRadius(0),
            IsEnabled = problem.Place is not null,
        };
        button.Click += (_, _) => GoTo?.Invoke(problem);
        // the whole sentence (the row may cut it short), then where a click goes
        return Tips.Set(button, problem.Text + "\n" + Tips.Problem(Where(problem), problem.Place is not null));
    }

    /// <summary>Where a problem is, in words: "Enemy types › Bandit", "Pictures", "Overview".</summary>
    public static string Where(ShellMessage problem)
    {
        if (problem.Place is not { } place)
        {
            return "";
        }
        var part = place.Part switch
        {
            ShellPart.OverviewKey => "Overview",
            ShellPart.CardsKey => "Cards",
            ShellPart.StateKey => "Quests and state",
            ShellPart.RoadKey => ShellPart.RoadTitle,
            ShellPart.CitiesKey => ShellPart.CitiesTitle,
            ShellPart.MapsKey => "Maps",
            ShellPart.PicturesKey => "Pictures",
            ShellPart.SoundsKey => "Sounds",
            var key when key.StartsWith("new:", StringComparison.Ordinal) => "New " + (ShellPart.NewThings.FirstOrDefault(n => "new:" + n.Word == key).Words ?? key).ToLowerInvariant(),
            var key => Darklands.Content.Records.RecordCatalogue.Kind(key[(key.IndexOf(':', StringComparison.Ordinal) + 1)..])?.Title ?? key,
        };
        var thing = place.Map ?? place.NewId ?? (place.Record is { } r ? $"no. {r}" : null);
        return thing is null ? part : $"{part} › {thing}" + (place.Field is { } f ? $" · {f}" : "");
    }

    private static T Top<T>(T c) where T : Control
    {
        DockPanel.SetDock(c, Dock.Top);
        return c;
    }

    private static T Left<T>(T c) where T : Control
    {
        DockPanel.SetDock(c, Dock.Left);
        return c;
    }

    private static T Right<T>(T c) where T : Control
    {
        DockPanel.SetDock(c, Dock.Right);
        return c;
    }
}
