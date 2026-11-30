using UnityEngine;

// The normal journey still drives the numerals, shaft and motor.
public sealed class WireCreakAnomaly : AnomalyBehaviour
{
    [SerializeField] private AudioSource speaker;
    [SerializeField] private AudioSource transientSpeaker;
    [SerializeField] private AudioClip strainLoop;
    [SerializeField] private AudioClip snap;
    [SerializeField] private AudioClip dragLoop;
    [SerializeField, Min(.1f)] private float firstSnapSeconds = 2f;
    [SerializeField, Min(.1f)] private float escalationSeconds = 3f;
    [SerializeField, Min(.1f)] private float fadeSeconds = 2f;

    private float startedAt;
    private bool sounding, playedFinalSnap;
    private WireCreakHatch hatch;
    private bool revealed;
    internal bool HasStartedStrongCreak { get; private set; }
    internal float Duration => firstSnapSeconds + escalationSeconds + fadeSeconds;

    protected override void Awake() { }
    internal void BindHatch(WireCreakHatch cabinHatch) => hatch = cabinHatch;

    public override void OnDiagnosisStart()
    {
        startedAt = Time.time;
        sounding = true;
        playedFinalSnap = false;
        HasStartedStrongCreak = false;
        speaker.clip = strainLoop;
        speaker.loop = true;
        speaker.volume = 0;
        speaker.Play();
    }

    private void Update()
    {
        if (!sounding) return;
        float elapsed = Time.time - startedAt;
        float escalation = Mathf.Clamp01((elapsed - firstSnapSeconds) / escalationSeconds);
        float tail = 1f - Mathf.Clamp01((elapsed - firstSnapSeconds - escalationSeconds) / fadeSeconds);
        speaker.volume = Mathf.Lerp(.16f, .55f, escalation) * Mathf.Clamp01(elapsed / .3f) * tail;
        if (!HasStartedStrongCreak && elapsed >= firstSnapSeconds)
        {
            transientSpeaker.PlayOneShot(snap, .82f);
            HasStartedStrongCreak = true;
        }
        if (!playedFinalSnap && elapsed >= firstSnapSeconds + escalationSeconds)
        {
            transientSpeaker.PlayOneShot(snap);
            playedFinalSnap = true;
        }
        if (elapsed >= Duration) StopAudio();
    }

    public override void OnReveal()
    {
        StopAudio();
        speaker.clip = dragLoop;
        speaker.volume = .62f;
        speaker.Play();
        if (hatch != null) hatch.Reveal();
        revealed = true;
    }

    public override void OnGraceStart() { }
    public override void OnGraceEnd(bool recovered) => OnCleanup();

    public override void OnCleanup()
    {
        StopAudio();
        if (revealed && hatch != null) hatch.Restore();
        revealed = false;
    }

    private void StopAudio()
    {
        sounding = false;
        if (speaker != null) speaker.Stop();
        if (transientSpeaker != null) transientSpeaker.Stop();
    }

    private void OnDisable() => OnCleanup();
}
