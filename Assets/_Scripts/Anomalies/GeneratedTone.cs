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

    private static AudioClip CreateClip(string name, float[] samples)
    {
        AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
