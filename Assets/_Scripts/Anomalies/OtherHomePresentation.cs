using TMPro;
using UnityEngine;

public sealed class OtherHomePresentation : MonoBehaviour
{
    [SerializeField] private GameObject[] closedFacade;
    [SerializeField] private GameObject entrance, umbrella;
    [SerializeField] private Transform hinge;
    [SerializeField] private TMP_Text number;
    [SerializeField] private TMP_Text landingSign;
    [SerializeField] private Renderer lampDiffuser;
    [SerializeField] private Light warmLight;
    [SerializeField] private Light thresholdLight;
    [SerializeField] private AudioSource domesticSound;
    private BeatDefinition beat;
    private float invitationStarted, angle;
    private bool inviting;
    private bool showing;
    private string originalLandingText;
    private MaterialPropertyBlock lampBeforeReveal, darkLamp;
    private bool revealed;
    internal bool Showing => showing;

    internal void Prepare(BeatDefinition definition)
    {
        beat = definition;
        showing = true;
        originalLandingText = landingSign.text;
        foreach (var part in closedFacade) part.SetActive(false);
        entrance.SetActive(true);
        umbrella.SetActive(beat.OtherHome.umbrella);
        number.text = GameTextCollection.Get(this, "residence.805", "805");
        domesticSound.clip = beat.OtherHome.domesticLoop;
        angle = 0;
        ApplyOpening();
    }

    internal void StartInvitation()
    {
        invitationStarted = Time.time;
        inviting = true;
    }

    internal void Reveal()
    {
        inviting = false;
        revealed = true;
        landingSign.text = beat.DisplayFloor + "階";
        number.text = (100 * beat.DisplayFloor + beat.OtherHome.roomSuffix).ToString();
        angle = beat.OtherHome.ajarDegrees;
        ApplyOpening();
        warmLight.intensity = thresholdLight.intensity = 0;
        domesticSound.Stop();
        lampBeforeReveal ??= new MaterialPropertyBlock();
        darkLamp ??= new MaterialPropertyBlock();
        lampDiffuser.GetPropertyBlock(lampBeforeReveal);
        lampDiffuser.GetPropertyBlock(darkLamp);
        darkLamp.SetColor("_EmissionColor", Color.black);
        lampDiffuser.SetPropertyBlock(darkLamp);
    }

    internal void HoldForDeathFade() => inviting = false;

#if VIS_BENCHMARK || UNITY_EDITOR
    internal void PreviewOpen(BeatDefinition definition)
    {
        Prepare(definition);
        angle = definition.OtherHome.finalDegrees;
        ApplyOpening();
    }
#endif

    private void Update()
    {
        if (!inviting) return;
        var settings = beat.OtherHome;
        float elapsed = Time.time - invitationStarted;
        if (elapsed < settings.firstInvitationSeconds) return;
        float target = elapsed < settings.finalInvitationSeconds ? settings.ajarDegrees : settings.finalDegrees;
        angle = Mathf.MoveTowards(angle, target, Time.deltaTime * 12f);
        ApplyOpening();
        if (!domesticSound.isPlaying && domesticSound.clip != null) domesticSound.Play();
    }

    private void ApplyOpening()
    {
        float fraction = Mathf.Clamp01(angle / Mathf.Max(1, beat.OtherHome.finalDegrees));
        hinge.localRotation = Quaternion.Euler(0, -angle, 0);
        warmLight.intensity = 1.6f * fraction;
        thresholdLight.intensity = 1.6f * Mathf.Sqrt(fraction);
        domesticSound.volume = Mathf.Lerp(0, .58f, Mathf.Sqrt(fraction));
    }

    internal void Restore()
    {
        if (!showing) return;
        showing = false;
        inviting = false;
        domesticSound.Stop();
        domesticSound.clip = null;
        angle = 0;
        ApplyOpening();
        landingSign.text = originalLandingText;
        number.text = GameTextCollection.Get(this, "residence.805", "805");
        if (revealed) lampDiffuser.SetPropertyBlock(lampBeforeReveal.isEmpty ? null : lampBeforeReveal);
        revealed = false;
        entrance.SetActive(false);
        foreach (var part in closedFacade) part.SetActive(true);
        beat = null;
    }
}
