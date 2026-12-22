using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

// What the "Changed" list says when the mod changes none of the game's records of the kind shown (CARDS-10).
internal sealed partial class RecordsView
{
    /// <summary>
    /// The words of an empty "Changed" list: the mod changes none of the game's records of this kind, and, when it adds new ones of its own
    /// (<paramref name="added"/> of them, called <paramref name="addedWords"/>, "new items"), that it does, so the modder does not look
    /// for them here. A mod that changes no existing record is normal: its own records are listed under "New in this mod".
    /// </summary>
    internal static string NoChangesWords(string kindTitle, int added, string addedWords) =>
        $"The mod changes none of the game's {kindTitle.ToLowerInvariant()}." + (added > 0
            ? $" It adds {added.ToString(System.Globalization.CultureInfo.InvariantCulture)} new {addedWords} of its own, listed under New in this mod."
            : " All lists the game's, to change one.");

    /// <summary>How many new records of the kind shown the mod holds, and the key of the sidebar part that lists them (null: the kind has none).</summary>
    internal (int Count, string? Key, string Words) NewOfKind()
    {
        if (Project is not { } project || ShellPart.NewKeyOf(_kind.Word) is not { } key)
        {
            return (0, null, "");
        }
        var thing = ShellPart.NewThings.First(n => "new:" + n.Word == key);
        return thing.Thing switch
        {
            NewThing.Items => (project.AddedItems.Count, key, project.AddedItems.Count == 1 ? "item" : "items"),
            NewThing.Saints => (project.AddedSaints.Count, key, project.AddedSaints.Count == 1 ? "saint" : "saints"),
            NewThing.EnemyTypes => (project.AddedEnemies.Count, key, project.AddedEnemies.Count == 1 ? "enemy type" : "enemy types"),
            NewThing.Places => (project.AddedPlaces.Count, key, project.AddedPlaces.Count == 1 ? "place" : "places"),
            _ => (project.AddedPotions.Count, key, project.AddedPotions.Count == 1 ? "potion" : "potions"),
        };
    }

    // the empty list's page: the sentence, and a button that goes to the mod's new records of the kind when it has some
    private Control NoChangesPanel()
    {
        var (added, key, words) = NewOfKind();
        var panel = new StackPanel { Spacing = 8, Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        panel.Children.Add(Words(NoChangesWords(_kind.Title, added, words), 13, WorkshopTheme.Muted));
        if (added > 0 && key is not null)
        {
            var go = WorkshopTheme.Outline(new TextBlock { Text = $"See the {added.ToString(System.Globalization.CultureInfo.InvariantCulture)} new {words}", FontSize = 13 });
            go.HorizontalAlignment = HorizontalAlignment.Left;
            go.Click += (_, _) => Navigate?.Invoke(key);
            Tips.Set(go, "Opens the mod's own new records of this kind, under New in this mod.");
            panel.Children.Add(go);
        }
        return panel;
    }
}
