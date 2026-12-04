using System.Collections;
using UnityEngine;

public partial class BeatStateMachine : MonoBehaviour
{
    [SerializeField] private TMPro.TMP_Text announcementSubtitle;
    [SerializeField] private Transform announcementOrigin;
    [SerializeField] private LureCorridorPresentation lurePresentation;
    [SerializeField] private OtherHomePresentation otherHome;
    [SerializeField] private Transform inspectionHatch;
    [Header("References")]
    [SerializeField] private BeatDefinition initialBeat;
    [SerializeField] private ResponseEvaluator responseEvaluator;
    [SerializeField] private ElevatorController elevatorController;
    [SerializeField] private FloorIndicator floorIndicator;
    [SerializeField] private Transform anomalyParent;
    [SerializeField] private CharacterController passenger;
    [SerializeField] private BoxCollider cabin;
    [SerializeField] private Transform lureSafetyBoundary;

    [Header("Startup")]
    [SerializeField] private bool beginInitialBeatOnStart;

    private Coroutine beatRoutine;
    private BeatDefinition currentBeat;
    private BeatState currentState;
    private GameObject currentAnomalyInstance;
    private AnomalyBehaviour currentAnomaly;
    private GameObject preparedPrefab, preparedInstance;
    private BeatDefinition preparedLureArrival;
    private SubmittedAction pendingAction;
    private bool hasPendingAction;
    private bool acceptsPlayerAction;
    private bool cueReady;
    private float daylightDeadline = float.PositiveInfinity;
    private CabinPowerPresentation panelFeedback;
    private HomecomingCampaign campaign;
    private NormalJourneyController encounterJourney;
    private WireCreakHatch wireCreakHatch;
    private ShaftWindowPresentation shaft;
    private PillarBlockade pillar;
    private bool warnedMissingDoorway;
    internal bool CrushDeath { get; private set; }
    internal DoorwayReturn ReturningThroughDoor { get; private set; }
    internal bool HomeDoorDeathActive { get; private set; }
    internal Color DeathFadeColor { get; private set; } = Color.black;

    public bool IsPassengerInsideCabin => CabinOccupancy.FullyContains(cabin, passenger);

    private struct SubmittedAction
    {
        public PlayerAction Action;
        public int FloorNumber;

        public SubmittedAction(PlayerAction action, int floorNumber)
        {
            Action = action;
            FloorNumber = floorNumber;
        }
    }

    private void Awake()
    {
        shaft = FindFirstObjectByType<ShaftWindowPresentation>();
        if (inspectionHatch != null) inspectionHatch.TryGetComponent(out wireCreakHatch);
        panelFeedback = GetComponent<CabinPowerPresentation>();
        if (responseEvaluator == null)
        {
            responseEvaluator = GetComponent<ResponseEvaluator>();
        }

        if (elevatorController == null)
        {
            elevatorController = FindFirstObjectByType<ElevatorController>();
        }

        if (floorIndicator == null)
        {
            floorIndicator = FindFirstObjectByType<FloorIndicator>();
        }
    }

    private void Start()
    {
        if (beginInitialBeatOnStart && initialBeat != null)
        {
            BeginBeat(initialBeat);
        }
    }

    public void BeginBeat(BeatDefinition def) => BeginBeat(def, false);

    internal void BeginBeat(BeatDefinition def, bool travelAlreadyCompleted, HomecomingCampaign story = null,
        NormalJourneyController movingJourney = null, bool recoveredLanding = false, bool arrivalAlreadyAnnounced = false)
    {
        if (def == null)
        {
            Debug.LogError($"{nameof(BeatStateMachine)} cannot begin a null beat definition.", this);
            return;
        }

        if (beatRoutine != null)
        {
            StopCoroutine(beatRoutine);
        }

        shaft?.FlushLandingCleanup();
        CleanupCurrentAnomaly();
        FinishHomeDoorDeath();
        ResetOverload();
        ResetEntrapment();
        campaign = story;
        encounterJourney = movingJourney;
        currentBeat = def;
        daylightDeadline = float.PositiveInfinity;
        ClearPendingAction();
        acceptsPlayerAction = false;
        cueReady = false;
        beatRoutine = StartCoroutine(def.Category switch
        {
            AnomalyCategory.Overload => RunDepartureOverload(def),
            AnomalyCategory.Entrapment => RunEntrapment(def),
            _ => RunBeat(def, travelAlreadyCompleted, recoveredLanding, arrivalAlreadyAnnounced)
        });
    }

