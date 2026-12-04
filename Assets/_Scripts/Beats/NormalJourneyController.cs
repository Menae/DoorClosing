using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The introduction's normal journey. Encounter/night sequencing remains owned by RunManager.
public class NormalJourneyController : MonoBehaviour
{
    private const float StopSilenceSeconds = 2f;
    private const float StopRestartDelay = 1f;
    public enum JourneyState { WaitingForCall, Boarding, Closing, Travelling, EmergencyStopped, Arrived, Complete }

    [SerializeField] private ElevatorController elevator;
    [SerializeField] private FloorIndicator indicator;
    [SerializeField] private CharacterController passenger;
    [SerializeField] private BoxCollider cabin;
    [SerializeField] private GameObject entranceHall;
    [SerializeField] private GameObject homeCorridor;
    [SerializeField] private Image fade;
    [SerializeField] private TMP_Text completionText;
    [SerializeField] private PlayerLook playerLook;
    [SerializeField] private RunManager encounterRun;
    [SerializeField] private bool routeThroughEncounterRun;
    [SerializeField, Min(0f)] private float fadeSeconds = 0.75f;
    [SerializeField] private bool showCompletionText = true;
    [SerializeField] private CabinPowerPresentation panelFeedback;

    public JourneyState State { get; private set; }
    public int AcceptedEmergencyStops { get; private set; }
    private HomecomingCampaign campaign;
    private bool FullStory => campaign != null && campaign.FullStory;
    private int changedFrame = -1;
    private float travelRemaining;
    private float activeTravelSeconds;
    private ElevatorTuning.TravelProfile travelProfile;
    private ShaftWindowPresentation shaft;
    private float travelStartPosition;
    private bool movingBetweenFloors => travelStartFloor != travelEndFloor;
    private float wireCreakLeadSeconds;
    private bool preparedEncounter;
    private bool preparedEnvironment;
    internal bool EncounterInMotion { get; private set; }
    internal bool EncounterMotionComplete => travelRemaining <= 0f;
    private int travelStartFloor, travelEndFloor;
    private float stopRemaining;
    private bool specialEmergencyStop, emergencyBlackout, emergencyStopPenaltyPending;
    private bool hijackBlackout;
    internal bool EmergencyBlackout => emergencyBlackout || hijackBlackout;
    internal bool EmergencyStopSilent { get; private set; }
    private bool homePresented;
    private Vector3 nightStartPosition;
    private Quaternion nightStartRotation;
    internal event System.Action IntroductionCompleted;
    internal void SetNightStartPose(Vector3 position, Quaternion rotation)
    {
        nightStartPosition = position; nightStartRotation = rotation;
    }

    internal void SetDemoNight(bool encounters)
    {
        routeThroughEncounterRun = encounters;
        if (fade != null) fade.gameObject.SetActive(false);
        if (playerLook != null) playerLook.enabled = true;
    }

    public bool IsBodyInside
    {
        get => CabinOccupancy.FullyContains(cabin, passenger);
    }

    private void Awake()
    {
        shaft = FindFirstObjectByType<ShaftWindowPresentation>();
        if (encounterRun != null) campaign = encounterRun.GetComponent<HomecomingCampaign>();
        if (passenger != null)
        {
            nightStartPosition = passenger.transform.position;
            nightStartRotation = passenger.transform.rotation;
        }
    }

    private void Start()
    {
        if (fade != null) fade.gameObject.SetActive(false);
        if (completionText != null) completionText.gameObject.SetActive(false);
        RestartNightAtEntrance();
    }

