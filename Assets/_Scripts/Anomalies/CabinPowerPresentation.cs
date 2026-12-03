using System.Collections.Generic;
using UnityEngine;

[AddComponentMenu("Graduation Project/暴走時のかご内設備")]
public sealed class CabinPowerPresentation : MonoBehaviour
{
    [SerializeField] private Light cabinLight;
    [Tooltip("消灯中に外部の照明を受けない、かご内の仕上げと操作盤")]
    [SerializeField] private Transform[] cabinFinishRoots;
    [SerializeField] private MeshRenderer unlitCapacityLegend;
    [SerializeField, Range(.35f, 1)] private float diagnosisBrightness = .85f;
    [SerializeField, Range(0, 1)] private float revealedBrightness = .65f;
    [SerializeField, Min(.1f)] private float fadeSeconds = 1.1f;
    [Header("通話とダメだった合図")]
    [SerializeField] private AudioSource callAudio;
    [SerializeField] private AudioSource penaltyAudio;
    [SerializeField, Min(.1f)] private float callSeconds = 3f;
    [SerializeField, Range(0, 1)] private float callVolume = .35f;
    [SerializeField, Min(.05f)] private float penaltySeconds = .32f;
    [SerializeField, Range(0, 1)] private float oneRideDip = .17f;
    [SerializeField, Range(0, 1)] private float twoRideDip = .25f;
    [SerializeField, Range(0, 1)] private float penaltyVolume = .5f;
    [SerializeField, Range(0, 1)] private float penaltyVolumeStep = .1f;
    [SerializeField, AudioLabel("消灯のリレー"), Tooltip("かごの照明が落ちる瞬間の接点音。")]
    private AudioClip blackoutSound;
    [SerializeField, Tooltip("リレー音が鳴る天井の位置。")]
    private AudioSource blackoutSpeaker;
    [SerializeField, AudioLabel("呼出音"), Tooltip("管理室の呼出音と休止を含む1周期。")]
    private AudioClip callSound;
    [SerializeField, AudioLabel("帰りが遠のく音"), Tooltip("照明の明滅に合わせて鳴らす低い衝撃。")]
    private AudioClip penaltySound;
    private HijackAnomaly owner;
    private float originalIntensity, scale = 1, target = 1;
    private readonly Queue<int> pendingPenalties = new Queue<int>();
    private AudioClip callTone, penaltyTone;
    private float cachedCallSeconds;
    private float pulseTime, pulseDepth, restingIntensity;
    private bool pulsing;
    private Light[] brakeLights;
    private bool[] brakeLightEnabled;
    private bool brakeBlackout;
    private bool holdForDeathFade;
    private CabinIndirectLight cabinSurfaces;

    private void Awake()
    {
        var surfaces = new List<MeshRenderer>();
        if (cabinFinishRoots != null)
            foreach (var root in cabinFinishRoots)
                if (root != null) surfaces.AddRange(root.GetComponentsInChildren<MeshRenderer>(true));
        cabinSurfaces = new CabinIndirectLight(surfaces.ToArray(), unlitCapacityLegend);
    }

    internal void SetBrakeBlackout(bool dark)
    {
        if (dark == brakeBlackout || cabinLight == null) return;
        brakeBlackout = dark;
        if (dark && blackoutSound != null && blackoutSpeaker != null) blackoutSpeaker.PlayOneShot(blackoutSound);
        cabinSurfaces.SetBlackout(dark);
        brakeLights ??= cabinLight.GetComponentsInChildren<Light>(true);
        brakeLightEnabled ??= new bool[brakeLights.Length];
        for (int i = 0; i < brakeLights.Length; i++)
        {
            if (dark) brakeLightEnabled[i] = brakeLights[i].enabled;
            brakeLights[i].enabled = !dark && brakeLightEnabled[i];
        }
    }

    internal void PlayCall() => PlayCall(callSeconds);

