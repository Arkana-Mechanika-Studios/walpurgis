using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's "About this mod", opened by the toolbar's About (rough spot 3 of the 1.3 dry run: a new mod's mod.json was half placeholders, and no page
/// edited them): the mod's name, version, description, authors and licence in a small form, in place of a record. Saving it writes
/// those five values into mod.json at once (ModManifestAbout), keeping the file's other keys, its comments and its layout; the
/// record changes keep their own Save.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    /// <summary>
    /// What the About form says of its button (trip 2 of the guide's newcomers): the five values are written into mod.json the moment
    /// the button is pressed, apart from the mod's Save and Undo, so nobody waits for Ctrl+S or expects Undo to take them back.
    /// (Joining them to the history would mean the project holding the mod's name and description as editable values; the plain
    /// label was the simple fix.)
    /// </summary>
    internal const string SavedAtOnceWords = "Saved at once: the five values go into mod.json when you press the button, not with Ctrl+S, and Undo does not take them back. The mod's other changes keep their own Save.";

    // whether something is typed into the About form last made that is not in mod.json yet
    private Func<bool> _aboutTyped = () => false;

    /// <summary>Something is typed into the About form that "Save these now" has not written yet.</summary>
    internal bool AboutTyped => _aboutTyped();

    /// <summary>Whether the page shows the About form rather than a record (the tests).</summary>
    internal bool AboutShown { get; private set; }

    /// <summary>
    /// Writes the mod's name, version, description, authors (separated by commas) and licence into its mod.json, and says so in the
    /// strip. Returns why it was refused (no name, a version that is not three numbers), or null (the tests and the form's Save).
    /// </summary>
    internal string? SetAbout(string name, string version, string description, string authors, string licence)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        string? refused;
        try
        {
            refused = ModManifestAbout.Write(project.Folder, new ModManifestAbout.About(name, version, description, ModManifestAbout.SplitAuthors(authors), licence));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            refused = e.Message;
        }
        Say([refused is null ? ($"Saved the mod's name, version, description, authors and licence in {Path.Combine(project.Folder, Darklands.Content.ModFolders.ManifestName)}.", WorkshopTheme.Ok)
            : ("Not saved: " + refused, WorkshopTheme.Bad)]);
        ModHasChanged();
        return refused;
    }

    /// <summary>Shows the About form on the page, alone (the tests; the shell shows it on the Overview, <see cref="AboutForm"/>).</summary>
    internal void ShowAbout()
    {
        if (Project is null)
        {
            return;
        }
        OpenBoxes.HandIn(this);
        AboutShown = true;
        _listColumn.IsVisible = false;
        Detail = AboutForm();
    }

    /// <summary>
    /// The About form: the mod's name, version, description, authors and licence, and "Save these" (the Overview's "About this
    /// mod" and <see cref="ShowAbout"/>). Null: no mod open.
    /// </summary>
    internal Control? AboutForm()
    {
        if (Project is not { } project)
        {
            return null;
        }
        var about = ModManifestAbout.Read(project.Folder);
        TextBox Box(string text, string watermark) => new() { Text = text, Watermark = watermark, Padding = new Thickness(6, 3), MinWidth = 420, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
        var name = Box(about.Name, "My first mod");
        var version = Box(about.Version, "1.0.0");
        version.MinWidth = 120;
        var description = Box(about.Description == ModManifestAbout.PlaceholderDescription ? "" : about.Description, ModManifestAbout.PlaceholderDescription);
        description.AcceptsReturn = true;
        description.TextWrapping = TextWrapping.Wrap;
        description.MinHeight = 60;
        description.Width = 520;
        var authors = Box(string.Join(", ", about.Authors), "your name, or several separated by commas");
        var licence = Box(about.Licence, "CC-BY-4.0, MIT, … or empty");
        var why = Words("", 11.5, WorkshopTheme.Bad);
        var save = WorkshopTheme.Primary(new TextBlock { Text = "Save these now" });
        Tips.Set(save, SavedAtOnceWords);
        // the form's boxes, and mod.json as it was when they were filled (a description still the placeholder is an empty box)
        ModManifestAbout.About Typed() => new(name.Text ?? "", version.Text ?? "", description.Text ?? "", ModManifestAbout.SplitAuthors(authors.Text ?? ""), licence.Text ?? "");
        ModManifestAbout.About shown = Typed();
        _aboutTyped = () => ModManifestAbout.Differ(shown, Typed());
        string? SaveAbout()
        {
            var file = ModManifestAbout.Read(project.Folder);
            var (written, asked, known) = ModManifestAbout.Beside(shown, Typed(), file.Description == ModManifestAbout.PlaceholderDescription ? file with { Description = "" } : file);
            if (asked is not null)
            {
                shown = known;
                return asked;
            }
            // (pressed, what is typed is written: the page made again shows it)
            shown = Typed();
            return SetAbout(written.Name, written.Version, written.Description, string.Join(", ", written.Authors), written.Licence);
        }

        save.Click += (_, _) => why.Text = SaveAbout() ?? "";

        var form = new Grid { ColumnDefinitions = new ColumnDefinitions("130,*") };
        var line = 0;
        void Row(string label, Control box, string hint)
        {
            form.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var words = Words(label, 12.5);
            var cell = new StackPanel { Spacing = 2, Children = { box, Words(hint, 11, WorkshopTheme.Faint) } };
            Grid.SetRow(words, line);
            Grid.SetRow(cell, line);
            Grid.SetColumn(cell, 1);
            words.Margin = new Thickness(0, 6, 12, 6);
            cell.Margin = new Thickness(0, 3, 0, 8);
            form.Children.Add(words);
            form.Children.Add(cell);
            line++;
        }
        Row("Name", name, "As players see it.");
        Row("Version", version, "Three numbers, such as 1.0.0: raise it for each release you share.");
        Row("Description", description, "What the mod changes, in a sentence or two: the packed README.txt begins with it.");
        Row("Authors", authors, "Who made it, separated by commas.");
        Row("Licence", licence, "The terms others may share or change it under (a licence's name, such as CC-BY-4.0); empty: none given.");

        var body = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                ShellUi.Explained($"The mod's own words in its mod.json ({project.Id}), as players see them.",
                    "Its id is the folder's name and stays. " + SavedAtOnceWords + " The file's other lines and comments are kept."),
                form,
                new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal,
                    Spacing = 10,
                    Children = { save, new TextBlock { Text = "Saved at once, not with Ctrl+S.", FontSize = 12, Foreground = B(WorkshopTheme.Muted), VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center } },
                },
                why,
            },
        };
        return Panel("About this mod", body);
    }
}
