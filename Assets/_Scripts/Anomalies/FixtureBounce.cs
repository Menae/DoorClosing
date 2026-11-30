using UnityEngine;

// Local reflected light for fixtures whose output changes during an encounter.
// The main Light remains the single source of truth, including during restoration.
[RequireComponent(typeof(Light))]
public sealed class FixtureBounce : MonoBehaviour
{
    [SerializeField] private Light reflectedLight;
    [SerializeField] private float nominalIntensity = 1f;
    [SerializeField] private float reflectedIntensity = 1f;
    [SerializeField] private Renderer[] diffusers;
    private Light source;
    private MaterialPropertyBlock block;
    private float lastScale = -1;
    private Color lastColor;
    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    private static readonly int Surface = Shader.PropertyToID("_BaseColor");

    private void Awake()
    {
        source = GetComponent<Light>();
        block = new MaterialPropertyBlock();
    }

    private void OnEnable() => lastScale = -1;

    private void LateUpdate()
    {
        float scale = source.enabled ? source.intensity / Mathf.Max(.001f, nominalIntensity) : 0;
        if (scale == lastScale && source.color == lastColor) return;
        lastScale = scale;
        lastColor = source.color;
        reflectedLight.intensity = reflectedIntensity * scale;
        reflectedLight.color = source.color;
        foreach (var diffuser in diffusers)
        {
            var material = diffuser.sharedMaterial;
            diffuser.GetPropertyBlock(block);
            block.SetColor(Emission, material.GetColor(Emission) * scale);
            block.SetColor(Surface, material.GetColor(Surface) * Mathf.Lerp(.1f, 1f, scale));
            diffuser.SetPropertyBlock(block);
        }
    }
}
