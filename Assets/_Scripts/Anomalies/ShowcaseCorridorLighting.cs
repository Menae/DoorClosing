using System;
using UnityEngine;

// Keep the LIGHTMAP_ON material path even without the night bake. The eighth-floor
// receivers get sky irradiance, while the cabin keeps its original atlas and UVs.
internal sealed class ShowcaseCorridorLighting
{
    private readonly Transform corridor;
    private readonly Light streetlight;
    private readonly Light[] fill = new Light[3];
    private Renderer[] receivers;
    private int[] atlas;
    private bool restoreStreetlight;
    private bool streetlightEnabled;
    private LightmapData[] nightMaps;
    private Texture2D skyIrradiance;
    private Color previousSky;
    private Light[] tubes;
    private bool[] tubeEnabled;
    private Renderer[] diffusers;
    private MaterialPropertyBlock[] diffuserState;

    internal ShowcaseCorridorLighting(Transform corridor, Light streetlight)
    {
        this.corridor = corridor;
        this.streetlight = streetlight;
    }

    internal void Prepare()
    {
        if (corridor == null || skyIrradiance != null) return;
        skyIrradiance = new Texture2D(1, 1, TextureFormat.RGBAHalf, false, true) { name = "Exterior sky irradiance" };
        for (int i = 0; i < fill.Length; i++)
        {
            var sky = new GameObject("Exterior light " + i);
            sky.transform.SetParent(corridor, false);
            sky.transform.localPosition = new Vector3(i == 0 ? -2f : -3.1f, 1.8f, .23f - 5f * i);
            fill[i] = sky.AddComponent<Light>();
            fill[i].type = LightType.Point;
            fill[i].range = i == 0 ? 5.5f : 7.2f;
            fill[i].shadows = LightShadows.None;
            fill[i].enabled = false;
        }
    }

    internal void Begin(ShowcaseWorld world)
    {
        if (corridor == null) return;

        nightMaps = LightmapSettings.lightmaps;
        int atlasCount = nightMaps.Length;
        Prepare();
        var variants = new LightmapData[atlasCount + 1];
        Array.Copy(nightMaps, variants, atlasCount);
        variants[atlasCount] = new LightmapData { lightmapColor = skyIrradiance };
        LightmapSettings.lightmaps = variants;
        receivers = Array.FindAll(corridor.GetComponentsInChildren<Renderer>(true),
            r => r.lightmapIndex >= 0 && r.lightmapIndex < atlasCount);
        atlas = new int[receivers.Length];
        for (int i = 0; i < receivers.Length; i++)
        {
            atlas[i] = receivers[i].lightmapIndex;
            receivers[i].lightmapIndex = atlasCount;
        }
        // The baked spill is replaced through the receivers' lightmap indices.
        restoreStreetlight = streetlight != null && streetlight.bakingOutput.lightmapBakeType != LightmapBakeType.Baked;
        if (restoreStreetlight)
        {
            streetlightEnabled = streetlight.enabled;
            streetlight.enabled = false;
        }
        foreach (var light in fill) light.enabled = true;
        if (world == ShowcaseWorld.Daylight) SwitchOffTubes();
    }

    private void SwitchOffTubes()
    {
        tubes = Array.FindAll(corridor.GetComponentsInChildren<Light>(true), l => l.name.StartsWith("FixtureLight", StringComparison.Ordinal));
        tubeEnabled = new bool[tubes.Length];
        for (int i = 0; i < tubes.Length; i++)
        {
            tubeEnabled[i] = tubes[i].enabled;
            tubes[i].enabled = false;
        }
        diffusers = Array.FindAll(corridor.GetComponentsInChildren<MeshRenderer>(true),
            r => r.name.StartsWith("LampDiffuser", StringComparison.Ordinal) || r.name == "Diffuser" && r.transform.parent.name == "HallLamp");
        diffuserState = new MaterialPropertyBlock[diffusers.Length];
        var working = new MaterialPropertyBlock();
        for (int i = 0; i < diffusers.Length; i++)
        {
            diffuserState[i] = new MaterialPropertyBlock();
            diffusers[i].GetPropertyBlock(diffuserState[i]);
            diffusers[i].GetPropertyBlock(working);
            working.SetColor("_EmissionColor", Color.black);
            diffusers[i].SetPropertyBlock(working);
        }
    }

    internal void Apply(ShowcaseWorld world, float progression, float intensity, float fillBlend)
    {
        if (receivers == null) return;

        bool dark = world == ShowcaseWorld.Blackout;
        bool day = world == ShowcaseWorld.Daylight;
        Color tint = dark ? new Color(.83f, .89f, .91f) :
            day ? new Color(1f, .94f, .83f) : new Color(.76f, .86f, 1f);
        float dusk = Mathf.Clamp01(progression);
        float remainingDaylight = (1f - dusk) * (1f - dusk);
        float bounce = dark ? .055f : (day ? .68f * remainingDaylight : .48f) * intensity;
        Color sky = new Color(tint.r * bounce, tint.g * bounce, tint.b * bounce, 1);
        if (sky != previousSky)
        {
            skyIrradiance.SetPixel(0, 0, sky);
            skyIrradiance.Apply(false, false);
            previousSky = sky;
        }
        for (int i = 0; i < fill.Length; i++)
        {
            float strength = dark ? .45f : (day ? 13f : 9f) * intensity;
            if (day) strength *= remainingDaylight;
            if (dark && i > 0) strength *= 1 - Mathf.SmoothStep(0, 1, progression * 2 - (2 - i) * .55f);
            fill[i].color = tint;
            fill[i].intensity = strength * Mathf.SmoothStep(0f, 1f, fillBlend);
        }
    }

    internal void Restore()
    {
        if (receivers == null) return;
        for (int i = 0; i < receivers.Length; i++)
            if (receivers[i] != null) receivers[i].lightmapIndex = atlas[i];
        LightmapSettings.lightmaps = nightMaps;
        nightMaps = null;
        if (tubes != null)
        {
            for (int i = 0; i < tubes.Length; i++)
                if (tubes[i] != null) tubes[i].enabled = tubeEnabled[i];
            for (int i = 0; i < diffusers.Length; i++)
                if (diffusers[i] != null) diffusers[i].SetPropertyBlock(diffuserState[i]);
            tubes = null;
            tubeEnabled = null;
            diffusers = null;
            diffuserState = null;
        }
        if (restoreStreetlight && streetlight != null) streetlight.enabled = streetlightEnabled;
        foreach (var light in fill)
            if (light != null) light.enabled = false;
        receivers = null;
        atlas = null;
    }

    internal void Dispose()
    {
        Restore();
        if (skyIrradiance != null) UnityEngine.Object.Destroy(skyIrradiance);
        foreach (var light in fill)
            if (light != null) UnityEngine.Object.Destroy(light.gameObject);
    }
}
