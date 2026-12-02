using System;
using System.Collections;
using UnityEngine;

// Scene-owned presentation only. BeatStateMachine remains the authority for input, deadlines and outcomes.
public sealed class LureCorridorPresentation : MonoBehaviour
{
    [Serializable]
    private sealed class Lamp
    {
        public Light light;
        public Renderer diffuser;
        [NonSerialized] public float intensity;
        [NonSerialized] public Color surface, emission;
        [NonSerialized] public MaterialPropertyBlock original, working;
    }
    [Header("奥から手前の順。帰路の照明は含めない")]
    [SerializeField] private Lamp[] lamps = Array.Empty<Lamp>();
    [Header("誤降車後の変化")]
    [SerializeField, Min(0)] private float lampInterval = .35f;
    [SerializeField, Min(0)] private float fadeSeconds = .65f;
    [SerializeField, Range(0, 1)] private float remainingLight = .06f;
    [Header("奥から聞こえる低い設備音")]
    [SerializeField] private AudioSource drone;
    [SerializeField, Range(0, 1)] private float droneVolume = .12f;
    [SerializeField, Min(0)] private float soundFadeSeconds = 1.2f;
    [Header("偽8階の見せ場")]
    [SerializeField] private Transform corridor;
    [SerializeField] private Light streetlight;
    [Header("昼・夜景がないときの805")]
    [SerializeField] private GameObject[] closedHomeFacade = Array.Empty<GameObject>();
    [SerializeField] private GameObject showcaseHomeFacade;
    [SerializeField] private Transform showcaseHomeHinge;
    [SerializeField] private Renderer showcaseHomeVoid;
    private MaterialPropertyBlock voidColor;
    private bool[] closedFacadeActive;
    private float homeDoorAngle;
    private BeatDefinition showcase;
    private ShowcaseCorridorLighting lightingRig;
    private ShowcaseScenery scenery;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private LureAnomaly owner;
    private bool hasSnapshot, revealing, overloadEscalation, escalationPaused, heldForDeathFade;
    private float elapsed;
    private float soundElapsed;
    private float previousVolume;
    private float exteriorFillBlend;
    private bool exteriorFillOpening;
    private ReflectionProbe wetReflection;
    private float originalReflection;
    public bool IsRevealing => revealing;
    internal void PauseEscalation(bool paused) => escalationPaused = paused;
    internal void HoldForDeathFade() => heldForDeathFade = true;
    internal bool HasFatalHomeDoor => showcase != null &&
        showcase.Showcase is ShowcaseWorld.Daylight or ShowcaseWorld.Blackout && HasHomeFacade;

    private bool HasHomeFacade => showcaseHomeFacade != null && showcaseHomeHinge != null && showcaseHomeVoid != null &&
        closedHomeFacade is { Length: > 0 } && Array.TrueForAll(closedHomeFacade, part => part != null);

    internal IEnumerator OpenFatalHomeDoor()
    {
        if (!ShowHomeFacade()) yield break;
        float start = homeDoorAngle;
        const float openingSeconds = .9f;
        const float viewSeconds = .6f;
        float startedAt = Time.time;
        for (float elapsed = 0; elapsed < openingSeconds + viewSeconds; elapsed = Time.time - startedAt)
        {
            SetHomeDoorAngle(Mathf.SmoothStep(start, 88f, elapsed / openingSeconds));
            yield return null;
        }
        SetHomeDoorAngle(88f);
    }

    private bool ShowHomeFacade()
    {
        if (showcase == null || !HasHomeFacade) return false;
        if (showcaseHomeFacade.activeSelf) return true;
        closedFacadeActive = new bool[closedHomeFacade.Length];
        for (int i = 0; i < closedHomeFacade.Length; i++)
        {
            var part = closedHomeFacade[i];
            if (part == null) continue;
            closedFacadeActive[i] = part.activeSelf;
            part.SetActive(false);
        }
        voidColor ??= new MaterialPropertyBlock();
        voidColor.SetColor(BaseColor, showcase.Showcase == ShowcaseWorld.Daylight ? Color.white * 4f : Color.black);
        if (showcaseHomeVoid != null) showcaseHomeVoid.SetPropertyBlock(voidColor);
        if (showcaseHomeFacade == null)
        {
            RestoreHomeFacade();
            return false;
        }
        showcaseHomeFacade.SetActive(true);
        return true;
    }

