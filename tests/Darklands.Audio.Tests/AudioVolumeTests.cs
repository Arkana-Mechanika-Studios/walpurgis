using System.Security.Cryptography;
using Darklands.Audio.Packs;
using Darklands.Content;

namespace Darklands.Audio.Tests;

/// <summary>
/// The player's Music and Sound effects volumes (decision AUDIO-2): each scales its own sound at the output and nothing else. At
/// 100 % the output is the drivers' own, value for value (the same bytes as before the volumes existed); at 0 % one kind is silent
/// and the other is untouched. Music is the towns-and-map driver's synthesised sound (FM, MT-32); sound effects are the battle
/// driver's and every Sound Blaster sample (the opening's clips, the ending's speech). An audio pack's replacements follow the
/// volume of their kind. The tests with the drivers need the original game files (DARKLANDS_DIR, or the "game" key of
/// local/paths.json); without them they pass without checking anything.
/// </summary>
public sealed class AudioVolumeTests : IDisposable
{
    private const int Rate = 44100;

    /// <summary>The output is rendered in blocks of this many frames; the scripts' requests are made between blocks.</summary>
    private const int BlockFrames = 1000;

    private readonly string _folder = Directory.CreateTempSubdirectory("dkvolume").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static GameFiles? Files()
    {
        var folder = Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") ?? "";
        return GameFiles.IsGameFolder(folder) && File.Exists(Path.Combine(folder, "ASOUND.DC")) ? new GameFiles(folder) : null;
    }

    /// <summary>A piece (towns-and-map driver), then a battle (the battle driver: three effects), then a piece again (swapped back).</summary>
    private static void PieceBattlePiece(SynthAudio audio, int block)
    {
        switch (block)
        {
            case 1: audio.PlayMusic(0x0B); break;
            case 100: audio.PlaySound(0x0E); break;
            case 130: audio.PlaySound(0x0A); break;
            case 160: audio.PlaySound(0x12); break;
            case 200: audio.PlayMusic(0x13); break;
        }
    }

    /// <summary>The opening's first scene, its fifth (only OPENDARK.DGT's clips) and the ending's fourth (only ENDDARK2.DGT's speech).</summary>
    private static void OpeningAndEnding(SynthAudio audio, int block)
    {
        switch (block)
        {
            case 1: audio.PlayMusic(0x2F); break;
            case 150: audio.PlayMusic(0x33); break;
            case 250: audio.PlayMusic(0x39); break;
        }
    }

    /// <summary>The output of <paramref name="blocks"/> blocks, and the output frame at which each request was carried out.</summary>
    private static (short[] Output, List<(int Number, long Frame)> Requests) Render(GameFiles files, SoundSetup setup, IMidiSynth? midi, AudioVolumes? volumes,
        Action<SynthAudio, int> script, int blocks)
    {
        var requests = new List<(int, long)>();
        var audio = new SynthAudio(files, Rate, setup, midi, e =>
        {
            if (e.Kind == AudioEventKind.Request)
            {
                requests.Add((e.Value, e.Frame));
            }
        });
        if (volumes is not null)
        {
            audio.Volumes = volumes;
        }
        var output = new short[2 * BlockFrames * blocks];
        for (var block = 0; block < blocks; block++)
        {
            script(audio, block);
            audio.Render(output.AsSpan(2 * BlockFrames * block, 2 * BlockFrames));
        }
        return (output, requests);
    }

