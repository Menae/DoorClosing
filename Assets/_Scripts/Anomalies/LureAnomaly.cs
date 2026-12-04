using TMPro;
using UnityEngine;

public class LureAnomaly : AnomalyBehaviour
{
    [Header("Lure")]
    [SerializeField] private GameObject hallwayRoot;
    [SerializeField] private TMP_Text plateText;
    [SerializeField] private string fakePlateString = "708";
    [SerializeField] private Light hallwayLight;
    [SerializeField] private Color hallwayRevealColor = new Color(0.25f, 1f, 0.35f);
    [SerializeField] private AudioSource revealDrone;
    [SerializeField] private Renderer wetSurface;

    private const float RevealedLightIntensityScale = 0.3f;
    private const string BrokenPlateString = "7#8";
    private const float TrialRevealLightIntensity = 5f;
    private const float TrialGraceLightIntensity = 3.5f;

    private AudioClip generatedRevealClip;
    private bool usesGeneratedRevealLight;
    private LureCorridorPresentation presentation;
    private ApartmentFootsteps footsteps;
    private ReflectionProbe wetReflection;
    private MaterialPropertyBlock wetProperties;
    private AudioSource wetSplash;
    [SerializeField, AudioLabel("バケツの水"), Tooltip("濡れた廊下で背後から聞こえる水音。")]
    private AudioClip bucketSound;
    [SerializeField, AudioLabel("廊下の機械音"), Tooltip("正体が見えたとき、廊下の向こうで鳴るうなり。")]
    private AudioClip revealSound;

    internal bool IsWet => wetSurface != null;

    private BeatDefinition definition;
    internal void BindPresentation(LureCorridorPresentation value, BeatDefinition beat)
    {
        presentation = value;
        definition = beat;
    }

    private bool IsShowcase => definition != null && definition.Showcase != ShowcaseWorld.None;

    protected override void Awake()
    {
        base.Awake();
        if (IsWet)
        {
            wetReflection = GetComponentInChildren<ReflectionProbe>(true);
            if (wetReflection != null) wetReflection.enabled = false;
            SetWetReflectionScale(1f);
        }
        else if (!TryGetComponent<PillarBlockade>(out _)) EnsurePrototypeRevealPresentation();

        if (hallwayRoot != null)
        {
            hallwayRoot.SetActive(false);
        }
    }

    // Appearance is prepared while the doors are still closed. Input/danger stays
    // owned by Diagnosis, so looking through the first gap cannot advance the timer.
    internal void PrepareArrival()
    {
        if (IsShowcase)
        {
            if (presentation != null) presentation.Begin(this, definition);
            return;
        }
        SetActiveIfPresent(hallwayRoot, nameof(hallwayRoot), true);
        if (IsWet)
        {
            footsteps ??= FindFirstObjectByType<ApartmentFootsteps>();
            if (footsteps != null) footsteps.SetWetFloor(this);
        }
        if (plateText != null || presentation == null)
            SetTextOrLog(plateText, nameof(plateText), GameTextCollection.Get(this, "lure.plate", fakePlateString));
    }

    public override void OnDiagnosisStart()
    {
        if (IsShowcase) return;
        base.OnDiagnosisStart();
        PrepareArrival();
        if (presentation != null) presentation.Begin(this);
    }

    public override void OnReveal()
    {
        if (presentation != null)
        {
            if (IsShowcase || !TryGetComponent<PillarBlockade>(out _)) presentation.Reveal(this);
            return;
        }
        if (IsWet) return;
        EnsurePrototypeRevealPresentation();
        base.OnReveal();

        if (HasReference(hallwayLight, nameof(hallwayLight)))
        {
            hallwayLight.color = hallwayRevealColor;
            hallwayLight.intensity = usesGeneratedRevealLight
                ? TrialRevealLightIntensity
                : hallwayLight.intensity * RevealedLightIntensityScale;
            hallwayLight.gameObject.SetActive(true);
        }

        PlayAudioOrLog(revealDrone, nameof(revealDrone), "Lure reveal drone playback");
        SetTextOrLog(plateText, nameof(plateText), GameTextCollection.Get(this, "lure.broken", BrokenPlateString));
    }

    public override void OnGraceStart()
    {
        if (presentation != null) return;
        base.OnGraceStart();
        if (hallwayLight != null)
        {
            hallwayLight.color = new Color(1f, 0.45f, 0.08f);
            if (usesGeneratedRevealLight)
            {
                hallwayLight.intensity = TrialGraceLightIntensity;
            }
        }
    }

    public override void OnGraceEnd(bool recovered)
    {
        if (presentation != null) return;
        base.OnGraceEnd(recovered);
        if (recovered && hallwayLight != null)
        {
            hallwayLight.color = new Color(0.2f, 0.8f, 0.45f);
        }
    }

    public override void OnCleanup()
    {
        if (presentation != null) presentation.Restore(this);
        base.OnCleanup();
        SetActiveIfPresent(hallwayRoot, nameof(hallwayRoot), false);
        StopLandingAudio();
        if (footsteps != null) footsteps.ClearWetFloor(this);

        if (generatedRevealClip != null)
        {
            Destroy(generatedRevealClip);
            generatedRevealClip = null;
        }
    }

