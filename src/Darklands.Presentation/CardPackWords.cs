using Darklands.Core.Economy;
using Darklands.Localization;

namespace Darklands.Presentation;

/// <summary>
/// The words a translation pack gives the cards' $-words (CardContext's Translation, PackVariable and PackMoney): one place, so the
/// card screen and the quest journal (a telling drawn again in another language, decision QUESTS-Q12) ask the pack alike. Null: the
/// pack has none (or no pack is loaded), and the original's words are used.
/// </summary>
// Not in the original: the 1.1 translations (docs/LOCALISATION.md).
public static class CardPackWords
{
    /// <summary>A pack's words for a text key (a place's, an item's, a word table's entry), or null.</summary>
    public static string? Translation(LanguagePack? pack, string key) =>
        pack is not null && pack.Localizer.IsTranslated(key) ? pack.Localizer.Get(key) : null;

    /// <summary>A pack's own card-text variable (its pronouns in its own forms), or null.</summary>
    public static string? Variable(LanguagePack? pack, string name, bool female) => pack?.Variable(name, female);

    /// <summary>An amount in a pack's money words, or null when the pack does not translate them.</summary>
    public static string? Money(LanguagePack? pack, Money money) =>
        pack is not null && pack.Localizer.IsTranslated(Core.GameTextIds.MoneyFlorins)
            ? MoneyWords.Format(money, (id, args) => pack.Localizer.Get(id, args))
            : null;
}
