using UnityEngine;

// Scene-owned sound and visuals. The encounter owns the shared start/stop cue.
public sealed class OverloadPresentation : MonoBehaviour
{
    [SerializeField] private GameObject litLegend;
    [SerializeField] private AudioSource buzzer;
    [SerializeField] private AudioSource footsteps;
    [SerializeField] private AudioClip[] stepClips;
    [SerializeField] private GameObject[] wetPrints;
    [SerializeField] private ShaftWindowPresentation shaft;
    [SerializeField] private GameObject notice;
    [SerializeField] private GameObject floorNotice;
    [SerializeField] private HomecomingCampaign campaign;

    private static readonly float[] SingleSteps = { .54f, .64f, .75f, .87f };
    private static readonly float[] SeveralSteps = { .17f, .23f, .31f, .40f, .46f, .52f, .62f, .69f, .76f, .83f, .91f };
    private AudioClip buzzerClip;
    private Vector3 stepOrigin;
    private float[] stepSchedule;
    private int playedSteps;
    private int printCount;
    private bool wet;
    internal bool CueActive { get; private set; }

    private void Awake()
    {
        stepOrigin = footsteps.transform.localPosition;
        buzzerClip = GeneratedTone.CreateOverloadBuzzer();
        buzzer.clip = buzzerClip;
    }

    private void Update()
    {
        bool show = campaign.FullStory && campaign.CurrentNight >= 3;
        bool showFloor = campaign.FullStory && campaign.CurrentNight >= 1;
        if (floorNotice != null && floorNotice.activeSelf != showFloor) floorNotice.SetActive(showFloor);
        if (notice.activeSelf != show) notice.SetActive(show);
    }

    internal void Begin(bool showWetPrints)
    {
        wet = showWetPrints;
        stepSchedule = wet ? SeveralSteps : SingleSteps;
        ResetSteps();
        GrowPrints(wet ? 2 : 0);
    }

    internal void RepeatCue(int stage)
    {
        CueActive = true;
        litLegend.SetActive(true);
        buzzer.volume = Mathf.Min(.26f + .035f * stage, .37f);
        if (!buzzer.isPlaying) buzzer.Play();
        if (wet) GrowPrints(2 + 2 * stage);
    }

    internal void SilenceCue()
    {
        CueActive = false;
        litLegend.SetActive(false);
        buzzer.Stop();
    }

    internal void ResetSteps() => playedSteps = 0;

    internal void PlayDepartingSteps(float progress, float scale)
    {
        while (playedSteps < stepSchedule.Length && progress >= stepSchedule[playedSteps])
        {
            float distance = Mathf.InverseLerp(.18f, .92f, stepSchedule[playedSteps]);
            footsteps.transform.localPosition = stepOrigin + Vector3.back * (distance * 1.8f);
            footsteps.pitch = wet ? .87f + (playedSteps % 3) * .08f : 1f;
            if (stepClips.Length > 0)
                footsteps.PlayOneShot(stepClips[playedSteps % stepClips.Length], scale * Mathf.Lerp(.72f, .42f, distance));
            playedSteps++;
            if (wet) GrowPrints(Mathf.CeilToInt(progress * wetPrints.Length));
        }
    }

    internal void HoldInShaft(bool hold) => shaft?.HoldBetweenFloors(hold);
    internal void SetReturnTravel(float rise) => shaft?.SetOverloadReturnTravel(rise);
    internal void EndReturnTravel() => shaft?.SetOverloadReturnTravel(null);

    internal void End()
    {
        SilenceCue();
        footsteps.Stop();
        ShowPrints(0);
        HoldInShaft(false);
        EndReturnTravel();
    }

    private void ShowPrints(int count)
    {
        for (int i = 0; i < wetPrints.Length; i++) wetPrints[i].SetActive(i < count);
        printCount = count;
    }

    private void GrowPrints(int count)
    {
        if (count > printCount) ShowPrints(Mathf.Min(count, wetPrints.Length));
    }

    private void OnDestroy()
    {
        if (buzzerClip != null) Destroy(buzzerClip);
    }
}