    public void SubmitAction(PlayerAction action, int floorNumber = -1) => ApplyAction(action, floorNumber, null);

    internal void SubmitInteraction(Interactable target)
    {
        // A sprint and click can be processed before the presentation's Update.
        if (target.ActionType == PlayerAction.TouchHomeDoor) otherHome?.UpdateApproachWarning();
        ApplyAction(target.ActionType, target.FloorNumber, target);
    }

    private void ApplyAction(PlayerAction action, int floorNumber, Interactable button)
    {
        if (HomeDoorDeathActive) return;
        if (pillar != null && pillar.Running && action != PlayerAction.PressClose)
        {
            if (action == PlayerAction.TouchHomeDoor) otherHome?.PlayResidentLock(button);
            if (action is PlayerAction.PressOpen or PlayerAction.PressEmergencyStop or PlayerAction.PressFloor or PlayerAction.PressCall)
                button?.PlayAcceptedClick();
            if (action == PlayerAction.PressCall) panelFeedback?.PlayCall();
            return;
        }
        if (action == PlayerAction.TouchHomeDoor && beatRoutine != null && currentAnomaly is LureAnomaly &&
            lurePresentation != null && lurePresentation.HasFatalHomeDoor &&
            currentState is BeatState.Arrive or BeatState.Diagnosis or BeatState.Committed or BeatState.Reveal or BeatState.Grace)
        {
            StopCoroutine(beatRoutine);
            ResetOverload();
            acceptsPlayerAction = false;
            ClearPendingAction();
            HomeDoorDeathActive = true;
            DeathFadeColor = currentBeat.Showcase == ShowcaseWorld.Blackout ? Color.black : Color.white;
            beatRoutine = StartCoroutine(PlayFatalHomeDoor());
            return;
        }
        if (overloadActive)
        {
            SubmitOverloadAction(action, button);
            return;
        }

        if (!acceptsPlayerAction || hasPendingAction)
        {
            return;
        }

        if (action == PlayerAction.None || action == PlayerAction.PressFloor || (currentBeat.Category != AnomalyCategory.Normal &&
            ResponseEvaluator.DecideEncounter(currentBeat, action, cueReady) == ResponseEvaluator.Response.Ignore))
        {
            return;
        }

        button?.PlayAcceptedClick();
        pendingAction = new SubmittedAction(action, floorNumber);
        hasPendingAction = true;
        if (action == PlayerAction.PressClose) elevatorController?.LightCloseButton(button);
        if (action == PlayerAction.PressCall && currentBeat.Category != AnomalyCategory.Entrapment)
            panelFeedback?.PlayCall();
    }

    private IEnumerator PlayFatalHomeDoor()
    {
        SetState(BeatState.Committed);
        GameEvents.RaisePlayerCommitted(PlayerAction.TouchHomeDoor);
        yield return lurePresentation.OpenFatalHomeDoor(passenger != null ? passenger.GetComponent<PlayerLook>() : null);
        CleanupForDeathFade();
        beatRoutine = null;
        GameEvents.RaiseBeatResolved(BeatOutcome.Death);
    }

    internal void FinishHomeDoorDeath()
    {
        HomeDoorDeathActive = false;
        CrushDeath = false;
        ReturningThroughDoor = null;
        DeathFadeColor = Color.black;
    }

