using UnityEngine;
using UnityEngine.Rendering;

// Cabin surfaces normally receive the building's baked ambient and reflection lighting.
// Supply a dark local probe while the fixture is off. Emissive panel materials stay live.
internal sealed class CabinIndirectLight
{
    // The Homecoming lights use layers 0 and 1. Layer 7 keeps the opaque cabin in
    // the camera's render passes without picking up light from overlapping landings.
    private const uint UnpoweredLayer = 1u << 7;
    private readonly MeshRenderer unlitLegend;
    private readonly bool ceiling;
    private static readonly int SurfaceColor = Shader.PropertyToID("_BaseColor");
    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    private static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
    private static readonly int Metallic = Shader.PropertyToID("_Metallic");
    private static readonly int MetricUV = Shader.PropertyToID("_UseMetricUV");
    private static readonly int FaceColor = Shader.PropertyToID("_FaceColor");
    private static readonly int WireColor = Shader.PropertyToID("_WireColor");
    private struct PreviousLighting
    {
        public uint layers;
        public LightProbeUsage probe;
        public ReflectionProbeUsage reflection;
        public MaterialPropertyBlock properties;
    }

    private readonly MeshRenderer[] surfaces;
    private readonly PreviousLighting[] previous;
    private readonly MaterialPropertyBlock working = new MaterialPropertyBlock();
    private static readonly SphericalHarmonicsL2[] Unlit = { new SphericalHarmonicsL2() };
    private bool dark;

    internal CabinIndirectLight(MeshRenderer[] surfaces, MeshRenderer unlitLegend = null, bool ceiling = false)
    {
        this.surfaces = surfaces;
        this.unlitLegend = unlitLegend;
        this.ceiling = ceiling;
        previous = new PreviousLighting[surfaces.Length];
    }

    internal void SetBlackout(bool value)
    {
        if (value == dark) return;
        dark = value;
        for (int i = 0; i < surfaces.Length; i++)
        {
            var surface = surfaces[i];
            if (surface == null) continue;
            ref var before = ref previous[i];
            if (dark)
            {
                before.layers = surface.renderingLayerMask;
                before.probe = surface.lightProbeUsage;
                before.reflection = surface.reflectionProbeUsage;
                surface.GetPropertyBlock(working);
                if (!working.isEmpty || before.properties != null)
                {
                    before.properties ??= new MaterialPropertyBlock();
                    surface.GetPropertyBlock(before.properties);
                }
                surface.renderingLayerMask = UnpoweredLayer;
                working.CopySHCoefficientArraysFrom(Unlit);
                if (surface == unlitLegend) working.SetColor(FaceColor, Color.black);
                // Raised panels lie outside the cabin reflection probe. The procedural
                // finish on the doorway also samples the building's environment.
                var finish = surface.sharedMaterial;
                if (ceiling || (finish != null && finish.HasProperty(MetricUV)))
                {
                    working.SetColor(Emission, Color.black);
                    working.SetColor(SurfaceColor, Color.black);
                    working.SetFloat(Smoothness, 0);
                    working.SetFloat(Metallic, 1);
                }
                if (finish != null && finish.HasProperty(WireColor))
                    working.SetColor(WireColor, Color.black);
                surface.lightProbeUsage = LightProbeUsage.CustomProvided;
                surface.reflectionProbeUsage = ReflectionProbeUsage.Off;
                surface.SetPropertyBlock(working);
            }
            else
            {
                surface.renderingLayerMask = before.layers;
                surface.lightProbeUsage = before.probe;
                surface.reflectionProbeUsage = before.reflection;
                surface.SetPropertyBlock(before.properties != null && !before.properties.isEmpty ? before.properties : null);
            }
        }
    }
}
