using UnityEngine;

// Local reflected light for fixtures whose output changes during an encounter.
// The main Light remains the single source of truth, including during restoration.
[RequireComponent(typeof(Light))]
public sealed class FixtureBounce : MonoBehaviour
{
    [SerializeField] private Light reflectedLight;
    [SerializeField] private Renderer[] diffusers;
    [SerializeField] private ReflectionProbe reflection;
    private Light source;
    private float nominalIntensity, reflectedIntensity, probeIntensity;
    private MaterialPropertyBlock block;
    private float lastScale = -1;
    private Color lastColor;
    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    private static readonly int Surface = Shader.PropertyToID("_BaseColor");

    private void Awake()
    {
        source = GetComponent<Light>();
        nominalIntensity = source != null ? source.intensity : 0;
        reflectedIntensity = reflectedLight != null ? reflectedLight.intensity : 0;
        probeIntensity = reflection != null ? reflection.intensity : 0;
        block = new MaterialPropertyBlock();
    }

    private void OnEnable() => lastScale = -1;

    private void LateUpdate()
    {
        if (source == null) return;
        float scale = source.enabled && nominalIntensity > 0 ? source.intensity / nominalIntensity : 0;
        if (scale == lastScale && source.color == lastColor) return;
        lastScale = scale;
        lastColor = source.color;
        if (reflection != null) reflection.intensity = probeIntensity * scale;
        if (reflectedLight != null)
        {
            reflectedLight.intensity = reflectedIntensity * scale;
            reflectedLight.color = source.color;
        }
        if (diffusers == null) return;
        foreach (var diffuser in diffusers)
        {
            if (diffuser == null) continue;
            var material = diffuser.sharedMaterial;
            if (material == null) continue;
            diffuser.GetPropertyBlock(block);
            block.SetColor(Emission, material.GetColor(Emission) * scale);
            block.SetColor(Surface, material.GetColor(Surface) * Mathf.Lerp(.1f, 1f, scale));
            diffuser.SetPropertyBlock(block);
        }
    }
}