    private IEnumerator RunBeat(BeatDefinition def, bool travelAlreadyCompleted, bool recoveredLanding, bool arrivalAlreadyAnnounced)
    {
        if (!travelAlreadyCompleted)
        {
            SetState(BeatState.Travel);
            elevatorController?.CloseDoors();
            while (elevatorController != null && elevatorController.IsDoorMoving) yield return null;
            elevatorController?.SetTravelling(true);
            // The comparison sequence has no route between landings. Its lead-in
            // belongs to the encounter definition, as do same-floor campaign beats.
            yield return WaitForSecondsFromDefinition(def.TravelSeconds);
        }

        bool reArrive = true;
        while (true)
        {
            if (reArrive) yield return ArriveForDiagnosis(def, recoveredLanding, arrivalAlreadyAnnounced);
            recoveredLanding = false;
            arrivalAlreadyAnnounced = false;
            SetState(BeatState.Diagnosis);
            if (reArrive)
            {
                if (currentAnomaly is HijackAnomaly { SpatialPresentation: { } ceiling })
                    ceiling.Begin(def.HijackDeadlineSeconds);
                else currentAnomaly?.OnDiagnosisStart();
            }
            if (reArrive && def.IsOtherHome) otherHome.StartInvitation(passenger != null ? passenger.transform : null);
            reArrive = true;
            bool completedPassively = false;
            yield return WaitForDiagnosisCommit(def, value => completedPassively = value);

            if (Time.time >= daylightDeadline)
            {
                CleanupForDeathFade();
                beatRoutine = null;
                GameEvents.RaiseBeatResolved(BeatOutcome.Death);
                yield break;
            }
            if (completedPassively)
            {
                yield return ResolveAndDepart(def, doorsAlreadyClosed: currentAnomaly is WireCreakAnomaly);
                GameEvents.RaiseBeatResolved(BeatOutcome.Correct);
                yield break;
            }

            SetState(BeatState.Committed);
            GameEvents.RaisePlayerCommitted(pendingAction.Action);

            if (def.IsFatalOtherHome && pendingAction.Action == PlayerAction.TouchHomeDoor)
            {
                yield return PresentOtherHomeDeath();
                CleanupForDeathFade();
                beatRoutine = null;
                GameEvents.RaiseBeatResolved(BeatOutcome.Death);
                yield break;
            }

            BeatOutcome diagnosisOutcome = Evaluate(pendingAction);
            if (diagnosisOutcome == BeatOutcome.Correct)
            {
                bool lureDoorsClosed = false;
                if (def.Category == AnomalyCategory.Lure)
                {
                    var followUp = campaign?.GetLureFollowUp(def);
                    yield return TryCloseLureDoors(closed => lureDoorsClosed = closed, daylightDeadline, forOverload: followUp != null);
                    if (!lureDoorsClosed)
                    {
                        reArrive = false;
                        continue;
                    }
                    daylightDeadline = float.PositiveInfinity;
                    if (followUp != null)
                    {
                        if (def.Showcase == ShowcaseWorld.Daylight) lurePresentation?.StopDaylightClock();
                        campaign.UseLureFollowUp();
                        OverloadResult result = OverloadResult.Death;
                        yield return RunOverload(followUp, false, true, value => result = value);
                        if (result != OverloadResult.ReturnToLure)
                        {
                            FinishOverload(result);
                            yield break;
                        }
                        cueReady = true;
                        diagnosisOutcome = BeatOutcome.WrongRevealed;
                    }
                }

                if (diagnosisOutcome == BeatOutcome.Correct)
                {
                    yield return ResolveAndDepart(def, lureDoorsClosed);
                    GameEvents.RaiseBeatResolved(BeatOutcome.Correct);
                    yield break;
                }
            }

            if (diagnosisOutcome == BeatOutcome.Represented)
            {
                yield return RepresentSameBeat();
                continue;
            }

            GameEvents.RaiseBeatResolved(BeatOutcome.WrongRevealed);

            SetState(BeatState.Reveal);
            pillar?.StartClosing(passenger);
            if (def.IsOtherHome)
            {
                if (def.IsLockedOtherHome && pendingAction.Action == PlayerAction.TouchHomeDoor)
                    otherHome.PlayLockedClank();
                otherHome.Reveal();
            }
            var spatial = (currentAnomaly as HijackAnomaly)?.SpatialPresentation;
            if (spatial != null) spatial.Reveal(def.RevealSeconds);
            else currentAnomaly?.OnReveal();
            if (pillar == null || !pillar.Running)
                yield return WaitForSecondsFromDefinition(Mathf.Min(def.RevealSeconds, daylightDeadline - Time.time));

            if (spatial != null)
            {
                spatial.SetBrakeBlackout(true);
                panelFeedback?.SetBrakeBlackout(true);
            }
            SetState(BeatState.Grace);
            currentAnomaly?.OnGraceStart();
            bool recovered = false;
            bool recoveryClosedLureDoors = false;
            yield return WaitForGraceRecovery(def, (value, doorsClosed) =>
            {
                recovered = value;
                recoveryClosedLureDoors = doorsClosed;
            });

            if (recovered)
            {
                pillar?.StopClock();
                currentAnomaly?.OnGraceEnd(true);
                yield return ResolveAndDepart(def, recoveryClosedLureDoors || currentAnomaly is WireCreakAnomaly);
                GameEvents.RaiseBeatResolved(BeatOutcome.GraceRecovered);
                yield break;
            }

            if (pillar != null && pillar.Running && Time.time >= pillar.Deadline)
            {
                CrushDeath = true;
                pillar.PlayCrush();
            }
            if (currentAnomaly is not HijackAnomaly) currentAnomaly?.OnGraceEnd(false);
            CleanupForDeathFade();
            GameEvents.RaiseBeatResolved(BeatOutcome.Death);
            beatRoutine = null;
            yield break;
        }
    }

