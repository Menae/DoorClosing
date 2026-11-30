using System.Collections;
using UnityEngine;

// The scene owns all physical references. The encounter controls the timing.
public sealed class EntrapmentPresentation : MonoBehaviour
{
    [SerializeField] private HomecomingCampaign campaign;
    [SerializeField] private GameObject notice;
    [SerializeField] private Light cabinLight;
    [SerializeField] private Light emergencyLight;
    [SerializeField] private ElevatorController elevator;
    [SerializeField] private ShaftWindowPresentation shaft;
    [SerializeField] private ApartmentRoomTone roomTone;
    [SerializeField] private GameObject gapWall;
    [SerializeField] private AudioSource stopAudio, hatchAudio, shaftAudio, intercomAudio;
    [SerializeField] private AudioClip[] answers;

    private AudioClip stopClip, knockClip, approachClip;
    private float previousIntensity, emergencyIntensity;
    private Vector3 approachOrigin;
    private Coroutine doorPulse;
    private int approachStage;
    internal bool Active { get; private set; }

    private void Awake()
    {
        emergencyIntensity = emergencyLight.intensity;
        approachOrigin = shaftAudio.transform.localPosition;
        emergencyLight.gameObject.SetActive(false);
    }

    private void Update()
    {
        bool show = campaign.FullStory && campaign.CurrentNight >= 4;
        if (notice.activeSelf != show) notice.SetActive(show);
    }

    internal void Begin()
    {
        Active = true;
        approachStage = 0;
        previousIntensity = cabinLight.intensity;
        cabinLight.intensity = 0f;
        emergencyLight.gameObject.SetActive(true);
        shaft.HoldBetweenFloors(true);
        shaft.SetWindowView(gapWall);
        roomTone.SetPowerCut(true);
    }

    internal void SetEmergencyLevel(float level) => emergencyLight.intensity = emergencyIntensity * level;

    internal void PlayStop(bool introduction)
    {
        if (stopClip == null) stopClip = GeneratedTone.CreateEntrapmentImpact("Soft drive stop", .39f, .062f, 49f);
        stopAudio.PlayOneShot(stopClip, introduction ? .76f : .58f);
    }

    internal void PlayHatchKnocks()
    {
        if (knockClip == null) knockClip = GeneratedTone.CreateEntrapmentImpact("Hatch knocks", .9f, .041f, 117f, .26f, .61f);
        hatchAudio.PlayOneShot(knockClip, .76f);
    }

    internal void Approach(float progress)
    {
        int stage = progress >= .72f ? 3 : progress >= .36f ? 2 : 1;
        if (stage == approachStage) return;
        approachStage = stage;
        if (approachClip == null) approachClip = GeneratedTone.CreateEntrapmentImpact("Shaft impacts", .6f, .075f, 71f, .27f);
        shaftAudio.transform.localPosition = approachOrigin + Vector3.back * ((3 - stage) * .75f);
        shaftAudio.PlayOneShot(approachClip, stage * .17f);
    }

    internal void StopApproach() => shaftAudio.Stop();

    internal float PlayAnswer(int index)
    {
        if (answers == null || answers.Length == 0) return 0f;
        var clip = answers[Mathf.Clamp(index, 0, answers.Length - 1)];
        if (clip == null) return 0f;
        intercomAudio.PlayOneShot(clip);
        return clip.length / Mathf.Max(.01f, Mathf.Abs(intercomAudio.pitch));
    }

    internal void PulseDoorGap()
    {
        if (doorPulse != null) StopCoroutine(doorPulse);
        doorPulse = StartCoroutine(ShowWall());
    }

    private IEnumerator ShowWall()
    {
        elevator.MoveEntrapmentDoorGap(.125f);
        while (elevator.IsDoorMoving) yield return null;
        yield return new WaitForSeconds(.65f);
        elevator.MoveEntrapmentDoorGap(0f);
        while (elevator.IsDoorMoving) yield return null;
        doorPulse = null;
    }

    internal void Restore()
    {
        if (!Active) return;
        Active = false;
        if (doorPulse != null)
        {
            StopCoroutine(doorPulse);
            doorPulse = null;
            if (elevator != null && elevator.isActiveAndEnabled) elevator.MoveEntrapmentDoorGap(0f);
        }
        if (gapWall != null) gapWall.SetActive(false);
        if (stopAudio != null) stopAudio.Stop();
        if (hatchAudio != null) hatchAudio.Stop();
        if (shaftAudio != null) shaftAudio.Stop();
        if (intercomAudio != null) intercomAudio.Stop();
        if (roomTone != null) roomTone.SetPowerCut(false);
        if (shaft != null)
        {
            shaft.SetWindowView(null);
            shaft.HoldBetweenFloors(false);
        }
        if (emergencyLight != null) emergencyLight.gameObject.SetActive(false);
        if (cabinLight != null) cabinLight.intensity = previousIntensity;
    }

    private void OnDisable() => Restore();

    private void OnDestroy()
    {
        if (stopClip != null) Destroy(stopClip);
        if (knockClip != null) Destroy(knockClip);
        if (approachClip != null) Destroy(approachClip);
    }
}
