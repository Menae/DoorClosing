using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class RunManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private BeatStateMachine beatStateMachine;
    [SerializeField] private NormalJourneyController nightJourney;
    [SerializeField] private Image blackFadeImage;
    [SerializeField] private TMP_Text nightClearText;

    [Header("Beat Script")]
    [SerializeField] private List<BeatDefinition> beatDefinitions = new List<BeatDefinition>();
    [SerializeField] private bool startRunOnStart = true;

#if UNITY_EDITOR
    [Header("Debug Input")]
    [SerializeField] private bool enableDebugCommitKey = true;
    [SerializeField] private Key debugCommitKey = Key.Space;
    [SerializeField] private Key debugWrongCommitKey = Key.X;
    [SerializeField] private Key debugCloseCommitKey = Key.C;
    [SerializeField] private PlayerAction debugWrongAction = PlayerAction.PressOpen;
    [SerializeField] private int debugWrongFloorNumber = -1;
#endif

    [Header("Clear Presentation")]
    [SerializeField, Min(0f)] private float clearFadeSeconds = 1.5f;
    [SerializeField] private string clearMessage = "NIGHT CLEAR";

    [Header("Death Presentation")]
    [SerializeField, Min(0f)] private float deathFadeOutSeconds = 0.75f;
    [SerializeField, Min(0f)] private float deathBlackHoldSeconds = 0.5f;
    [SerializeField, Min(0f)] private float deathFadeInSeconds = 0.75f;

    private int currentBeatIndex = -1;
    private BeatDefinition currentBeat;
    private Coroutine clearRoutine;
    private Coroutine deathRoutine;
    private bool runClearInProgress;
    private bool deathRestartInProgress;
    private bool audioPausedBeforeDeath;
    private bool awaitingHomeReturn;
    private HomecomingCampaign campaign;
    private IList<BeatDefinition> ActiveDefinitions => beatDefinitions;
    internal bool Restarting => deathRestartInProgress;
    internal bool SilencesDeathAudio { get; private set; }
    internal bool LocksGameplayForDeath => beatStateMachine != null && beatStateMachine.HomeDoorDeathActive;
    internal event System.Action HomeRunCompleted;
    internal event System.Action PlayerDied;

    private void Awake()
    {
        campaign = GetComponent<HomecomingCampaign>();
        if (beatStateMachine == null)
        {
            beatStateMachine = GetComponent<BeatStateMachine>();
        }

        PrepareClearUi();
    }

    private void OnEnable()
    {
        GameEvents.OnBeatStateChanged += HandleBeatStateChanged;
        GameEvents.OnBeatResolved += HandleBeatResolved;
    }

    private void OnDisable()
    {
        GameEvents.OnBeatStateChanged -= HandleBeatStateChanged;
        GameEvents.OnBeatResolved -= HandleBeatResolved;
        RestoreDeathAudio();
    }

    private void Start()
    {
        if (startRunOnStart)
        {
            StartRunFromBeginning();
        }
    }

#if UNITY_EDITOR
    private void Update()
    {
        if (!enableDebugCommitKey || DemoSession.PreviewPickerOpen || runClearInProgress || deathRestartInProgress || Keyboard.current == null)
        {
            return;
        }

        if (Keyboard.current[debugCommitKey].wasPressedThisFrame)
        {
            SubmitDebugCorrectAction();
        }

        if (Keyboard.current[debugWrongCommitKey].wasPressedThisFrame)
        {
            SubmitDebugWrongAction();
        }

        if (Keyboard.current[debugCloseCommitKey].wasPressedThisFrame)
        {
            SubmitDebugCloseAction();
        }
    }
