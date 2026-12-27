using Darklands.Launcher;

namespace Darklands.Host.Sdl.Tests;

/// <summary>When the program opens the launcher before the game (LauncherStart): at every start, unless it is set to be skipped.</summary>
public sealed class LauncherStartTests
{
    [Theory]
    [InlineData(false, false, true, false, false, LauncherReason.EveryStart)]  // an ordinary start
    [InlineData(false, false, true, false, true, null)]                        // the box "Skip this screen next time"
    [InlineData(false, true, true, false, true, LauncherReason.Asked)]         // skipped, but Shift held or --setup
    [InlineData(false, false, false, false, true, LauncherReason.GameNotFound)] // skipped, but no game: it must ask
    [InlineData(false, false, true, true, false, LauncherReason.FirstRun)]
    [InlineData(true, true, false, true, false, null)]                         // --no-launcher, or the Workshop's start
    public void TheLauncherComesFirstUnlessSkipped(bool never, bool asked, bool gameFound, bool firstRun, bool skip, LauncherReason? expected) =>
        Assert.Equal(expected, LauncherStart.Reason(never, asked, gameFound, firstRun, skip));
}
