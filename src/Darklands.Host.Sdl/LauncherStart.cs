using Darklands.Launcher;

namespace Darklands.Host.Sdl;

/// <summary>Whether a start of the program opens the launcher (the settings screen) before the game, and why.</summary>
internal static class LauncherStart
{
    /// <summary>
    /// The launcher comes first at every start (Not in the original: since 1.3 there is one program, no "Walpurgis Launcher.exe" beside it).
    /// Null: straight to the game.
    /// </summary>
    /// <param name="never">--no-launcher, or a start that must not stop for it (a translation test, a scenario from the Workshop).</param>
    /// <param name="asked">--setup, or Shift held as the program starts.</param>
    /// <param name="gameFound">The original game's folder is known and holds the game.</param>
    /// <param name="firstRun">No settings file existed before this start.</param>
    /// <param name="skip">The launcher's box "Skip this screen next time" (startup.skipLauncher).</param>
    public static LauncherReason? Reason(bool never, bool asked, bool gameFound, bool firstRun, bool skip) =>
        never ? null
        : asked ? LauncherReason.Asked
        : !gameFound ? LauncherReason.GameNotFound
        : firstRun ? LauncherReason.FirstRun
        : skip ? null
        : LauncherReason.EveryStart;
}
