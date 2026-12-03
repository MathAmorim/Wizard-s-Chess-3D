using System;
using Godot;

namespace WizardsChess.Audio;

/// <summary>
/// Procedural cathedral audio synthesizer (replaces Tone.js).
/// Pre-generates 16-bit PCM AudioStreamWav buffers on startup and routes playback
/// through the "Cathedral" AudioBus with cavernous AudioEffectReverb.
/// </summary>
public partial class CathedralAudio : Node
{
    private const int SampleRate = 44100;
    private const int PlayerPoolSize = 6;

    public bool Enabled { get; set; } = true;

    private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[PlayerPoolSize];
    private int _nextPlayer;

    private AudioStreamWav _selectStream = null!;
    private AudioStreamWav _moveStream = null!;
    private AudioStreamWav _attackShatterStream = null!;
    private AudioStreamWav _victoryStream = null!;

    public override void _Ready()
    {
        string bus = AudioServer.GetBusIndex("Cathedral") >= 0 ? "Cathedral" : "Master";
        for (int i = 0; i < PlayerPoolSize; i++)
        {
            var p = new AudioStreamPlayer { Bus = bus };
            AddChild(p);
            _players[i] = p;
        }

        _selectStream = BuildSelectWav();
        _moveStream = BuildMoveWav();
        _attackShatterStream = BuildAttackShatterWav();
        _victoryStream = BuildVictoryWav();
    }

    public void PlaySelect() => Play(_selectStream, -8f);
    public void PlayMove() => Play(_moveStream, -4f);
    public void PlayAttackShatter() => Play(_attackShatterStream, -2f);
    public void PlayVictory() => Play(_victoryStream, -3f);

    private void Play(AudioStreamWav stream, float volumeDb)
    {
        if (!Enabled) return;
        AudioStreamPlayer p = _players[_nextPlayer];
        _nextPlayer = (_nextPlayer + 1) % PlayerPoolSize;
        p.Stream = stream;
        p.VolumeDb = volumeDb;
        p.Play();
    }

    private static AudioStreamWav BuildSelectWav()
    {
        float[] buf = new float[(int)(SampleRate * 0.45f)];
        AddFmNote(buf, 0f, 659.25f, 0.38f, 0.25f); // E5
        return ToWav(buf);
    }

    private static AudioStreamWav BuildMoveWav()
    {
        float[] buf = new float[(int)(SampleRate * 0.85f)];
        // Brown noise bandpass-like filtered stone slide
        var rng = new Random(1337);
        float brown = 0f;
        float lp = 0f;
        float hp = 0f;
        float prevIn = 0f;
        int slideLen = (int)(SampleRate * 0.55f);

        for (int i = 0; i < slideLen; i++)
        {
            float t = (float)i / SampleRate;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            brown = Math.Clamp(brown + white * 0.04f, -1f, 1f);

            // Simple bandpass around ~260Hz
            lp += 0.055f * (brown - lp);
            hp = 0.96f * (hp + lp - prevIn);
            prevIn = lp;

            float env = t < 0.08f
                ? t / 0.08f
                : MathF.Exp(-(t - 0.08f) * 6.5f);
            buf[i] += hp * env * 0.55f;
        }

        // Stone thud at +0.35s (C2 = 65.41 Hz)
        AddMembraneHit(buf, 0.35f, 65.41f, 0.35f, 0.42f);
        return ToWav(buf);
    }

    private static AudioStreamWav BuildAttackShatterWav()
    {
        float[] buf = new float[(int)(SampleRate * 1.15f)];

        // Heavy strike thud (F1 = 43.65 Hz)
        AddMembraneHit(buf, 0f, 43.65f, 0.65f, 0.85f);

        // Cascading crystalline debris notes: C6, D#6, F#6, A6, B5, E6, G#6
        float[] freqs = { 1046.50f, 1244.51f, 1479.98f, 1760.00f, 987.77f, 1318.51f, 1661.22f };
        for (int i = 0; i < freqs.Length; i++)
        {
            AddFmNote(buf, 0.02f + i * 0.035f, freqs[i], 0.36f, 0.22f);
        }

        return ToWav(buf);
    }

    private static AudioStreamWav BuildVictoryWav()
    {
        float[] buf = new float[(int)(SampleRate * 1.6f)];
        // C4, G4, C5, E5, G5
        float[] freqs = { 261.63f, 392.00f, 523.25f, 659.25f, 783.99f };
        for (int i = 0; i < freqs.Length; i++)
        {
            AddFmNote(buf, i * 0.12f, freqs[i], 0.75f, 0.24f);
        }
        return ToWav(buf);
    }

    private static void AddMembraneHit(float[] buf, float startSec, float baseFreq, float durationSec, float amp)
    {
        int startIdx = (int)(startSec * SampleRate);
        int len = (int)(durationSec * SampleRate);
        float phase = 0f;

        for (int i = 0; i < len && startIdx + i < buf.Length; i++)
        {
            float t = (float)i / SampleRate;
            float pitchMult = 1f + 4.0f * MathF.Exp(-t / 0.055f);
            float freq = baseFreq * pitchMult;
            phase += Mathf.Tau * freq / SampleRate;
            float env = MathF.Exp(-t * 6.0f);
            buf[startIdx + i] += MathF.Sin(phase) * env * amp;
        }
    }

    private static void AddFmNote(float[] buf, float startSec, float freq, float durationSec, float amp)
    {
        int startIdx = (int)(startSec * SampleRate);
        int len = (int)(durationSec * SampleRate);

        for (int i = 0; i < len && startIdx + i < buf.Length; i++)
        {
            float t = (float)i / SampleRate;
            float env = t < 0.003f ? t / 0.003f : MathF.Exp(-(t - 0.003f) * 8.5f);
            float mod = MathF.Sin(Mathf.Tau * freq * 2.5f * t) * 1.6f * env;
            float sample = MathF.Sin(Mathf.Tau * freq * t + mod);
            buf[startIdx + i] += sample * env * amp;
        }
    }

    private static AudioStreamWav ToWav(float[] samples)
    {
        byte[] data = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            float clamped = Math.Clamp(samples[i], -0.98f, 0.98f);
            short pcm = (short)(clamped * 32767f);
            data[i * 2] = (byte)(pcm & 0xFF);
            data[i * 2 + 1] = (byte)((pcm >> 8) & 0xFF);
        }

        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            Stereo = false,
            Data = data
        };
    }
}