    private IEnumerator ArriveForDiagnosis(BeatDefinition def, bool recoveredLanding, bool arrivalAlreadyAnnounced)
    {
        cueReady = false;
        SetState(BeatState.Arrive);
        SpawnAnomaly(def);
        if (currentAnomaly is WireCreakAnomaly) yield break;
        if (def.IsOtherHome) otherHome.Prepare(def);
        if (currentAnomaly is LureAnomaly arrivingLure) arrivingLure.PrepareArrival();
        floorIndicator?.SetFloor(def.DisplayFloor);

        if (def.DoorsStayClosed)
        {
            if (currentAnomaly is HijackAnomaly { SpatialPresentation: not null })
            {
                elevatorController?.SetTravelling(false);
                elevatorController?.PlayArrival();
            }
            else if (!def.IsOtherHome && currentAnomaly is not HijackAnomaly) floorIndicator?.Flicker();
            yield break;
        }

        if (!recoveredLanding && !def.IsOtherHome) floorIndicator?.Flicker();
        elevatorController?.SetTravelling(false);
        if (elevatorController != null && !arrivalAlreadyAnnounced)
        {
            elevatorController.PlayArrival();
            yield return WaitForSecondsFromDefinition(elevatorController.ArrivalDoorDelay);
        }
        if (def.Showcase != ShowcaseWorld.None) lurePresentation?.BeginDoorOpening();
        elevatorController?.OpenDoors();
        // Main's standalone prototype has a one-second minimum even without a door rig.
        if (elevatorController?.Tuning == null) yield return WaitForSecondsFromDefinition(1f);
        while (elevatorController != null && elevatorController.IsDoorMoving) yield return null;
    }

    private IEnumerator RepresentSameBeat()
    {
        acceptsPlayerAction = false;
        ClearPendingAction();
        CleanupCurrentAnomaly();

        SetState(BeatState.Depart);
        elevatorController?.CloseDoors();
        if (elevatorController?.Tuning == null) yield return WaitForSecondsFromDefinition(1f);
        while (elevatorController != null && elevatorController.IsDoorMoving) yield return null;

        SetState(BeatState.Travel);
        elevatorController?.SetTravelling(true);
        yield return WaitForSecondsFromDefinition(elevatorController?.Tuning?.RepresentedTravelSeconds ?? 3f);
    }

    private IEnumerator ResolveAndDepart(BeatDefinition def, bool doorsAlreadyClosed = false)
    {
        if (doorsAlreadyClosed && def.Showcase == ShowcaseWorld.Daylight)
            lurePresentation?.ReleaseDaylightOnDeparture();
        SetState(BeatState.Resolve);
        if (currentAnomaly is HijackAnomaly hijack)
        {
            yield return PresentHijackStop(def, hijack);
            CleanupCurrentAnomaly();
            SetState(BeatState.Depart);
            beatRoutine = null;
            yield break;
        }
        if (def.Category != AnomalyCategory.Provocation)
        {
            elevatorController?.SetTravelling(false);
        }
        yield return WaitForSecondsFromDefinition(elevatorController?.Tuning?.DoorHoldSeconds ?? .5f);
        while (encounterJourney != null && !encounterJourney.EncounterMotionComplete) yield return null;

        SetState(BeatState.Depart);
        if (!doorsAlreadyClosed)
        {
            elevatorController?.CloseDoors();
            if (elevatorController?.Tuning == null) yield return WaitForSecondsFromDefinition(1f);
            while (elevatorController != null && elevatorController.IsDoorMoving) yield return null;
        }

        if (def.Category != AnomalyCategory.Normal)
        {
            elevatorController?.SetTravelling(true);
        }

        CleanupCurrentAnomaly(afterLandingDeparture: true);
        beatRoutine = null;
    }

