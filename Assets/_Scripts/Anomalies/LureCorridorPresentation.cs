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
    [SerializeField] private Transform daylightFirstDoor;
    [Tooltip("昼の偽8階で、801号室の先から802の激化境界までに進む暗さ。値を上げると境界の手前で暗くなります。")]
    [SerializeField, Range(0, 0.9f)] private float daylightApproachProgressLimit = .45f;
    [SerializeField] private Light streetlight;
    [SerializeField] private Mesh showcaseVistaMesh;
    [Header("昼・夜景がないときの805")]
    [SerializeField] private GameObject[] closedHomeFacade = Array.Empty<GameObject>();
    [SerializeField] private GameObject showcaseHomeFacade;
    [SerializeField] private Transform showcaseHomeHinge;
    [SerializeField] private Renderer showcaseHomeVoid;
    [SerializeField] private GameObject blackoutHomeInterior;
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
    private float daylightApproachProgress;
    private float daylightRevealStart;
    private float daylightOverloadDeathSeconds;
    private float soundElapsed;
    private float previousVolume;
    private float exteriorFillBlend;
    private bool exteriorFillOpening;
    public bool IsRevealing => revealing;
    internal void PauseEscalation(bool paused) => escalationPaused = paused;
    internal void HoldForDeathFade()
    {
        heldForDeathFade = true;
        if (showcase?.Showcase == ShowcaseWorld.Daylight && (revealing || overloadEscalation))
            ApplyWorld(1f);
    }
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
        bool daylight = showcase.Showcase == ShowcaseWorld.Daylight;
        if (blackoutHomeInterior != null) blackoutHomeInterior.SetActive(!daylight);
        showcaseHomeVoid.enabled = daylight || blackoutHomeInterior == null;
        voidColor ??= new MaterialPropertyBlock();
        voidColor.SetColor(BaseColor, daylight ? Color.white * 4f : Color.black);
        showcaseHomeVoid.SetPropertyBlock(voidColor);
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
        if (blackoutHomeInterior != null) blackoutHomeInterior.SetActive(false);
        if (showcaseHomeVoid != null) showcaseHomeVoid.enabled = true;
        SetHomeDoorAngle(0f);
        if (closedFacadeActive == null || closedHomeFacade == null) return;
        int count = Mathf.Min(closedFacadeActive.Length, closedHomeFacade.Length);
        for (int i = 0; i < count; i++)
            if (closedHomeFacade[i] != null) closedHomeFacade[i].SetActive(closedFacadeActive[i]);
        closedFacadeActive = null;
    }

    internal void SampleDaylightApproach(Vector3 passengerPosition, Transform safetyBoundary)
    {
        if (showcase?.Showcase != ShowcaseWorld.Daylight || revealing || heldForDeathFade ||
            daylightOverloadDeathSeconds > 0f || daylightFirstDoor == null || safetyBoundary == null) return;

        const float pastDoorCenter = .5f;
        var direction = safetyBoundary.forward;
        float distanceFromDoor = Vector3.Dot(passengerPosition - daylightFirstDoor.position, direction);
        float boundaryFromDoor = Vector3.Dot(safetyBoundary.position - daylightFirstDoor.position, direction);
        if (boundaryFromDoor <= pastDoorCenter) return;

        float progress = daylightApproachProgressLimit * Mathf.InverseLerp(pastDoorCenter, boundaryFromDoor, distanceFromDoor);
        // Like the reveal, the daylight change does not rewind while returning to the lift.
        if (progress <= daylightApproachProgress) return;
        daylightApproachProgress = progress;
        ApplyWorld(WorldProgress);
    }

    internal void BeginOverloadEscalation()
    {
        if (!hasSnapshot || revealing) return;
        overloadEscalation = true;
        escalationPaused = true;
        elapsed = 0;
    }

    internal void BeginOverloadDeathApproach(float seconds)
    {
        if (!overloadEscalation || showcase?.Showcase != ShowcaseWorld.Daylight) return;
        daylightRevealStart = WorldProgress;
        daylightOverloadDeathSeconds = Mathf.Max(.001f, seconds);
        elapsed = 0f;
    }

    internal void Begin(LureAnomaly source, BeatDefinition world = null)
    {
        if (hasSnapshot && owner == source && world != null && showcase != null && showcase.Showcase == world.Showcase)
        {
            // The prepared exterior uses the asset. The encounter supplies its night-adjusted timing.
            showcase = world;
            return;
        }
        RestoreState();
        owner = source; hasSnapshot = true; revealing = false;
        elapsed = daylightRevealStart = 0f;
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
        scenery ??= new ShowcaseScenery(corridor, showcaseVistaMesh);
        lightingRig.Prepare();
        scenery.Prepare(world);
    }

    private void ApplyWorld(float progress)
    {
        lightingRig.Apply(showcase.Showcase, progress, showcase.ExteriorIntensity, exteriorFillBlend);
        float exterior = showcase.ExteriorIntensity;
        // The exterior shader applies its existing dusk curve. Bring its residual night light to zero.
        if (showcase.Showcase == ShowcaseWorld.Daylight) exterior *= 1f - Mathf.SmoothStep(0f, 1f, progress);
        scenery.Apply(showcase.Showcase, progress, exterior, showcase.ExteriorIntensity);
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
            elapsed = elapsedFraction * EscalationDuration;
            UpdateLighting();
        }
    }