#endif

    public void StartRunFromBeginning()
    {
        if (ActiveDefinitions == null || ActiveDefinitions.Count == 0)
        {
            Debug.LogError($"{nameof(RunManager)} needs at least one {nameof(BeatDefinition)}.", this);
            return;
        }

        if (beatStateMachine == null)
        {
            Debug.LogError($"{nameof(RunManager)} needs a {nameof(BeatStateMachine)} reference.", this);
            return;
        }

        runClearInProgress = false;
        deathRestartInProgress = false;
        awaitingHomeReturn = false;
        PrepareClearUi();
        StartBeatAtIndex(0);
    }

    public void BeginEncounterRun()
    {
        nightJourney?.PrepareEncounterEnvironment();
        StartRunFromBeginning();
    }

    internal void PrepareCampaignEncounter(BeatDefinition definition) => beatStateMachine.PrepareAnomaly(definition);

    internal void DiscardPreparedCampaignEncounter() => beatStateMachine?.DiscardPreparedAnomaly();

    internal void PrepareLureArrival(BeatDefinition definition) => beatStateMachine.PrepareLureArrival(definition);

    internal void BeginCampaignEncounter(BeatDefinition definition, bool recoveredLanding = false,
        bool arrivalAlreadyAnnounced = false)
    {
        awaitingHomeReturn = false;
        bool inMotion = nightJourney.EncounterInMotion;
        bool rideWithDoorsClosed = definition.Category == AnomalyCategory.Hijack && definition.DoorsStayClosed;
        if (definition.Category != AnomalyCategory.Entrapment && !rideWithDoorsClosed && !inMotion)
            nightJourney.PrepareEncounterEnvironment();
        currentBeat = definition;
        Debug.Log($"[Run] Night {campaign.CurrentNight}, ride {campaign.CurrentRide}: {definition.DebugLabel}", this);
        beatStateMachine.BeginBeat(definition, true, campaign, inMotion || rideWithDoorsClosed ? nightJourney : null,
            recoveredLanding, arrivalAlreadyAnnounced);
    }

    internal void BeginCampaignDeparture(BeatDefinition definition)
    {
        awaitingHomeReturn = false;
        currentBeat = definition;
        beatStateMachine.BeginBeat(definition, true, campaign);
    }

    internal void OfferCampaignHome() => awaitingHomeReturn = true;

    public void CompleteRunAfterHome()
    {
        if (!awaitingHomeReturn || runClearInProgress)
        {
            Debug.LogWarning("[Run] Ignored home completion outside the post-encounter return.", this);
            return;
        }

        awaitingHomeReturn = false;
        CompleteRun();
    }

    private void StartBeatAtIndex(int beatIndex)
    {
        if (beatIndex < 0 || beatIndex >= ActiveDefinitions.Count)
        {
            Debug.LogError($"{nameof(RunManager)} beat index {beatIndex} is out of range.", this);
            return;
        }

        currentBeatIndex = beatIndex;
        currentBeat = ActiveDefinitions[currentBeatIndex];

        if (currentBeat == null)
        {
            Debug.LogError($"{nameof(RunManager)} beat {currentBeatIndex + 1} is not assigned.", this);
            return;
        }

#if UNITY_EDITOR
        WarnIfFinalBeatCannotClearWithDebugKey();
#endif
        Debug.Log($"[Run] Begin beat {currentBeatIndex + 1}/{ActiveDefinitions.Count}: {currentBeat.DebugLabel}", this);
        beatStateMachine.BeginBeat(currentBeat);
    }

#if UNITY_EDITOR
    private void WarnIfFinalBeatCannotClearWithDebugKey()
    {
        if (!IsFinalBeat() || currentBeat == null)
        {
            return;
        }

        if (currentBeat.Category == AnomalyCategory.Normal && currentBeat.CorrectAction == PlayerAction.PressClose)
        {
            Debug.LogWarning($"[Run] Final beat '{currentBeat.DebugLabel}' is Normal + PressClose. Space submits PressClose, but ResponseEvaluator treats Normal/PressClose as Represented, so RunClear will not fire. Use CorrectAction={PlayerAction.TouchHomeDoor} for clear testing.", this);
        }
    }

    private void SubmitDebugCorrectAction()
    {
        if (currentBeat == null || beatStateMachine == null)
        {
            return;
        }

        Debug.Log($"[Run][Debug] Submit {currentBeat.CorrectAction} floor={currentBeat.CorrectFloorNumber} for {currentBeat.DebugLabel}", this);
        beatStateMachine.SubmitAction(currentBeat.CorrectAction, currentBeat.CorrectFloorNumber);
    }

    private void SubmitDebugWrongAction()
    {
        if (currentBeat == null || beatStateMachine == null)
        {
            return;
        }

        Debug.Log($"[Run][Debug] Submit wrong {debugWrongAction} floor={debugWrongFloorNumber} for {currentBeat.DebugLabel}", this);
        beatStateMachine.SubmitAction(debugWrongAction, debugWrongFloorNumber);
    }

    private void SubmitDebugCloseAction()
    {
        if (currentBeat == null || beatStateMachine == null)
        {
            return;
        }

        Debug.Log($"[Run][Debug] Submit {PlayerAction.PressClose} for {currentBeat.DebugLabel}", this);
        beatStateMachine.SubmitAction(PlayerAction.PressClose);
    }

