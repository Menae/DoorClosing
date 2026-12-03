using UnityEngine;

public static class GeneratedTone
{
    private const int SampleRate = 44100;

    public static AudioClip CreateMechanicalLoop(string name, float seconds = 1f)
    {
        int length = Mathf.Max(1, Mathf.RoundToInt(seconds * SampleRate));
        float[] samples = new float[length];
        for (int i = 0; i < length; i++)
        {
            float time = i / (float)SampleRate;
            float pulse = Mathf.Sin(time * Mathf.PI * 2f * 28f) * 0.11f;
            float hum = Mathf.Sin(time * Mathf.PI * 2f * 56f) * 0.07f;
            float rattle = Mathf.Sin(time * Mathf.PI * 2f * 91f) * Mathf.Sin(time * Mathf.PI * 2f * 3f) * 0.025f;
            samples[i] = pulse + hum + rattle;
        }

        return CreateClip(name, samples);
    }

    public static AudioClip CreateWarningChime(string name, float seconds = 0.7f)
    {
        int length = Mathf.Max(1, Mathf.RoundToInt(seconds * SampleRate));
        float[] samples = new float[length];
        for (int i = 0; i < length; i++)
        {
            float time = i / (float)SampleRate;
            float envelope = Mathf.Clamp01(time / 0.025f) * Mathf.Clamp01((seconds - time) / 0.15f);
            float twoTone = Mathf.Sin(time * Mathf.PI * 2f * 660f) + Mathf.Sin(time * Mathf.PI * 2f * 880f) * 0.45f;
            samples[i] = twoTone * envelope * 0.12f;
        }

        return CreateClip(name, samples);
    }

    internal static AudioClip CreatePanelTone(string name, float seconds, bool ringback)
    {
        int length = Mathf.Max(1, Mathf.RoundToInt(seconds * SampleRate));
        var samples = new float[length];
        for (int i = 0; i < length; i++)
        {
            float time = i / (float)SampleRate;
            float phase = time * Mathf.PI * 2f;
            float remaining = seconds - time;
            if (ringback)
            {
                float ringTime = time % 1.4f;
                float envelope = Mathf.Clamp01(ringTime / .02f) * Mathf.Clamp01(Mathf.Min(remaining, .6f - ringTime) / .04f);
                samples[i] = envelope * (.18f * Mathf.Sin(400f * phase) + .08f * Mathf.Sin(416f * phase));
            }
            else
            {
                float envelope = Mathf.Clamp01(time / .025f) * Mathf.Clamp01(remaining / .16f);
                samples[i] = envelope * (.32f * Mathf.Sin(76f * phase) + .09f * Mathf.Sin(114f * phase));
            }
        }
        return CreateClip(name, samples);
    }

    internal static AudioClip CreateOverloadBuzzer()
    {
        var samples = new float[SampleRate];
        for (int i = 0; i < samples.Length; i++)
        {
            float time = i / (float)SampleRate;
            float phase = time * Mathf.PI * 2f;
            float envelope = Mathf.SmoothStep(0f, 1f, time / .085f);
            envelope *= Mathf.SmoothStep(0f, 1f, (1f - time) / .11f);
            samples[i] = envelope * (.12f * Mathf.Sin(440f * phase) + .025f * Mathf.Sin(880f * phase)
                + .018f * Mathf.Sin(1320f * phase));
        }
        return CreateClip("Overload buzzer", samples);
    }

    internal static AudioClip CreateEntranceAcknowledgement()
    {
        const float seconds = .07f;
        var samples = new float[Mathf.RoundToInt(seconds * SampleRate)];
        for (int i = 0; i < samples.Length; i++)
        {
            float time = i / (float)SampleRate;
            float envelope = Mathf.Clamp01(time / .006f) * Mathf.Clamp01((seconds - time) / .011f);
            samples[i] = envelope * .4f * Mathf.Sin(2 * Mathf.PI * 1100f * time);
        }
        return CreateClip("Entrance acknowledgement", samples);
    }

    internal static AudioClip CreateRejectedPress()
    {
        var samples = new float[Mathf.RoundToInt(.18f * SampleRate)];
        for (int i = 0; i < samples.Length; i++)
        {
            float time = i / (float)SampleRate;
            float pulse = time % .097f;
            float envelope = Mathf.Clamp01(pulse / .006f) * Mathf.Clamp01((.069f - pulse) / .012f);
            float phase = time * (2 * Mathf.PI * 146f);
            samples[i] = envelope * (.24f * Mathf.Sin(phase) + .09f * Mathf.Sin(3 * phase) + .035f * Mathf.Sin(5 * phase));
        }
        return CreateClip("Rejected button", samples);
    }

