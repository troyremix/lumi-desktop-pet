using System;
using System.Collections.Generic;
using System.IO;
using System.Media;

internal enum SoundCue
{
    Crunch,
    Water,
    Squeak,
    Refill,
    Paw,
    Chime
}

// Synthesizes ultra-soft, organic Foley WAVs in memory (or loads user-provided WAV overrides
// from %LOCALAPPDATA%\Lumi\sounds\<name>.wav) with zero external audio dependencies.
internal sealed class SoundPack : IDisposable
{
    private const int SampleRate = 44100;
    private readonly Dictionary<SoundCue, SoundPlayer> players = new Dictionary<SoundCue, SoundPlayer>();
    private readonly Dictionary<SoundCue, long> lastPlayed = new Dictionary<SoundCue, long>();
    private bool disposed;

    public bool Enabled { get; set; }

    internal SoundPack(bool enabled)
    {
        Enabled = enabled;
    }

    internal static string CustomSoundsDir
    {
        get
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Lumi", "sounds");
        }
    }

    internal void Play(SoundCue cue, long nowMs, bool mutedByMode, int minIntervalMs)
    {
        if (disposed || !Enabled || mutedByMode) return;
        long prev;
        if (lastPlayed.TryGetValue(cue, out prev) && nowMs - prev < minIntervalMs) return;
        lastPlayed[cue] = nowMs;
        try
        {
            SoundPlayer player = GetOrBuild(cue);
            if (player != null) player.Play();
        }
        catch
        {
            // Never let audio device quirks affect the desktop pet.
        }
    }

    internal static byte[] BuildWavBytes(SoundCue cue)
    {
        float[] samples;
        switch (cue)
        {
            case SoundCue.Crunch: samples = SynthCrunch(); break;
            case SoundCue.Water: samples = SynthWater(); break;
            case SoundCue.Squeak: samples = SynthSqueak(); break;
            case SoundCue.Refill: samples = SynthRefill(); break;
            case SoundCue.Chime: samples = SynthChime(); break;
            default: samples = SynthPaw(); break;
        }
        return EncodeWav(samples);
    }

    private SoundPlayer GetOrBuild(SoundCue cue)
    {
        SoundPlayer player;
        if (players.TryGetValue(cue, out player)) return player;

        string customPath = Path.Combine(CustomSoundsDir, cue.ToString().ToLowerInvariant() + ".wav");
        byte[] wav = null;
        if (File.Exists(customPath))
        {
            try { wav = File.ReadAllBytes(customPath); }
            catch { wav = null; }
        }
        if (wav == null || wav.Length < 44) wav = BuildWavBytes(cue);

        MemoryStream ms = new MemoryStream(wav);
        player = new SoundPlayer(ms);
        player.Load();
        players[cue] = player;
        return player;
    }

    // Crisp, soft dry-kibble crunches (3 micro-bursts of band-limited noise + woody click).
    private static float[] SynthCrunch()
    {
        int len = (int)(SampleRate * 0.48);
        float[] buf = new float[len];
        Random rng = new Random(101);
        double[] offsets = { 0.01, 0.16, 0.30 };
        for (int b = 0; b < offsets.Length; b++)
        {
            int start = (int)(offsets[b] * SampleRate);
            int dur = (int)(0.055 * SampleRate);
            double lp = 0, hpPrev = 0, prevIn = 0;
            double gain = b == 1 ? 0.24 : 0.19;
            for (int i = 0; i < dur && start + i < len; i++)
            {
                double t = i / (double)SampleRate;
                double env = Math.Min(1.0, t / 0.0025) * Math.Exp(-t * 58.0);
                double n = rng.NextDouble() * 2.0 - 1.0;
                // Simple 1-pole band-pass around ~2kHz
                double hp = 0.72 * (hpPrev + n - prevIn);
                prevIn = n; hpPrev = hp;
                lp += 0.36 * (hp - lp);
                double wood = Math.Sin(2.0 * Math.PI * (390 + b * 45) * t) * Math.Exp(-t * 95.0) * 0.35;
                buf[start + i] += (float)((lp * 1.15 + wood) * env * gain);
            }
        }
        return buf;
    }

    // Soft water lapping: gentle rising bubble resonance + quiet splash shimmer.
    private static float[] SynthWater()
    {
        int len = (int)(SampleRate * 0.56);
        float[] buf = new float[len];
        Random rng = new Random(202);
        double[] offsets = { 0.01, 0.19, 0.36 };
        for (int b = 0; b < offsets.Length; b++)
        {
            int start = (int)(offsets[b] * SampleRate);
            int dur = (int)(0.075 * SampleRate);
            double phase = 0, lp = 0;
            double f0 = 360 + b * 45, f1 = 780 + b * 60;
            for (int i = 0; i < dur && start + i < len; i++)
            {
                double u = i / (double)dur;
                double t = i / (double)SampleRate;
                double freq = f0 + (f1 - f0) * Math.Pow(u, 0.75);
                phase += 2.0 * Math.PI * freq / SampleRate;
                double env = Math.Sin(Math.PI * u) * Math.Exp(-u * 2.1);
                double n = rng.NextDouble() * 2.0 - 1.0;
                lp += 0.22 * (n - lp);
                double splash = lp * Math.Exp(-t * 110.0) * 0.25;
                buf[start + i] += (float)((Math.Sin(phase) * 0.85 + splash) * env * 0.20);
            }
        }
        return buf;
    }

    // Gentle, cute plush toy double squeak (never shrill).
    private static float[] SynthSqueak()
    {
        int len = (int)(SampleRate * 0.21);
        float[] buf = new float[len];
        Random rng = new Random(303);
        double phase = 0, lp = 0;
        for (int i = 0; i < len; i++)
        {
            double u = i / (double)len;
            double env = Math.Sin(Math.PI * u);
            env = env * env;
            double pitch = 980.0 + 420.0 * Math.Sin(Math.PI * u) - 160.0 * u;
            phase += 2.0 * Math.PI * pitch / SampleRate;
            double tone = Math.Sin(phase) * 0.82 + Math.Sin(phase * 2.0) * 0.14;
            double air = rng.NextDouble() * 2.0 - 1.0;
            lp += 0.28 * (air - lp);
            buf[i] = (float)((tone + lp * 0.12) * env * 0.16);
        }
        return buf;
    }

    // Pouring fresh kibble into a ceramic bowl (soft cascading dry taps).
    private static float[] SynthRefill()
    {
        int len = (int)(SampleRate * 0.46);
        float[] buf = new float[len];
        Random rng = new Random(404);
        for (int k = 0; k < 14; k++)
        {
            double pos = 0.015 + k * 0.026 + rng.NextDouble() * 0.012;
            int start = (int)(pos * SampleRate);
            int dur = (int)(0.032 * SampleRate);
            double f = 750 + rng.NextDouble() * 900;
            double lp = 0;
            double macroEnv = Math.Sin(Math.PI * (k + 0.5) / 14.0);
            for (int i = 0; i < dur && start + i < len; i++)
            {
                double t = i / (double)SampleRate;
                double env = Math.Exp(-t * 135.0);
                double n = rng.NextDouble() * 2.0 - 1.0;
                lp += 0.42 * (n - lp);
                double ping = Math.Sin(2.0 * Math.PI * f * t) * 0.45 + lp * 0.65;
                buf[start + i] += (float)(ping * env * macroEnv * 0.17);
            }
        }
        return buf;
    }

    // Ultra-subtle warm wooden tap for petting / catching paw.
    private static float[] SynthPaw()
    {
        int len = (int)(SampleRate * 0.11);
        float[] buf = new float[len];
        double phase = 0;
        for (int i = 0; i < len; i++)
        {
            double t = i / (double)SampleRate;
            double u = i / (double)len;
            double freq = 320.0 + 110.0 * u;
            phase += 2.0 * Math.PI * freq / SampleRate;
            double env = Math.Min(1.0, t / 0.005) * Math.Exp(-t * 36.0);
            buf[i] = (float)(Math.Sin(phase) * env * 0.13);
        }
        return buf;
    }

    // Warm kalimba/marimba two-note chime when finishing a focus session or triple-tap excitement.
    private static float[] SynthChime()
    {
        int len = (int)(SampleRate * 0.62);
        float[] buf = new float[len];
        double[] freqs = { 523.25, 783.99 }; // C5 -> G5
        double[] starts = { 0.01, 0.14 };
        for (int n = 0; n < freqs.Length; n++)
        {
            int start = (int)(starts[n] * SampleRate);
            for (int i = 0; start + i < len; i++)
            {
                double t = i / (double)SampleRate;
                double env = Math.Min(1.0, t / 0.006) * Math.Exp(-t * 6.8);
                double s = Math.Sin(2.0 * Math.PI * freqs[n] * t) * 0.85
                         + Math.Sin(2.0 * Math.PI * freqs[n] * 2.0 * t) * 0.15 * Math.Exp(-t * 14.0);
                buf[start + i] += (float)(s * env * 0.19);
            }
        }
        return buf;
    }

    private static byte[] EncodeWav(float[] samples)
    {
        int dataBytes = samples.Length * 2;
        using (MemoryStream ms = new MemoryStream(44 + dataBytes))
        using (BinaryWriter bw = new BinaryWriter(ms))
        {
            bw.Write(0x46464952); // "RIFF"
            bw.Write(36 + dataBytes);
            bw.Write(0x45564157); // "WAVE"
            bw.Write(0x20746D66); // "fmt "
            bw.Write(16);
            bw.Write((short)1);   // PCM
            bw.Write((short)1);   // Mono
            bw.Write(SampleRate);
            bw.Write(SampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(0x61746164); // "data"
            bw.Write(dataBytes);
            for (int i = 0; i < samples.Length; i++)
            {
                float v = Math.Max(-0.95f, Math.Min(0.95f, samples[i]));
                bw.Write((short)Math.Round(v * 32767f));
            }
            return ms.ToArray();
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        foreach (SoundPlayer p in players.Values)
        {
            try { p.Stop(); p.Dispose(); }
            catch { }
        }
        players.Clear();
    }
}
