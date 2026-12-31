using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Darklands.Core.Rules;
using Darklands.Simulation.Mods;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The companions on the Quests and state page (docs/MODS.md "Companions"): who may join the party, each with a form of its own: the names, a
/// woman or a man, the figure in battle as a picture, the age, the attributes and the skills. What the author leaves alone is the game's own,
/// and shown so. Every change is one word of the companion in mod.json and one step of the history (<see cref="CompanionEdits"/>).
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsView
{
    // the companion whose form is open (null: the first; "": none)
    private string? _openCompanion;

    // the figures' pictures from the player's files, read once
    private CompanionFigures? _figures;
    private bool _figuresRead;

    /// <summary>
    /// Opens the form of companion <paramref name="id"/>, the others folded (a click on its heading, the card editor's Open link, the tests).
    /// </summary>
    internal void OpenCompanion(string id)
    {
        _openCompanion = id;
        ShowModState();
        if (_companionShown is { } shown)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => shown.BringIntoView());
        }
    }

    // the heading of the companion whose form is open
    private Control? _companionShown;

    private Control CompanionsPanel(RecordsProject project, IReadOnlyList<string> uses)
    {
        _companionShown = null;
        var companions = CompanionEdits.All(project.Story);
        var body = new StackPanel { Spacing = 12 };
        body.Children.Add(Words("People of the mod who may join the party for a time. A card lets them join with the effect “Somebody joins the party for a time”, and "
            + "a choice, a place or a ship can ask whether one of them is with the party (“A companion is with the party”).", 12, WorkshopTheme.Muted));
        var why = new TextBlock { FontSize = 12, Foreground = B(WorkshopTheme.Bad), TextWrapping = TextWrapping.Wrap, IsVisible = false };
        var open = _openCompanion ?? companions.FirstOrDefault().Id;
        foreach (var (id, json) in companions)
        {
            body.Children.Add(CompanionForm(project, id, json, id == open, uses, why));
        }
        body.Children.Add(NewCompanion(project, why));
        body.Children.Add(why);
        return Panel("Companions", body, Counted.Of(companions.Count, "companion"));
    }

    // "the name" and a button: a companion as the game would make him, to be described in the form that opens
    private WrapPanel NewCompanion(RecordsProject project, TextBlock why)
    {
        var name = new TextBox { Width = 220, Padding = new Thickness(6, 3), Watermark = "Anna of the Mill", MaxLength = Companions.MaxName };
        AutomationProperties.SetName(name, "The new companion's name");
        ToolTip.SetTip(name, "The full name of somebody new who may join the party.");
        void Make()
        {
            var id = "";
            var refused = project.EditStory(s => CompanionEdits.Add(s, name.Text ?? "", null, out id));
            if (refused is null)
            {
                _openCompanion = id;
            }
            Change(refused, why);
        }
        name.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                Make();
                e.Handled = true;
            }
        };
        var make = WorkshopTheme.Outline(new TextBlock { Text = "+ Add a companion" });
        make.Click += (_, _) => Make();
        Tips.Set(make, "Adds somebody of this name to the mod, as able as those the game itself lets join, and opens the form to say more.");
        return FormLine(name, make);
    }

    // a companion's heading (a click opens or folds it) and, when it is open, the form
    private StackPanel CompanionForm(RecordsProject project, string id, JsonObject json, bool open, IReadOnlyList<string> uses, TextBlock why)
    {
        var form = new StackPanel { Spacing = 4 };
        var name = CompanionEdits.NameOf(id, json);
        var heading = WorkshopTheme.Ghost(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                WorkshopIcons.Make(open ? "chevron-down" : "chevron-right", 13),
                new TextBlock { Text = name, FontSize = 16, FontWeight = FontWeight.SemiBold },
                Code(id),
            },
        });
        Tips.Set(heading, open ? "Folds this companion's form." : "Opens this companion's form.");
        heading.Click += (_, _) => OpenCompanion(open ? "" : id);
        form.Children.Add(heading);
        if (!open)
        {
            return form;
        }
        _companionShown = heading;
        // written by hand, or put right only in part so far
        if (CompanionEdits.Wrong(id, json) is { } wrong)
        {
            form.Children.Add(Words(wrong, 12.5, WorkshopTheme.Warn));
        }
        string? Edit(string key, JsonNode? value) => project.EditStory(s => CompanionEdits.Set(s, id, key, value));

        var full = QuestBox(CardPhrases.Str(json["name"]) ?? "", $"The full name, at most {Num(Companions.MaxName)} letters. Press Enter to keep it.", 220, why,
            text => Edit("name", text.Trim()), CardPhrases.Str(json["name"]) ?? "");
        full.MaxLength = Companions.MaxName;
        var given = CardPhrases.Str(json["shortName"]) ?? "";
        var brief = QuestBox(given, $"The name on the party's list, at most {Num(Companions.MaxShortName)} letters. Left empty, it is the first letters of the full one.", 110, why,
            text => Edit("shortName", text.Trim() is { Length: > 0 } written ? written : null), given);
        (brief.MaxLength, brief.Watermark) = (Companions.MaxShortName, CompanionEdits.ShortOf(name));
        AutomationProperties.SetName(full, "Full name");
        AutomationProperties.SetName(brief, "Short name");
        form.Children.Add(FormRow("Name", FormLine(full, FormWords("on the party's list"), brief)));
        var woman = CompanionEdits.IsWoman(json);
        form.Children.Add(FormRow("Woman or man", FormLine(
            Round("a woman", woman, () => Change(Edit("woman", true), why)),
            Round("a man", !woman, () => Change(Edit("woman", null), why)))));
        form.Children.Add(FormRow("In battle", FigureChips(json, figure => Change(Edit("figure", figure), why))));
        form.Children.Add(FormRow("Age", FormLine(FormNumber(CardPhrases.Int(json["age"]) ?? Companions.DefaultAge, (Companions.LeastAge, Companions.MostAge), age =>
            Change(Edit("age", age == Companions.DefaultAge ? null : age), why)), FormWords("years"))));
        form.Children.Add(Rule());
        form.Children.Add(Words("The numbers in grey are the game's own, those of the people it lets join itself. Write another number to set it; empty the box to have the game's again.",
            12, WorkshopTheme.Muted));
        form.Children.Add(AbilityRow(project, id, "Attributes", "attributes", CardPhrases.Attributes, PartyRules.HiredAttributes, i => (1, ModFolder.MostOfAnAttribute[i]), why));
        form.Children.Add(AbilityRow(project, id, "Skills", "skills", CardPhrases.Skills, PartyRules.HiredSkills, _ => (0, ModFolder.MostOfASkill), why));
        form.Children.Add(Rule());
        form.Children.Add(FormRow("In the story", CompanionUses(project, id, json, uses)));
        var remove = WorkshopTheme.Ghost(new TextBlock { Text = "✕ Take this companion out", FontSize = 13 });
        remove.HorizontalAlignment = HorizontalAlignment.Left;
        remove.Click += (_, _) => Change(project.EditStory(s => CompanionEdits.Remove(s, id, CompanionEdits.NamedIn(s, project.CardJson, id))), why);
        Tips.Set(remove, "Takes the companion out of the mod. Refused while something in the mod names it, and it says where. Ctrl+Z puts it back.");
        form.Children.Add(remove);
        return form;
    }

    // the four figures as pictures with their words under them, the chosen one lit
    private WrapPanel FigureChips(JsonObject json, Action<JsonNode?> choose)
    {
        if (!_figuresRead)
        {
            (_figuresRead, _figures) = (true, CompanionFigures.From(Project!.Game.Files));
        }
        var chips = new WrapPanel { Orientation = Orientation.Horizontal };
        var chosen = CompanionEdits.FigureOf(json);
        var own = CompanionEdits.IsWoman(json) ? Companions.Woman : Companions.Man;
        foreach (var (figure, words) in CompanionFigures.Offered)
        {
            var on = figure == chosen;
            var shown = new StackPanel { Spacing = 2 };
            if (_figures?.Of(figure) is { } picture)
            {
                var image = new Image { Source = picture, Width = 2 * picture.PixelSize.Width, Height = 2 * picture.PixelSize.Height, Stretch = Stretch.Fill };
                RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
                shown.Children.Add(image);
            }
            shown.Children.Add(new TextBlock { Text = words, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center });
            var chip = new ToggleButton
            {
                Content = shown, IsChecked = on, Tag = figure, Padding = new Thickness(6, 4), Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(2), BorderBrush = B(on ? WorkshopTheme.Accent : WorkshopTheme.Line2), Background = on ? B(WorkshopTheme.AccentSoft) : Brushes.Transparent,
            };
            AutomationProperties.SetName(chip, words);
            // the figure a woman or a man has anyway is not written
            chip.Click += (_, _) => choose(figure == own ? null : JsonValue.Create(figure));
            chips.Children.Add(Tips.Set(chip, $"In battle the companion looks like {words} of the game's. The picture comes from the player's own game."));
        }
        return chips;
    }

    // every attribute or skill with its number: a bar for the eye, a box to write in. A number kept changes its own row only, so that one can
    // go from box to box with Tab
    private Grid AbilityRow(RecordsProject project, string id, string label, string list, IReadOnlyList<HelpOption> abilities, IReadOnlyList<int> own,
        Func<int, (int Least, int Most)> limits, TextBlock why)
    {
        var rows = new WrapPanel { Orientation = Orientation.Horizontal };
        for (var i = 0; i < abilities.Count; i++)
        {
            var (ability, words, usual, limit) = (abilities[i].Value, abilities[i].Words, own[i], limits(i));
            int? Written() => CardPhrases.Int(((project.Story[CompanionEdits.Key] as JsonObject)?[id]?[list] as JsonObject)?[ability]);
            const double Length = 36;
            var bar = new Border { Height = 5, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left };
            var box = new TextBox { Width = 44, MinWidth = 0, Padding = new Thickness(4, 2), FontSize = 13, HorizontalContentAlignment = HorizontalAlignment.Center, Watermark = Num(usual) };
            AutomationProperties.SetName(box, words);
            void Look()
            {
                var written = Written();
                box.Text = written is int n ? Num(n) : "";
                bar.Width = Length * Math.Clamp(written ?? usual, 0, limit.Most) / limit.Most;
                bar.Background = B(written is null ? WorkshopTheme.Line2 : WorkshopTheme.Accent);
            }
            Look();
            ToolTip.SetTip(box, $"{words}: {Num(limit.Least)} to {Num(limit.Most)}; the game's own is {Num(usual)}. Press Enter to keep the number.");
            OnKept(box, () => Written() is int n ? Num(n) : "", text =>
            {
                int? wanted = text.Length == 0 ? null : int.TryParse(text, out var n) ? n : -1;
                var refused = project.EditStory(s => CompanionEdits.SetAbility(s, id, list, ability, wanted));
                (why.Text, why.IsVisible) = (refused ?? "", refused is not null);
                Look();
                if (refused is null)
                {
                    ModHasChanged();
                }
            });
            // (no room for the "Enter" of the wider boxes: the frame of the box says that it is being written in)
            box.InnerRightContent = null;
            rows.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Margin = new Thickness(0, 0, 10, 3),
                Children =
                {
                    new TextBlock { Text = words, FontSize = 13, Width = 108, VerticalAlignment = VerticalAlignment.Center },
                    new Border { Width = Length, Height = 5, CornerRadius = new CornerRadius(2), Background = B(WorkshopTheme.Raised), Child = bar, VerticalAlignment = VerticalAlignment.Center },
                    box,
                },
            });
        }
        return FormRow(label, rows);
    }

    // the card lines that let the companion join or go, or how to make one
    private static StackPanel CompanionUses(RecordsProject project, string id, JsonObject json, IReadOnlyList<string> uses)
    {
        var lines = new StackPanel { Spacing = 2 };
        var who = $"{CompanionEdits.NameOf(id, json)} ({CompanionEdits.ShortNameOf(id, json)})";
        foreach (var line in uses.Where(u => u.Contains(who, StringComparison.Ordinal)))
        {
            lines.Children.Add(Words(line, 11.5, WorkshopTheme.Muted));
        }
        if (lines.Children.Count == 0)
        {
            var named = CompanionEdits.NamedIn(project.Story, project.CardJson, id);
            lines.Children.Add(named.Count > 0
                ? Words($"Named in {StoryNames.Listed(named)}.", 12, WorkshopTheme.Muted)
                : Words("No card lets this companion join yet. In the card editor, open a choice, then Add an effect › Somebody joins the party for a time, and pick the name.",
                    12, WorkshopTheme.Warn));
        }
        return lines;
    }
}