    private void Update()
    {
        if (EncounterInMotion)
        {
            // Keep publishing the original ride samples while the encounter owns input.
            // Once the numerals reach the landing, the shaft renderer coasts as usual.
            if (travelRemaining > 0f)
            {
                travelRemaining -= Time.deltaTime;
                UpdateMovingFloorDisplay();
            }
            return;
        }
        if (State == JourneyState.EmergencyStopped)
        {
            stopRemaining -= Time.deltaTime;
            if (specialEmergencyStop)
                SetEmergencyStopSilence(stopRemaining <= StopSilenceSeconds + StopRestartDelay && stopRemaining > StopRestartDelay);
            float revealAt = specialEmergencyStop ? StopRestartDelay : Mathf.Max(0f, (elevator.Tuning?.EmergencyStopSeconds ?? 1f) - .18f);
            if (stopRemaining <= revealAt)
            {
                SetEmergencyBlackout(false);
                if (emergencyStopPenaltyPending)
                {
                    emergencyStopPenaltyPending = false;
                    panelFeedback?.PlayPenalty(1);
                }
            }
            if (stopRemaining <= 0f)
            {
                elevator.ResumeTravelAfterStop();
                UpdateMovingFloorDisplay();
                ChangeState(JourneyState.Travelling);
            }
        }
        else if (State == JourneyState.Travelling)
        {
            bool stopsDuringTravel = FullStory && campaign.NextEncounterStopsDuringTravel;
            travelRemaining -= Time.deltaTime;
            if (stopsDuringTravel) travelRemaining = Mathf.Max(travelRemaining, activeTravelSeconds * .5f);
            UpdateMovingFloorDisplay();
            PrepareApproachingEncounter();
            bool playWire = wireCreakLeadSeconds > 0f && travelRemaining <= wireCreakLeadSeconds;
            bool arrived = travelRemaining <= 0f || (stopsDuringTravel && travelRemaining <= activeTravelSeconds * .5f);
            bool waitingForWindow = !movingBetweenFloors && shaft != null && shaft.isActiveAndEnabled && shaft.LandingInView;
            if ((playWire || arrived) && !waitingForWindow)
            {
                if (FullStory)
                {
                    var definition = campaign.TakeEncounter();
                    if (definition != null)
                    {
                        ChangeState(JourneyState.Closing);
                        EncounterInMotion = playWire;
                        enabled = playWire;
                        encounterRun.BeginCampaignEncounter(definition);
                    }
                    else
                    {
                        campaign.OfferReturn();
                        if (routeThroughEncounterRun) encounterRun.OfferCampaignHome();
                        StartCoroutine(ArriveHome());
                    }
                }
                else if (routeThroughEncounterRun && encounterRun != null && !homePresented)
                {
                    ChangeState(JourneyState.Closing);
                    enabled = false;
                    encounterRun.BeginEncounterRun();
                }
                else
                {
                    StartCoroutine(ArriveHome());
                }
            }
        }
    }

    private void PrepareApproachingEncounter()
    {
        if (!FullStory || encounterRun == null || campaign.NextEncounter is not { } next) return;
        if (!preparedEncounter && travelRemaining <= activeTravelSeconds * .75f)
        {
            preparedEncounter = true;
            encounterRun.PrepareCampaignEncounter(next);
        }
        if (next.Category == AnomalyCategory.Lure && !preparedEnvironment &&
            (shaft != null && shaft.isActiveAndEnabled ? !shaft.LandingInView : travelRemaining <= activeTravelSeconds * .3f))
        {
            // Swap the floor while the car is still between landings.
            preparedEnvironment = true;
            PrepareEncounterEnvironment();
            if (!preparedEncounter)
            {
                preparedEncounter = true;
                encounterRun.PrepareCampaignEncounter(next);
            }
            encounterRun.PrepareLureArrival(next);
        }
    }

    public void SubmitAction(PlayerAction action, int floorNumber = -1) => ApplyAction(action, floorNumber, null);

    internal void SubmitInteraction(Interactable target) => ApplyAction(target.ActionType, target.FloorNumber, target);

