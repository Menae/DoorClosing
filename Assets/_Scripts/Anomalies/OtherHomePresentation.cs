using System.Collections;
using TMPro;
using UnityEngine;

public sealed class OtherHomePresentation : MonoBehaviour
{
    internal const string RevealFloorTextKey = "other_home.reveal_floor";
    internal const string DefaultRevealFloorText = "{0}階";
    private const float RevealDoorSeconds = .4f;
    private const float FatalOpeningSeconds = .12f;
    [SerializeField, Min(.1f)] private float fatalViewSeconds = 1f;
    [SerializeField] private GameObject decay;
    [SerializeField] private Renderer hallView;
    [SerializeField] private GameObject genkan;
    [SerializeField, Min(0)] private float hallViewSeconds = .35f;
    [SerializeField, AudioLabel("住民の扉の鍵")] private AudioClip residentLock;
    private bool wetDoor;
    private bool genkanWasActive;
    private Vector3 dryHingePosition, dryHingeScale;
    private const float WarningLeadDistance = .5f;
    [SerializeField] private GameObject[] closedFacade;
    [SerializeField] private GameObject entrance, umbrella;
    [SerializeField] private Transform hinge;
    [SerializeField] private TMP_Text number;
    [SerializeField] private TMP_Text landingSign;
    [SerializeField] private GameObject landingPlate;
    [SerializeField] private Renderer lampDiffuser;
    [SerializeField] private Light warmLight;
    [SerializeField] private Light thresholdLight;
    [SerializeField] private AudioSource domesticSound;
    [SerializeField] private Transform room804;
    [SerializeField] private GameObject abnormalNameplate;
    [SerializeField] private AudioSource doorImpact;
    private BeatDefinition beat;
    private float invitationStarted, angle;
    private bool inviting;
    private bool showing;
    private string originalLandingText;
    private MaterialPropertyBlock lampBeforeReveal, darkLamp;
    private bool revealed;
    private bool holdingDoor;
    private bool landingAudioStopped;
    private Transform approachingPassenger;
    private float warningDistance;
    [SerializeField, AudioLabel("扉のきしみ"), Tooltip("805が自分で動き始めるときの丁番の音。")]
    private AudioClip ajarSound;
    [SerializeField, AudioLabel("805の内側からの打音"), Tooltip("804に近づいた時に一度だけ強く扉を叩く音。")]
    private AudioClip warningSound;
    [SerializeField, AudioLabel("鍵の掛かった扉"), Tooltip("805の内側で取っ手と錠を揺する音。")]
    private AudioClip latchSound;
    [SerializeField, AudioLabel("重い衝突音"), Tooltip("5階で扉が急に開くときの衝撃。")]
    private AudioClip heavySlamSound;
    [SerializeField, AudioLabel("鋭い衝突音"), Tooltip("3階で扉が急に開くときの衝撃。")]
    private AudioClip sharpSlamSound;
    private float revealAt, revealFromAngle;
    internal bool Showing => showing;

    internal void Prepare(BeatDefinition definition)
    {
        if (showing && beat != null && beat.DisplayFloor == definition.DisplayFloor)
        {
            beat = definition;
            return;
        }
        beat = definition;
        showing = true;
        landingAudioStopped = false;
        originalLandingText = landingSign.text;
        foreach (var part in closedFacade) part.SetActive(false);
        entrance.SetActive(true);
        umbrella.SetActive(beat.OtherHome.umbrella);
        number.text = GameTextCollection.Get(this, "residence.805", "805");
        domesticSound.clip = beat.OtherHome.domesticLoop;
        angle = 0;
        ApplyOpening();
    }

    internal void PrepareWetDoor(int night)
    {
        wetDoor = showing = true;
        originalLandingText = landingSign.text;
        foreach (var part in closedFacade) part.SetActive(false);
        genkanWasActive = genkan.activeSelf;
        genkan.SetActive(false);
        // The closed facade overlaps the jambs and sill. Fit the working leaf inside them.
        dryHingePosition = hinge.localPosition;
        dryHingeScale = hinge.localScale;
        hinge.localPosition += new Vector3(-.027f, .028f, 0);
        hinge.localScale = Vector3.Scale(dryHingeScale, new Vector3(.94f, .977f, 1));
        var properties = new MaterialPropertyBlock();
        properties.SetMatrix("_WorldToDoor", entrance.transform.worldToLocalMatrix);
        properties.SetFloat("_MailNight", night);
        hallView.SetPropertyBlock(properties);
        hallView.gameObject.SetActive(true);
        entrance.SetActive(true);
        umbrella.SetActive(false);
    }

