using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The $-words of a box of words (docs/MODS.md "Texts", "Quest details"), the same for a page's text, a choice and a line on a menu:
/// under the box what each word it uses says, or what its quest still lacks; and buttons that put in the words of every quest of the mod.
/// </summary>
internal sealed partial class CardEditorView
{
    // what the $-words in the box say, followed as the modder types; empty for a box without one
    private StackPanel WordsUsed(TextBox box, ModPage? page)
    {
        var used = new StackPanel { Spacing = 2 };
        string? shown = null;
        void Fill()
        {
            var words = CardWords.UsedVariables(box.Text ?? "");
            var now = string.Join(' ', words);
            if (now == shown)
            {
                return;
            }
            shown = now;
            used.Children.Clear();
            var late = new HashSet<string>(StringComparer.Ordinal);
            foreach (var word in words)
            {
                used.Children.Add(WordUsed(word));
                // the page's own "do" runs after its text is read: a quest it starts has no details yet when the text names them
                if (page is not null && _names.Quests.FirstOrDefault(q => q.Words.Any(w => w.Word == word)) is { } quest
                    && CardEdits.StartsQuests(page.Effects).Contains(quest.Id) && late.Add(quest.Id))
                {
                    used.Children.Add(StartsTooLate(page, quest));
                }
            }
            used.IsVisible = used.Children.Count > 0;
        }
        box.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty)
            {
                Fill();
            }
        };
        Fill();
        return used;
    }

    /// <summary>The button that moves a quest's start into the way before the page (<see cref="CardEdits.StartQuestBefore"/>).</summary>
    internal const string StartBeforeWords = "Start it in the choice before";

    // why the quest's words say nothing on this page yet, and the button that mends it
    private StackPanel StartsTooLate(ModPage page, QuestName quest)
    {
        var move = Small(StartBeforeWords, "Takes “Start a quest” out of this page and puts it, with its deadline and journal entry, into every choice or page of text that leads here. Ctrl+Z puts it back.",
            () => StartBefore(page.Index, quest.Id));
        move.HorizontalAlignment = HorizontalAlignment.Left;
        return new StackPanel
        {
            Spacing = 4,
            Children =
            {
                Words($"This page starts the quest “{quest.Title}”, but only after its text is read: the first time, the text says “someone” or “a place” instead of the quest's details.", 12.5, WorkshopTheme.Warn),
                move,
            },
        };
    }

    /// <summary>Moves the start of <paramref name="quest"/> before the page; returns why it was refused (shown over the board too), or null.</summary>
    internal string? StartBefore(int page, string quest) => Edit(c => CardEdits.StartQuestBefore(c, page, quest));

    // one $-word explained: what the game writes for it, what its quest lacks, or that the editor does not know it
    private TextBlock WordUsed(string word)
    {
        if (CardWords.Says(word, _names.Quests) is { } says)
        {
            return Words($"{word}: {says} (shown as “{CardWords.WithExamples(word, _names.Quests)}” in the preview).", 12.5, WorkshopTheme.Muted);
        }
        return Words(CardWords.Missing(word, _names.Quests) is var (quest, lacks)
            ? $"{word}: the quest “{quest.Title}” {lacks}. Give it one under Story › Quests and state; until then the player sees the word as written."
            : $"{word}: not a word the editor knows; the game may still know it (docs/MODS.md, Texts), else it is shown as written.", 12.5, WorkshopTheme.Warn);
    }

    // a button that puts a $-word in the box where its cursor is; the text is kept at once, or when the box is left
    private static Button WordChip(TextBox box, string word, string shown, string says, bool atOnce)
    {
        var label = new TextBlock { Text = shown, FontSize = 12 };
        if (shown == word)
        {
            label.FontFamily = Mono;
        }
        var chip = WorkshopTheme.Ghost(label);
        chip.Padding = new Thickness(6, 2);
        // the box keeps the keyboard, so nothing typed there is kept (and the drawer drawn again) before the word is in
        chip.Focusable = false;
        chip.Click += (_, _) =>
        {
            // (what is typed in another box is kept first, which may draw the drawer again)
            if (TopLevel.GetTopLevel(box) is { } window)
            {
                OpenBoxes.HandIn(window, but: box);
            }
            var now = OpenBoxes.Now(box);
            RecordsView.PutWord(now, word);
            if (atOnce)
            {
                OpenBoxes.KeepNow(now);
            }
        };
        return Tips.Set(chip, $"Puts {word} in the text where the cursor is: the game writes {says} in its place.");
    }

    // a row of word buttons for each quest of the mod, and what each quest could still have
    private StackPanel QuestWordRows(TextBox box, bool atOnce)
    {
        var rows = new StackPanel { Spacing = 6 };
        foreach (var quest in _names.Quests)
        {
            var own = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var word in quest.Words)
            {
                own.Children.Add(WordChip(box, word.Word, word.Button, word.Says, atOnce));
            }
            rows.Children.Add(Label($"Put in, from the quest “{quest.Title}”"));
            rows.Children.Add(own);
            if (MissingWords(quest) is { } missing)
            {
                rows.Children.Add(Words(missing, 12, WorkshopTheme.Helper));
            }
        }
        return rows;
    }

    /// <summary>
    /// What a quest's words could still say once it has the details ("Once the quest has them …"), or null when it has all.
    /// <paramref name="where"/> says where to add them, or is empty on that page itself.
    /// </summary>
    internal static string? MissingWords(QuestName quest, string where = " (Story › Quests and state)") => quest.Missing.Count == 0 ? null
        : $"Once the quest has them{where}, also: {string.Join(", ", quest.Missing.Select(w => w.Button))}.";

    // the same rows folded under a small button, for the one-line boxes (a choice, a line on a menu); null without a quest
    private StackPanel? FoldedQuestWords(TextBox box, bool atOnce)
    {
        if (_names.Quests.Count == 0)
        {
            return null;
        }
        var rows = QuestWordRows(box, atOnce);
        rows.IsVisible = false;
        rows.Margin = new Thickness(12, 0, 0, 4);
        var label = new TextBlock { Text = QuestWordsButton, FontSize = 12 };
        var open = WorkshopTheme.Ghost(label);
        open.Padding = new Thickness(6, 2);
        open.HorizontalAlignment = HorizontalAlignment.Left;
        open.Focusable = false;
        open.Click += (_, _) =>
        {
            rows.IsVisible = !rows.IsVisible;
            label.Text = rows.IsVisible ? "Quest words ▴" : QuestWordsButton;
        };
        Tips.Set(open, "Words the game fills in from your quests: who gives one, where it leads, what it promises, the days left.");
        return new StackPanel { Spacing = 4, Children = { open, rows } };
    }

    /// <summary>The button that unfolds the quests' words under a one-line box.</summary>
    internal const string QuestWordsButton = "Quest words ▾";
}
