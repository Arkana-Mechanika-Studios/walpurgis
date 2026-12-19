namespace Darklands.Audio;

/// <summary>
/// The player's two volume settings, Music and Sound effects (sound.musicVolume and sound.effectsVolume, 0..1 here, 0..100 % in the
/// settings file). One object is shared by the game's own sound (<see cref="SynthAudio"/>) and an audio pack's mixer
/// (<see cref="Packs.PackMixer"/>), and may be changed while they play (the in-game settings screen's Sound volumes, Alt-T): the
/// change is heard at once.
/// </summary>
/// <remarks>
/// <para>New code (a host comfort, not part of the 1992 game, which has no volume of its own: only its Music and Sound effects
/// options, on or off). The volumes scale what reaches the sound device and nothing else: the drivers run, take their requests,
/// keep the game timer and answer the game exactly as at 100 %, so the game, its timing, the ticks heard, the recordings and the
/// replays are the same at any volume.</para>
/// <para>What is music and what is a sound effect (decision AUDIO-2): music is what
/// the towns-and-map driver synthesises (the FM chip, the MT-32, the speaker: the game's pieces); sound effects are what the battle
/// driver plays, and every sample of the Sound Blaster (the battle's digitised effects, the opening's clips and the ending's
/// speech). An audio pack's pieces and card music are music; its battle effects and the mods' card sounds are sound effects.</para>
/// <para>Read on the sound device's thread and set on the game's: each level is one float, written and read whole.</para>
/// </remarks>
public sealed class AudioVolumes
{
    private volatile float _music = 1f;
    private volatile float _effects = 1f;

    /// <summary>The music's level, 0..1 (1: as the drivers play it).</summary>
    public float Music
    {
        get => _music;
        set => _music = Clamp(value);
    }

    /// <summary>The sound effects' level, 0..1 (1: as the drivers play them).</summary>
    public float Effects
    {
        get => _effects;
        set => _effects = Clamp(value);
    }

    /// <summary>True while both are at 100 %: the sound is exactly the drivers' own.</summary>
    public bool Full => _music == 1f && _effects == 1f;

    /// <summary>The levels from the settings' percentages (null: 100 %).</summary>
    public static AudioVolumes FromPercent(int? music, int? effects) => new() { Music = Level(music), Effects = Level(effects) };

    /// <summary>A setting's percentage (0..100; null: 100 %) as a level, 0..1.</summary>
    public static float Level(int? percent) => Clamp((percent ?? 100) / 100f);

    private static float Clamp(float value) => float.IsNaN(value) ? 1f : Math.Clamp(value, 0f, 1f);
}