    internal void PlayResidentLock(Interactable door)
    {
        if (door == null || residentLock == null) return;
        AudioSource.PlayClipAtPoint(residentLock, door.transform.position, .15f);
    }

    internal void StartInvitation(Transform passenger)
    {
        if (beat.IsLockedOtherHome)
        {
            if (revealed || passenger == null) return;
            approachingPassenger = passenger;
            warningDistance = passenger.TryGetComponent<InteractionRaycaster>(out var raycaster)
                ? raycaster.InteractionDistance + WarningLeadDistance : 0f;
            return;
        }
        invitationStarted = Time.time;
        inviting = true;
    }

    internal void PlayLockedClank()
    {
        PlayImpact(latchSound);
    }

    internal IEnumerator OpenFatalDoor(PlayerLook playerLook)
    {
        HoldForDeathFade();
        var turnView = playerLook?.CreateFocusTransition(entrance.transform.position + Vector3.up * 1.45f);
        bool quietInvitation = !wetDoor && beat.IsFatalOtherHome;
        PlayImpact(quietInvitation ? sharpSlamSound : heavySlamSound);
        warmLight.intensity = thresholdLight.intensity = 0;
        domesticSound.Stop();
        if (!revealed)
        {
            lampBeforeReveal ??= new MaterialPropertyBlock();
            lampDiffuser.GetPropertyBlock(lampBeforeReveal);
            darkLamp ??= new MaterialPropertyBlock();
            darkLamp.SetColor("_EmissionColor", Color.black);
            lampDiffuser.SetPropertyBlock(darkLamp);
        }
        if (!wetDoor && decay != null) decay.SetActive(true);

        // Both open leaves are behind the crossing eye. Their planes are parallel (94° and -86°).
        float openAngle = wetDoor ? 94f : 88f;
        float openingSeconds = FatalOpeningSeconds * openAngle / 88f;
        float startAngle = angle;
        float started = Time.time;
        while (Time.time - started < openingSeconds)
        {
            float progress = Mathf.SmoothStep(0f, 1f, (Time.time - started) / openingSeconds);
            SetDoorAngle(Mathf.Lerp(startAngle, openAngle, progress));
            turnView?.Invoke(progress);
            yield return null;
        }
        SetDoorAngle(openAngle);
        turnView?.Invoke(1f);
        yield return new WaitForSeconds(wetDoor ? hallViewSeconds : fatalViewSeconds);
    }

    private void PlayImpact(AudioClip clip)
    {
        if (doorImpact == null || clip == null) return;
        doorImpact.clip = clip;
        doorImpact.Play();
    }

    internal void Reveal()
    {
        inviting = false;
        approachingPassenger = null;
        revealed = true;
        revealAt = Time.time;
        revealFromAngle = angle;
        if (!landingAudioStopped && !beat.IsLockedOtherHome && angle < beat.OtherHome.ajarDegrees) PlayImpact(ajarSound);
        if (landingPlate != null)
        {
            landingPlate.SetActive(true);
            landingSign.gameObject.SetActive(true);
        }
        char floor = (char)('０' + beat.DisplayFloor);
        try { landingSign.text = string.Format(GameTextCollection.Get(this, RevealFloorTextKey, DefaultRevealFloorText), floor); }
        catch (System.FormatException) { landingSign.text = string.Format(DefaultRevealFloorText, floor); }
        number.text = (100 * beat.DisplayFloor + beat.OtherHome.roomSuffix).ToString();
        warmLight.intensity = thresholdLight.intensity = 0;
        domesticSound.Stop();
        lampBeforeReveal ??= new MaterialPropertyBlock();
        darkLamp ??= new MaterialPropertyBlock();
        lampDiffuser.GetPropertyBlock(lampBeforeReveal);
        lampDiffuser.GetPropertyBlock(darkLamp);
        darkLamp.SetColor("_EmissionColor", Color.black);
        lampDiffuser.SetPropertyBlock(darkLamp);
    }

