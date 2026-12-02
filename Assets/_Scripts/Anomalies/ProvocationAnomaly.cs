using System.Collections;
using TMPro;
using UnityEngine;

public class ProvocationAnomaly : AnomalyBehaviour
{
    private const float RevealedPitch = 0.6f;
    private const float LampBlinkIntervalSeconds = 0.2f;
    private const float AnnouncementFadeSeconds = .15f;

    [Header("Provocation")]
    [SerializeField] private string normalAnnouncement = "安全確認のため、非常停止を押してください。";
    [SerializeField] private string revealedAnnouncement = "押して。押して。押して。";
    [SerializeField] private AudioSource speaker;
    [SerializeField] private AudioClip announceClip;
    [SerializeField] private AudioClip revealedClip;
    [SerializeField] private TMP_Text subtitle;
    [SerializeField] private GameObject revealLamp;
    [SerializeField, Min(0f)] private float firstDelay = 3f;
    [SerializeField, Min(0f)] private float repeatInterval = 15f;

    private Coroutine announcementRoutine;
    private Coroutine presentationRoutine;
    private Coroutine revealLampRoutine;
    private float originalSpeakerPitch;
    private bool announcementCueReady;

    internal bool IsAnnouncementCueReady => announcementCueReady;
    public bool IsAnnouncementPlaying => speaker != null && speaker.isPlaying;

    internal void BindSubtitle(TMP_Text destination, Transform origin)
    {
        if (destination != null) subtitle = destination;
        if (origin != null)
        {
            transform.position = origin.position;
            if (revealLamp != null) revealLamp.transform.position = origin.position + new Vector3(0, .10f, -.05f);
        }
        ClearSubtitle();
    }

    protected override void Awake()
    {
        if (speaker == null)
        {
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = .35f;
            speaker.volume = .8f;
        }
        originalSpeakerPitch = speaker.pitch;
        if (revealLamp == null)
        {
            revealLamp = new GameObject("ProvocationRevealLamp");
            revealLamp.transform.SetParent(transform, false);
            revealLamp.transform.localPosition = new Vector3(0f, .38f, -.58f);
            var light = revealLamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Color.red;
            light.range = 2.5f;
            light.intensity = 2f;
        }
        revealLamp.SetActive(false);
    }

    public override void OnDiagnosisStart()
    {
        StopRoutine(ref announcementRoutine);
        announcementRoutine = StartCoroutine(AnnouncementLoop());
    }

    public override void OnReveal()
    {
        StopRoutine(ref announcementRoutine);
        PresentAnnouncement(GameTextCollection.Get(this, "provocation.revealed", revealedAnnouncement),
            revealedClip != null ? revealedClip : announceClip, RevealedPitch);
        StopRoutine(ref revealLampRoutine);
        revealLampRoutine = StartCoroutine(BlinkRevealLamp());
    }

    public override void OnGraceStart() { }
    public override void OnGraceEnd(bool recovered) { }
    public override void OnCleanup() => ResetPresentation();
    private void OnDisable() => ResetPresentation();

    private void ResetPresentation()
    {
        StopRoutine(ref announcementRoutine);
        StopRoutine(ref presentationRoutine);
        StopRoutine(ref revealLampRoutine);
        announcementCueReady = false;
        ClearSubtitle();
        if (speaker != null)
        {
            speaker.Stop();
            speaker.pitch = originalSpeakerPitch;
        }
        if (revealLamp != null) revealLamp.SetActive(false);
    }

    private void ClearSubtitle()
    {
        if (subtitle == null) return;
        subtitle.text = "";
        subtitle.alpha = 0f;
    }

    private IEnumerator AnnouncementLoop()
    {
        if (firstDelay > 0f) yield return new WaitForSeconds(firstDelay);
        else yield return null;

        while (true)
        {
            PresentAnnouncement(GameTextCollection.Get(this, "provocation.normal", normalAnnouncement),
                announceClip, originalSpeakerPitch);
            if (repeatInterval > 0f) yield return new WaitForSeconds(repeatInterval);
            else yield return null;
        }
    }

    private void PresentAnnouncement(string message, AudioClip clip, float pitch)
    {
        StopRoutine(ref presentationRoutine);
        announcementCueReady = false;
        if (subtitle == null) WarnMissingReferenceOnce(nameof(subtitle));
        presentationRoutine = StartCoroutine(PresentCue(message));

        if (clip == null) clip = speaker.clip;
        if (clip == null)
        {
            WarnMissingReferenceOnce(nameof(announceClip));
            return;
        }
        speaker.pitch = pitch;
        speaker.clip = clip;
        speaker.Play();
    }

    private IEnumerator PresentCue(string message)
    {
        // Preserve the old display's two 150 ms steps before allowing a decisive cue.
        float previousAlpha = subtitle != null ? subtitle.alpha : 0f;
        for (float elapsed = 0; elapsed < AnnouncementFadeSeconds; elapsed += Time.deltaTime)
        {
            if (subtitle != null) subtitle.alpha = Mathf.Lerp(previousAlpha, 0f, elapsed / AnnouncementFadeSeconds);
            yield return null;
        }
        if (subtitle != null) subtitle.text = message.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
        for (float elapsed = 0; elapsed < AnnouncementFadeSeconds; elapsed += Time.deltaTime)
        {
            if (subtitle != null) subtitle.alpha = Mathf.Clamp01(elapsed / AnnouncementFadeSeconds);
            yield return null;
        }
        if (subtitle != null) subtitle.alpha = 1f;
        announcementCueReady = true;
        presentationRoutine = null;
    }

    private IEnumerator BlinkRevealLamp()
    {
        while (true)
        {
            revealLamp.SetActive(!revealLamp.activeSelf);
            yield return new WaitForSeconds(LampBlinkIntervalSeconds);
        }
    }

    private void StopRoutine(ref Coroutine routine)
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
    }
}
