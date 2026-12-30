using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;

namespace Darklands.Workshop;

/// <summary>
/// The Workshop's look (W-0, the approved "ux2" design): a neutral dark tool, near-black and greys, one muted gold accent drawn from
/// the game for focus, selection and the primary actions; the platform's UI font on a 12 / 13 / 15 / 20 scale; the game's own look
/// only inside the preview, and the project's emblem and wordmark on the start page. The colour of each kind of chip in a text.
/// </summary>
// Not in the original: the 1.1 Workshop. Our own colours; the emblem, the painting and the wordmark's fonts are the project's own (the launcher's).
internal static class WorkshopTheme
{
    // the surfaces, from the window's ground up
    public static readonly Color Bg = Color.Parse("#151618");
    public static readonly Color Side = Color.Parse("#1b1c1f");
    public static readonly Color Surface = Color.Parse("#202125");
    public static readonly Color Raised = Color.Parse("#26282c");
    public static readonly Color Hover = Color.Parse("#2c2e33");
    public static readonly Color Line = Color.Parse("#2f3136");
    public static readonly Color Line2 = Color.Parse("#3a3c42");

    // the text
    public static readonly Color Text = Color.Parse("#e8e8ea");
    public static readonly Color Muted = Color.Parse("#a0a2a8");

    /// <summary>
    /// Help and hint text (WSUI-3): lighter than <see cref="Faint"/>, so it reads at 4.5:1 or more on every surface of the Workshop
    /// (5.5:1 on the window's ground, 4.6:1 on a raised box); the 1.3.0-beta.1 hints were in Faint, about 3.7:1.
    /// </summary>
    public static readonly Color Helper = Color.Parse("#8b8e95");

    /// <summary>Disabled things only (a greyed choice, a list's column heads): below the 4.5:1 that text to read needs.</summary>
    public static readonly Color Faint = Color.Parse("#6e7178");

    /// <summary>The smallest text the Workshop's pages draw (WSUI-3): notes and hints were 10.5 to 11.5 pixels before the shell.</summary>
    public const double SmallestText = 12.5;

    /// <summary>The body text of the shell's pages (WSUI-3).</summary>
    public const double BodyText = 14;

    /// <summary>The WCAG contrast ratio of two colours (1 to 21), for the tests that hold the help text to 4.5:1.</summary>
    public static double Contrast(Color a, Color b)
    {
        static double Channel(byte c)
        {
            var s = c / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        static double Luminance(Color c) => 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        var (light, dark) = (Math.Max(Luminance(a), Luminance(b)), Math.Min(Luminance(a), Luminance(b)));
        return (light + 0.05) / (dark + 0.05);
    }

    // the accent and the states
    public static readonly Color Accent = Color.Parse("#c9a24a");
    public static readonly Color AccentDark = Color.Parse("#8a6a2a");
    public static readonly Color AccentSoft = Color.FromArgb(0x24, 0xC9, 0xA2, 0x4A);
    public static readonly Color Ok = Color.Parse("#4fa46a");
    public static readonly Color Warn = Color.Parse("#d9a03f");
    public static readonly Color Bad = Color.Parse("#e0564e");

    /// <summary>A note (the problems panel's third level, WSUI-1): blue, apart from the warnings' amber.</summary>
    public static readonly Color Info = Color.Parse("#7aa7e0");

    // the editor's earlier names, on the new palette
    public static readonly Color Wood = Bg;
    public static readonly Color WoodLight = Side;
    public static readonly Color WoodLine = Line;
    public static readonly Color Parchment = Text;
    public static readonly Color ParchmentDim = Muted;
    public static readonly Color Ink = Text;
    public static readonly Color Gold = Accent;
    public static readonly Color GoldDark = AccentDark;
    public static readonly Color Translated = Ok;
    public static readonly Color Problem = Bad;
    public static readonly Color Untranslated = Faint;

    // the chips' colours inside the texts (on the dark surfaces): line ends, option lines and indents, names and arguments, colour tags
    public static readonly Color ChipBreak = Color.Parse("#8a8d94");
    public static readonly Color ChipOption = Color.Parse("#7aa7e0");
    public static readonly Color ChipName = Color.Parse("#8fc79c");
    public static readonly Color ChipColour = Color.Parse("#ef8a83");
    public static readonly Color ChipLiteral = Color.Parse("#c9a24a");

    public static IBrush Brush(Color c) => new SolidColorBrush(c);

    /// <summary>The Beta badge (WorkshopVersion.IsBeta), its version in the tip; hidden in a release.</summary>
    public static Control BetaBadge()
    {
        var badge = new Border
        {
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 0),
            Height = 18,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Background = Brush(AccentSoft),
            BorderBrush = Brush(Color.FromArgb(0x80, Accent.R, Accent.G, Accent.B)),
            BorderThickness = new Thickness(1),
            IsVisible = Darklands.Workshop.Text.WorkshopVersion.IsBeta,
            Child = new TextBlock { Text = "Beta", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = Brush(Accent), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center },
        };
        ToolTip.SetTip(badge, $"Workshop {Darklands.Workshop.Text.WorkshopVersion.Current}: a beta. Packs you save record this version; please report what goes wrong (… menu, Report a problem).");
        return badge;
    }