    private IEnumerator PresentHijackStop(BeatDefinition def, HijackAnomaly hijack)
    {
        var spatial = hijack.SpatialPresentation;
        hijack.Brake();
        panelFeedback?.StopCall();
        elevatorController?.StopDriveImmediately();
        elevatorController?.PlayHijackBrake(spatial != null);
        if (spatial != null)
        {
            const float descentSeconds = .5f;
            spatial.BeginBrakeDescent();
            for (float elapsed = 0; elapsed < descentSeconds; elapsed += Time.deltaTime)
            {
                spatial.ApplyBrakeDescent(elapsed / descentSeconds);
                yield return null;
            }
            spatial.ApplyBrakeDescent(1f);
            spatial.SetBrakeBlackout(false);
            panelFeedback?.SetBrakeBlackout(false);
            elevatorController?.PlayCeilingImpact();
            encounterJourney?.PrepareRecoveryLanding();
            encounterJourney?.HideEighthLanding(false);
            yield break;
        }

        const float blackoutSeconds = 2f;
        encounterJourney?.HideRecoveryLandings(true);
        encounterJourney?.SetHijackBlackout(true);
        panelFeedback?.SetBrakeBlackout(true);
        encounterJourney?.PrepareRecoveryLanding();
        yield return WaitForSecondsFromDefinition(blackoutSeconds);
        panelFeedback?.SetBrakeBlackout(false);
        encounterJourney?.SetHijackBlackout(false);

        const float approachFloors = .55f;
        int arrivalFloor = def.DisplayFloor;
        float startPosition = arrivalFloor - approachFloors;
        var profile = elevatorController?.Tuning?.Travel(approachFloors) ?? new ElevatorTuning.TravelProfile(
            approachFloors, ElevatorTuning.DefaultSpeedMetresPerMinute, ElevatorTuning.DefaultRampSeconds);
        float stableDisplayBeforeArrival = Mathf.Min(.18f, profile.Seconds * .25f);
        elevatorController?.BeginTravel();
        floorIndicator?.StartRecoveryGlitch();
        bool stable = false;
        for (float elapsed = 0; elapsed < profile.Seconds; elapsed += Time.deltaTime)
        {
            if (!stable && profile.Seconds - elapsed <= stableDisplayBeforeArrival)
            {
                stable = true;
                floorIndicator?.RestoreFloor(arrivalFloor);
            }
            elevatorController?.SampleRide(profile, elapsed, arrivalFloor - 1, arrivalFloor, null, startPosition);
            yield return null;
        }
        floorIndicator?.RestoreFloor(arrivalFloor);
        elevatorController?.SetTravelling(false);
        encounterJourney?.HideRecoveryLandings(false);
        encounterJourney?.HideEighthLanding(false);
    }

    private IEnumerator WaitForDiagnosisCommit(BeatDefinition def, System.Action<bool> onPassiveCompletion)
    {
        ClearPendingAction();
        acceptsPlayerAction = true;

        float diagnosisStarted = Time.time;
        float hijackDeadline = float.PositiveInfinity;
        float passiveSeconds = def.Category == AnomalyCategory.Provocation ? def.PassiveSuccessSeconds : 0f;
        while (!hasPendingAction)
        {
            if (!cueReady && HasDecisiveCue(def))
            {
                cueReady = true;
                if (def.HasHijackDeadline) hijackDeadline = Time.time + def.HijackDeadlineSeconds;
            }
            if (def.Showcase == ShowcaseWorld.Daylight && float.IsPositiveInfinity(daylightDeadline) &&
                passenger != null && lurePresentation != null && lurePresentation.IsPastFirstDoor(passenger.bounds.center, lureSafetyBoundary))
            {
                daylightDeadline = Time.time + lurePresentation.DaylightDarkSeconds;
                lurePresentation.StartDaylightClock(Time.time);
            }
            if (Time.time >= daylightDeadline) break;
            if (def.Category == AnomalyCategory.Lure && cueReady && TriggerLureBoundary())
            {
                pendingAction = new SubmittedAction(PlayerAction.ExitCab, -1);
                hasPendingAction = true;
                break;
            }

            if (Time.time >= hijackDeadline)
            {
                pendingAction = new SubmittedAction(PlayerAction.None, -1);
                hasPendingAction = true;
                break;
            }

            if (cueReady && passiveSeconds > 0f && Time.time - diagnosisStarted >= passiveSeconds)
            {
                acceptsPlayerAction = false;
                onPassiveCompletion?.Invoke(true);
                yield break;
            }

            yield return null;
        }

        acceptsPlayerAction = false;
        onPassiveCompletion?.Invoke(false);
    }

