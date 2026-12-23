using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Workshop.RecordsPage;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Shell;

/// <summary>
/// "Change many…" (WSUI-5): one field of every record the list shows, changed by a percentage of the game's value, with a preview
/// first. The dialog names the records (as many as the list shows: the search and the All/Changed filter choose them), lets the
/// modder choose the field and the percentage, and shows a table of each record's value now and the value it would get; for enemy
/// types, the types not listed that change too (they fight with the kind of a listed type). Apply changes them in one step of the
/// undo history (WSUI-6); Cancel changes nothing.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed class ChangeManyDialog : Window
{
    private readonly RecordsView _page;
    private readonly ComboBox _field = new() { MinWidth = 220 };
    private readonly NumericUpDown _percent = new() { Value = 10, Minimum = -100, Maximum = 1000, Increment = 5, FormatString = "+0.##;-0.##;0", Width = 130 };
    private readonly Grid _table = new() { ColumnDefinitions = new ColumnDefinitions("60,*,100,100") };
    private readonly TextBlock _summary = Words("", 13.5);
    private readonly TextBlock _also = Words("", 13, WorkshopTheme.Warn);
    private readonly Button _apply = WorkshopTheme.Primary(new TextBlock { Text = "Apply" });

    /// <summary>The dialog over the records <paramref name="page"/> lists.</summary>
    public ChangeManyDialog(RecordsView page)
    {
        _page = page;
        Title = "Change many";
        Icon = WorkshopTheme.Icon();
        Width = 680;
        Height = 640;
        CanResize = true;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FontFamily = WorkshopTheme.UiFont;
        FontSize = WorkshopTheme.BodyText;
        Background = B(WorkshopTheme.Surface);
        Foreground = B(WorkshopTheme.Text);
        Content = Build();
        Preview();
    }

    /// <summary>The field and the percentage chosen, once Apply is pressed (null: cancelled).</summary>
    internal (string Field, double Percent)? Choice { get; private set; }

    /// <summary>The preview's rows, as the table shows them (the tests): record number, name, value now, value after.</summary>
    internal IReadOnlyList<(int Index, string Name, long Now, long New)> Rows { get; private set; } = [];

    /// <summary>Chooses the field and the percentage, as the modder would (the tests).</summary>
    internal void Choose(string field, double percent)
    {
        _field.SelectedIndex = _page.ManyFields.ToList().FindIndex(f => f.Name == field);
        _percent.Value = (decimal)percent;
        Preview();
    }

    /// <summary>Presses Apply (the tests): closes the dialog with the choice.</summary>
    internal void Apply()
    {
        if (_field.SelectedIndex < 0)
        {
            return;
        }
        Choice = (_page.ManyFields[_field.SelectedIndex].Name, (double)(_percent.Value ?? 0));
        Close(true);
    }

    private Control Build()
    {
        var fields = _page.ManyFields;
        _field.ItemsSource = fields.Select(f => FieldLabels.Of(_page.Kind, f).Label).ToList();
        // the field and percentage applied last on this page, else the price or the first field and +10
        var last = _page.LastMany is { } l ? fields.ToList().FindIndex(f => f.Name == l.Field) : -1;
        _field.SelectedIndex = last >= 0 ? last : fields.ToList().FindIndex(f => f.Name is "value" or "price") is >= 0 and var at ? at : 0;
        if (last >= 0)
        {
            _percent.Value = (decimal)_page.LastMany!.Value.Percent;
        }
        _field.SelectionChanged += (_, _) => Preview();
        _percent.ValueChanged += (_, _) => Preview();
        _apply.Click += (_, _) => Apply();
        var cancel = WorkshopTheme.Outline(new TextBlock { Text = "Cancel" });
        cancel.Click += (_, _) => Close(false);

        var choose = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Children =
            {
                Centred(Words("Change", 14)), _field, Centred(Words("by", 14)), _percent, Centred(Words("% of the game's value", 14)),
            },
        };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("60,*,100,100"), Margin = new Thickness(0, 0, 0, 4) };
        AddRow(head, 0, Words("No.", 12.5, WorkshopTheme.Helper), Words("Record", 12.5, WorkshopTheme.Helper), Words("Now", 12.5, WorkshopTheme.Helper), Words("After", 12.5, WorkshopTheme.Helper));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, _apply } };
        var top = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = $"Change many: {_page.Kind.Title.ToLowerInvariant()}", FontSize = 20, FontWeight = FontWeight.SemiBold },
                ShellUi.Explained($"{Counted.Of(_page.Listed.Count, "record")}: those the list shows (the search and the filter choose them).",
                    "Each record gets the game's value changed by the percentage, rounded, kept within the field's range. Apply changes them all at once, as one step: Ctrl+Z takes it back."),
                choose,
                _summary,
                _also,
                head,
            },
        };
        var root = new DockPanel { Margin = new Thickness(22, 18) };
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(buttons, Dock.Bottom);
        buttons.Margin = new Thickness(0, 12, 0, 0);
        root.Children.Add(top);
        root.Children.Add(buttons);
        root.Children.Add(new Border
        {
            BorderBrush = B(WorkshopTheme.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Background = B(WorkshopTheme.Bg),
            Child = new ScrollViewer { Content = _table, Padding = new Thickness(10, 6) },
        });
        return root;
    }

    // the table again, for the field and the percentage chosen; the values that change in gold
    private void Preview()
    {
        _table.Children.Clear();
        _table.RowDefinitions.Clear();
        if (_field.SelectedIndex < 0 || _page.ManyFields.Count == 0)
        {
            Rows = [];
            _summary.Text = "No field of these records can be changed by a percentage.";
            _apply.IsEnabled = false;
            return;
        }
        var field = _page.ManyFields[_field.SelectedIndex];
        var spot = field.Spot!;
        Rows = _page.PreviewMany(field.Name, (double)(_percent.Value ?? 0)) ?? [];
        var line = 0;
        foreach (var (index, name, now, after) in Rows)
        {
            var changes = now != after;
            AddRow(_table, line++,
                new TextBlock { Text = index.ToString(CultureInfo.InvariantCulture), FontFamily = Mono, FontSize = 12.5, Foreground = B(WorkshopTheme.Helper) },
                Words(name.Length > 0 ? name : "(no name)", 13.5, wrap: false),
                new TextBlock { Text = spot.Show(now), FontFamily = Mono, FontSize = 13 },
                new TextBlock { Text = spot.Show(after), FontFamily = Mono, FontSize = 13, Foreground = B(changes ? WorkshopTheme.Accent : WorkshopTheme.Muted) });
        }
        var changed = Rows.Count(r => r.Now != r.New);
        _summary.Text = $"{changed} of {Counted.Of(Rows.Count, "record")} {(changed == 1 ? "changes" : "change")}.";
        var also = _page.ManyAlsoChanged();
        _also.Text = also.Count == 0 ? "" : RecordsView.AlsoChangedWords(also);
        _also.IsVisible = also.Count > 0;
        _apply.IsEnabled = Rows.Count > 0;
    }

    private static void AddRow(Grid grid, int line, params Control[] cells)
    {
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (var c = 0; c < cells.Length; c++)
        {
            Grid.SetRow(cells[c], line);
            Grid.SetColumn(cells[c], c);
            cells[c].Margin = new Thickness(0, 3, 10, 3);
            grid.Children.Add(cells[c]);
        }
    }

    private static T Centred<T>(T c) where T : Control
    {
        c.VerticalAlignment = VerticalAlignment.Center;
        return c;
    }
}