    internal void StopLandingAudio()
    {
        presentation?.StopLandingAudio(this);
        if (wetSplash != null) wetSplash.Stop();
        if (revealDrone != null) revealDrone.Stop();
    }

    internal void PlayWetOverloadSplash(Transform player)
    {
        if (wetSplash == null) PlayWetBoundarySplash(player);
    }

    protected override void OnDestroy()
    {
        if (presentation != null) presentation.Restore(this);
        if (footsteps != null) footsteps.ClearWetFloor(this);
        if (generatedRevealClip != null) Destroy(generatedRevealClip);
        base.OnDestroy();
    }

    internal void PlayWetBoundarySplash(Transform player)
    {
        if (!IsWet || player == null) return;
        if (wetSplash == null)
        {
            var origin = new GameObject("Wet corridor bucket splash");
            origin.transform.SetParent(transform, false);
            wetSplash = origin.AddComponent<AudioSource>();
            wetSplash.playOnAwake = false;
            wetSplash.spatialBlend = 1f;
            wetSplash.dopplerLevel = 0f;
            wetSplash.volume = .62f;
            wetSplash.minDistance = 1.35f;
            wetSplash.maxDistance = 9f;
            wetSplash.clip = bucketSound;
        }
        wetSplash.transform.position = player.position - player.forward;
        wetSplash.Play();
    }

    internal void SetWetReflectionScale(float scale)
    {
        if (wetReflection == null || wetReflection.customBakedTexture == null) return;
        wetProperties ??= new MaterialPropertyBlock();
        wetSurface.GetPropertyBlock(wetProperties);
        Vector3 center = wetReflection.transform.TransformPoint(wetReflection.center);
        Vector3 half = wetReflection.size * .5f;
        Vector3 origin = wetReflection.transform.position;
        wetProperties.SetTexture("_WetReflection", wetReflection.customBakedTexture);
        wetProperties.SetVector("_WetReflectionOrigin", new Vector4(origin.x, origin.y, origin.z, 1f));
        wetProperties.SetVector("_WetReflectionMin", center - half);
        wetProperties.SetVector("_WetReflectionMax", center + half);
        wetProperties.SetFloat("_WetReflectionStrength", wetReflection.intensity * scale);
        wetSurface.SetPropertyBlock(wetProperties);
    }

    internal bool HasWaterAt(Vector3 feet)
    {
        if (!IsWet || !wetSurface.gameObject.activeInHierarchy) return false;
        var bounds = wetSurface.bounds;
        if (feet.x < bounds.min.x || feet.x > bounds.max.x || feet.z < bounds.min.z || feet.z > bounds.max.z ||
            Mathf.Abs(feet.y - bounds.center.y) > .18f) return false;
        // Use the same world-space mask as WetFloor.shader, including its dry patches.
        var p = new Vector2(feet.x, feet.z);
        float water = Noise(p * .95f + new Vector2(3.1f, 7.7f)) + Noise(p * 4.3f) * .13f;
        float margin = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.18f, 1.55f, Mathf.Abs(p.x + .16f * Mathf.Sin(p.y * 1.2f))));
        return (water - (1f - wetSurface.sharedMaterial.GetFloat("_Coverage"))) * margin >= .012f;
    }

    private static float Noise(Vector2 point)
    {
        Vector2 cell = new Vector2(Mathf.Floor(point.x), Mathf.Floor(point.y));
        Vector2 f = point - cell;
        f = new Vector2(Mathf.SmoothStep(0f, 1f, f.x), Mathf.SmoothStep(0f, 1f, f.y));
        static float Hash(Vector2 p)
        {
            float value = Mathf.Sin(Vector2.Dot(p, new Vector2(127.1f, 311.7f))) * 43758.5453f;
            return value - Mathf.Floor(value);
        }
        return Mathf.Lerp(Mathf.Lerp(Hash(cell), Hash(cell + Vector2.right), f.x),
            Mathf.Lerp(Hash(cell + Vector2.up), Hash(cell + Vector2.one), f.x), f.y);
    }

    private void EnsurePrototypeRevealPresentation()
    {
        if (hallwayLight == null && hallwayRoot != null)
        {
            usesGeneratedRevealLight = true;
            GameObject lightObject = new GameObject("TrialRevealLight");
            lightObject.transform.SetParent(hallwayRoot.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, 0f, 1.1f);
            hallwayLight = lightObject.AddComponent<Light>();
            hallwayLight.type = LightType.Point;
            hallwayLight.range = 7f;
            hallwayLight.intensity = TrialRevealLightIntensity;
            hallwayLight.shadows = LightShadows.None;
            lightObject.SetActive(false);
        }

        if (revealDrone == null)
        {
            revealDrone = gameObject.AddComponent<AudioSource>();
            revealDrone.playOnAwake = false;
            revealDrone.loop = true;
            revealDrone.spatialBlend = 0.65f;
            revealDrone.volume = 0.28f;
            revealDrone.pitch = 0.65f;
        }
        if (revealSound != null) revealDrone.clip = revealSound;
        else if (revealDrone.clip == null)
            revealDrone.clip = generatedRevealClip = GeneratedTone.CreateMechanicalLoop("LureTrialRevealDrone");
    }
}