    private bool HasDecisiveCue(BeatDefinition def)
    {
        if (currentAnomaly is HijackAnomaly hijack)
            return hijack.SpatialPresentation is { } ceiling ? ceiling.CurrentRise > 0f :
                floorIndicator != null && floorIndicator.IsShowingFloor && floorIndicator.CurrentDisplayedFloor > def.DisplayFloor;
        if (def.Category == AnomalyCategory.Lure && floorIndicator != null)
            return floorIndicator.IsShowingFloor && floorIndicator.CurrentDisplayedFloor == def.DisplayFloor;
        if (currentAnomaly is ProvocationAnomaly announcement) return announcement.IsAnnouncementCueReady;
        if (currentAnomaly is VoiceProvocationAnomaly voice) return voice.HasStartedPlea;
        if (currentAnomaly is WireCreakAnomaly wire) return wire.HasStartedStrongCreak;
        return true;
    }

    private bool IsPastLureBoundary()
    {
        if (currentBeat.IsOtherHome || passenger == null || cabin == null || lureSafetyBoundary == null) return false;
        if (pillar != null) return pillar.Past(passenger.bounds.center);
        return Vector3.Dot(passenger.bounds.center - lureSafetyBoundary.position, lureSafetyBoundary.forward) > 0f;
    }

    private bool TriggerLureBoundary()
    {
        if (!IsPastLureBoundary()) return false;
        pillar?.StartClosing(passenger);
        if (currentAnomaly is LureAnomaly lure) lure.PlayWetBoundarySplash(passenger.transform);
        return true;
    }

    private IEnumerator WaitForGraceRecovery(BeatDefinition def, System.Action<bool, bool> onComplete)
    {
        ClearPendingAction();
        acceptsPlayerAction = true;

        float deadline = def.FatalGraceTimeout ? Mathf.Min(daylightDeadline, Time.time + def.GraceSeconds) : float.PositiveInfinity;
        if (pillar != null && pillar.Running) deadline = pillar.Deadline;
        bool wasPastBoundary = def.Category == AnomalyCategory.Lure && IsPastLureBoundary();
        while (Time.time < deadline)
        {
            if (def.Category == AnomalyCategory.Lure && pillar == null)
            {
                bool pastBoundary = IsPastLureBoundary();
                if (def.FatalGraceTimeout && pastBoundary && !wasPastBoundary && !hasPendingAction)
                {
                    pendingAction = new SubmittedAction(PlayerAction.ExitCab, -1);
                    hasPendingAction = true;
                }
                wasPastBoundary = pastBoundary;
            }
            if (hasPendingAction)
            {
                GameEvents.RaisePlayerCommitted(pendingAction.Action);

                if (def.Category == AnomalyCategory.Lure && pendingAction.Action == PlayerAction.PressClose)
                {
                    acceptsPlayerAction = false;
                    bool doorsClosed = false;
                    yield return TryCloseLureDoors(closed => doorsClosed = closed, deadline);
                    if (doorsClosed)
                    {
                        onComplete?.Invoke(true, true);
                        yield break;
                    }

                    ClearPendingAction();
                    acceptsPlayerAction = true;
                    continue;
                }

                if (Evaluate(pendingAction) == BeatOutcome.Correct)
                {
                    acceptsPlayerAction = false;
                    onComplete?.Invoke(true, false);
                    yield break;
                }

                acceptsPlayerAction = false;
                if (otherHome != null && (def.IsOtherHome || currentAnomaly is LureAnomaly { IsWet: true }) &&
                    pendingAction.Action == PlayerAction.TouchHomeDoor)
                    yield return PresentOtherHomeDeath();
                onComplete?.Invoke(false, false);
                yield break;
            }

            yield return null;
        }

        acceptsPlayerAction = false;
        onComplete?.Invoke(def.HasPassiveSuccess, false);
    }

