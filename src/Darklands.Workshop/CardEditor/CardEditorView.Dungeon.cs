using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Darklands.Core.Battles.Dungeons;
using Darklands.Simulation.Mods;
using Darklands.Workshop.Cards;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The form of a dungeon page (docs/MODS.md "Dungeons"): the kind and the size as tiles, the foes and the leader with their figures, the
/// treasure, the object to find, and an example built by the game's own builder and drawn as a plan, with "Another example". Each change
/// is one step of the undo history, as in every other form of the card editor.
/// </summary>
// Not in the original: the Workshop's card editor.
internal sealed partial class CardEditorView
{
    // the example shown for a dungeon whose rooms differ in each game, by card and page; kept while the editor is open
    private readonly Dictionary<(int Card, string Page), int> _examples = [];

    /// <summary>The example shown on a page's form (the tests): the one the page keeps, else the one last asked for.</summary>
    internal int ExampleShown(ModPage page) =>
        CardPhrases.Int(page.Json["dungeon"]?["example"]) ?? _examples.GetValueOrDefault((_card ?? 0, page.Id), 1);

    private Control DungeonEditor(ModPage page)
    {
        var dungeon = page.Json["dungeon"] as JsonObject ?? [];
        var form = new StackPanel { Spacing = 12 };
        form.Children.Add(KindTiles(page, dungeon));
        form.Children.Add(Block("Who is in it", DungeonFoes(page, dungeon)));
        form.Children.Add(Block("Treasure", DungeonLoot(page, dungeon)));
        form.Children.Add(Block("Something to find", DungeonObject(page, dungeon), "An object of your story, which the party can always reach."));
        form.Children.Add(Words(DungeonForm.WonWhen(dungeon), 13, WorkshopTheme.Helper));
        form.Children.Add(Phrase(DungeonForm.AgainPieces(dungeon), (_, value) => SetDungeon(page, now => DungeonForm.With(now, "newEachTime", CardPhrases.Str(value) == "yes"), "Coming back to the dungeon")));
        form.Children.Add(Block("An example", ExampleOf(page, dungeon), "Built by the game itself, seen from above."));
        return form;
    }

    // the dungeon of a page as it is now, changed: one step of the history
    private string? SetDungeon(ModPage page, Func<JsonObject, JsonObject> change, string label) =>
        SetPart(page, null, "dungeon", change(PartNow(page, null, "dungeon") as JsonObject ?? []), $"{label} of page “{page.Id}”");

    // one thing of a list of the dungeon (its foes, its treasure), changed
    private string? SetEntry(ModPage page, string list, int at, Func<JsonObject, JsonObject> change, string label) => SetDungeon(page,
        now => (now[list] as JsonArray)?.ElementAtOrDefault(at) is JsonObject entry ? DungeonForm.WithEntry(now, list, at, change(entry)) : now, label);

    // a copy of a thing with one field set
    private static JsonObject WithField(JsonObject thing, string field, JsonNode? value)
    {
        var changed = (JsonObject)thing.DeepClone();
        changed[field] = value?.DeepClone();
        return changed;
    }

    // ---- kind and size ----