    /// <summary>The UI font: the platform's (Segoe UI Variable on Windows), with the usual fallbacks.</summary>
    public static readonly FontFamily UiFont = new("avares://WalpurgisWorkshop/Assets/Fonts#Inter, Segoe UI Variable Text, Segoe UI, Cantarell, Noto Sans, sans-serif");

    /// <summary>The colour a chip's text takes (null: words, the text colour).</summary>
    public static Color? ChipColourOf(Darklands.Workshop.Text.TextToken token) => token.Kind switch
    {
        Darklands.Workshop.Text.TokenKind.Name => ChipName,
        Darklands.Workshop.Text.TokenKind.Placeable when token.Text.StartsWith("{\"", StringComparison.Ordinal) => ChipLiteral,
        Darklands.Workshop.Text.TokenKind.Placeable => ChipName,
        Darklands.Workshop.Text.TokenKind.Tag when token.Text is "<br>" or "<p>" => ChipBreak,
        Darklands.Workshop.Text.TokenKind.Tag when token.Text == "</c>" || token.Text.StartsWith("<c", StringComparison.Ordinal) && token.Text.Length > 3 && char.IsAsciiDigit(token.Text[2]) => ChipColour,
        Darklands.Workshop.Text.TokenKind.Tag => ChipOption,
        _ => null,
    };

    /// <summary>The theme's resources and styles on the application.</summary>
    public static void Apply(Application app)
    {
        app.RequestedThemeVariant = ThemeVariant.Dark;
        var r = app.Resources;
        // the Fluent theme's own keys, so every control takes the colours
        r["SystemAccentColor"] = Accent;
        r["SystemAccentColorLight1"] = Accent;
        r["SystemAccentColorLight2"] = Accent;
        r["SystemAccentColorDark1"] = AccentDark;
        r["SolidBackgroundFillColorBase"] = Bg;
        r["ApplicationPageBackgroundThemeBrush"] = Brush(Bg);
        r["ContentControlThemeFontFamily"] = UiFont;
        r["ControlContentThemeFontSize"] = 13.0;
        r["TextControlBackground"] = Brush(Surface);
        r["TextControlBackgroundPointerOver"] = Brush(Surface);
        r["TextControlBackgroundFocused"] = Brush(Surface);
        r["TextControlForeground"] = Brush(Text);
        r["TextControlForegroundPointerOver"] = Brush(Text);
        r["TextControlForegroundFocused"] = Brush(Text);
        // a box's placeholder is read as a hint (WSUI-3: 4.5:1 or more)
        r["TextControlPlaceholderForeground"] = Brush(Helper);
        r["TextControlPlaceholderForegroundPointerOver"] = Brush(Helper);
        r["TextControlPlaceholderForegroundFocused"] = Brush(Helper);
        r["TextControlBorderBrush"] = Brush(Line2);
        r["TextControlBorderBrushPointerOver"] = Brush(Line2);
        r["TextControlBorderBrushFocused"] = Brush(Accent);
        r["TextControlSelectionHighlightColor"] = Brush(Color.FromArgb(0x70, Accent.R, Accent.G, Accent.B));
        r["ButtonBackground"] = Brush(Raised);
        r["ButtonBackgroundPointerOver"] = Brush(Hover);
        r["ButtonBackgroundPressed"] = Brush(Line2);
        r["ButtonForeground"] = Brush(Text);
        r["ButtonForegroundPointerOver"] = Brush(Text);
        r["ButtonForegroundPressed"] = Brush(Text);
        r["ButtonBorderBrush"] = Brush(Line2);
        r["ButtonBorderBrushPointerOver"] = Brush(Line2);
        r["ListBoxItemBackgroundPointerOver"] = Brush(Hover);
        r["ListBoxItemBackgroundSelected"] = Brush(AccentSoft);
        r["ListBoxItemBackgroundSelectedPointerOver"] = Brush(Color.FromArgb(0x38, Accent.R, Accent.G, Accent.B));
        r["ListBoxItemBackgroundSelectedPressed"] = Brush(Color.FromArgb(0x38, Accent.R, Accent.G, Accent.B));
        r["ComboBoxBackground"] = Brush(Surface);
        r["ComboBoxBackgroundPointerOver"] = Brush(Hover);
        r["ComboBoxForeground"] = Brush(Text);
        r["ComboBoxBorderBrush"] = Brush(Line2);
        r["ComboBoxDropDownBackground"] = Brush(Raised);
        r["ExpanderHeaderBackground"] = Brush(Side);
        r["ExpanderHeaderBackgroundPointerOver"] = Brush(Hover);
        r["ExpanderHeaderBackgroundPressed"] = Brush(Hover);
        r["ExpanderHeaderForeground"] = Brush(Text);
        r["ExpanderHeaderBorderBrush"] = Brush(Line);
        r["ExpanderContentBackground"] = Brush(Bg);
        r["ExpanderContentBorderBrush"] = Brush(Line);
        r["CheckBoxCheckBackgroundFillChecked"] = Brush(Accent);
        r["CheckBoxCheckBackgroundFillCheckedPointerOver"] = Brush(Accent);
        r["CheckBoxCheckGlyphForegroundChecked"] = Brush(Bg);
        r["TabItemHeaderForegroundSelected"] = Brush(Text);
        r["TabItemHeaderSelectedPipeFill"] = Brush(Accent);
        // a chosen line of a list: a soft accent and a mark at its left, its words as they are (the Fluent theme fills it with the accent)
        var soft = Brush(AccentSoft);
        var softer = Brush(Color.FromArgb(0x38, Accent.R, Accent.G, Accent.B));
        foreach (var (also, brush) in new[] { ((string?)null, soft), (":pointerover", softer), (":pressed", softer) })
        {
            app.Styles.Add(new Style(x =>
            {
                var item = x.OfType<ListBoxItem>().Class(":selected");
                return (also is null ? item : item.Class(also)).Template().Name("PART_ContentPresenter");
            })
            {
                Setters = { new Setter(ContentPresenter.BackgroundProperty, brush) },
            });
        }
        app.Styles.Add(new Style(x => x.OfType<ListBoxItem>().Class(":selected"))
        {
            Setters = { new Setter(ListBoxItem.ForegroundProperty, Brush(Text)) },
        });
    }