    private IEnumerator PresentOtherHomeDeath()
    {
        HomeDoorDeathActive = true;
        bool wet = currentAnomaly is LureAnomaly { IsWet: true };
        DoorwayReturn route = null;
        if (wet)
        {
            route = otherHome.GetComponent<DoorwayReturn>();
            if (!CanReturnThroughDoor(route)) yield break;
            yield return route.GiveDoorClearance();
            otherHome.PrepareWetDoor(campaign != null ? campaign.CurrentNight : 0);
        }
        yield return otherHome.OpenFatalDoor(passenger != null ? passenger.GetComponent<PlayerLook>() : null);
        if (wet && CanReturnThroughDoor(route)) ReturningThroughDoor = route;
    }

    private bool CanReturnThroughDoor(DoorwayReturn route)
    {
        if (route != null && route.CanWalk) return true;
        if (!warnedMissingDoorway)
        {
            warnedMissingDoorway = true;
            Debug.LogWarning("[DoorwayReturn] 805の自動歩行の参照が不足しています。通常の暗転で夜を再開します。", this);
        }
        return false;
    }

    private IEnumerator TryCloseLureDoors(System.Action<bool> onComplete, float deadline = float.PositiveInfinity, bool forOverload = false)
    {
        if (elevatorController == null)
        {
            onComplete?.Invoke(false);
            yield break;
        }

        bool startedInside = IsPassengerInsideCabin;
        if (forOverload) elevatorController.CloseDoorsToOverloadCue(() => IsPassengerInsideCabin);
        else elevatorController.CloseDoorsForDeparture(() => IsPassengerInsideCabin);
        // A valid departure may finish closing after the deadline. If the sensor
        // reopens the doors, the original deadline still applies.
        while (elevatorController.IsDoorMoving)
        {
            if (Time.time >= deadline && (pillar != null && pillar.Running || !startedInside || elevatorController.LastCloseObstructed))
                break;
            yield return null;
        }
        onComplete?.Invoke(startedInside && !elevatorController.IsDoorMoving &&
            !elevatorController.IsDoorOpen && !elevatorController.LastCloseObstructed);
    }

    private BeatOutcome Evaluate(SubmittedAction submittedAction)
    {
        if (responseEvaluator == null)
        {
            Debug.LogWarning($"{nameof(BeatStateMachine)} has no {nameof(ResponseEvaluator)}. Falling back to wrong.", this);
            return BeatOutcome.WrongRevealed;
        }

        return responseEvaluator.Evaluate(currentBeat, submittedAction.Action, submittedAction.FloorNumber);
    }

    internal void PrepareAnomaly(BeatDefinition definition)
    {
        DiscardPreparedAnomaly();
        if (definition == null || definition.AnomalyPrefab == null ||
            definition.Category is not (AnomalyCategory.Lure or AnomalyCategory.Hijack)) return;
        preparedPrefab = definition.AnomalyPrefab;
        preparedInstance = Instantiate(preparedPrefab, anomalyParent);
        preparedInstance.SetActive(false);
        if (definition.Showcase != ShowcaseWorld.None) lurePresentation?.PrepareWorld(definition.Showcase);
    }

    internal void DiscardPreparedAnomaly()
    {
        if (preparedLureArrival != null && preparedLureArrival.IsOtherHome) otherHome.Restore();
        preparedLureArrival = null;
        if (preparedInstance != null)
        {
            if (preparedInstance.GetComponentInChildren<LureAnomaly>(true) is { } lure) lurePresentation?.Restore(lure);
            Destroy(preparedInstance);
        }
        preparedInstance = null;
        preparedPrefab = null;
    }

    internal void PrepareLureArrival(BeatDefinition definition)
    {
        if (definition.IsOtherHome)
        {
            otherHome.Prepare(definition);
            preparedLureArrival = definition;
            return;
        }
        if (preparedInstance == null || preparedPrefab != definition.AnomalyPrefab ||
            preparedInstance.GetComponentInChildren<LureAnomaly>(true) is not { } lure) return;
        ConfigureAnomalyTransform(preparedInstance, definition);
        preparedInstance.SetActive(true);
        lure.BindPresentation(lurePresentation, definition);
        lure.PrepareArrival();
        preparedLureArrival = definition;
    }