    private void ApplyAction(PlayerAction action, int floorNumber, Interactable button)
    {
        if (Time.frameCount == changedFrame || State == JourneyState.Complete || elevator == null || encounterRun?.Restarting == true) return;
        if (State == JourneyState.Travelling || State == JourneyState.EmergencyStopped)
        {
            if (movingBetweenFloors && travelEndFloor is >= 2 and <= 7 &&
                indicator != null && indicator.CurrentDisplayedFloor != 8) return;
            var response = ResponseEvaluator.Decide(FullStory && routeThroughEncounterRun ?
                ResponseEvaluator.Situation.Travel : ResponseEvaluator.Situation.ZeroTravel, action);
            if (State == JourneyState.EmergencyStopped &&
                (response == ResponseEvaluator.Response.Stop || response == ResponseEvaluator.Response.StopAndExtend)) return;
            if (response is ResponseEvaluator.Response.Stop or ResponseEvaluator.Response.StopAndExtend or
                ResponseEvaluator.Response.Ring or ResponseEvaluator.Response.RingAndExtend) button?.PlayAcceptedClick();
            ApplyPanelResponse(response);
            return;
        }
        if (State == JourneyState.Closing)
        {
            if (action == PlayerAction.PressClose && elevator.DestinationSelected &&
                elevator.IsDoorMoving && !elevator.LastCloseObstructed)
            {
                button?.PlayAcceptedClick();
                elevator.LightCloseButton(button);
            }
            return;
        }
        if (elevator.IsDoorMoving) return;

        if (State == JourneyState.Arrived)
        {
#if UNITY_EDITOR
            // Night zero normally reopens at home. A reserved ride can depart from here.
            if (!routeThroughEncounterRun && action == PlayerAction.PressClose && IsBodyInside &&
                campaign?.PreviewSelection != null && campaign.Exhibition != null)
            {
                button?.PlayAcceptedClick();
                elevator.LightCloseButton(button);
                StartCoroutine(DepartFromHome());
                return;
            }
#endif
            var response = ResponseEvaluator.Decide(FullStory && routeThroughEncounterRun ?
                ResponseEvaluator.Situation.Home : ResponseEvaluator.Situation.ZeroHome, action);
            if (response is ResponseEvaluator.Response.KeepOpen or ResponseEvaluator.Response.RetryArrival or
                ResponseEvaluator.Response.Depart or ResponseEvaluator.Response.Ring or ResponseEvaluator.Response.RingAndExtend)
                button?.PlayAcceptedClick();
            switch (response)
            {
                case ResponseEvaluator.Response.KeepOpen: elevator.OpenDoors(); break;
                case ResponseEvaluator.Response.RetryArrival:
                    elevator.LightCloseButton(button);
                    StartCoroutine(CloseAndReopen());
                    break;
                case ResponseEvaluator.Response.Depart:
                    elevator.LightCloseButton(button);
                    StartCoroutine(DepartFromHome());
                    break;
                case ResponseEvaluator.Response.Correct:
                    if (!IsBodyInside) CompleteHome();
                    break;
                default: ApplyPanelResponse(response); break;
            }
            return;
        }

        if (action == PlayerAction.PressOpen)
        {
            button?.PlayAcceptedClick();
            elevator.OpenDoors();
            if (State == JourneyState.WaitingForCall) ChangeState(JourneyState.Boarding);
        }
        else if (State == JourneyState.Boarding && action == PlayerAction.PressFloor && floorNumber == 8 && IsBodyInside)
        {
            button?.PlayAcceptedClick();
            elevator.SelectDestination(true);
            StartCoroutine(CloseAndTravel());
        }
        else if (action == PlayerAction.PressClose && State == JourneyState.Boarding)
        {
            button?.PlayAcceptedClick();
            elevator.LightCloseButton(button);
            StartCoroutine(CloseWithoutDeparture());
        }
    }

    private void ApplyPanelResponse(ResponseEvaluator.Response response)
    {
        if (response == ResponseEvaluator.Response.Stop || response == ResponseEvaluator.Response.StopAndExtend)
        {
            AcceptedEmergencyStops++;
            specialEmergencyStop = AcceptedEmergencyStops == 4;
            emergencyStopPenaltyPending = response == ResponseEvaluator.Response.StopAndExtend;
            SetEmergencyBlackout(true);
            if (specialEmergencyStop)
            {
                elevator.StopDriveImmediately();
                stopRemaining = elevator.PlayUnnecessaryStopImpact() + StopSilenceSeconds + StopRestartDelay;
            }
            else
            {
                elevator.SetTravelling(false);
                stopRemaining = elevator.Tuning?.EmergencyStopSeconds ?? 1f;
                elevator.PlayRejectedPress();
            }
            ChangeState(JourneyState.EmergencyStopped);
        }
        if (response == ResponseEvaluator.Response.Ring || response == ResponseEvaluator.Response.RingAndExtend)
            panelFeedback?.PlayCall();
        if (response == ResponseEvaluator.Response.Extend)
            elevator.PlayRejectedPress();
        if (response == ResponseEvaluator.Response.StopAndExtend || response == ResponseEvaluator.Response.RingAndExtend ||
            response == ResponseEvaluator.Response.Extend)
        {
            var previousTarget = campaign.NextEncounter;
            campaign.ExtendReturn(1);
            var nextTarget = campaign.NextEncounter;
            if (nextTarget != previousTarget && (previousTarget?.RecoversAtEight == true ||
                (previousTarget == null && nextTarget?.RecoversAtEight == true)))
                RetargetRecoveryApproach(previousTarget, nextTarget);
            if (response != ResponseEvaluator.Response.StopAndExtend) panelFeedback?.PlayPenalty(1);
        }
    }

