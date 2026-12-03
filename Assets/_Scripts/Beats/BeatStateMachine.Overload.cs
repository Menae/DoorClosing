using System;
using System.Collections;
using UnityEngine;

public partial class BeatStateMachine
{
    private enum OverloadResult { Correct, Recovered, Death, ReturnToLure }
    private enum OverloadDiagnosis { Correct, Wrong, PassengerLeft }

    [SerializeField] private OverloadPresentation overloadPresentation;
    private bool overloadActive;
    private bool acceptsOpenHold;
    private bool holdingOpen;
    private bool holdInterrupted;
    private PlayerAction overloadAction = PlayerAction.None;
    internal bool OpenHoldActive => holdingOpen;

    internal bool TryStartOpenHold()
    {
        if (!overloadActive || !acceptsOpenHold || !cueReady || !IsPassengerInsideCabin) return false;
        holdingOpen = true;
        return true;
    }

    internal void EndOpenHold()
    {
        if (holdingOpen) holdInterrupted = true;
        holdingOpen = false;
    }

    private void SubmitOverloadAction(PlayerAction action, Interactable button)
    {
        if (overloadAction != PlayerAction.None) return;
        if (ResponseEvaluator.Decide(ResponseEvaluator.Situation.Overload, action, cueReady) == ResponseEvaluator.Response.Wrong ||
            (action == PlayerAction.TouchHomeDoor && currentBeat.Category == AnomalyCategory.Lure && !IsPassengerInsideCabin))
        {
            button?.PlayAcceptedClick();
            overloadAction = action;
            if (action == PlayerAction.PressClose) elevatorController?.LightCloseButton(button);
            if (action == PlayerAction.PressCall) panelFeedback?.PlayCall();
        }
    }

    private IEnumerator RunDepartureOverload(BeatDefinition definition)
    {
        OverloadResult result = OverloadResult.Death;
        yield return RunOverload(definition, campaign?.Attempt == 1, false, value => result = value);
        FinishOverload(result);
    }

    private IEnumerator RunOverload(BeatDefinition definition, bool introduction, bool atLure, Action<OverloadResult> complete)
    {
        overloadActive = true;
        float footstepScale = introduction ? definition.OverloadIntroductionMultiplier : 1f;
        if (atLure) lurePresentation?.BeginOverloadEscalation();
        PlayerAction wrongAction = PlayerAction.None;
        while (true)
        {
            OverloadDiagnosis diagnosis = OverloadDiagnosis.PassengerLeft;
            yield return DiagnoseOverload(definition, footstepScale, value => diagnosis = value);
            ClearOverloadCue();
            if (diagnosis == OverloadDiagnosis.Correct)
            {
                complete(OverloadResult.Correct);
                yield break;
            }
            if (diagnosis == OverloadDiagnosis.Wrong)
            {
                wrongAction = overloadAction;
                overloadAction = PlayerAction.None;
                bool departed = false;
                yield return TryWrongOverloadDeparture(value => departed = value);
                if (departed) break;
            }

            bool lureError = false;
            yield return ReturnWithPassengerOutside(definition, atLure, () => lureError = true);
            if (lureError)
            {
                ResetOverload();
                complete(OverloadResult.ReturnToLure);
                yield break;
            }
        }

        SetState(BeatState.Committed);
        GameEvents.RaisePlayerCommitted(wrongAction);
        GameEvents.RaiseBeatResolved(BeatOutcome.WrongRevealed);
        float graceSeconds = definition.GraceSeconds * (introduction ? definition.OverloadIntroductionMultiplier : 1f);
        if (atLure && lurePresentation != null)
            lurePresentation.BeginOverloadDeathApproach(definition.RevealSeconds + graceSeconds);
        SetState(BeatState.Reveal);
        overloadPresentation?.RepeatCue(definition.OverloadUnattendedAttempts);
        elevatorController.SetTravelling(true);
        float sink = 0f;
        while (sink < definition.RevealSeconds)
        {
            sink += Time.deltaTime;
            elevatorController.SetOverloadDrop(-.075f * Mathf.SmoothStep(0f, 1f, sink / definition.RevealSeconds));
            yield return null;
        }
        elevatorController.SetTravelling(false);
        overloadPresentation?.HoldInShaft(true);
        cueReady = acceptsOpenHold = true;
        SetState(BeatState.Grace);
        overloadPresentation?.ResetSteps();
        float held = 0f;
        float deadline = Time.time + graceSeconds;
        while (Time.time < deadline)
        {
            if (DemoSession.BlocksGameplay) { yield return null; continue; }
            if (overloadAction != PlayerAction.None)
            {
                GameEvents.RaisePlayerCommitted(overloadAction);
                break;
            }
            if (holdInterrupted)
            {
                held = 0f;
                overloadPresentation?.ResetSteps();
                holdInterrupted = false;
            }
            held = holdingOpen ? held + Time.deltaTime : 0f;
            if (holdingOpen) overloadPresentation?.PlayDepartingSteps(held / definition.OverloadHoldSeconds, footstepScale);
            else overloadPresentation?.ResetSteps();
            if (held >= definition.OverloadHoldSeconds)
            {
                complete(OverloadResult.Recovered);
                yield break;
            }
            yield return null;
        }
        complete(OverloadResult.Death);
    }