    internal void HoldForDeathFade()
    {
        inviting = false;
        approachingPassenger = null;
        holdingDoor = true;
    }

#if VIS_BENCHMARK || UNITY_EDITOR
    internal void PreviewOpen(BeatDefinition definition)
    {
        Prepare(definition);
        angle = definition.OtherHome.finalDegrees;
        ApplyOpening();
    }
#endif

    internal void UpdateApproachWarning()
    {
        if (approachingPassenger == null || abnormalNameplate == null) return;
        Vector3 forward = entrance.transform.forward;
        Vector3 position = approachingPassenger.position;
        bool near805 = Vector3.Dot(position - entrance.transform.position, forward) <= warningDistance;
        bool at804 = room804 != null && Vector3.Dot(position - room804.position, forward) <= 0f;
        if (!near805 && !at804) return;

        approachingPassenger = null;
        abnormalNameplate.SetActive(true);
        PlayImpact(warningSound);
    }

    private void Update()
    {
        if (holdingDoor) return;
        UpdateApproachWarning();
        if (revealed && !beat.IsLockedOtherHome)
        {
            SetDoorAngle(Mathf.SmoothStep(revealFromAngle, beat.OtherHome.ajarDegrees, (Time.time - revealAt) / RevealDoorSeconds));
            return;
        }
        if (!inviting) return;
        var settings = beat.OtherHome;
        float elapsed = Time.time - invitationStarted;
        if (elapsed < settings.firstInvitationSeconds) return;
        float target = elapsed < settings.finalInvitationSeconds ? settings.ajarDegrees : settings.finalDegrees;
        if (!landingAudioStopped && angle == 0 && target > 0) PlayImpact(ajarSound);
        angle = Mathf.MoveTowards(angle, target, Time.deltaTime * 12f);
        ApplyOpening();
        if (!landingAudioStopped && !domesticSound.isPlaying && domesticSound.clip != null) domesticSound.Play();
    }

    private void ApplyOpening()
    {
        float fraction = beat != null ? Mathf.Clamp01(angle / Mathf.Max(1, beat.OtherHome.finalDegrees)) : 0f;
        SetDoorAngle(angle);
        if (warmLight != null) warmLight.intensity = 1.6f * fraction;
        if (thresholdLight != null) thresholdLight.intensity = 1.6f * Mathf.Sqrt(fraction);
        if (domesticSound != null)
        {
            float volume = beat != null && beat.IsFatalOtherHome ? .14f : .58f;
            domesticSound.volume = volume * Mathf.Sqrt(fraction);
        }
    }

    private void SetDoorAngle(float degrees)
    {
        angle = degrees;
        if (hinge != null) hinge.localRotation = Quaternion.Euler(0, wetDoor ? angle : -angle, 0);
    }

    internal void Restore()
    {
        if (!showing) return;
        showing = false;
        inviting = false;
        approachingPassenger = null;
        holdingDoor = false;
        if (abnormalNameplate != null) abnormalNameplate.SetActive(false);
        StopLandingAudio();
        if (domesticSound != null) domesticSound.clip = null;
        angle = 0;
        ApplyOpening();
        if (landingSign != null) landingSign.text = originalLandingText;
        if (landingPlate != null)
        {
            landingPlate.SetActive(false);
            landingSign.gameObject.SetActive(false);
        }
        if (number != null) number.text = GameTextCollection.Get(this, "residence.805", "805");
        if (decay != null) decay.SetActive(false);
        if (wetDoor)
        {
            hinge.localPosition = dryHingePosition;
            hinge.localScale = dryHingeScale;
            hallView.gameObject.SetActive(false);
            genkan.SetActive(genkanWasActive);
        }
        wetDoor = false;
        if (lampBeforeReveal != null && lampDiffuser != null) lampDiffuser.SetPropertyBlock(lampBeforeReveal.isEmpty ? null : lampBeforeReveal);
        revealed = false;
        if (entrance != null) entrance.SetActive(false);
        foreach (var part in closedFacade)
            if (part != null) part.SetActive(true);
        beat = null;
    }

    internal void StopLandingAudio()
    {
        landingAudioStopped = true;
        if (doorImpact != null) doorImpact.Stop();
        if (domesticSound != null) domesticSound.Stop();
    }
}