#endif

    internal void Reveal(LureAnomaly source)
    {
        if (!hasSnapshot || source != owner || revealing) return;
        bool daylight = showcase?.Showcase == ShowcaseWorld.Daylight;
        if (daylight) daylightRevealStart = WorldProgress;
        revealing = true;
        if (!overloadEscalation || daylight) elapsed = 0;
        overloadEscalation = false;
        soundElapsed = 0;
        if (owner.IsWet) return;
        if (drone != null && drone.clip != null) { drone.volume = 0; drone.Play(); }
    }

    private void Update()
    {
        if (exteriorFillOpening)
        {
            exteriorFillBlend = Mathf.MoveTowards(exteriorFillBlend, 1f, Time.deltaTime / .8f);
            exteriorFillOpening = exteriorFillBlend < 1f;
            ApplyWorld(WorldProgress);
        }
        if ((!revealing && !overloadEscalation) || heldForDeathFade) return;
        // A committed overload counts down even while the doors are shut or Open is held.
        if (escalationPaused && daylightOverloadDeathSeconds == 0f) return;
        if (owner != null && owner.IsWet)
        {
            if (overloadEscalation && elapsed == 0f)
                owner.PlayWetOverloadSplash(FindFirstObjectByType<PlayerLook>()?.transform);
            elapsed += Time.deltaTime;
            return;
        }
        elapsed += Time.deltaTime;
        UpdateLighting();
        if (revealing)
        {
            soundElapsed += Time.deltaTime;
            if (drone != null) drone.volume = droneVolume * Progress(soundElapsed, soundFadeSeconds);
        }
    }

    private float EscalationDuration => showcase.Showcase == ShowcaseWorld.Daylight
        ? showcase.RevealSeconds + showcase.GraceSeconds : showcase.EscalationSeconds;

    private float WorldProgress
    {
        get
        {
            float duration = daylightOverloadDeathSeconds > 0f ? daylightOverloadDeathSeconds :
                Mathf.Max(.001f, EscalationDuration);
            if (showcase.Showcase != ShowcaseWorld.Daylight) return Mathf.Clamp01(elapsed / duration);
            if (heldForDeathFade && (revealing || overloadEscalation)) return 1f;
            if (overloadEscalation && daylightOverloadDeathSeconds == 0f)
                return Mathf.Max(daylightApproachProgress, Mathf.Min(elapsed, showcase.RevealSeconds) / duration);
            // Only the state machine can commit to death. A close that finishes
            // during the transition can still return the player to the lift.
            const float lastLivingProgress = .9f;
            return Mathf.Max(daylightApproachProgress,
                Mathf.Lerp(daylightRevealStart, lastLivingProgress, Mathf.Clamp01(elapsed / duration)));
        }
    }

    private void UpdateLighting()
    {
        float lampTime = elapsed;
        if (showcase != null)
        {
            float progress = WorldProgress;
            ApplyWorld(progress);
            if (showcase.Showcase == ShowcaseWorld.Daylight) return;
            lampTime = progress * (Mathf.Max(0, lamps.Length - 1) * lampInterval + fadeSeconds);
        }
        for (int i = 0; i < lamps.Length; i++)
        {
            var lamp = lamps[i]; if (lamp == null) continue;
            float t = Progress(lampTime - i * lampInterval, fadeSeconds);
            float scale = Mathf.Lerp(1, remainingLight, t);
            if (lamp.light != null) lamp.light.intensity = lamp.intensity * scale;
            if (lamp.diffuser != null)
            {
                lamp.diffuser.GetPropertyBlock(lamp.working);
                lamp.working.SetColor(BaseColor, lamp.surface * Mathf.Lerp(1, .12f, t));
                lamp.working.SetColor(EmissionColor, lamp.emission * scale);
                lamp.diffuser.SetPropertyBlock(lamp.working);
            }
        }
    }

    private static float Progress(float elapsed, float seconds) => elapsed < 0 ? 0 :
        Mathf.SmoothStep(0, 1, seconds <= 0 ? 1 : Mathf.Clamp01(elapsed / seconds));

    internal void Restore(LureAnomaly source)
    {
        // A destroyed earlier encounter must never restore over a newer encounter's state.
        if (source == owner) RestoreState();
    }

    internal void StopLandingAudio(LureAnomaly source)
    {
        if (source == owner && drone != null) drone.Stop();
    }

    private void RestoreState()
    {
        revealing = false;
        overloadEscalation = false;
        escalationPaused = false;
        heldForDeathFade = false;
        daylightApproachProgress = 0f;
        daylightOverloadDeathSeconds = 0f;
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
        if (owner != null && owner.IsWet) owner.SetWetReflectionScale(1f);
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