    internal static AudioClip CreateLockedDoorRattle()
    {
        var samples = new float[Mathf.RoundToInt(.39f * SampleRate)];
        var noise = new System.Random(801);
        float previous = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float time = i / (float)SampleRate;
            float strike = time >= .22f ? time - .22f : time >= .105f ? time - .105f : time;
            float grit = 2f * (float)noise.NextDouble() - 1f;
            float envelope = Mathf.Clamp01(strike / .003f) * Mathf.Exp(-strike * 46f);
            float phase = strike * (2 * Mathf.PI);
            samples[i] = envelope * (.18f * Mathf.Sin(172f * phase) + .12f * Mathf.Sin(683f * phase)
                + .05f * Mathf.Sin(1411f * phase) + .045f * (grit - previous));
            previous = grit;
        }
        return CreateClip("Locked iron door", samples);
    }

    internal static AudioClip CreateEntrapmentImpact(string name, float seconds, float attack, float frequency,
        params float[] repeats)
    {
        var samples = new float[Mathf.RoundToInt(seconds * SampleRate)];
        var noise = new System.Random(4203);
        float filteredNoise = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float time = i / (float)SampleRate;
            float impactTime = time;
            foreach (float repeat in repeats)
                if (time >= repeat) impactTime = time - repeat;
            filteredNoise = Mathf.Lerp(filteredNoise, (float)(2 * noise.NextDouble() - 1), .075f);
            float envelope = Mathf.SmoothStep(0, 1, Mathf.Clamp01(impactTime / attack))
                * Mathf.Exp(-impactTime * 17f) * Mathf.Clamp01((seconds - time) / .035f);
            float phase = impactTime * Mathf.PI * 2f * frequency;
            samples[i] = envelope * (.30f * Mathf.Sin(phase) + .12f * Mathf.Sin(phase * 1.61f) + .23f * filteredNoise);
        }
        return CreateClip(name, samples);
    }

    internal static AudioClip CreateCeilingDescent()
    {
        const float seconds = .5f;
        var samples = new float[Mathf.RoundToInt(seconds * SampleRate)];
        var noise = new System.Random(805);
        float filtered = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float time = i / (float)SampleRate;
            float phase = 2 * Mathf.PI * (33 * time + 46 * time * time);
            float grit = (float)(2 * noise.NextDouble() - 1);
            filtered = Mathf.Lerp(filtered, grit, .055f);
            float envelope = Mathf.SmoothStep(0, 1, time / .10f) * Mathf.Clamp01((seconds - time) / .045f);
            float scrape = .65f + .35f * Mathf.Sin(phase * .31f);
            samples[i] = envelope * (.11f * Mathf.Sin(phase) + .03f * Mathf.Sin(phase * 2.04f) +
                scrape * (.25f * filtered + .035f * grit));
        }
        return CreateClip("Ceiling moving", samples);
    }

    internal static AudioClip CreateWaterSplash(bool bucket)
    {
        float duration = bucket ? .76f : .28f;
        var samples = new float[Mathf.RoundToInt(duration * SampleRate)];
        var random = new System.Random(bucket ? 802 : 801);
        float low = 0f, mid = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float time = i / (float)SampleRate;
            float noise = 2f * (float)random.NextDouble() - 1f;
            low = Mathf.Lerp(low, noise, .035f);
            mid = Mathf.Lerp(mid, noise, .27f);
            float strike = Mathf.Min(time, Mathf.Abs(time - (bucket ? .09f : .036f)) + .024f);
            float rush = Mathf.Clamp01(time / .008f) * Mathf.Exp(-strike * (bucket ? 9f : 20f));
            float drops = Mathf.Exp(-time * (bucket ? 5f : 13f)) * Mathf.Pow(Mathf.Abs(Mathf.Sin(time * 79f)), 5f);
            float plop = Mathf.Sin(2f * Mathf.PI * (135f * time + 320f * time * time)) * Mathf.Exp(-time * 26f);
            samples[i] = Mathf.Clamp01((duration - time) / .055f)
                * (rush * ((bucket ? .95f : .70f) * (mid - low) + .32f * low)
                    + .17f * drops * (noise - mid) + .16f * plop * Mathf.Clamp01(time / .008f));
        }
        return CreateClip(bucket ? "Wet corridor bucket splash" : "Wet corridor footstep", samples);
    }

    private static AudioClip CreateClip(string name, float[] samples)
    {
        AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
