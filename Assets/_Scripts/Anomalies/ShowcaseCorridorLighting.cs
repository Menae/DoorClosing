using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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
    private float[] tubeIntensity;
    private Color[] diffuserSurface, diffuserEmission;
    private readonly MaterialPropertyBlock lampBlock = new MaterialPropertyBlock();
    private Volume daylightVolume;
    private VolumeProfile daylightProfile;
    private ColorAdjustments daylightFilter;
    private ReflectionProbeUsage[] originalReflections;
    private LightProbeUsage[] originalProbes;
    private MaterialPropertyBlock[] previousSurfaceBlocks;
    private static readonly SphericalHarmonicsL2[] NightAmbient = { new SphericalHarmonicsL2() };
    private Renderer[] reflectiveSurfaces;
    private bool suppressingReflections;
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
        if (world is ShowcaseWorld.Daylight or ShowcaseWorld.Blackout)
        {
            CacheTubes();
            if (world == ShowcaseWorld.Daylight) SetTubeGlow(0f, dimCover: false);
            else
            {
                reflectiveSurfaces = Array.FindAll(corridor.GetComponentsInChildren<MeshRenderer>(true),
                    r => Array.IndexOf(diffusers, r) < 0 && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_BaseColor"));
                originalProbes = Array.ConvertAll(reflectiveSurfaces, r => r.lightProbeUsage);
                previousSurfaceBlocks = new MaterialPropertyBlock[reflectiveSurfaces.Length];
                originalReflections = Array.ConvertAll(reflectiveSurfaces, r => r.reflectionProbeUsage);
            }
        }
    }

    private void CacheTubes()
    {
        tubes = Array.FindAll(corridor.GetComponentsInChildren<Light>(true),
            l => l.transform.parent != null && (l.name.StartsWith("FixtureLight", StringComparison.Ordinal) ||
                l.transform.parent.name.StartsWith("FixtureLight", StringComparison.Ordinal)));
        tubeEnabled = Array.ConvertAll(tubes, l => l.enabled);
        tubeIntensity = Array.ConvertAll(tubes, l => l.intensity);
        diffusers = Array.FindAll(corridor.GetComponentsInChildren<MeshRenderer>(true),
            r => r.name.StartsWith("LampDiffuser", StringComparison.Ordinal) || r.name == "Diffuser" && r.transform.parent.name == "HallLamp");
        diffuserSurface = Array.ConvertAll(diffusers, r => r.sharedMaterial.GetColor("_BaseColor"));
        diffuserEmission = Array.ConvertAll(diffusers, r => r.sharedMaterial.GetColor("_EmissionColor"));
        diffuserState = new MaterialPropertyBlock[diffusers.Length];
        for (int i = 0; i < diffusers.Length; i++)
        {
            diffuserState[i] = new MaterialPropertyBlock();
            diffusers[i].GetPropertyBlock(diffuserState[i]);
        }
    }

    internal void SetBlackoutGlow(float glow)
    {
        SetTubeGlow(glow, dimCover: true);
        if (reflectiveSurfaces == null || suppressingReflections == (glow == 0f)) return;
        suppressingReflections = glow == 0f;
        for (int i = 0; i < reflectiveSurfaces.Length; i++)
        {
            var surface = reflectiveSurfaces[i];
            if (surface == null) continue;
            if (suppressingReflections)
            {
                previousSurfaceBlocks[i] = new MaterialPropertyBlock();
                surface.GetPropertyBlock(previousSurfaceBlocks[i]);
                surface.GetPropertyBlock(lampBlock);
                lampBlock.CopySHCoefficientArraysFrom(NightAmbient);
                lampBlock.SetFloat("_Smoothness", .03f);
                lampBlock.SetFloat("_Metallic", 0f);
                surface.lightProbeUsage = LightProbeUsage.CustomProvided;
                surface.reflectionProbeUsage = ReflectionProbeUsage.Off;
                surface.SetPropertyBlock(lampBlock);
            }
            else RestoreSurface(i);
        }
    }

    private void SetTubeGlow(float glow, bool dimCover)
    {
        if (tubes == null) return;
        for (int i = 0; i < tubes.Length; i++)
        {
            tubes[i].enabled = tubeEnabled[i] && glow > 0f;
            tubes[i].intensity = tubeIntensity[i] * glow;
        }
        for (int i = 0; i < diffusers.Length; i++)
        {
            diffusers[i].GetPropertyBlock(lampBlock);
            lampBlock.SetColor("_EmissionColor", diffuserEmission[i] * glow);
            if (dimCover) lampBlock.SetColor("_BaseColor", diffuserSurface[i] * Mathf.Lerp(.12f, 1f, glow));
            diffusers[i].SetPropertyBlock(lampBlock);
        }
    }

    private void RestoreSurface(int i)
    {
        var surface = reflectiveSurfaces[i];
        if (surface == null) return;
        surface.lightProbeUsage = originalProbes[i];
        surface.reflectionProbeUsage = originalReflections[i];
        surface.SetPropertyBlock(previousSurfaceBlocks[i].isEmpty ? null : previousSurfaceBlocks[i]);
    }

    internal void SetDaylightFilter(float darkness, bool dying = false)
    {
        if (daylightVolume == null)
        {
            if (darkness <= 0f || corridor == null) return;
            var go = new GameObject("昼の暗がり");
            go.transform.SetParent(corridor, false);
            daylightVolume = go.AddComponent<Volume>();
            daylightVolume.isGlobal = true;
            daylightVolume.priority = 1000f;
            daylightProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            daylightVolume.sharedProfile = daylightProfile;
            daylightFilter = daylightProfile.Add<ColorAdjustments>();
            daylightFilter.colorFilter.Override(Color.black);
        }
        float weight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.6f, 1f, darkness));
        daylightVolume.weight = dying ? weight : Mathf.Min(.9f, weight);
    }

    internal IEnumerator ReleaseDaylightFilter()
    {
        if (daylightVolume == null || daylightVolume.weight <= 0f) yield break;
        float start = Time.time;
        float weight = daylightVolume.weight;
        const float seconds = .5f;
        while (Time.time - start < seconds)
        {
            daylightVolume.weight = Mathf.SmoothStep(weight, 0f, (Time.time - start) / seconds);
            yield return null;
        }
        daylightVolume.weight = 0f;
    }

    internal static float DaylightIrradiance(float progress)
    {
        float light = 1f - Mathf.Clamp01(progress);
        return light * light;
    }

    internal void Apply(ShowcaseWorld world, float progression, float intensity, float fillBlend)
    {
        if (receivers == null) return;

        bool dark = world == ShowcaseWorld.Blackout;
        bool day = world == ShowcaseWorld.Daylight;
        Color tint = dark ? new Color(.83f, .89f, .91f) :
            day ? new Color(1f, .94f, .83f) : new Color(.76f, .86f, 1f);
        float dusk = Mathf.Clamp01(progression);
        float remainingDaylight = DaylightIrradiance(dusk);
        float bounce = dark ? Mathf.Lerp(.055f, .0008f, dusk) : (day ? .68f * remainingDaylight : .48f) * intensity;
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
            if (dark) strength *= 1f - dusk;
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
                if (tubes[i] != null) { tubes[i].enabled = tubeEnabled[i]; tubes[i].intensity = tubeIntensity[i]; }
            for (int i = 0; i < diffusers.Length; i++)
                if (diffusers[i] != null) diffusers[i].SetPropertyBlock(diffuserState[i]);
            tubes = null;
            tubeEnabled = null;
            diffusers = null;
            diffuserState = null;
        }
        if (suppressingReflections)
            for (int i = 0; i < reflectiveSurfaces.Length; i++)
                RestoreSurface(i);
        suppressingReflections = false;
        reflectiveSurfaces = null;
        if (daylightVolume != null) daylightVolume.weight = 0f;
        if (restoreStreetlight && streetlight != null) streetlight.enabled = streetlightEnabled;
        foreach (var light in fill)
            if (light != null) light.enabled = false;
        receivers = null;
        atlas = null;
    }

    internal void Dispose()
    {
        Restore();
        if (daylightVolume != null) UnityEngine.Object.Destroy(daylightVolume.gameObject);
        if (daylightFilter != null) UnityEngine.Object.Destroy(daylightFilter);
        if (daylightProfile != null) UnityEngine.Object.Destroy(daylightProfile);
        if (skyIrradiance != null) UnityEngine.Object.Destroy(skyIrradiance);
        foreach (var light in fill)
            if (light != null) UnityEngine.Object.Destroy(light.gameObject);
    }
}