    private void SetEmergencyBlackout(bool dark)
    {
        if (dark == emergencyBlackout) return;
        emergencyBlackout = dark;
        panelFeedback?.SetBrakeBlackout(dark);
    }

    internal void SetHijackBlackout(bool dark) => hijackBlackout = dark;

    internal void HideEighthLanding(bool hide)
    {
        if (shaft != null) shaft.HideEighthLanding = hide;
    }

    internal void HideRecoveryLandings(bool hide)
    {
        if (shaft != null) shaft.HideRecoveryLandings = hide;
    }

    private void SetEmergencyStopSilence(bool silent)
    {
        if (EmergencyStopSilent == silent) return;
        EmergencyStopSilent = silent;
        DemoSession.RefreshEmergencyStopAudio(this);
    }

    private void CompleteHome()
    {
        ChangeState(JourneyState.Complete);
        if (routeThroughEncounterRun && encounterRun != null) encounterRun.CompleteRunAfterHome();
        else StartCoroutine(CompleteIntroduction());
    }

    internal void PrepareRecoveryLanding()
    {
#if UNITY_EDITOR
        campaign?.PreparePreviewRide(true);
#endif
        var next = campaign?.NextEncounter;
        if (next != null && !next.CanOpenAtRecoveredLanding) return;
        PrepareEncounterEnvironment();
        if (next == null) return;
        encounterRun.PrepareCampaignEncounter(next);
        encounterRun.PrepareLureArrival(next);
    }

    internal void BeginFollowingRide(bool atRecoveredLanding = false, bool arrivalAlreadyAnnounced = false)
    {
        enabled = true;
#if UNITY_EDITOR
        campaign.PreparePreviewRide(atRecoveredLanding);
#endif
        campaign.BeginRide();
        var next = campaign.NextEncounter;
        if (atRecoveredLanding && (next == null || next.CanOpenAtRecoveredLanding))
        {
            ChangeState(JourneyState.Closing);
            var definition = campaign.TakeEncounter();
            if (definition != null)
            {
                enabled = false;
                encounterRun.BeginCampaignEncounter(definition, recoveredLanding: true,
                    arrivalAlreadyAnnounced: arrivalAlreadyAnnounced);
            }
            else
            {
                campaign.OfferReturn();
                encounterRun.OfferCampaignHome();
                StartCoroutine(ArriveHome(arrivalAlreadyAnnounced));
            }
            return;
        }
        travelStartFloor = indicator != null ? indicator.CurrentDisplayedFloor : 8;
        travelEndFloor = campaign.NextEncounterFloor;
        float leadInSeconds = campaign.NextEncounterTravelSeconds;
        StartTravel(leadInSeconds > 0f ? leadInSeconds : elevator.Tuning?.SameFloorReturnSeconds ?? 4f,
            shaft != null ? shaft.ReleasedFloor : null);
    }

    internal void ResumeFirstRide()
    {
        enabled = true;
        StartFirstTravel();
    }

    public void PresentHomeAfterEncounters()
    {
        if (!routeThroughEncounterRun)
        {
            return;
        }

        enabled = true;
        StartCoroutine(ArriveHome());
    }

    public void PrepareEncounterEnvironment()
    {
        // Swap while doors are closed. False arrivals must be comparable with the real eighth floor.
        // Keep homePresented false: only completing the encounter run permits home-door completion.
        if (!routeThroughEncounterRun
#if UNITY_EDITOR
            && campaign?.PreviewEncounterOnRide != true
#endif
        ) return;
        if (entranceHall != null) entranceHall.SetActive(false);
        if (homeCorridor != null) homeCorridor.SetActive(true);
    }

    internal bool PrepareExhibitionRetry()
    {
        if (!routeThroughEncounterRun || !FullStory || campaign.Exhibition == null) return false;
        campaign.StartAttempt();
        return true;
    }

    public void RestartNightAtEntrance() => ResetJourneyAtEntrance(false);

