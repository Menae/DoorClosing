using System.Collections;
using UnityEngine;

public partial class BeatStateMachine
{
    private const float IntercomAnswerTail = .25f;
    [SerializeField] private EntrapmentPresentation entrapmentPresentation;
    private bool entrapmentActive;

    private IEnumerator RunEntrapment(BeatDefinition definition)
    {
        var settings = definition.Entrapment;
        bool abrupt = settings.stopStyle == BeatDefinition.EntrapmentStopStyle.Abrupt;
        bool introduction = campaign?.IntroducesEntrapment == true;
        float introductionScale = introduction ? settings.introductionMultiplier : 1f;
        entrapmentActive = true;
        SetState(BeatState.Travel);
        if (!abrupt)
        {
            float started = Time.time;
            floorIndicator?.StartEntrapmentFlicker();
            while (Time.time - started < settings.brakingSeconds)
            {
                float progress = (Time.time - started) / settings.brakingSeconds;
                elevatorController?.SetEntrapmentBrake(1f - progress);
                yield return null;
            }
        }

        panelFeedback?.ClearFeedback();
        elevatorController?.StopForEntrapment();
        floorIndicator?.SetEntrapmentDisplay(false);
        entrapmentPresentation?.Begin();
        SetEntrapmentLight(settings.emergencyLightLevels, 0f, introductionScale);
        if (abrupt) entrapmentPresentation?.PlayStop(introduction);

        ClearPendingAction();
        cueReady = acceptsPlayerAction = true;
        SetState(BeatState.Diagnosis);
        float timeout = settings.callDeadlineSeconds * introductionScale;
        float deadline = Time.time + timeout;
        while (!hasPendingAction && Time.time < deadline)
        {
            SetEntrapmentLight(settings.emergencyLightLevels, 1f - (deadline - Time.time) / timeout, introductionScale);
            yield return null;
        }

        acceptsPlayerAction = false;
        PlayerAction action = hasPendingAction ? pendingAction.Action : PlayerAction.None;
        SetState(BeatState.Committed);
        if (action != PlayerAction.None) GameEvents.RaisePlayerCommitted(action);
        bool recovering = ResponseEvaluator.DecideEncounter(definition.Category, action, true) != ResponseEvaluator.Response.Correct;
        if (recovering)
        {
            GameEvents.RaiseBeatResolved(BeatOutcome.WrongRevealed);
            SetState(BeatState.Reveal);
            entrapmentPresentation?.SetEmergencyLevel(settings.graceLightLevel);
            if (action == PlayerAction.PressOpen) entrapmentPresentation?.PulseDoorGap();
            ClearPendingAction();
            deadline = Time.time + definition.GraceSeconds * introductionScale;
            acceptsPlayerAction = true;
            SetState(BeatState.Grace);
            while (!hasPendingAction && Time.time < deadline)
            {
                entrapmentPresentation?.Approach(1f - (deadline - Time.time) / (definition.GraceSeconds * introductionScale));
                yield return null;
            }
            acceptsPlayerAction = false;
            if (!hasPendingAction || pendingAction.Action != PlayerAction.PressCall)
            {
                if (hasPendingAction) GameEvents.RaisePlayerCommitted(pendingAction.Action);
                // RunManager restores the cabin under the opaque death fade.
                beatRoutine = null;
                GameEvents.RaiseBeatResolved(BeatOutcome.Death);
                yield break;
            }
            GameEvents.RaisePlayerCommitted(pendingAction.Action);
        }

        SetState(BeatState.Resolve);
        yield return WaitForIntercom(settings, recovering);
        ResetEntrapment();
        elevatorController?.SetTravelling(true);
        SetState(BeatState.Depart);
        beatRoutine = null;
        GameEvents.RaiseBeatResolved(recovering ? BeatOutcome.GraceRecovered : BeatOutcome.Correct);
    }

    private IEnumerator WaitForIntercom(BeatDefinition.EntrapmentSettings settings, bool recovering)
    {
        float scale = recovering ? settings.graceCallScale : 1f;
        float ringSeconds = settings.ringSeconds * scale;
        entrapmentPresentation?.StopApproach();
        panelFeedback?.PlayCall(ringSeconds);
        float cueDelay = ringSeconds * .28f;
        yield return WaitForSecondsFromDefinition(cueDelay);
        if (settings.ringbackEvent == BeatDefinition.EntrapmentRingbackEvent.DoorGap) entrapmentPresentation?.PulseDoorGap();
        else entrapmentPresentation?.PlayHatchKnocks();
        yield return WaitForSecondsFromDefinition(Mathf.Max(0, ringSeconds - cueDelay));
        panelFeedback?.StopCall();
        yield return WaitForSecondsFromDefinition(settings.answerDelaySeconds * scale);
        int answer = campaign?.RegisterIntercomAnswer() ?? 0;
        float clipLength = entrapmentPresentation?.PlayAnswer(answer) ?? 0f;
        float minimum = clipLength > 0f ? clipLength + IntercomAnswerTail : 0f;
        yield return WaitForSecondsFromDefinition(Mathf.Max(settings.restartAfterAnswerSeconds * scale, minimum));
    }

    private void SetEntrapmentLight(float[] levels, float progress, float introductionScale)
    {
        if (levels == null || levels.Length == 0) return;
        int stage = Mathf.Clamp(Mathf.FloorToInt(progress * levels.Length), 0, levels.Length - 1);
        entrapmentPresentation?.SetEmergencyLevel(Mathf.Clamp01(levels[stage] * introductionScale));
    }

    internal void ResetEntrapment()
    {
        if (!entrapmentActive) return;
        entrapmentActive = false;
        acceptsPlayerAction = cueReady = false;
        floorIndicator?.SetEntrapmentDisplay(true);
        elevatorController?.SetEntrapmentBrake(1f);
        panelFeedback?.StopCall();
        entrapmentPresentation?.Restore();
    }

}
