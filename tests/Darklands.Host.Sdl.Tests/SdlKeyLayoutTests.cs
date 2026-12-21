using System.Runtime.InteropServices;
using Darklands.Platform;

namespace Darklands.Host.Sdl.Tests;

/// <summary>
/// '+' and '-' reach the game as the original's words on every keyboard layout. SDL3's key events give the layout's unshifted key
/// (SDL_KEYCODE_OPTIONS "none"), so with Shift the host looks the shifted character up in the layout: AZERTY's '=' key gives '+'
/// (it gave '=' before, and '+' never arrived), its '&amp;' key '1'; the keypad's minus and plus give 4A2Dh and 4E2Bh (they gave nothing).
/// The table holds what SDL3 reports for each layout (measured: the French, German and US layouts loaded, SDL_GetKeyFromScancode).
/// </summary>
[Collection("SDL")] // SDL is not thread-safe: its tests run one at a time
public sealed class SdlKeyLayoutTests
{
    private const int Shift = SdlNative.KeyModLeftShift;

    // (layout, SDL scancode, the event's key, the layout's key with Shift, Shift held, the game key)
    public static TheoryData<string, int, int, int, bool, int> Presses() => new()
    {
        // French AZERTY: '+' is Shift with the '=' key (the US '=' place), '-' the '6' key, the digits Shift with the top row
        { "fr", 46, '=', '+', true, 0x0D2B },
        { "fr", 46, '=', '+', false, 0x0D3D },
        { "fr", 35, '-', '6', false, 0x0C2D },
        { "fr", 35, '-', '6', true, 0x0736 },
        { "fr", 30, '&', '1', true, 0x0231 },
        { "fr", 30, '&', '1', false, '&' },
        { "fr", 4, 'q', 'Q', true, 0x1051 },
        // German QWERTZ: '+' its own key (the US ']' place), '-' the US '/' place
        { "de", 48, '+', '*', false, 0x0D2B },
        { "de", 56, '-', '_', false, 0x0C2D },
        { "de", 30, '1', '!', true, 0x0231 },
        // US QWERTY: '+' is Shift with '=', '-' its own key; Shift with '-' is '_' as under DOS
        { "us", 46, '=', '+', true, 0x0D2B },
        { "us", 46, '=', '+', false, 0x0D3D },
        { "us", 45, '-', '_', false, 0x0C2D },
        { "us", 45, '-', '_', true, '_' },
        { "us", 4, 'a', 'A', true, 0x1E41 },
        { "us", 4, 'a', 'A', false, 0x1E61 },
        // the keypad's minus and plus on every layout (SDL's keypad keycodes)
        { "fr", 86, 0x40000056, 0x40000056, false, 0x4A2D },
        { "fr", 87, 0x40000057, 0x40000057, false, 0x4E2B },
        { "us", 87, 0x40000057, 0x40000057, true, 0x4E2B },
    };

    [Theory]
    [MemberData(nameof(Presses))]
    public void APressGivesTheGameTheLayoutsCharacter(string layout, int scancode, int key, int shifted, bool shift, int expected)
    {
        Assert.False(string.IsNullOrEmpty(layout));
        Assert.Equal(expected, SdlKeyMap.ToGameKey(scancode, key, shift ? Shift : 0, shift ? shifted : 0));
    }

    [Fact]
    public void AltWithTheKeypadsPlusOrMinusCarriesNoCharacter()
    {
        Assert.Equal(0x4E00, SdlKeyMap.ToGameKey(87, 0x40000057, 0x0100, 0));
        Assert.Equal(0x4A00, SdlKeyMap.ToGameKey(86, 0x40000056, 0x0100, 0));
    }

    // (SDL scancode, the event's key in a non-Latin or accented layout, the layout's key with Shift, Shift held, Alt held, the game key)
    // simulated SDL key events (GitHub issue 20): the system's layout is not changed
    public static TheoryData<int, int, int, bool, bool, int> NonLatinPresses() => new()
    {
        // Russian ЙЦУКЕН: the US 'A' key gives 'ф', the 'Q' key 'й', the 'C' key 'с'; the game gets the US letter of the place
        { 4, 'ф', 'Ф', false, false, 0x1E61 },     // a
        { 4, 'ф', 'Ф', true, false, 0x1E41 },      // A
        { 20, 'й', 'Й', false, false, 0x1071 },    // q
        { 6, 'с', 'С', false, false, 0x2E63 },     // c
        { 6, 'с', 'С', false, true, 0x2E00 },      // Alt-C: the Alt key carries no character
        { 16, 'ь', 'Ь', false, true, 0x3200 },     // Alt-M
        // Greek: the 'S' key gives 'σ'
        { 22, 'σ', 'Σ', false, false, 0x1F73 },
        // French AZERTY's digit row: 'é' on the US '2' key gives '2' with or without Shift (it gave nothing)
        { 31, 'é', '2', true, false, 0x0332 },
        { 31, 'é', '2', false, false, 0x0332 },
        { 39, 'à', '0', true, false, 0x0B30 },
    };

    [Theory]
    [MemberData(nameof(NonLatinPresses))]
    public void ANonLatinKeyGivesTheUsLetterOrDigitOfItsPlace(int scancode, int key, int shifted, bool shift, bool alt, int expected)
    {
        var mod = (shift ? Shift : 0) | (alt ? 0x0100 : 0);
        Assert.Equal(expected, SdlKeyMap.ToGameKey(scancode, key, mod, shift ? shifted : 0));
    }

