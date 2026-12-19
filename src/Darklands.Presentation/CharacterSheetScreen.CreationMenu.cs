using Darklands.Core;

namespace Darklands.Presentation;

/// <summary>The character sheet opened from the "Create a new party" menu (CharacterCreationScreen.MemberSheet).</summary>
public sealed partial class CharacterSheetScreen
{
    /// <summary>
    /// The player's rules when the sheet is opened from the "Create a new party" menu; null when it is opened in a game.
    /// The menu's sheet works on a game of its own that keeps the 1992 rules (CharacterCreationScreen.SheetState), so the
    /// player's rules come here. With <see cref="OriginalBehaviour.FixNoGivesAtCreation"/> on (the Fixed and Restored rules)
    /// the sheet gives nothing on the menu, which ends the gear trick (a kit given away there came back each time its owner
    /// was deleted from the party and added again). The rule itself is in <see cref="Simulation.SheetSession"/>.
    /// </summary>
    public OriginalBehaviour? CreationMenu
    {
        get => _s.CreationMenu;
        set => _s.CreationMenu = value;
    }
}
