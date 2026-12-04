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
    [SerializeField, Min(.1f), Tooltip("801の中心を0.5m過ぎてから完全な闇に達する時間。")]
    private float daylightDarkSeconds = 30f;
    [SerializeField, Range(0, 1), Tooltip("激化境界を越えて最初に達する暗さの割合。")]
    private float daylightRevealTarget = .6f;
    [SerializeField, Min(.01f), Tooltip("境界を越えてから最初の暗さまで進む時間。")]
    private float daylightRevealRampSeconds = 1f;
    internal float DaylightDarkSeconds => daylightDarkSeconds;
    internal bool IsPastFirstDoor(Vector3 position, Transform boundary) =>
        daylightFirstDoor != null && boundary != null &&
        Vector3.Dot(position - daylightFirstDoor.position, boundary.forward) >= .5f;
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
    private float daylightStartedAt = float.PositiveInfinity;
    private float daylightAtDeparture;
    private float daylightApproachProgress => Mathf.Max(daylightAtDeparture, Mathf.Clamp01((Time.time - daylightStartedAt) / daylightDarkSeconds));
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
        if (showcase?.Showcase == ShowcaseWorld.Daylight && !fatalDoorOpen)
            ApplyWorld(1f);
    }
    internal bool HasFatalHomeDoor => showcase != null &&
        showcase.Showcase is ShowcaseWorld.Daylight or ShowcaseWorld.Blackout or ShowcaseWorld.Snow && HasHomeFacade;

    private bool HasHomeFacade => showcaseHomeFacade != null && showcaseHomeHinge != null && showcaseHomeVoid != null &&
        closedHomeFacade is { Length: > 0 } && Array.TrueForAll(closedHomeFacade, part => part != null);

    private bool fatalDoorOpen;
    internal IEnumerator OpenFatalHomeDoor(PlayerLook look)
    {
        if (!ShowHomeFacade()) yield break;
        fatalDoorOpen = true;
        lightingRig?.SetDaylightFilter(0f);
        var target = showcaseHomeVoid.bounds.center;
        target.y = showcaseHomeFacade.transform.position.y + 1.45f;
        var turn = showcase.Showcase == ShowcaseWorld.Snow && look != null
            ? look.CreateFocusTransition(target) : null;
        float start = homeDoorAngle;
        const float openingSeconds = .9f;
        const float viewSeconds = .6f;
        float startedAt = Time.time;
        for (float elapsed = 0; elapsed < openingSeconds + viewSeconds; elapsed = Time.time - startedAt)
        {
            float progress = Mathf.SmoothStep(0f, 1f, elapsed / openingSeconds);
            SetHomeDoorAngle(Mathf.Lerp(start, 88f, progress));
            turn?.Invoke(progress);
            yield return null;
        }
        turn?.Invoke(1f);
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
        bool daylight = showcase.Showcase != ShowcaseWorld.Blackout;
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

    internal void StartDaylightClock(float startedAt) => daylightStartedAt = startedAt;

    internal void StopDaylightClock()
    {
        daylightAtDeparture = WorldProgress;
        daylightStartedAt = float.PositiveInfinity;
    }

    internal void ReleaseDaylightOnDeparture()
    {
        if (showcase?.Showcase != ShowcaseWorld.Daylight) return;
        StopDaylightClock();
        revealing = false;
        overloadEscalation = false;
        exteriorFillOpening = false;
        // Keep the last exterior lighting behind the doors. Only the cabin view recovers.
        StartCoroutine(lightingRig.ReleaseDaylightFilter());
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
        bool day = showcase.Showcase == ShowcaseWorld.Daylight;
        if (day) exterior *= ShowcaseCorridorLighting.DaylightIrradiance(progress);
        // Drive the sky and its light from the same clock. The legacy dusk curve
        // in the scenery shader would multiply the sky by a second falloff.
        scenery.Apply(showcase.Showcase, day ? 0f : progress, exterior, showcase.ExteriorIntensity);
        if (day && !fatalDoorOpen) lightingRig.SetDaylightFilter(progress, heldForDeathFade);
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
            revealing = true;
            escalationPaused = true;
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
        if (owner.IsWet || showcase?.Showcase == ShowcaseWorld.Blackout) return;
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
        if (!revealing && !overloadEscalation && !heldForDeathFade && !float.IsPositiveInfinity(daylightStartedAt))
            ApplyWorld(WorldProgress);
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
        if (revealing && showcase?.Showcase != ShowcaseWorld.Blackout)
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
            if (daylightOverloadDeathSeconds > 0f)
                return Mathf.Max(daylightApproachProgress, Mathf.Lerp(daylightRevealStart, 1f, elapsed / duration));
            if (!revealing) return daylightApproachProgress;
            float ramp = Mathf.Min(daylightRevealRampSeconds, duration);
            float target = Mathf.Max(daylightRevealStart, daylightRevealTarget);
            float reveal = elapsed < ramp ? Mathf.Lerp(daylightRevealStart, target, elapsed / ramp) :
                Mathf.Lerp(target, 1f, Mathf.InverseLerp(ramp, duration, elapsed));
            return Mathf.Max(daylightApproachProgress, reveal);
        }
    }

    private void UpdateLighting()
    {
        float lampTime = elapsed;
        if (showcase != null)
        {
            float progress = WorldProgress;
            if (showcase.Showcase == ShowcaseWorld.Blackout && revealing)
            {
                float t = Mathf.Clamp01(elapsed / .32f);
                float glow = t >= 1f ? 0f : (Mathf.Cos(t * Mathf.PI * 7f) > .15f ? 1f - t : .035f);
                lightingRig.SetBlackoutGlow(glow);
                ApplyWorld(1f - glow);
                return;
            }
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
        StopAllCoroutines();
        revealing = false;
        overloadEscalation = false;
        escalationPaused = false;
        heldForDeathFade = false;
        daylightStartedAt = float.PositiveInfinity;
        daylightAtDeparture = 0f;
        fatalDoorOpen = false;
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
        if (owner != null && owner.TryGetComponent<PillarBlockade>(out var pillar)) pillar.Clear();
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
