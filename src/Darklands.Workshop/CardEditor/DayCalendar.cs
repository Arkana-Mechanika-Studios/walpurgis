using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Core.Time;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// A calendar of the game's year to pick a day on: the twelve months, and the days of the one shown under them, each a click.
/// The day chosen is lit; a dot marks a day some saint is remembered on (its name in the tip). There are no weekdays: the game's year
/// always has 365 days, so its weeks are not the real ones.
/// </summary>
// Not in the original: the Workshop's card editor.
internal sealed class DayCalendar : StackPanel
{
    private const int DaysInARow = 10;
    private const int MonthsInARow = 6;

    private readonly (int Day, int Month) _chosen;
    private readonly ILookup<int, string> _saints;
    private readonly Action<int, int> _picked;

    /// <param name="day">The day chosen (1 to 31).</param>
    /// <param name="month">Its month (1: January).</param>
    /// <param name="shown">The month to show, or null: the chosen day's.</param>
    /// <param name="saints">The names of the saints remembered on each day of the year.</param>
    /// <param name="picked">Called with the day and the month clicked.</param>
    /// <param name="monthShown">Called when another month is shown, so that the form drawn anew shows it again.</param>
    public DayCalendar(int day, int month, int? shown, ILookup<int, string> saints, Action<int, int> picked, Action<int> monthShown)
    {
        (_chosen, _saints, _picked) = ((day, month), saints, picked);
        Spacing = 4;
        HorizontalAlignment = HorizontalAlignment.Left;
        MonthShown = Math.Clamp(shown ?? month, 1, GameDate.MonthsPerYear);
        Draw(monthShown);
    }

    /// <summary>The month whose days are shown (1: January).</summary>
    public int MonthShown { get; private set; }

    private void Draw(Action<int> monthShown)
    {
        Children.Clear();
        // as wide as the card's drawer has room for
        var months = new Avalonia.Controls.Primitives.UniformGrid { Columns = MonthsInARow, HorizontalAlignment = HorizontalAlignment.Left };
        for (var m = 1; m <= GameDate.MonthsPerYear; m++)
        {
            var month = m;
            var tab = Cell(EventWords.Month(m)[..3], m == MonthShown, $"Shows the days of {EventWords.Month(m)}.", () =>
            {
                MonthShown = month;
                monthShown(month);
                Draw(monthShown);
            }, 56);
            // the chosen day's month stays marked while another is looked at
            tab.FontWeight = m == _chosen.Month ? FontWeight.SemiBold : FontWeight.Normal;
            months.Children.Add(tab);
        }
        Children.Add(months);
        var days = new Avalonia.Controls.Primitives.UniformGrid { Columns = DaysInARow, HorizontalAlignment = HorizontalAlignment.Left };
        for (var d = 1; d <= GameDate.DaysInMonth(MonthShown - 1); d++)
        {
            var day = d;
            var saints = _saints[new GameDate(0, (short)d, (short)(MonthShown - 1), 0).DayOfYear].ToList();
            var tip = $"{d.ToString(CultureInfo.InvariantCulture)} {EventWords.Month(MonthShown)}" + (saints.Count > 0 ? ": the day of " + string.Join(", ", saints) : "") + ". Click to choose it.";
            var month = MonthShown;
            days.Children.Add(Cell(d.ToString(CultureInfo.InvariantCulture) + (saints.Count > 0 ? "·" : ""), (d, MonthShown) == _chosen, tip, () => _picked(day, month), 33));
        }
        Children.Add(days);
        Children.Add(Words("A dot marks a saint's day: point at it to see whose.", 12, WorkshopTheme.Helper));
    }

    private static Button Cell(string words, bool on, string tip, Action click, double width)
    {
        var cell = new Button
        {
            Content = words,
            Width = width,
            Padding = new Thickness(0, 4),
            Margin = new Thickness(1),
            FontSize = 12.5,
            CornerRadius = new CornerRadius(4),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Background = on ? B(WorkshopTheme.AccentSoft) : B(WorkshopTheme.Raised),
            BorderBrush = on ? B(WorkshopTheme.Accent) : Brushes.Transparent,
            BorderThickness = new Thickness(1),
        };
        cell.Click += (_, _) => click();
        return Tips.Set(cell, tip);
    }
}