    [Fact]
    public void WhileTheNameBoxTakesTypedLettersTheyComeAsTextNotAsUsLetters()
    {
        // Russian 'ф' on the 'A' key: no BIOS key (its letter comes as SDL's text), with or without Shift
        Assert.Equal(Keys.None, SdlKeyMap.ToGameKey(4, 'ф', 0, 0, unicodeTyping: true));
        Assert.Equal(Keys.None, SdlKeyMap.ToGameKey(4, 'ф', Shift, 'Ф', unicodeTyping: true));
        // the box's own keys and a Latin layout's letters stay BIOS words: Enter, Backspace, 'a'
        Assert.Equal(Keys.Enter, SdlKeyMap.ToGameKey(40, 0x0D, 0, 0, unicodeTyping: true));
        Assert.Equal(Keys.Backspace, SdlKeyMap.ToGameKey(42, 0x08, 0, 0, unicodeTyping: true));
        Assert.Equal(0x1E61, SdlKeyMap.ToGameKey(4, 'a', 0, 0, unicodeTyping: true));
        // Alt with a Cyrillic key is still the hot key of its place
        Assert.Equal(0x2E00, SdlKeyMap.ToGameKey(6, 'с', 0x0100, 0, unicodeTyping: true));
        // without the box: the US letter, as everywhere
        Assert.Equal(0x1E61, SdlKeyMap.ToGameKey(4, 'ф', 0, 0, unicodeTyping: false));
        // SDL's text: each letter outside ASCII a typed key, ASCII none (its key gave it)
        Assert.Equal([Keys.Typed('Ф'), Keys.Typed('ё')], SdlKeyMap.TypedKeys("Фaё"));
        Assert.Empty(SdlKeyMap.TypedKeys("abc"));
        // a typed key is no character of the BIOS's: never a hot key elsewhere
        Assert.True(Keys.IsTyped(Keys.Typed('ф')));
        Assert.Equal('ф', Keys.TypedCharacter(Keys.Typed('ф')));
        Assert.Equal('\0', Keys.CharacterOf(Keys.Typed('ф')));
        Assert.False(Keys.IsTyped(Keys.Enter));
    }

    [Fact]
    public void ANonLatinKeyThatIsNeitherLetterNorDigitGivesNothing()
    {
        // the Russian layout's 'х' on the US '[' key (scancode 47): no US letter or digit there, so no key, as before
        Assert.Equal(Keys.None, SdlKeyMap.ToGameKey(47, 'х', 0, 0));
        // a Latin layout's own keys are unchanged: US 'z' (scancode 29)
        Assert.Equal(0x2C7A, SdlKeyMap.ToGameKey(29, 'z', 0, 0));
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadKeyboardLayout(string id, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr ActivateKeyboardLayout(IntPtr hkl, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint thread);

    /// <summary>
    /// The real SDL3 keymap of each layout (Windows: the layout loaded for this thread only, the thread's own layout put back after): the
    /// '+' and '-' keys of the layout, through the host's lookup, give the original's words.
    /// </summary>
    [Theory]
    [InlineData("0000040C", 46, true, 35, false)]   // French AZERTY: Shift+'=' key, the '6' key
    [InlineData("00000407", 48, false, 56, false)]  // German QWERTZ: the '+' key, the '-' key
    [InlineData("00000409", 46, true, 45, false)]   // US QWERTY: Shift+'=' key, the '-' key
    public void TheLayoutsPlusAndMinusKeysGiveTheOriginalsWords(string layout, int plusKey, bool plusShift, int minusKey, bool minusShift)
    {
        var bundled = Path.Combine(AppContext.BaseDirectory, "SDL3.dll");
        var library = File.Exists(bundled) ? bundled : LocalPaths.Get("sdl", "DARKLANDS_SDL3_PATH");
        if (!OperatingSystem.IsWindows() || library is null || !File.Exists(library))
        {
            return;
        }
        var before = GetKeyboardLayout(0);
        var hkl = LoadKeyboardLayout(layout, 0);
        if (hkl == IntPtr.Zero)
        {
            return;
        }
        ActivateKeyboardLayout(hkl, 0);
        try
        {
            SdlNative.ConfigureLibrary(library);
            SdlNative.SDL_SetHint(SdlNative.HintKeycodeOptions, "none");
            Assert.True(SdlNative.SDL_Init(SdlNative.InitVideo));
            try
            {
                int Press(int scancode, bool shift)
                {
                    var mod = shift ? Shift : 0;
                    var key = SdlNative.SDL_GetKeyFromScancode(scancode, (ushort)mod, true);
                    var shifted = shift ? SdlNative.SDL_GetKeyFromScancode(scancode, Shift, false) : 0;
                    return SdlKeyMap.ToGameKey(scancode, key, mod, shifted);
                }
                Assert.Equal('+', Keys.CharacterOf(Press(plusKey, plusShift)));
                Assert.Equal('-', Keys.CharacterOf(Press(minusKey, minusShift)));
                Assert.Equal(0x0C2D, Press(minusKey, minusShift));
                Assert.Equal(0x4E2B, Press(87, false));
                Assert.Equal(0x4A2D, Press(86, false));
            }
            finally
            {
                SdlNative.SDL_Quit();
            }
        }
        finally
        {
            ActivateKeyboardLayout(before, 0);
        }
    }
}