    internal void ResetJourneyAtEntrance(bool preparedRetry, bool placeAtNightStart = true)
    {
        StopAllCoroutines();
        emergencyStopPenaltyPending = false;
        SetEmergencyStopSilence(false);
        SetEmergencyBlackout(false);
        SetHijackBlackout(false);
        panelFeedback?.SetBrakeBlackout(false);
        HideEighthLanding(false);
        HideRecoveryLandings(false);
        encounterRun?.DiscardPreparedCampaignEncounter();
        enabled = true;
        homePresented = false;
        EncounterInMotion = false;
        wireCreakLeadSeconds = 0f;
        panelFeedback?.ClearFeedback();
        travelRemaining = 0f;
        stopRemaining = 0f;
        elevator?.SetTravelling(false);
        elevator?.ResetDoorsClosed();
        indicator?.SetFloor(1);
        if (entranceHall != null) entranceHall.SetActive(true);
        if (homeCorridor != null) homeCorridor.SetActive(false);
        if (completionText != null) completionText.gameObject.SetActive(false);

        if (placeAtNightStart && passenger != null)
        {
            bool wasEnabled = passenger.enabled;
            passenger.enabled = false;
            passenger.transform.SetPositionAndRotation(nightStartPosition, nightStartRotation);
            passenger.enabled = wasEnabled;
            Physics.SyncTransforms();
        }

        if (placeAtNightStart) playerLook?.ResetView(nightStartRotation);
        if (!preparedRetry) PrepareExhibitionRetry();
        ChangeState(JourneyState.WaitingForCall);
    }

    private IEnumerator CloseAndTravel()
    {
        ChangeState(JourneyState.Closing);
        bool departureEncounter = FullStory && campaign.HasFirstDeparture;
        if (departureEncounter && elevator.IsDoorOpen) elevator.CloseDoorsToOverloadCue(() => IsBodyInside);
        else elevator.CloseDoors();
        while (elevator.IsDoorMoving) yield return null;
        if (elevator.LastCloseObstructed || !IsBodyInside)
        {
            elevator.SelectDestination(false);
            elevator.OpenDoors();
            ChangeState(JourneyState.Boarding);
            yield break;
        }
        if (FullStory)
        {
            if (campaign.Exhibition == null || campaign.Attempt == 0) campaign.StartAttempt();
#if UNITY_EDITOR
            campaign.PreparePreviewRide(false);
#endif
            campaign.BeginRide();
            if (departureEncounter)
            {
                enabled = false;
                encounterRun.BeginCampaignDeparture(campaign.FirstDeparture());
                yield break;
            }
        }
        StartFirstTravel();
    }

    private void StartFirstTravel()
    {
        travelStartFloor = 1;
        travelEndFloor = campaign?.FirstRideFloor ?? 8;
        StartTravel(0f, shaft != null ? shaft.ReleasedFloor : null);
    }

    private void StartTravel(float sameFloorSeconds, float? resumedPosition = null)
    {
        EncounterInMotion = false;
        preparedEncounter = false;
        preparedEnvironment = false;
        var wire = FullStory ? campaign.NextWireCreak : null;
        wireCreakLeadSeconds = wire != null ? wire.Duration : 0f;
        travelStartPosition = resumedPosition ?? travelStartFloor;
        float floors = travelEndFloor - travelStartPosition;
        bool runaway = FullStory && campaign.NextEncounter?.IsRunaway == true;
        HideEighthLanding(FullStory && campaign.NextEncounter?.RecoversAtEight == true);
        travelProfile = MakeTravelProfile(floors, !runaway);
        activeTravelSeconds = movingBetweenFloors ? travelProfile.Seconds : SameFloorTravelSeconds(sameFloorSeconds);
        // A very short physical trip can start after the authored wire cue.
        // Keep the cue's lead-in without slowing the car between landings.
        travelRemaining = movingBetweenFloors ? Mathf.Max(activeTravelSeconds, wireCreakLeadSeconds) : activeTravelSeconds;
        elevator.BeginTravel();
        UpdateMovingFloorDisplay();
        ChangeState(JourneyState.Travelling);
    }

    private float SameFloorTravelSeconds(float seconds)
    {
        if (shaft == null || !shaft.isActiveAndEnabled) return seconds;
        float clearWindowSeconds = shaft.DepartureWindowClearanceSeconds;
        if (campaign?.NextEncounterStopsDuringTravel == true) clearWindowSeconds *= 2f;
        return Mathf.Max(seconds, clearWindowSeconds);
    }

    private ElevatorTuning.TravelProfile MakeTravelProfile(float floors, bool stopAtDestination) =>
        elevator.Tuning?.Travel(floors, stopAtDestination) ?? new ElevatorTuning.TravelProfile(
            floors, ElevatorTuning.DefaultSpeedMetresPerMinute, ElevatorTuning.DefaultRampSeconds, stopAtDestination);