    /// <summary>A plain button: no fill until pointed at (the toolbar's).</summary>
    public static Button Ghost(Control content, string? tip = null)
    {
        var button = new Button
        {
            Content = content,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 5),
            CornerRadius = new CornerRadius(6),
            Foreground = Brush(Text),
        };
        if (tip is not null)
        {
            ToolTip.SetTip(button, tip);
        }
        // without a tip of its own, the one its words call for (Shell/Tips.cs)
        return Shell.Tips.Give(button);
    }

    /// <summary>
    /// A small tool that cannot be used now stays without a ground: on the grey one the theme gives it, it looks pressed.
    /// </summary>
    public static Button NoGroundWhenOff(Button button)
    {
        button.Resources["ButtonBackgroundDisabled"] = Brushes.Transparent;
        return button;
    }

    /// <summary>The primary action (one per view): the accent filled; its tip found by its words (Shell/Tips.cs).</summary>
    public static Button Primary(Control content) => Shell.Tips.Give(new Button
    {
        Content = content,
        Background = Brush(Accent),
        Foreground = Brush(Color.Parse("#17140c")),
        BorderThickness = new Thickness(0),
        Padding = new Thickness(12, 6),
        CornerRadius = new CornerRadius(6),
        FontWeight = FontWeight.SemiBold,
    });

    /// <summary>A secondary action: outlined; its tip found by its words (Shell/Tips.cs).</summary>
    public static Button Outline(Control content) => Shell.Tips.Give(new Button
    {
        Content = content,
        Background = Brushes.Transparent,
        BorderBrush = Brush(Line2),
        BorderThickness = new Thickness(1),
        Padding = new Thickness(12, 6),
        CornerRadius = new CornerRadius(6),
        Foreground = Brush(Text),
    });

    /// <summary>An icon and words side by side (a button's content).</summary>
    public static Control IconText(string icon, string words, double size = 15) => new StackPanel
    {
        Orientation = Avalonia.Layout.Orientation.Horizontal,
        Spacing = 7,
        Children = { WorkshopIcons.Make(icon, size), new TextBlock { Text = words, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center } },
    };

    /// <summary>A keycap (a shortcut's key, quiet).</summary>
    public static Control Key(string key) => new Border
    {
        BorderBrush = Brush(Line2),
        BorderThickness = new Thickness(1, 1, 1, 2),
        CornerRadius = new CornerRadius(4),
        Background = Brush(Surface),
        Padding = new Thickness(5, 0),
        Margin = new Thickness(2, 0),
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        Child = new TextBlock { Text = key, FontSize = 11, Foreground = Brush(Muted) },
    };

    /// <summary>The project's emblem (the game's icon: the castle, the red sun, "Darklands Restoration Project").</summary>
    public static Bitmap Emblem => _emblem ??= LoadEmblem();

    private static Bitmap? _emblem;

    private static Bitmap LoadEmblem()
    {
        using var stream = AssetLoader.Open(new Uri("avares://WalpurgisWorkshop/Assets/emblem.png"));
        return new Bitmap(stream);
    }

    /// <summary>The Workshop's window icon: the project's emblem.</summary>
    public static WindowIcon Icon()
    {
        using var stream = AssetLoader.Open(new Uri("avares://WalpurgisWorkshop/Assets/WalpurgisWorkshop.ico"));
        return new WindowIcon(stream);
    }
}
