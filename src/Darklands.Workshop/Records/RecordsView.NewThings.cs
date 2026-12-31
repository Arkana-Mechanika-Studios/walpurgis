using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's lists of the mod's own new things (the review's split, §5 item 3): the sidebar's "New in this mod" shows the
/// mod's new items, saints, enemy types or potions in the list, apart from the game's records; the page shows the chosen one's form
/// (the block the 1.3.0-beta.1 page stacked under the game's records, RecordsView.NewItems.cs and its siblings), and "New …" at the
/// top of the list shows the form that adds one, with what a new thing of that sort is.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    // the add form shown in place of a new thing (the list's "New item…")
    private bool _adding;

    // the game's record last shown of each kind: the add forms propose it as the new thing's base (the type, saint or formula shown)
    private readonly Dictionary<string, int> _lastShown = [];

    /// <summary>The words of a sort of new things: its list's title, its add button, its search box, its empty list.</summary>
    internal static (string Title, string Add, string Search, string None) NewWords(NewThing thing) => thing switch
    {
        NewThing.Items => ("New items", "New item…", "Search the mod's new items", "The mod adds no item yet. New item… adds one."),
        NewThing.Saints => ("New saints", "New saint…", "Search the mod's new saints", "The mod adds no saint yet. New saint… adds one."),
        NewThing.EnemyTypes => ("New enemy types", "New enemy type…", "Search the mod's new enemy types", "The mod adds no enemy type yet. New enemy type… adds one."),
        NewThing.Places => ("New places", "New place…", "Search the mod's new places", "The mod adds no place yet. New place… adds one."),
        _ => ("New potions", "New potion…", "Search the mod's new potions", "The mod adds no potion yet. New potion… adds one."),
    };

    // the mod's new things of one sort, by id and name
    private IReadOnlyList<(string Id, string Name)> NewOf(NewThing thing) => Project is not { } project ? [] : thing switch
    {
        NewThing.Items => [.. project.AddedItems.Select(i => (i.Id, i.Name))],
        NewThing.Saints => [.. project.AddedSaints.Select(s => (s.Id, s.Name))],
        NewThing.EnemyTypes => [.. project.AddedEnemies.Select(e => (e.Id, e.Name))],
        NewThing.Places => [.. project.AddedPlaces.Select(p => (p.Id, p.Name))],
        _ => [.. project.AddedPotions.Select(p => (p.Id, p.Name))],
    };

    // the list of the mod's new things whose name or id holds the search; <paramref name="choose"/>: the id to show, else the first
    private void ListNew(NewThing thing, string words, string? choose = null)
    {
        var all = NewOf(thing);
        var shown = words.Length == 0 ? all : [.. all.Where(n => n.Name.Contains(words, StringComparison.OrdinalIgnoreCase) || n.Id.Contains(words, StringComparison.OrdinalIgnoreCase))];
        Listed = [];
        ListedNew = [.. shown.Select(n => n.Id)];
        foreach (var (id, name) in shown)
        {
            var mark = _problems.Where(p => p.Place is { } at && at.Part == PartKey && at.NewId == id).OrderByDescending(p => p.Level).FirstOrDefault();
            var row = new DockPanel();
            if (mark is not null)
            {
                var level = ShellUi.LevelMark(mark.Level, 15);
                ToolTip.SetTip(level, mark.Text);
                row.Children.Add(Right(level));
            }
            var names = new StackPanel
            {
                Children =
                {
                    Words(name.Length > 0 ? name : "(no name)", 13.5, wrap: false),
                    new TextBlock { Text = id, FontFamily = Mono, FontSize = 12, Foreground = B(WorkshopTheme.Helper), TextTrimming = TextTrimming.CharacterEllipsis },
                },
            };
            row.Children.Add(names);
            _records.Items.Add(Tips.Set(new ListBoxItem { Content = row, Padding = new Thickness(8, 6) }, Tips.Row(name.Length > 0 ? name : id, 0)));
        }
        _listNote.Text = all.Count == 0 ? NewWords(thing).None : "";
        var at = choose is null ? 0 : Math.Max(0, ListedNew.ToList().IndexOf(choose));
        Relist(() => _records.SelectedIndex = ListedNew.Count > 0 ? at : -1);
        ShowSelected();
    }

    // the new thing chosen: its form (the block of RecordsView.NewItems.cs and its siblings) under its name; after an add or a
    //   removal the list follows first (the thing added chosen)
    private void ShowSelectedNew(NewThing thing)
    {
        var now = NewOf(thing).Select(n => n.Id).ToList();
        var listed = ListedNew;
        if ((_search.Text ?? "").Trim().Length == 0 && !now.SequenceEqual(listed))
        {
            var added = now.FirstOrDefault(id => !listed.Contains(id));
            Relist(_records.Items.Clear);
            ListNew(thing, "", added ?? ShownNewBefore(listed));
            return;
        }
        if (ShownNew is not { } id || Project is not { } project)
        {
            Detail = new StackPanel { Children = { NewHeading(thing), None(NewWords(thing).None) } };
            if (Project is not null && NewOf(thing).Count == 0)
            {
                ShowAdder();
            }
            return;
        }
        if (thing == NewThing.Saints)
        {
            // a new saint's page has its own heading and tabs (SAINTS-1; the review's mock-up 04)
            Detail = NewSaintPage(project.AddedSaints.First(s => s.Id == id));
            return;
        }
        Control block = thing switch
        {
            NewThing.Items => NewItemBlock(project.AddedItems.First(i => i.Id == id)),
            NewThing.EnemyTypes => NewEnemyBlock(project.AddedEnemies.First(e => e.Id == id)),
            NewThing.Places => NewPlaceBlock(project.AddedPlaces.First(p => p.Id == id)),
            _ => NewPotionBlock(project.AddedPotions.First(p => p.Id == id)),
        };
        Detail = new StackPanel { Children = { NewHeading(thing), block } };
    }

    // the new thing shown before a removal, to keep the list's place (null: the first)
    private string? ShownNewBefore(IReadOnlyList<string> listed) =>
        _records.SelectedIndex > 0 && _records.SelectedIndex - 1 < listed.Count ? listed[_records.SelectedIndex - 1] : null;

    // a new thing's page heading: the sort, in a line what such a thing is (the rest on hover)
    private Control NewHeading(NewThing thing) => new StackPanel
    {
        Children =
        {
            new TextBlock { Text = NewWords(thing).Title, FontSize = 24, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 4) },
            thing == NewThing.Places ? ShellUi.Explained("Villages, castles, caves, towns made of your cards: places you put on the travel map, beside the game's own.",
                "The game's own quests never choose them; your cards, quests and spots on the map can. A saved game loads without the mod: the party then stands on the map where the place was.")
            : ShellUi.Explained(thing switch
            {
                NewThing.Items => "A new item says what it is, its kind; a saved game holds the kind's plain game item in its place.",
                NewThing.Saints => "A new saint prays as one of the game's saints, its base, or has help of its own made of the game saints' blocks.",
                NewThing.EnemyTypes => "A new enemy type fights with the sheets of one of the game's types, its base, under the mod's own name and fields.",
                _ => "A new potion is one of the game's potions, its base, with the mod's own name, formula and grades.",
            }, "A saved game holds the base, so the game loads without the mod; the mod's cards give, teach or fight the new thing by its id. "
                + "The form that adds one (New … at the top of the list) says the whole of it."),
        },
    };

    // what a "Remove" button said: gone, or what still names it
    private void Removed(string? refused, string what)
    {
        Say([refused is null ? ($"Removed the new {what}.", WorkshopTheme.Muted) : (refused, WorkshopTheme.Bad)]);
        ModHasChanged();
        ShowSelected();
    }

    /// <summary>Shows the form that adds a new thing of the sort listed (the list's "New …" button; the tests).</summary>
    internal void ShowAdder()
    {
        if (Project is null || ShownThing is not { } thing)
        {
            return;
        }
        var word = ShellPart.NewThings.First(n => n.Thing == thing).Word;
        var proposed = _lastShown.TryGetValue(word, out var last) ? last : 0;
        Relist(() => _records.SelectedIndex = -1);
        _adding = true;
        Detail = thing switch
        {
            NewThing.Items => NewItemsPanel(),
            NewThing.Saints => NewSaintsPanel(proposed),
            NewThing.EnemyTypes => NewEnemiesPanel(proposed),
            NewThing.Places => NewPlacesPanel(),
            _ => NewPotionsPanel(proposed),
        };
        NewThingShown?.Invoke();
    }

    /// <summary>The add form is shown (the tests).</summary>
    internal bool AdderShown => _adding;

    /// <summary>
    /// The new items' saved-game Try (the toolbar's "Try in the game ▾" on the new items): the game's load screen on the Try's saved
    /// games, without the mod (the stand-ins in the pack) or with it (the new items back).
    /// </summary>
    private Control SavedGamesTry()
    {
        var without = WorkshopTheme.Outline(new TextBlock { Text = "Load a saved game without the mod" });
        var with = WorkshopTheme.Outline(new TextBlock { Text = "…with the mod" });
        without.Click += (_, _) => TrySavedGames(withMod: false);
        with.Click += (_, _) => TrySavedGames(withMod: true);
        return Panel("Try in the game", new StackPanel
        {
            Spacing = 8,
            Children =
            {
                ShellUi.Explained("Opens the game's load screen on the Try's saved games.", "Carry a new item (its page's Try), save the game, then load it without the mod (its plain item is in the pack) and with it (the new item is back)."),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { without, with } },
            },
        });
    }
}