    private IEnumerator DiagnoseOverload(BeatDefinition definition, float footstepScale, Action<OverloadDiagnosis> complete)
    {
        overloadPresentation?.Begin(definition.OverloadWetFootprints);
        ActivateOverloadCue();
        int unattended = 0;
        float idle = 0f;
        float held = 0f;
        bool attempted = false;
        bool unloaded = false;

        while (true)
        {
            if (DemoSession.BlocksGameplay) { yield return null; continue; }

            if (HasLeftCabin())
            {
                complete(OverloadDiagnosis.PassengerLeft);
                yield break;
            }

            if (unloaded)
            {
                if (!holdingOpen)
                {
                    if (IsPassengerInsideCabin && !elevatorController.IsDoorMoving)
                    {
                        ClearOverloadCue();
                        SetState(BeatState.Resolve);
                        yield return CloseOverloadDoors();
                        if (!elevatorController.LastCloseObstructed)
                        {
                            complete(OverloadDiagnosis.Correct);
                            yield break;
                        }
                    }
                }
                yield return null;
                continue;
            }

            if (overloadAction != PlayerAction.None) break;

            if (holdInterrupted && holdingOpen) held = 0f;
            holdInterrupted = false;
            if (holdingOpen)
            {
                attempted = true;
                held += Time.deltaTime;
                overloadPresentation?.PlayDepartingSteps(held / definition.OverloadHoldSeconds, footstepScale);
                if (held >= definition.OverloadHoldSeconds)
                {
                    unloaded = true;
                    acceptsOpenHold = false;
                    cueReady = false;
                    overloadPresentation?.SilenceCue();
                }
            }
            else
            {
                idle += Time.deltaTime;
                if (held > 0f || idle >= definition.OverloadRetrySeconds)
                {
                    if (!attempted && ++unattended >= definition.OverloadUnattendedAttempts) break;
                    idle = held = 0f;
                    attempted = false;
                    overloadPresentation?.ResetSteps();
                    elevatorController.CloseDoorsToOverloadCue(() => IsPassengerInsideCabin);
                    // A fresh hold during the close attempt can immediately reopen the doors.
                    while (elevatorController.IsDoorMoving && !holdingOpen && overloadAction == PlayerAction.None)
                        yield return null;
                    elevatorController.OpenDoors();
                    overloadPresentation?.RepeatCue(unattended);
                }
            }
            yield return null;
        }

        complete(OverloadDiagnosis.Wrong);
    }

    private IEnumerator TryWrongOverloadDeparture(Action<bool> complete)
    {
        // Crossing the threshold takes priority over the queued wrong departure.
        while (!HasLeftCabin())
        {
            if (!IsPassengerInsideCabin) { yield return null; continue; }
            elevatorController.CloseDoorsForDeparture(() => IsPassengerInsideCabin);
            while (!HasLeftCabin() && elevatorController.IsDoorMoving) yield return null;
            if (HasLeftCabin()) break;
            if (!elevatorController.LastCloseObstructed)
            {
                complete(true);
                yield break;
            }
        }
        complete(false);
    }

    private void ActivateOverloadCue()
    {
        elevatorController.OpenDoors();
        SetState(BeatState.Diagnosis);
        cueReady = acceptsOpenHold = true;
        overloadPresentation?.RepeatCue(0);
    }

    private void ClearOverloadCue()
    {
        cueReady = acceptsOpenHold = holdingOpen = holdInterrupted = false;
        lurePresentation?.PauseEscalation(false);
    }

    private bool HasLeftCabin() => passenger != null && cabin != null &&
        elevatorController.HasCrossedEntrance(passenger, cabin.bounds);

