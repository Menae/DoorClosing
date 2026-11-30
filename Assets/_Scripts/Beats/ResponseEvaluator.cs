using UnityEngine;

public class ResponseEvaluator : MonoBehaviour
{
    internal enum Situation { ZeroTravel, Travel, ZeroHome, Home, Lure, Provocation, Hijack, Overload, Entrapment }
    internal enum Response { Ignore, Continue, KeepOpen, RetryArrival, Depart, Stop, StopAndExtend, Ring, RingAndExtend, Extend, Correct, Wrong, Hold, RetryDeparture, LeaveUnresolved }

    internal static Response Decide(Situation situation, PlayerAction action, bool cueReady = true)
    {
        if (!cueReady) return Response.Ignore;
        switch (situation)
        {
            case Situation.ZeroTravel:
            case Situation.Travel:
                if (action == PlayerAction.None) return Response.Continue;
                if (action == PlayerAction.PressEmergencyStop) return situation == Situation.Travel ? Response.StopAndExtend : Response.Stop;
                if (action == PlayerAction.PressCall) return situation == Situation.Travel ? Response.RingAndExtend : Response.Ring;
                return Response.Ignore;
            case Situation.ZeroHome:
            case Situation.Home:
                if (action == PlayerAction.None || action == PlayerAction.PressOpen) return Response.KeepOpen;
                if (action == PlayerAction.PressClose) return situation == Situation.Home ? Response.Depart : Response.RetryArrival;
                if (action == PlayerAction.PressEmergencyStop) return situation == Situation.Home ? Response.Extend : Response.Ignore;
                if (action == PlayerAction.PressCall) return situation == Situation.Home ? Response.RingAndExtend : Response.Ring;
                return action == PlayerAction.TouchHomeDoor ? Response.Correct : Response.Ignore;
            case Situation.Lure:
                if (action == PlayerAction.PressClose) return Response.Correct;
                if (action == PlayerAction.PressEmergencyStop || action == PlayerAction.PressCall ||
                    action == PlayerAction.ExitCab || action == PlayerAction.TouchHomeDoor) return Response.Wrong;
                return Response.Ignore;
            case Situation.Provocation:
                if (action == PlayerAction.None) return Response.Correct;
                return action == PlayerAction.PressEmergencyStop || action == PlayerAction.PressCall ? Response.Wrong : Response.Ignore;
            case Situation.Hijack:
                if (action == PlayerAction.PressEmergencyStop) return Response.Correct;
                return action == PlayerAction.None || action == PlayerAction.PressCall ? Response.Wrong : Response.Ignore;
            case Situation.Entrapment:
                if (action == PlayerAction.PressCall) return Response.Correct;
                return action == PlayerAction.None || action == PlayerAction.PressOpen ||
                    action == PlayerAction.PressEmergencyStop ? Response.Wrong : Response.Ignore;
            case Situation.Overload:
                switch (action)
                {
                    case PlayerAction.PressOpen: return Response.Hold;
                    case PlayerAction.None: return Response.RetryDeparture;
                    case PlayerAction.ExitCab: return Response.LeaveUnresolved;
                    case PlayerAction.PressClose:
                    case PlayerAction.PressEmergencyStop:
                    case PlayerAction.PressCall: return Response.Wrong;
                    default: return Response.Ignore;
                }
            default:
                return Response.Ignore;
        }
    }

    internal static Response DecideEncounter(BeatDefinition definition, PlayerAction action, bool cueReady)
    {
        if (definition.IsOtherHome && action == PlayerAction.ExitCab) return Response.Ignore;
        var category = definition.Category;
        var situation = category == AnomalyCategory.Lure ? Situation.Lure :
            category == AnomalyCategory.Provocation ? Situation.Provocation :
            category == AnomalyCategory.Overload ? Situation.Overload :
            category == AnomalyCategory.Entrapment ? Situation.Entrapment : Situation.Hijack;
        return Decide(situation, action, cueReady);
    }

    public BeatOutcome Evaluate(BeatDefinition beatDefinition, PlayerAction action, int floorNumber)
    {
        if (beatDefinition == null)
        {
            return BeatOutcome.WrongRevealed;
        }

        if (beatDefinition.Category == AnomalyCategory.Normal && action == PlayerAction.PressClose)
        {
            return BeatOutcome.Represented;
        }

        if (beatDefinition.Category != AnomalyCategory.Normal)
            return DecideEncounter(beatDefinition, action, true) == Response.Correct
                ? BeatOutcome.Correct : BeatOutcome.WrongRevealed;

        if (action == PlayerAction.None)
        {
            return BeatOutcome.WrongRevealed;
        }

        if (action != beatDefinition.CorrectAction)
        {
            return BeatOutcome.WrongRevealed;
        }

        if (beatDefinition.CorrectFloorNumber >= 0 && floorNumber != beatDefinition.CorrectFloorNumber)
        {
            return BeatOutcome.WrongRevealed;
        }

        return BeatOutcome.Correct;
    }
}