    private void SetHomeDoorAngle(float angle)
    {
        homeDoorAngle = angle;
        if (showcaseHomeHinge != null) showcaseHomeHinge.localRotation = Quaternion.Euler(0, -angle, 0);
    }

    private void RestoreHomeFacade()
    {
        if (showcaseHomeFacade != null) showcaseHomeFacade.SetActive(false);
        SetHomeDoorAngle(0f);
        if (closedFacadeActive == null || closedHomeFacade == null) return;
        int count = Mathf.Min(closedFacadeActive.Length, closedHomeFacade.Length);
        for (int i = 0; i < count; i++)
            if (closedHomeFacade[i] != null) closedHomeFacade[i].SetActive(closedFacadeActive[i]);
        closedFacadeActive = null;
    }

    internal void BeginOverloadEscalation()
    {
        if (!hasSnapshot || revealing) return;
        overloadEscalation = true;
        escalationPaused = true;
        elapsed = 0;
    }

    internal void Begin(LureAnomaly source, BeatDefinition world = null)
    {
        if (hasSnapshot && owner == source && world != null && showcase != null && showcase.Showcase == world.Showcase) return;
        RestoreState();
        owner = source; hasSnapshot = true; revealing = false;
        wetReflection = source != null ? source.GetComponentInChildren<ReflectionProbe>(true) : null;
        if (wetReflection != null) originalReflection = wetReflection.intensity;
        foreach (var lamp in lamps)
        {
            if (lamp == null) continue;
            if (lamp.light != null) lamp.intensity = lamp.light.intensity;
            if (lamp.diffuser == null) continue;
            lamp.original ??= new MaterialPropertyBlock(); lamp.working ??= new MaterialPropertyBlock();
            lamp.diffuser.GetPropertyBlock(lamp.original);
            var material = lamp.diffuser.sharedMaterial;
            lamp.surface = material != null && material.HasProperty(BaseColor) ? material.GetColor(BaseColor) : Color.white;
            lamp.emission = material != null && material.HasProperty(EmissionColor) ? material.GetColor(EmissionColor) : Color.black;
        }
        if (drone != null) { previousVolume = drone.volume; drone.Stop(); }
        showcase = world;
        if (showcase != null)
        {
            PrepareWorld(showcase.Showcase);
            exteriorFillBlend = source == null ? 1f : 0f;
            lightingRig.Begin(showcase.Showcase);
            ApplyWorld(0);
            if (HasFatalHomeDoor && showcase.Showcase == ShowcaseWorld.Blackout)
            {
                ShowHomeFacade();
                SetHomeDoorAngle(11f);
            }
        }
    }

    internal void PrepareWorld(ShowcaseWorld world)
    {
        lightingRig ??= new ShowcaseCorridorLighting(corridor, streetlight);
        scenery ??= new ShowcaseScenery(corridor);
        lightingRig.Prepare();
        scenery.Prepare(world);
    }

    private void ApplyWorld(float progress)
    {
        lightingRig.Apply(showcase.Showcase, progress, showcase.ExteriorIntensity, exteriorFillBlend);
        scenery.Apply(showcase.Showcase, progress, showcase.ExteriorIntensity, showcase.ExteriorIntensity);
    }

    internal void BeginDoorOpening()
    {
        // The corridor is already ready behind the windows. Let its direct spill
        // reach the cabin gradually as the car doors uncover the landing.
        exteriorFillOpening = showcase != null && exteriorFillBlend < 1f;
    }

#if VIS_BENCHMARK || UNITY_EDITOR
    internal void PreviewWorld(BeatDefinition world, float elapsedFraction = 0)
    {
        RestoreState();
        if (world == null) return;
        Begin(null, world);
        if (elapsedFraction > 0)
        {
            elapsed = elapsedFraction * world.EscalationSeconds;
            UpdateLighting();
        }
    }
#endif