    private static string Hash(short[] output) =>
        Convert.ToHexString(SHA256.HashData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(output.AsSpan())))[..16];

    /// <summary>The frames [from, to) of an interleaved stereo output.</summary>
    private static short[] Frames(short[] output, long from, long to) => output[(int)(2 * from)..(int)(2 * to)];

    /// <summary>
    /// At 100 % the output is the drivers' own: the same bytes as the program gave before the volumes existed (these hashes were
    /// taken with master cf593716, which had none), with no volume set or with both set to 100 %. A change to the drivers' emulation
    /// that changes their sound on purpose updates the hashes.
    /// </summary>
    [Theory]
    [InlineData(SoundCard.AdLib, "B82F33DF371516BA", "9317ED09F79AD7F1")]
    [InlineData(SoundCard.SoundBlaster, "B82F33DF371516BA", "6B187267F7307D08")]
    [InlineData(SoundCard.SoundBlasterPro2, "73CB56CBB7C077D3", "E75E530E12418386")]
    public void AtFullVolumeTheOutputIsTheDriversOwn(SoundCard card, string pieceBattlePiece, string openingAndEnding)
    {
        if (Files() is not { } files)
        {
            return;
        }
        var setup = SoundSetup.ForFmCard(files, new SoundCardSettings(card));
        foreach (var volumes in new[] { null, new AudioVolumes(), AudioVolumes.FromPercent(100, 100) })
        {
            Assert.Equal(pieceBattlePiece, Hash(Render(files, setup, null, volumes, PieceBattlePiece, 7 * Rate / BlockFrames).Output));
            Assert.Equal(openingAndEnding, Hash(Render(files, setup, null, volumes, OpeningAndEnding, 10 * Rate / BlockFrames).Output));
        }
    }

    /// <summary>
    /// Music at 0 %: the pieces are silent, the battle's effects sound exactly as at 100 %; sound effects at 0 %: the battle is
    /// silent, the pieces sound exactly as at 100 %. (The frames at a swap of drivers are left out: an output frame there is
    /// interpolated between the two drivers' sound.)
    /// </summary>
    [Theory]
    [InlineData(SoundCard.AdLib)]
    [InlineData(SoundCard.SoundBlasterPro2)]
    public void EachVolumeScalesItsOwnDriverOnly(SoundCard card)
    {
        if (Files() is not { } files)
        {
            return;
        }
        var setup = SoundSetup.ForFmCard(files, new SoundCardSettings(card));
        const int Blocks = 240;
        var (full, requests) = Render(files, setup, null, null, PieceBattlePiece, Blocks);
        var noMusic = Render(files, setup, null, AudioVolumes.FromPercent(0, 100), PieceBattlePiece, Blocks).Output;
        var noEffects = Render(files, setup, null, AudioVolumes.FromPercent(100, 0), PieceBattlePiece, Blocks).Output;
        var battle = requests.First(r => r.Number == 0x0E).Frame;
        var back = requests.First(r => r.Number == 0x13).Frame;
        long end = Blocks * BlockFrames;
        // the first piece (after the first block: the volumes' ramp from 100 %), the battle, the second piece
        (long From, long To)[] towns = [(BlockFrames, battle), (back + 2, end)];
        (long From, long To) fight = (battle + 2, back);
        Assert.Contains(Frames(full, BlockFrames, battle), s => s != 0);
        Assert.Contains(Frames(full, fight.From, fight.To), s => s != 0);
        foreach (var (from, to) in towns)
        {
            Assert.All(Frames(noMusic, from, to), s => Assert.Equal(0, s));
            Assert.Equal(Frames(full, from, to), Frames(noEffects, from, to));
        }
        Assert.Equal(Frames(full, fight.From, fight.To), Frames(noMusic, fight.From, fight.To));
        Assert.All(Frames(noEffects, fight.From, fight.To), s => Assert.Equal(0, s));
    }

    /// <summary>The ending's speech and the opening's clips are Sound Blaster samples: sound effects, untouched by the music's volume.</summary>
    [Fact]
    public void TheSamplesAreSoundEffects()
    {
        if (Files() is not { } files)
        {
            return;
        }
        var setup = SoundSetup.ForFmCard(files, new SoundCardSettings(SoundCard.SoundBlaster));
        static void Speech(SynthAudio audio, int block)
        {
            if (block == 1)
            {
                audio.PlayMusic(0x39);      // the ending's fourth scene: ENDDARK2.DGT's speech, no FM
            }
        }
        const int Blocks = 6 * Rate / BlockFrames;
        var full = Frames(Render(files, setup, null, null, Speech, Blocks).Output, BlockFrames, Blocks * BlockFrames);
        Assert.Contains(full, s => s != 0);
        Assert.Equal(full, Frames(Render(files, setup, null, AudioVolumes.FromPercent(0, 100), Speech, Blocks).Output, BlockFrames, Blocks * BlockFrames));
        Assert.All(Frames(Render(files, setup, null, AudioVolumes.FromPercent(100, 0), Speech, Blocks).Output, BlockFrames, Blocks * BlockFrames),
            s => Assert.Equal(0, s));
    }

    /// <summary>A MIDI synthesiser whose output is a constant level: what reaches the output is the volume applied to it.</summary>
    private sealed class ConstantSynth(short level) : IMidiSynth
    {
        public void PlayShortMessage(uint message)
        {
        }

        public void PlaySysex(ReadOnlySpan<byte> sysex)
        {
        }

        public void Render(Span<short> interleavedStereo) => interleavedStereo.Fill(level);

        public void Dispose()
        {
        }
    }

    /// <summary>
    /// The Roland driver: the MT-32 plays the loaded driver's kind, music on the towns-and-map driver and effects on the battle
    /// driver, at once from the swap; a volume moved while playing reaches its new value in a short ramp, without a jump.
    /// </summary>
    [Fact]
    public void TheRolandModuleFollowsTheDriverLoaded()
    {
        if (Files() is not { } files || !files.Exists("RSOUND.DLC"))
        {
            return;
        }
        var setup = SoundSetup.ForChoice(files, "mt32") with { Card = new SoundCardSettings(SoundCard.SoundBlasterPro2, 0x220, 5, 1) };
        var volumes = AudioVolumes.FromPercent(50, 25);
        void Script(SynthAudio audio, int block)
        {
            switch (block)
            {
                case 20: audio.PlaySound(0x11); break;
                case 40: audio.PlayMusic(0x13); break;
                case 60: volumes.Music = 0f; break;
            }
        }
        var (output, requests) = Render(files, setup, new ConstantSynth(1000), volumes, Script, 80);
        var battle = requests.First(r => r.Number == 0x11).Frame;
        var back = requests.First(r => r.Number == 0x13).Frame;
        Assert.All(Frames(output, BlockFrames, battle), s => Assert.Equal(500, s));
        Assert.All(Frames(output, battle + 1, back), s => Assert.Equal(250, s));
        Assert.All(Frames(output, back + 1, 60 * BlockFrames), s => Assert.Equal(500, s));
        // Music moved to 0 % at block 60: down in steps of at most 1000 / (10 ms of frames), silent after 10 ms
        var ramp = Frames(output, 60 * BlockFrames, 61 * BlockFrames).Where((_, i) => i % 2 == 0).ToArray();
        var step = (int)Math.Ceiling(1000.0 / (0.01 * Rate)) + 1;
        Assert.All(ramp.Zip(ramp.Skip(1)), p => Assert.InRange(p.First - p.Second, 0, step));
        Assert.All(Frames(output, 61 * BlockFrames, 80 * BlockFrames), s => Assert.Equal(0, s));
    }

    // ---------------------------------------------------------------- an audio pack's replacements

    /// <summary>A source of a constant level (the drivers' sound as the mixer sees it).</summary>
    private sealed class ConstantSource(short level) : IPcmSource
    {
        public void Render(Span<short> interleavedStereo) => interleavedStereo.Fill(level);
    }

    private PackMixer ToneMixer(AudioVolumes volumes)
    {
        WriteWav(Path.Combine(_folder, "inn-1.wav"), Rate / 2, 0.25f);
        WriteWav(Path.Combine(_folder, "battle-death.wav"), Rate, 0.5f);
        var pack = AudioPack.Load(_folder);
        Assert.Empty(pack.Problems);
        pack.PreloadAsync(Rate).GetAwaiter().GetResult();
        return new PackMixer(pack, Rate) { Source = new ConstantSource(1000), Volumes = volumes };
    }

    private static short[] Block(PackMixer mixer, int frames = 2048)
    {
        var buffer = new short[2 * frames];
        mixer.Render(buffer);
        return buffer;
    }

    private static void WriteWav(string path, int frames, float level)
    {
        var samples = new short[frames * 2];
        Array.Fill(samples, (short)Math.Round(level * 32768));
        WavFile.Write(path, samples, Rate);
    }

    /// <summary>A replaced piece plays at the Music volume, a replaced battle effect at the Sound effects volume; 100 % is the file as it is.</summary>
    [Theory]
    [InlineData(100, 100)]
    [InlineData(40, 100)]
    [InlineData(100, 0)]
    [InlineData(0, 70)]
    public void APacksReplacementsFollowTheVolumeOfTheirKind(int music, int effects)
    {
        var volumes = AudioVolumes.FromPercent(music, effects);
        var mixer = ToneMixer(volumes);
        mixer.Request(0, AudioKind.Music, 0x09);        // inn-1: music
        Block(mixer);
        Assert.True(mixer.SourceMuted);
        Assert.All(Block(mixer), s => Assert.Equal((short)(0.25f * volumes.Music * 32767f), s));
        mixer.Request(0, AudioKind.Effect, 0x0A);       // battle-death: an effect (the battle driver ends the piece)
        Block(mixer, Rate / 10);
        Assert.All(Block(mixer), s => Assert.Equal((short)(0.5f * volumes.Effects * 32767f), s));
    }
}