    private Control KindTiles(ModPage page, JsonObject dungeon)
    {
        var kinds = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var (value, name, says, picture) in DungeonForm.Kinds)
        {
            var face = _preview.GamePicture(JsonValue.Create(picture), 128) is { } drawn
                ? (Control)new Image { Source = Bitmap(drawn), Width = 128, Height = 80, Stretch = Stretch.Uniform }
                : Placeholder(128, 80, name);
            kinds.Children.Add(PictureChip(face, name, says, DungeonForm.Kind(dungeon) == value, () => SetDungeon(page, now => DungeonForm.With(now, "kind", value), "Kind of dungeon")));
        }
        var sizes = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var (value, name, says) in DungeonForm.Sizes(DungeonForm.Kind(dungeon)))
        {
            sizes.Children.Add(SizeTile(name, says, DungeonForm.Size(dungeon) == value, () => SetDungeon(page, now => DungeonForm.With(now, "size", value), "Size of the dungeon")));
        }
        return new StackPanel { Spacing = 6, Children = { kinds, sizes } };
    }

    // a size: its name over what it is, the one in use framed
    private static Button SizeTile(string name, string says, bool current, Action pick)
    {
        var tile = new Button
        {
            Width = 132,
            Padding = new Thickness(10, 6),
            Margin = new Thickness(0, 0, 6, 4),
            CornerRadius = new CornerRadius(6),
            Background = B(WorkshopTheme.Raised),
            BorderBrush = B(current ? WorkshopTheme.Accent : WorkshopTheme.Line2),
            BorderThickness = new Thickness(current ? 2 : 1),
            Content = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = name, FontSize = 13.5, FontWeight = current ? FontWeight.SemiBold : FontWeight.Normal },
                    new TextBlock { Text = says, FontSize = 11.5, Foreground = B(WorkshopTheme.Muted), TextWrapping = TextWrapping.Wrap },
                },
            },
        };
        tile.Click += (_, _) => pick();
        return Tips.Set(tile, $"{name}: {says}.");
    }

    // ---- foes and leader ----

    private Control DungeonFoes(ModPage page, JsonObject dungeon)
    {
        var list = new StackPanel { Spacing = 6 };
        var foes = (dungeon["foes"] as JsonArray ?? []).Select(f => f as JsonObject ?? []).ToList();
        for (var i = 0; i < foes.Count; i++)
        {
            var (at, foe) = (i, foes[i]);
            list.Children.Add(WithFigure(foe["enemy"], Phrase(CardPhrases.FoePieces(foe, _names),
                (field, value) => SetEntry(page, "foes", at, foes => CardPhrases.ChangeFoe(foes, field, value), "Foes"),
                PhraseTools(("✕", foes.Count > 1 ? "Takes these foes out." : "A dungeon has at least one sort of foe.",
                    foes.Count > 1 ? () => SetDungeon(page, now => DungeonForm.WithEntry(now, "foes", at, null), "Foes taken out") : null)))));
        }
        var firstEnemy = _names.Enemies.FirstOrDefault()?.Value ?? "enemy:0";
        var room = foes.Count < DungeonPlan.MaxFoeSorts;
        var add = Small("+ Add foes", room ? $"Adds a sort of foe, at most {Num(DungeonPlan.MaxFoeSorts)}. Each number is how many stand together; a floor shows two sorts." : $"A dungeon has at most {Num(DungeonPlan.MaxFoeSorts)} sorts of foe.",
            () => SetDungeon(page, now => DungeonForm.WithEntry(now, "foes", foes.Count, new JsonObject { ["enemy"] = firstEnemy, ["count"] = 2 }), "Foes added"), room);
        list.Children.Add(Leftmost(add));
        list.Children.Add(Phrase(DungeonForm.GuardPieces(dungeon), (_, value) => SetDungeon(page, now => DungeonForm.With(now, "guard", value), "Guard")));
        if (dungeon["leader"] is JsonObject leader)
        {
            list.Children.Add(Label("Their leader"));
            list.Children.Add(WithFigure(leader["enemy"], Phrase(DungeonForm.LeaderPieces(leader, _names),
                Set,
                PhraseTools(("✕", "Takes the leader out.", () => SetDungeon(page, now => DungeonForm.With(now, "leader", null), "Leader taken out"))))));
            list.Children.Add(Phrase(DungeonForm.LeaderPlacePieces(leader), Set));

            string? Set(string field, JsonNode? value) => SetDungeon(page, now => DungeonForm.With(now, "leader", DungeonForm.ChangeLeader(now["leader"] as JsonObject ?? [], field, value)), "Leader");
        }
        else
        {
            list.Children.Add(Leftmost(Small("+ Add a leader", "One foe above the others, waiting deep inside. The dungeon is won when he is beaten.",
                () => SetDungeon(page, now => DungeonForm.With(now, "leader", new JsonObject { ["enemy"] = firstEnemy, ["quality"] = 3 }), "Leader added"))));
        }
        return list;
    }

    // a foe's line with its figure before it, as the battle draws it
    private DockPanel WithFigure(JsonNode? enemy, Control line)
    {
        const int width = 44, height = 56;
        Control face = Placeholder(width, height, "");
        if (CardPhrases.Str(enemy) is { } id && _project.EnemyNumber(id) is { } type && Bench()?.Figure(type, DungeonBench.Floor) is { } figure)
        {
            var image = new Image { Source = Bitmap(figure), Width = width, Height = height, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
            face = new Border { Width = width, Height = height, Background = B(Color.FromUInt32(DungeonBench.Floor)), CornerRadius = new CornerRadius(4), ClipToBounds = true, Child = image };
        }
        face.Margin = new Thickness(0, 0, 8, 0);
        face.VerticalAlignment = VerticalAlignment.Center;
        line.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(face, Dock.Left);
        return new DockPanel { Children = { face, line } };
    }

    private static Control Leftmost(Control control)
    {
        control.HorizontalAlignment = HorizontalAlignment.Left;
        return control;
    }

    // ---- treasure, and the object to find ----

    private Control DungeonLoot(ModPage page, JsonObject dungeon)
    {
        var list = new StackPanel { Spacing = 4 };
        var chests = DungeonForm.HasChests(dungeon);
        if (chests)
        {
            list.Children.Add(Phrase(DungeonForm.UsualLootPieces(dungeon), (_, value) => SetDungeon(page, now => DungeonForm.With(now, "usualLoot", CardPhrases.Str(value) == "yes"), "Chests")));
        }
        else
        {
            list.Children.Add(Words("A small mine has no chests: the leader carries what you add here, three things at most.", 12.5, WorkshopTheme.Muted));
        }
        var loot = (dungeon["loot"] as JsonArray ?? []).Select(t => t as JsonObject ?? []).ToList();
        for (var i = 0; i < loot.Count; i++)
        {
            var (at, thing) = (i, loot[i]);
            list.Children.Add(Phrase(DungeonForm.LootPieces(thing, _names), (field, value) => SetEntry(page, "loot", at, treasure => WithField(treasure, field, value), "Treasure"), PhraseTools(("✕", "Takes this treasure out.", () => SetDungeon(page, now => DungeonForm.WithEntry(now, "loot", at, null), "Treasure taken out")))));
        }
        var room = loot.Count < (chests ? DungeonPlan.MaxLoot : dungeon["leader"] is null ? 0 : 3);
        list.Children.Add(Leftmost(Small("+ Add treasure", room ? "Adds something to the chests; the game spreads it over them." : chests ? $"A dungeon takes at most {Num(DungeonPlan.MaxLoot)} treasures of yours." : "Add a leader first, to carry it (three things at most).",
            () => SetDungeon(page, now => DungeonForm.WithEntry(now, "loot", loot.Count, new JsonObject { ["item"] = FirstItem, ["count"] = 1 }), "Treasure added"), room)));
        return list;
    }

    private Control DungeonObject(ModPage page, JsonObject dungeon)
    {
        if (dungeon["object"] is not JsonObject)
        {
            var place = DungeonForm.HasChests(dungeon) || dungeon["leader"] is not null;
            return Leftmost(Small("+ Add an object to find", place ? "One thing the party must bring out: in the deepest chest, or carried by the leader." : "A small mine has no chests: add a leader first, to carry it.", () =>
                SetDungeon(page, now => DungeonForm.With(now, "object", new JsonObject { ["item"] = FirstItem }), "Object added"), place));
        }
        return Phrase(DungeonForm.ObjectPieces(dungeon, _names), (field, value) => SetDungeon(page, now =>
        {
            var changed = WithField(now["object"] as JsonObject ?? [], field, value);
            if (field == "in" && CardPhrases.Str(value) == "chest")
            {
                changed.Remove("in");
            }
            return DungeonForm.With(now, "object", changed);
        }, "Object to find"), PhraseTools(("✕", "Takes the object out.", () => SetDungeon(page, now => DungeonForm.With(now, "object", null), "Object taken out"))));
    }

    // what a new line names first: the mod's own item if it has one (the story's object, most likely), else the game's first
    private string FirstItem => (_names.Items.FirstOrDefault(i => !i.Value.StartsWith("item:", StringComparison.Ordinal)) ?? _names.Items.FirstOrDefault())?.Value ?? "item:0";

    // ---- the example ----

    // the game's builders over the player's files, or null when there are none to read
    private DungeonBench? Bench() => _preview.HasGame ? _project.DungeonBench() : null;

    /// <summary>The example of a page's dungeon as the form shows it, or why there is none (the tests).</summary>
    internal (DungeonExample? Example, string Words) Built(ModPage page)
    {
        if (Bench() is not { } bench)
        {
            return (null, "No game folder: the example is built from your game's own files.");
        }
        var (dungeon, why) = _project.ReadDungeon(page.Json);
        if (dungeon is null)
        {
            return (null, "The game cannot read this dungeon yet: " + why);
        }
        return bench.Example(dungeon, ExampleShown(page)) is { } example ? (example, example.Words)
            : (null, "The game finds no way to build this one. In the game the party would find the way in blocked and turn back. Try another example, a larger size or less treasure.");
    }

    /// <summary>"Another example": the next one, kept in the page when its rooms are the same in every game (the button and the tests).</summary>
    internal void AnotherExample(ModPage page)
    {
        var next = ExampleShown(page) % DataDungeon.MaxExample + 1;
        _examples[(_card ?? 0, page.Id)] = next;
        if (page.Json["dungeon"] is JsonObject { } dungeon && dungeon["example"] is not null)
        {
            SetDungeon(page, now => DungeonForm.With(now, "example", next), "Rooms");
        }
        else
        {
            Refresh();
        }
    }

    /// <summary>The widest a floor's plan is shown on the form: two stand side by side.</summary>
    private const int WidestPlan = 184;

    private Control ExampleOf(ModPage page, JsonObject dungeon)
    {
        var panel = new StackPanel { Spacing = 8 };
        var (example, words) = Built(page);
        panel.Children.Add(new DockPanel
        {
            Children =
            {
                Right(Small("Another example", "Builds the next one, with other rooms.", () => AnotherExample(page), Bench() is not null)),
                Words(words, 13, example is null ? WorkshopTheme.Warn : WorkshopTheme.Text),
            },
        });
        if (example is not null)
        {
            var plans = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var floor in example.Floors)
            {
                // a large floor (a mine's) is shown small, two in a row, and whole while the pointer is on it
                var plan = Bitmap(floor.Plan);
                var width = Math.Min(floor.Plan.Width, WidestPlan);
                var image = new Image { Source = plan, Width = width, Height = (double)width * floor.Plan.Height / floor.Plan.Width, Stretch = Stretch.Uniform };
                if (width < floor.Plan.Width)
                {
                    RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.HighQuality);
                    ToolTip.SetTip(image, new Image { Source = plan, Width = floor.Plan.Width, Height = floor.Plan.Height, Stretch = Stretch.None });
                }
                plans.Children.Add(new StackPanel
                {
                    Spacing = 2,
                    Margin = new Thickness(0, 0, 10, 8),
                    Children =
                    {
                        new Border { CornerRadius = new CornerRadius(4), ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Left, Child = image },
                        new TextBlock { Text = floor.Words, FontSize = 12, Foreground = B(WorkshopTheme.Muted), TextWrapping = TextWrapping.Wrap, MaxWidth = Math.Max(150, width) },
                    },
                });
            }
            panel.Children.Add(plans);
            panel.Children.Add(PlanKey(dungeon));
        }
        panel.Children.Add(Phrase(DungeonForm.RoomsPieces(dungeon), (_, value) =>
            SetDungeon(page, now => DungeonForm.With(now, "example", CardPhrases.Str(value) == "shown" ? ExampleShown(page) : null), "Rooms")));
        return panel;
    }

    // what the marks of a plan mean, only those the dungeon can have
    private static WrapPanel PlanKey(JsonObject dungeon)
    {
        var key = new WrapPanel { Orientation = Orientation.Horizontal };
        void Mark(uint colour, string words) => key.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Margin = new Thickness(0, 0, 12, 2),
            Children =
            {
                new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(2), Background = B(Color.FromUInt32(colour)), VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = words, FontSize = 12, Foreground = B(WorkshopTheme.Muted) },
            },
        });
        Mark(DungeonBench.Way, "the way in and out");
        Mark(DungeonBench.Foe, "foes");
        if (dungeon["leader"] is not null)
        {
            Mark(DungeonBench.Leader, "the leader");
        }
        if (DungeonForm.HasChests(dungeon))
        {
            Mark(DungeonBench.Chest, "a chest");
        }
        if (dungeon["object"] is not null && !DungeonForm.ObjectOnLeader(dungeon))
        {
            Mark(DungeonBench.Object, "the object, in its chest");
        }
        Mark(DungeonBench.Stairs, "stairs");
        Mark(DungeonBench.Door, "a door");
        return key;
    }
}