    internal void PlayCall(float seconds)
    {
        if (callAudio == null) return;
        if (callSound != null)
        {
            callAudio.Stop();
            callAudio.clip = callSound;
            callAudio.loop = true;
            callAudio.volume = callVolume;
            double now = AudioSettings.dspTime;
            callAudio.PlayScheduled(now);
            callAudio.SetScheduledEndTime(now + seconds);
            return;
        }
        callAudio.loop = false;
        if (callTone == null || cachedCallSeconds != seconds)
        {
            callAudio.Stop();
            if (callTone != null) Destroy(callTone);
            cachedCallSeconds = seconds;
            callTone = GeneratedTone.CreatePanelTone("Intercom ringback", seconds, true);
        }
        callAudio.clip = callTone;
        callAudio.volume = callVolume;
        callAudio.Play();
    }

    internal void StopCall()
    {
        if (callAudio != null) callAudio.Stop();
    }

    internal void PlayPenalty(int rides)
    {
        if (pulsing) pendingPenalties.Enqueue(rides);
        else BeginPulse(rides);
    }

    private void BeginPulse(int rides)
    {
        restingIntensity = cabinLight != null ? cabinLight.intensity : 0;
        pulseTime = 0;
        pulseDepth = rides == 2 ? twoRideDip : oneRideDip;
        pulsing = true;
        if (penaltyAudio == null) return;
        if (penaltyTone == null) penaltyTone = penaltySound ?? GeneratedTone.CreatePanelTone("Return delayed", penaltySeconds, false);
        float volume = penaltyVolume + (rides == 2 ? penaltyVolumeStep : 0);
        penaltyAudio.PlayOneShot(penaltyTone, Mathf.Clamp01(volume));
    }

    internal void FinishPenaltyPulse()
    {
        if (pulsing && owner == null && cabinLight != null) cabinLight.intensity = restingIntensity;
        pulsing = false;
        pendingPenalties.Clear();
    }

    internal void ClearFeedback()
    {
        FinishPenaltyPulse();
        if (callAudio != null) callAudio.Stop();
        if (penaltyAudio != null) penaltyAudio.Stop();
    }
    internal void Begin(HijackAnomaly source)
    {
        Restore(owner); owner = source; scale = 1; target = diagnosisBrightness;
        if (cabinLight != null) originalIntensity = pulsing ? restingIntensity : cabinLight.intensity;
    }
    internal void Reveal(HijackAnomaly source) { if (source == owner) target = revealedBrightness; }
    internal void HoldForDeathFade(HijackAnomaly source)
    {
        if (source == owner) holdForDeathFade = true;
    }
    internal void Restore(HijackAnomaly source)
    {
        if (owner == null || source != owner) return;
        if (cabinLight != null) cabinLight.intensity = originalIntensity;
        if (pulsing) restingIntensity = originalIntensity;
        owner = null; scale = target = 1;
        holdForDeathFade = false;
    }
    private void Update()
    {
        if (holdForDeathFade) return;
        if (owner != null)
            scale = Mathf.MoveTowards(scale, target, Time.deltaTime / Mathf.Max(.1f, fadeSeconds));
        if (!pulsing)
        {
            if (owner != null && cabinLight != null) cabinLight.intensity = originalIntensity * scale;
            return;
        }
        pulseTime += Time.deltaTime;
        float phase = Mathf.Clamp01(pulseTime / penaltySeconds);
        float baseline = owner != null ? originalIntensity * scale : restingIntensity;
        if (cabinLight != null) cabinLight.intensity = phase < 1 ? baseline * (1 - pulseDepth * Mathf.Sin(Mathf.PI * phase)) : baseline;
        if (phase < 1) return;
        pulsing = false;
        if (pendingPenalties.Count != 0) BeginPulse(pendingPenalties.Dequeue());
    }
    private void OnDisable()
    {
        SetBrakeBlackout(false);
        ClearFeedback();
        Restore(owner);
    }
    private void OnDestroy()
    {
        if (callTone != null) Destroy(callTone);
        if (penaltyTone != null && penaltyTone != penaltySound) Destroy(penaltyTone);
    }
}