    internal void Reveal(LureAnomaly source)
    {
        if (!hasSnapshot || source != owner || revealing) return;
        revealing = true;
        if (!overloadEscalation) elapsed = 0;
        overloadEscalation = false;
        soundElapsed = 0;
        if (drone != null && drone.clip != null) { drone.volume = 0; drone.Play(); }
    }

    private void Update()
    {
        if (exteriorFillOpening)
        {
            exteriorFillBlend = Mathf.MoveTowards(exteriorFillBlend, 1f, Time.deltaTime / .8f);
            exteriorFillOpening = exteriorFillBlend < 1f;
            lightingRig.Apply(showcase.Showcase, 0f, showcase.ExteriorIntensity, exteriorFillBlend);
        }
        if ((!revealing && !overloadEscalation) || escalationPaused || heldForDeathFade) return;
        elapsed += Time.deltaTime;
        UpdateLighting();
        if (revealing)
        {
            soundElapsed += Time.deltaTime;
            if (drone != null) drone.volume = droneVolume * Progress(soundElapsed, soundFadeSeconds);
        }
    }

    private void UpdateLighting()
    {
        float lampTime = elapsed;
        if (showcase != null)
        {
            float progress = Mathf.Clamp01(elapsed / showcase.EscalationSeconds);
            ApplyWorld(progress);
            if (showcase.Showcase == ShowcaseWorld.Daylight) return;
            lampTime = progress * (Mathf.Max(0, lamps.Length - 1) * lampInterval + fadeSeconds);
        }
        float originalOutput = 0, currentOutput = 0;
        for (int i = 0; i < lamps.Length; i++)
        {
            var lamp = lamps[i]; if (lamp == null) continue;
            float t = Progress(lampTime - i * lampInterval, fadeSeconds);
            float scale = Mathf.Lerp(1, remainingLight, t);
            if (lamp.light != null)
            {
                lamp.light.intensity = lamp.intensity * scale;
                originalOutput += lamp.intensity;
                currentOutput += lamp.light.intensity;
            }
            if (lamp.diffuser != null)
            {
                lamp.diffuser.GetPropertyBlock(lamp.working);
                lamp.working.SetColor(BaseColor, lamp.surface * Mathf.Lerp(1, .12f, t));
                lamp.working.SetColor(EmissionColor, lamp.emission * scale);
                lamp.diffuser.SetPropertyBlock(lamp.working);
            }
        }
        // The puddle's authored cubemap contains bright images of the overhead tubes.
        if (wetReflection != null && originalOutput > 0)
            wetReflection.intensity = originalReflection * currentOutput / originalOutput;
    }

    private static float Progress(float elapsed, float seconds) => elapsed < 0 ? 0 :
        Mathf.SmoothStep(0, 1, seconds <= 0 ? 1 : Mathf.Clamp01(elapsed / seconds));

    internal void Restore(LureAnomaly source)
    {
        // A destroyed earlier encounter must never restore over a newer encounter's state.
        if (source == owner) RestoreState();
    }

    private void RestoreState()
    {
        revealing = false;
        overloadEscalation = false;
        escalationPaused = false;
        heldForDeathFade = false;
        exteriorFillOpening = false;
        if (!hasSnapshot) return;
        lightingRig?.Restore();
        scenery?.Restore();
        RestoreHomeFacade();
        showcase = null;
        foreach (var lamp in lamps)
        {
            if (lamp == null) continue;
            if (lamp.light != null) lamp.light.intensity = lamp.intensity;
            if (lamp.diffuser != null) lamp.diffuser.SetPropertyBlock(lamp.original);
        }
        if (drone != null) { drone.Stop(); drone.volume = previousVolume; }
        if (wetReflection != null) wetReflection.intensity = originalReflection;
        wetReflection = null;
        hasSnapshot = false; owner = null;
    }
    private void OnDisable() => RestoreState();
    private void OnDestroy()
    {
        RestoreState();
        scenery?.Dispose();
        lightingRig?.Dispose();
    }
}