#endif

    private void HandleBeatStateChanged(BeatState newState)
    {
        string beatLabel = currentBeat != null ? currentBeat.DebugLabel : "No Beat";
        Debug.Log($"[BeatState] {beatLabel}: {newState}", this);
    }

    private void HandleBeatResolved(BeatOutcome outcome)
    {
        Debug.Log($"[BeatOutcome] {outcome}", this);

        if (outcome == BeatOutcome.RunClear || runClearInProgress || deathRestartInProgress)
        {
            return;
        }

        if (outcome == BeatOutcome.Death)
        {
            Debug.Log("[Run] Death. Restarting from the first beat after fade.", this);
            BeginDeathRestart();
            return;
        }

        if (outcome != BeatOutcome.Correct && outcome != BeatOutcome.GraceRecovered)
        {
            return;
        }

        if (campaign != null && campaign.FullStory && nightJourney != null)
        {
            bool firstDeparture = currentBeat != null && currentBeat.Category == AnomalyCategory.Overload;
            bool atRecoveredLanding = currentBeat?.RecoversAtEight == true;
            bool arrivalAlreadyAnnounced = currentBeat?.IsCeiling == true;
            currentBeat = null;
            if (firstDeparture) nightJourney.ResumeFirstRide();
            else nightJourney.BeginFollowingRide(atRecoveredLanding, arrivalAlreadyAnnounced);
            return;
        }

        if (IsFinalBeat())
        {
            if (nightJourney != null)
            {
                awaitingHomeReturn = true;
                nightJourney.PresentHomeAfterEncounters();
                return;
            }

            CompleteRun();
            return;
        }

        int nextBeatIndex = currentBeatIndex + 1;
        if (nextBeatIndex < ActiveDefinitions.Count)
        {
            StartBeatAtIndex(nextBeatIndex);
            return;
        }

        Debug.LogWarning("[Run] Success outcome received but no next beat exists. Treating as run clear.", this);
        CompleteRun();
    }

    private bool IsFinalBeat()
    {
        return ActiveDefinitions != null && currentBeatIndex == ActiveDefinitions.Count - 1;
    }

    internal void PrepareFollowingNight()
    {
        runClearInProgress = false;
        awaitingHomeReturn = false;
        currentBeat = null;
        currentBeatIndex = -1;
        PrepareClearUi();
    }

    private void CompleteRun()
    {
        runClearInProgress = true;
        Debug.Log("[Run] Run clear.", this);
        GameEvents.RaiseBeatResolved(BeatOutcome.RunClear);

        if (clearRoutine != null)
        {
            StopCoroutine(clearRoutine);
        }

        clearRoutine = StartCoroutine(ShowNightClear());
    }

    private void BeginDeathRestart()
    {
        deathRestartInProgress = true;
        audioPausedBeforeDeath = AudioListener.pause;
        var doorway = beatStateMachine != null && nightJourney != null ? beatStateMachine.ReturningThroughDoor : null;
        SilencesDeathAudio = doorway == null;
        if (SilencesDeathAudio) AudioListener.pause = true;
        PlayerDied?.Invoke();
        campaign?.ResetAttempt();

        if (deathRoutine != null)
        {
            StopCoroutine(deathRoutine);
        }

        deathRoutine = StartCoroutine(doorway != null ? ReturnThroughDoor(doorway) : RestartAfterDeathFade());
    }

    private IEnumerator ReturnThroughDoor(DoorwayReturn doorway)
    {
        bool preparedRetry = nightJourney.PrepareExhibitionRetry();
        yield return doorway.WalkIntoDoor();
        yield return doorway.WalkIntoHall(() => ResetLandingAfterDeath(preparedRetry, placeAtNightStart: false));
        deathRestartInProgress = false;
        beatStateMachine.FinishHomeDoorDeath();
        deathRoutine = null;
    }

    private IEnumerator RestartAfterDeathFade()
    {
        if (blackFadeImage == null)
        {
            Debug.Log("[Run] Death fade image is not assigned. Restarting immediately.", this);
            beatStateMachine?.ResetEntrapment();
            beatStateMachine?.ResetOtherHome();
            beatStateMachine?.ResetLure();
            beatStateMachine?.ResetHijack();
            beatStateMachine?.FinishHomeDoorDeath();
            StartRunFromBeginning();
            RestoreDeathAudio();
            deathRoutine = null;
            yield break;
        }

        if (nightClearText != null)
        {
            nightClearText.gameObject.SetActive(false);
        }

        Color deathColor = beatStateMachine != null ? beatStateMachine.DeathFadeColor : Color.black;
        blackFadeImage.color = deathColor;
        blackFadeImage.gameObject.SetActive(true);
        if (beatStateMachine == null || !beatStateMachine.CrushDeath)
            yield return FadeBlackImage(0f, 1f, deathFadeOutSeconds);
        yield return WaitForSecondsFromDefinition(deathBlackHoldSeconds);
        ResetLandingAfterDeath();
        blackFadeImage.color = deathColor;
        blackFadeImage.gameObject.SetActive(true);
        yield return FadeBlackImage(1f, 0f, deathFadeInSeconds);
        blackFadeImage.gameObject.SetActive(false);

        deathRestartInProgress = false;
        beatStateMachine?.FinishHomeDoorDeath();
        RestoreDeathAudio();
        deathRoutine = null;
    }

    private void ResetLandingAfterDeath(bool preparedRetry = false, bool placeAtNightStart = true)
    {
        beatStateMachine?.ResetEntrapment();
        beatStateMachine?.ResetOtherHome();
        beatStateMachine?.ResetLure();
        beatStateMachine?.ResetHijack();
        if (nightJourney != null)
        {
            PrepareFollowingNight();
            nightJourney.ResetJourneyAtEntrance(preparedRetry, placeAtNightStart);
        }
        else StartRunFromBeginning();
        deathRestartInProgress = true;
    }

    private void RestoreDeathAudio()
    {
        if (!SilencesDeathAudio) return;
        SilencesDeathAudio = false;
        AudioListener.pause = DemoSession.AudioPauseAfterDeath(this, audioPausedBeforeDeath);
    }

    private IEnumerator ShowNightClear()
    {
        if (blackFadeImage == null || nightClearText == null)
        {
            Debug.Log(clearMessage, this);
            yield break;
        }

        nightClearText.text = GameTextCollection.Get(this, "run.clear", clearMessage);
        nightClearText.gameObject.SetActive(false);
        blackFadeImage.color = Color.clear;
        blackFadeImage.gameObject.SetActive(true);

        yield return FadeBlackImage(0f, 1f, clearFadeSeconds);
        nightClearText.gameObject.SetActive(campaign == null || !campaign.FullStory || !campaign.HasFollowingNight);
        HomeRunCompleted?.Invoke();
    }

    internal void HideClearMessage()
    {
        if (nightClearText != null) nightClearText.gameObject.SetActive(false);
    }

    private IEnumerator FadeBlackImage(float fromAlpha, float toAlpha, float seconds)
    {
        if (blackFadeImage == null)
        {
            yield break;
        }

        Color fadeColor = blackFadeImage.color;
        fadeColor.a = fromAlpha;
        blackFadeImage.color = fadeColor;

        if (seconds <= 0f)
        {
            fadeColor.a = toAlpha;
            blackFadeImage.color = fadeColor;
            yield break;
        }

        float elapsedSeconds = 0f;
        while (elapsedSeconds < seconds)
        {
            elapsedSeconds += Time.deltaTime;
            fadeColor.a = Mathf.Lerp(fromAlpha, toAlpha, Mathf.Clamp01(elapsedSeconds / seconds));
            blackFadeImage.color = fadeColor;
            yield return null;
        }

        fadeColor.a = toAlpha;
        blackFadeImage.color = fadeColor;
    }

    private IEnumerator WaitForSecondsFromDefinition(float seconds)
    {
        if (seconds <= 0f)
        {
            yield break;
        }

        yield return new WaitForSeconds(seconds);
    }

    private void PrepareClearUi()
    {
        if (blackFadeImage != null)
        {
            blackFadeImage.color = Color.clear;
            blackFadeImage.gameObject.SetActive(false);
        }

        if (nightClearText != null)
        {
            nightClearText.text = GameTextCollection.Get(this, "run.clear", clearMessage);
            nightClearText.gameObject.SetActive(false);
        }
    }
}
