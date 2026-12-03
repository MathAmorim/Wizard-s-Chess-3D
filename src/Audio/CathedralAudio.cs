using System;
using Godot;

namespace WizardsChess.Audio;

/// <summary>
/// Procedural cathedral audio synthesizer with separate Ambient (Cathedral)
/// and Piece SFX buses and real-time volume controls.
/// </summary>
public partial class CathedralAudio : Node
{
    private const int SampleRate = 44100;
    private const int PlayerPoolSize = 6;

    private bool _enabled = true;
    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            ApplyBusVolumes();
        }
    }

    public float MasterVolume { get; private set; } = 1.0f;
    public float AmbientVolume { get; private set; } = 0.65f;
    public float SfxVolume { get; private set; } = 0.90f;

    private readonly AudioStreamPlayer[] _sfxPlayers = new AudioStreamPlayer[PlayerPoolSize];
    private AudioStreamPlayer _ambientPlayer = null!;
    private int _nextPlayer;

    private AudioStreamWav _selectStream = null!;
    private AudioStreamWav _moveStream = null!;
    private AudioStreamWav _attackShatterStream = null!;
    private AudioStreamWav _victoryStream = null!;
    private AudioStreamWav _ambientStream = null!;

    public override void _Ready()
    {
        string sfxBus = AudioServer.GetBusIndex("SFX") >= 0
            ? "SFX"
            : (AudioServer.GetBusIndex("Cathedral") >= 0 ? "Cathedral" : "Master");

        for (int i = 0; i < PlayerPoolSize; i++)
        {
            var p = new AudioStreamPlayer { Bus = sfxBus };
            AddChild(p);
            _sfxPlayers[i] = p;
        }

        string ambientBus = AudioServer.GetBusIndex("Ambient") >= 0 ? "Ambient" : "Master";
        _ambientPlayer = new AudioStreamPlayer
        {
            Name = "CathedralAmbientPlayer",
            Bus = ambientBus,
            VolumeDb = -10f
        };
        AddChild(_ambientPlayer);

        _selectStream = BuildSelectWav();
        _moveStream = BuildMoveWav();
        _attackShatterStream = BuildAttackShatterWav();
        _victoryStream = BuildVictoryWav();
        _ambientStream = BuildCathedralAmbientWav();

        ApplyBusVolumes();

        if (DisplayServer.GetName() != "headless")
        {
            _ambientPlayer.Stream = _ambientStream;
            _ambientPlayer.Play();
        }
    }

    public void SetMasterVolume(float linear)
    {
        MasterVolume = Math.Clamp(linear, 0f, 1f);
        ApplyBusVolumes();
    }

    public void SetAmbientVolume(float linear)
    {
        AmbientVolume = Math.Clamp(linear, 0f, 1f);
        ApplyBusVolumes();
    }

    public void SetSfxVolume(float linear)
    {
        SfxVolume = Math.Clamp(linear, 0f, 1f);
        ApplyBusVolumes();
    }

    private void ApplyBusVolumes()
    {
        int masterIdx = AudioServer.GetBusIndex("Master");
        if (masterIdx >= 0)
        {
            AudioServer.SetBusMute(masterIdx, !_enabled || MasterVolume <= 0.001f);
            AudioServer.SetBusVolumeDb(masterIdx, Mathf.LinearToDb(Math.Max(MasterVolume, 0.0001f)));
        }

        int sfxIdx = AudioServer.GetBusIndex("SFX");
        if (sfxIdx >= 0)
        {
            AudioServer.SetBusMute(sfxIdx, SfxVolume <= 0.001f);
            AudioServer.SetBusVolumeDb(sfxIdx, Mathf.LinearToDb(Math.Max(SfxVolume, 0.0001f)));
        }

        int ambIdx = AudioServer.GetBusIndex("Ambient");
        if (ambIdx >= 0)
        {
            AudioServer.SetBusMute(ambIdx, AmbientVolume <= 0.001f);
            AudioServer.SetBusVolumeDb(ambIdx, Mathf.LinearToDb(Math.Max(AmbientVolume, 0.0001f)));
        }
    }

    public void PlaySelect() => PlaySfx(_selectStream, -8f);
    public void PlayMove() => PlaySfx(_moveStream, -4f);
    public void PlayAttackShatter() => PlaySfx(_attackShatterStream, -2f);
    public void PlayVictory() => PlaySfx(_victoryStream, -3f);

    private void PlaySfx(AudioStreamWav stream, float volumeDb)
    {
        if (!_enabled || SfxVolume <= 0.001f) return;
        AudioStreamPlayer p = _sfxPlayers[_nextPlayer];
        _nextPlayer = (_nextPlayer + 1) % PlayerPoolSize;
        p.Stream = stream;
        p.VolumeDb = volumeDb;
        p.Play();
    }

    /// <summary>
    /// Seamless 6-second Gothic Cathedral ambient loop: warm cavernous pipe-organ drone
    /// in D minor (integer cycles for phase-locked loop) + gentle filtered sanctuary air.
    /// </summary>
    private static AudioStreamWav BuildCathedralAmbientWav()
    {
        const float durationSec = 6.0f;
        int totalSamples = (int)(SampleRate * durationSec);
        float[] buf = new float[totalSamples];

        // Snap frequencies to integer multiples of 1/durationSec so the loop is 100% seamless
        float Snap(float hz) => MathF.Round(hz * durationSec) / durationSec;
        float fD2 = Snap(73.42f);
        float fA2 = Snap(110.00f);
        float fD3 = Snap(146.83f);
        float fF3 = Snap(174.61f);
        float fA3 = Snap(220.00f);
        float lfo1 = Snap(1f / 6f);
        float lfo2 = Snap(2f / 6f);

        var rng = new Random(4242);
        float lpNoise = 0f;
        float lpNoise2 = 0f;

        for (int i = 0; i < totalSamples; i++)
        {
            float t = (float)i / SampleRate;
            float swell1 = 0.72f + 0.28f * MathF.Sin(Mathf.Tau * lfo1 * t);
            float swell2 = 0.65f + 0.35f * MathF.Sin(Mathf.Tau * lfo2 * t + 1.2f);

            float drone =
                MathF.Sin(Mathf.Tau * fD2 * t) * 0.24f * swell1 +
                MathF.Sin(Mathf.Tau * fA2 * t) * 0.14f * swell2 +
                MathF.Sin(Mathf.Tau * fD3 * t) * 0.08f * swell1 +
                MathF.Sin(Mathf.Tau * fF3 * t) * 0.045f * swell2 +
                MathF.Sin(Mathf.Tau * fA3 * t) * 0.03f * swell1;

            // Gentle sanctuary wind / air murmur
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lpNoise += 0.006f * (white - lpNoise);
            lpNoise2 += 0.004f * (lpNoise - lpNoise2);

            buf[i] = drone * 0.65f + lpNoise2 * 0.35f;
        }

        // Short crossfade at loop boundary for the noise component
        int fadeLen = SampleRate / 10;
        for (int i = 0; i < fadeLen; i++)
        {
            float alpha = (float)i / fadeLen;
            int tailIdx = totalSamples - fadeLen + i;
            float blended = buf[tailIdx] * (1f - alpha) + buf[i] * alpha;
            buf[tailIdx] = blended;
        }

        AudioStreamWav wav = ToWav(buf);
        wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        wav.LoopBegin = 0;
        wav.LoopEnd = totalSamples;
        return wav;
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

            lp += 0.055f * (brown - lp);
            hp = 0.96f * (hp + lp - prevIn);
            prevIn = lp;

            float env = t < 0.08f
                ? t / 0.08f
                : MathF.Exp(-(t - 0.08f) * 6.5f);
            buf[i] += hp * env * 0.55f;
        }

        AddMembraneHit(buf, 0.35f, 65.41f, 0.35f, 0.42f);
        return ToWav(buf);
    }

    private static AudioStreamWav BuildAttackShatterWav()
    {
        float[] buf = new float[(int)(SampleRate * 1.15f)];
        AddMembraneHit(buf, 0f, 43.65f, 0.65f, 0.85f);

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
