using System.Collections;
using UnityEngine;

/// <summary>Visual extension above the cabin. Never moves the player, controls or colliders.</summary>
public sealed class SpatialCabinPresentation : MonoBehaviour
{
    [SerializeField] private Transform movingCeiling;
    [SerializeField] private Transform upperWalls;
    [SerializeField] private GameObject visualRoot;
    [SerializeField] private string sourceRootName = "Building";
    [SerializeField] private string[] sourceCeilingPaths;
    [SerializeField, Min(0)] private float diagnosisRise = 4f;
    [SerializeField, Min(0)] private float revealedRise = 6f;
    [SerializeField, Min(.1f)] private float riseSeconds = 3f;
    [SerializeField, Min(.1f)] private float revealSeconds = 1.4f;

    [SerializeField, AudioLabel("天井のきしみ"), Tooltip("天井が上がっている間だけ繰り返す金属の音。")]
    private AudioSource riseSpeaker;
    private Renderer[] originals;
    private CabinIndirectLight raisedSurfaces;
    private bool[] originalEnabled;
    private Light[] cabinLights;
    private float[] cabinLightIntensities;
    private Light upperFill;
    private float upperFillIntensity, descentStart;
    private CabinPowerPresentation cabinPower;
    private Coroutine motion;
    private bool ownsCeiling;
    public float CurrentRise { get; private set; }
    public bool IsActive => ownsCeiling;

    internal void BindCabinPower(CabinPowerPresentation presentation) => cabinPower = presentation;

    private void Awake()
    {
        upperFill = visualRoot.GetComponentInChildren<Light>(true);
        raisedSurfaces = new CabinIndirectLight(visualRoot.GetComponentsInChildren<MeshRenderer>(true), ceiling: true);
        if (upperFill != null) upperFillIntensity = upperFill.intensity;
        visualRoot.SetActive(false);
    }

    public void Begin() => Begin(riseSeconds);

    internal void Begin(float untilReveal)
    {
        Restore();
        Transform building = null;
        foreach (var root in gameObject.scene.GetRootGameObjects())
            if (root.name == sourceRootName) building = root.transform;
        if (building == null || sourceCeilingPaths == null || sourceCeilingPaths.Length == 0)
        {
            Debug.LogError("空間異常の元天井が見つかりません。Prefabの接続設定を確認してください。", this);
            return;
        }
        originals = new Renderer[sourceCeilingPaths.Length];
        originalEnabled = new bool[originals.Length];
        // Validate every binding before changing any source renderer.
        for (int i = 0; i < originals.Length; i++)
        {
            var source = building.Find(sourceCeilingPaths[i]);
            originals[i] = source != null ? source.GetComponent<Renderer>() : null;
            if (originals[i] == null)
            {
                Debug.LogError("空間異常の接続切れ: " + sourceCeilingPaths[i], this);
                return;
            }
            originalEnabled[i] = originals[i].enabled;
        }
        var fixture = building.Find("CeilingLight");
        cabinLights = fixture != null ? fixture.GetComponentsInChildren<Light>(true) : System.Array.Empty<Light>();
        cabinPower?.FinishPenaltyPulse();
        cabinLightIntensities = System.Array.ConvertAll(cabinLights, light => light.intensity);
        MatchCeilingLighting();
        ownsCeiling = true;
        SetRise(0);
        AnimateTo(diagnosisRise, untilReveal > 0f ? untilReveal : riseSeconds);
    }

    public void Reveal() => Reveal(revealSeconds);

    internal void Reveal(float untilGrace)
    {
        if (ownsCeiling) AnimateTo(Mathf.Max(diagnosisRise, revealedRise), untilGrace > 0f ? untilGrace : revealSeconds);
    }

    private void AnimateTo(float target, float seconds)
    {
        if (motion != null) StopCoroutine(motion);
        motion = StartCoroutine(Rise(target, seconds));
    }

    private IEnumerator Rise(float target, float seconds)
    {
        float start = CurrentRise;
        for (float elapsed = 0; elapsed < seconds; elapsed += Time.deltaTime)
        {
            SetRise(Mathf.Lerp(start, target, Mathf.SmoothStep(0, 1, elapsed / seconds)));
            if (CurrentRise > start && riseSpeaker != null && !riseSpeaker.isPlaying && !AudioListener.pause)
                riseSpeaker.Play();
            yield return null;
        }
        SetRise(target);
        if (riseSpeaker != null) riseSpeaker.Stop();
        motion = null;
    }

    private void SetRise(float height)
    {
        CurrentRise = height;
        if (movingCeiling != null) movingCeiling.localPosition = Vector3.up * height;
        if (upperWalls != null) upperWalls.localScale = new Vector3(1, Mathf.Max(.001f, height), 1);
        if (!ownsCeiling) return;
        bool raised = height > 0f;
        if (visualRoot != null && visualRoot.activeSelf != raised)
        {
            for (int i = 0; i < originals.Length; i++)
                if (originals[i] != null) originals[i].enabled = !raised && originalEnabled[i];
            visualRoot.SetActive(raised);
        }
        float attenuation = 1f / (1f + .34f * height * height);
        for (int i = 0; i < cabinLights.Length; i++)
            if (cabinLights[i] != null) cabinLights[i].intensity = cabinLightIntensities[i] * attenuation;
        if (upperFill != null) upperFill.intensity = upperFillIntensity * Mathf.SmoothStep(0, 1, height / .8f);
    }

    private void MatchCeilingLighting()
    {
        var block = new MaterialPropertyBlock();
        foreach (var replacement in movingCeiling.GetComponentsInChildren<Renderer>(true))
        {
            foreach (var source in originals)
            {
                if (source.name != replacement.name ||
                    (source.bounds.center - replacement.bounds.center).sqrMagnitude > .0001f) continue;
                replacement.lightmapIndex = source.lightmapIndex;
                replacement.lightmapScaleOffset = source.lightmapScaleOffset;
                replacement.lightProbeUsage = source.lightProbeUsage;
                replacement.reflectionProbeUsage = source.reflectionProbeUsage;
                replacement.probeAnchor = source.probeAnchor;
                replacement.shadowCastingMode = source.shadowCastingMode;
                replacement.receiveShadows = source.receiveShadows;
                source.GetPropertyBlock(block);
                replacement.SetPropertyBlock(block);
                break;
            }
        }
    }

    internal void BeginBrakeDescent()
    {
        FreezeRise();
        descentStart = CurrentRise;
    }

    internal void FreezeRise()
    {
        if (motion != null) StopCoroutine(motion);
        motion = null;
        if (riseSpeaker != null) riseSpeaker.Stop();
    }

    internal void ApplyBrakeDescent(float progress) => SetRise(descentStart * (1f - progress * progress));

    internal void SetBrakeBlackout(bool dark)
    {
        if (upperFill != null) upperFill.enabled = !dark;
        raisedSurfaces.SetBlackout(dark);
    }

    public void Restore()
    {
        if (raisedSurfaces != null) SetBrakeBlackout(false);
        if (motion != null) StopCoroutine(motion);
        motion = null;
        if (riseSpeaker != null) riseSpeaker.Stop();
        if (ownsCeiling)
        {
            SetRise(0);
            for (int i = 0; i < originals.Length; i++)
                if (originals[i] != null) originals[i].enabled = originalEnabled[i];
        }
        ownsCeiling = false;
        if (visualRoot != null) visualRoot.SetActive(false);
        if (movingCeiling != null && upperWalls != null) SetRise(0);
    }

    private void OnDisable() => Restore();
    private void OnDestroy() => Restore();
}