    private IEnumerator ReturnWithPassengerOutside(BeatDefinition definition, bool atLure, Action onLureError)
    {
        SetState(BeatState.Depart);
        elevatorController.CloseDoors();
        bool sailed = false;
        bool firstFloor = !atLure;
        int origin = firstFloor ? 1 : 8;
        const float departureRise = 1f;
        ElevatorTuning.TravelProfile? returnLeg = firstFloor
            ? elevatorController.Tuning?.Travel(departureRise) ?? new ElevatorTuning.TravelProfile(
                departureRise, ElevatorTuning.DefaultSpeedMetresPerMinute, ElevatorTuning.DefaultRampSeconds)
            : null;
        float returnSeconds = returnLeg.HasValue ? returnLeg.Value.Seconds * 2f : definition.OverloadReturnSeconds;
        float elapsed = 0f;
        while (true)
        {
            if (atLure && (overloadAction == PlayerAction.TouchHomeDoor || TriggerLureBoundary()))
            {
                elevatorController.SetTravelling(false);
                overloadPresentation?.EndReturnTravel();
                floorIndicator?.SetFloor(origin);
                elevatorController.OpenDoors();
                onLureError();
                yield break;
            }

            if (!sailed && !elevatorController.IsDoorMoving)
            {
                if (elevatorController.LastCloseObstructed)
                {
                    if (IsPassengerInsideCabin) break;
                    if (HasLeftCabin()) elevatorController.CloseDoors();
                }
                else
                {
                    sailed = true;
                    overloadPresentation?.SilenceCue();
                    SetState(BeatState.Travel);
                    elevatorController.SetTravelling(true);
                }
            }

            if (sailed && elapsed < returnSeconds)
            {
                elapsed += Time.deltaTime;
                float rise;
                if (returnLeg is { } leg)
                {
                    float legTime = Mathf.Clamp(Mathf.Min(elapsed, returnSeconds - elapsed), 0f, leg.Seconds);
                    rise = leg.Position(legTime);
                    elevatorController.SetEntrapmentBrake(leg.SpeedFraction(legTime));
                }
                else rise = Mathf.Sin(Mathf.Clamp01(elapsed / returnSeconds) * Mathf.PI);
                overloadPresentation?.SetReturnTravel(rise * (firstFloor ? departureRise : .8f));
                if (firstFloor) floorIndicator?.SetFloor(origin + Mathf.FloorToInt(rise + .25f));
                if (elapsed >= returnSeconds)
                {
                    elevatorController.SetTravelling(false);
                    overloadPresentation?.EndReturnTravel();
                    floorIndicator?.SetFloor(origin);
                    elevatorController.OpenDoors();
                    SetState(BeatState.Arrive);
                }
            }
            if (sailed && elapsed >= returnSeconds && IsPassengerInsideCabin) break;
            yield return null;
        }
        overloadAction = PlayerAction.None;
        elevatorController.CloseDoorsToOverloadCue(() => IsPassengerInsideCabin);
        while (elevatorController.IsDoorMoving)
        {
            if (atLure && (overloadAction == PlayerAction.TouchHomeDoor || TriggerLureBoundary()))
            {
                elevatorController.OpenDoors();
                onLureError();
                yield break;
            }
            yield return null;
        }
    }

    private IEnumerator CloseOverloadDoors()
    {
        elevatorController.CloseDoorsForDeparture(() => IsPassengerInsideCabin);
        while (elevatorController.IsDoorMoving) yield return null;
    }

    private void FinishOverload(OverloadResult result)
    {
        ResetOverload();
        beatRoutine = null;
        if (result == OverloadResult.Death)
        {
            CleanupForDeathFade();
            GameEvents.RaiseBeatResolved(BeatOutcome.Death);
            return;
        }
        CleanupCurrentAnomaly(afterLandingDeparture: true);
        SetState(BeatState.Depart);
        GameEvents.RaiseBeatResolved(result == OverloadResult.Recovered ? BeatOutcome.GraceRecovered : BeatOutcome.Correct);
    }

    private void ResetOverload()
    {
        if (!overloadActive) return;
        ClearOverloadCue();
        overloadActive = false;
        overloadAction = PlayerAction.None;
        if (overloadPresentation != null) overloadPresentation.End();
        if (elevatorController != null) elevatorController.SetOverloadDrop(0f);
    }

    private void LateUpdate()
    {
        bool chainedOverload = overloadActive && currentBeat.Category == AnomalyCategory.Lure;
        lurePresentation?.PauseEscalation(chainedOverload && (holdingOpen || !elevatorController.IsDoorOpen));
        if ((currentState == BeatState.Diagnosis || chainedOverload) &&
            currentBeat?.Showcase == ShowcaseWorld.Daylight && passenger != null)
            lurePresentation?.SampleDaylightApproach(passenger.bounds.center, lureSafetyBoundary);
    }

    private void OnDisable()
    {
        if (shaft != null) shaft.FlushLandingCleanup();
        ResetOverload();
        if (entrapmentActive && beatRoutine != null)
        {
            StopCoroutine(beatRoutine);
            beatRoutine = null;
        }
        ResetEntrapment();
    }
}