    private void RetargetRecoveryApproach(BeatDefinition previous, BeatDefinition next)
    {
        encounterRun.DiscardPreparedCampaignEncounter();
        preparedEncounter = preparedEnvironment = false;
        HideEighthLanding(next.RecoversAtEight);
        float elapsed = Mathf.Clamp(activeTravelSeconds - travelRemaining, 0f, activeTravelSeconds);
        if (movingBetweenFloors)
        {
            if ((previous?.IsRunaway == true) == next.IsRunaway) return;
            float position = travelProfile.Position(elapsed);
            travelProfile = MakeTravelProfile(travelEndFloor - travelStartPosition, !next.IsRunaway);
            activeTravelSeconds = travelProfile.Seconds;
            elapsed = travelProfile.ElapsedAtPosition(position);
        }
        else
        {
            float lead = next.TravelSeconds > 0f ? next.TravelSeconds : elevator.Tuning?.SameFloorReturnSeconds ?? 4f;
            activeTravelSeconds = SameFloorTravelSeconds(lead);
        }
        travelRemaining = Mathf.Max(0f, activeTravelSeconds - elapsed);
    }

    private void UpdateMovingFloorDisplay()
    {
        if (!movingBetweenFloors) return;
        float elapsed = Mathf.Clamp(activeTravelSeconds - travelRemaining, 0f, activeTravelSeconds);
        elevator.SampleRide(travelProfile, elapsed, travelStartFloor, travelEndFloor, indicator, travelStartPosition);
    }

    private IEnumerator DepartFromHome()
    {
        ChangeState(JourneyState.Closing);
        elevator.CloseDoorsForDeparture(() => IsBodyInside);
        while (elevator.IsDoorMoving) yield return null;
        if (elevator.LastCloseObstructed || elevator.IsDoorOpen)
        {
            ChangeState(JourneyState.Arrived);
            yield break;
        }
        campaign.ExtendReturn(2);
        campaign.LeaveReturn();
        panelFeedback?.PlayPenalty(2);
        homePresented = false;
        BeginFollowingRide();
    }

    private IEnumerator CloseWithoutDeparture()
    {
        ChangeState(JourneyState.Closing);
        elevator.CloseDoors();
        // The elevator's existing safety sensor reopens an obstructed door.
        while (elevator.IsDoorMoving) yield return null;
        elevator.LightCloseButton(null);
        ChangeState(JourneyState.Boarding);
    }

    private IEnumerator CloseAndReopen()
    {
        ChangeState(JourneyState.Closing);
        elevator.CloseDoors();
        while (elevator.IsDoorMoving) yield return null;
        if (!elevator.LastCloseObstructed) yield return new WaitForSeconds(0.5f);
        elevator.OpenDoors();
        while (elevator.IsDoorMoving) yield return null;
        ChangeState(homePresented ? JourneyState.Arrived : JourneyState.Boarding);
    }

    private IEnumerator ArriveHome(bool arrivalAlreadyAnnounced = false)
    {
        ChangeState(JourneyState.Closing); // Discard arrival-transition clicks.
        elevator.SetTravelling(false);
        indicator?.SetFloor(8);
        if (!arrivalAlreadyAnnounced)
        {
            elevator.PlayArrival();
            yield return new WaitForSeconds(elevator.ArrivalDoorDelay);
        }
        homePresented = true;
        if (entranceHall != null) entranceHall.SetActive(false);
        if (homeCorridor != null) homeCorridor.SetActive(true);
        elevator.OpenDoors();
        while (elevator.IsDoorMoving) yield return null;
        ChangeState(JourneyState.Arrived);
    }

    private IEnumerator CompleteIntroduction()
    {
        if (playerLook != null) playerLook.enabled = false;
        if (fade != null)
        {
            fade.gameObject.SetActive(true);
            float elapsed = 0f;
            while (elapsed < fadeSeconds)
            {
                elapsed += Time.deltaTime;
                fade.color = new Color(0, 0, 0, Mathf.Clamp01(elapsed / fadeSeconds));
                yield return null;
            }
            fade.color = Color.black;
        }
        if (completionText != null) completionText.gameObject.SetActive(showCompletionText && !FullStory);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        IntroductionCompleted?.Invoke();
    }

    private void ChangeState(JourneyState state)
    {
        State = state;
        changedFrame = Time.frameCount;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log($"[NormalJourney] {state} bodyInside={IsBodyInside} stops={AcceptedEmergencyStops}", this);
#endif
    }
}