    private void SpawnAnomaly(BeatDefinition def)
    {
        shaft?.FlushLandingCleanup();
        CleanupCurrentAnomaly();

        if (def.AnomalyPrefab == null)
        {
            if (def.IsOtherHome && preparedLureArrival != null && preparedLureArrival.DisplayFloor == def.DisplayFloor)
                preparedLureArrival = null;
            DiscardPreparedAnomaly();
            return;
        }

        if (preparedInstance != null && preparedPrefab == def.AnomalyPrefab)
        {
            currentAnomalyInstance = preparedInstance;
            preparedInstance = null;
            preparedPrefab = null;
            preparedLureArrival = null;
        }
        else
        {
            DiscardPreparedAnomaly();
            currentAnomalyInstance = Instantiate(def.AnomalyPrefab, anomalyParent);
        }
        ConfigureAnomalyTransform(currentAnomalyInstance, def);
        currentAnomalyInstance.SetActive(true);
        currentAnomaly = currentAnomalyInstance.GetComponentInChildren<AnomalyBehaviour>();
        if (currentAnomaly is WireCreakAnomaly wire) wire.BindHatch(wireCreakHatch);
        if (currentAnomaly is ProvocationAnomaly provocation) provocation.BindSubtitle(announcementSubtitle, announcementOrigin);
        if (currentAnomaly is LureAnomaly lure)
        {
            lure.BindPresentation(lurePresentation, def);
            if (lurePresentation != null && def.Showcase == ShowcaseWorld.None)
                pillar = lure.GetComponent<PillarBlockade>();
        }
        if (currentAnomaly is HijackAnomaly hijack) hijack.BindCabinPower(GetComponent<CabinPowerPresentation>());

        if (currentAnomaly == null)
        {
            Debug.LogWarning($"{nameof(BeatDefinition)} '{def.DebugLabel}' anomaly prefab has no {nameof(AnomalyBehaviour)}.", this);
        }
    }

    private static void ConfigureAnomalyTransform(GameObject instance, BeatDefinition def)
    {
        instance.transform.SetLocalPositionAndRotation(def.PresentationLocalPosition, Quaternion.identity);
        instance.transform.localScale = def.PresentationLocalScale;
    }

    private void CleanupCurrentAnomaly(bool afterLandingDeparture = false)
    {
        panelFeedback?.SetBrakeBlackout(false);
        encounterJourney?.SetHijackBlackout(false);
        bool restoreOtherHome = otherHome != null && otherHome.Showing &&
            (preparedLureArrival == null || !preparedLureArrival.IsOtherHome);
        var anomaly = currentAnomaly;
        var instance = currentAnomalyInstance;
        var landingPillar = pillar;
        pillar = null;
        currentAnomaly = null;
        currentAnomalyInstance = null;

        void RestorePresentation()
        {
            if (landingPillar != null) landingPillar.Clear();
            if (restoreOtherHome && otherHome != null) otherHome.Restore();
            if (anomaly != null) anomaly.OnCleanup();
            if (instance != null) Destroy(instance);
        }

        if (afterLandingDeparture && shaft != null && shaft.isActiveAndEnabled && campaign != null && campaign.FullStory &&
            (anomaly is LureAnomaly || restoreOtherHome))
        {
            if (anomaly is LureAnomaly lure) lure.StopLandingAudio();
            if (restoreOtherHome) otherHome.StopLandingAudio();
            shaft.DeferLandingCleanup(RestorePresentation);
        }
        else RestorePresentation();
    }

    private void CleanupForDeathFade()
    {
        if (currentBeat.Showcase == ShowcaseWorld.Snow) DeathFadeColor = Color.white;
        if (currentBeat.IsOtherHome) otherHome.HoldForDeathFade();
        else if (currentAnomaly is LureAnomaly && lurePresentation != null) lurePresentation.HoldForDeathFade();
        else if (currentAnomaly is HijackAnomaly hijack) hijack.HoldForDeathFade();
        else CleanupCurrentAnomaly();
    }

    internal void ResetHijack()
    {
        if (currentAnomaly is HijackAnomaly) CleanupCurrentAnomaly();
    }

    internal void ResetOtherHome() => otherHome?.Restore();

    internal void ResetLure()
    {
        if (currentAnomaly is LureAnomaly) CleanupCurrentAnomaly();
    }

    private void SetState(BeatState newState)
    {
        currentState = newState;
        GameEvents.RaiseBeatStateChanged(newState);
    }

    private void ClearPendingAction()
    {
        pendingAction = new SubmittedAction(PlayerAction.None, -1);
        hasPendingAction = false;
    }

    private IEnumerator WaitForSecondsFromDefinition(float seconds)
    {
        if (seconds <= 0f)
        {
            yield break;
        }

        yield return new WaitForSeconds(seconds);
    }
}
