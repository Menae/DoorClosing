#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace GraduationProject.Tests
{
    public partial class PlayableDemoTests
    {
        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_WireCreak_NoInputKeepsNormalTravelAndReachesHome()
        {
            yield return StartWireCreak(captureHall: SessionState.GetBool("SYS-005.Capture", false));
            yield return VerifyWireCreakTravel();
            var story = Find("HomecomingCampaign");
            int homeRide = StoryInt(story, "HomeRide");
            yield return Until(() => Find("WireCreakAnomaly") == null, "the wire fades and the ride completes");
            Assert.That(StoryInt(story, "CurrentRide"), Is.EqualTo(3));
            Assert.That(EncounterState(), Is.EqualTo("Depart"));
            for (int ride = 3; ride < homeRide; ride++) yield return FinishEncounter();
            yield return WaitState("Arrived");
            Assert.That(StoryInt(story, "CurrentRide"), Is.EqualTo(homeRide));
            Assert.That(DisplayedFloor(), Is.EqualTo(8));
            Assert.That(DoorOpen(), Is.True);
            if (SessionState.GetBool("SYS-005.Capture", false))
            {
                yield return Aim(GameObject.Find("FloorPlate").transform.position);
                yield return CaptureGameViewEvidence("08-eighth-floor-baked.png", "artifacts/captures/SYS-005");
            }
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_WireCreak_EmergencyRevealsHatchAndWaitingRecovers()
        {
            yield return StartWireCreak();
            var wire = Find("WireCreakAnomaly");
            var story = Find("HomecomingCampaign");
            int homeRide = StoryInt(story, "HomeRide");
            Assert.That(CampaignSaveTests.Get(wire, "HasStartedStrongCreak"), Is.False);
            var button = (Component)CampaignSaveTests.Get(Find("InteractionRaycaster"), "CurrentTarget");
            Assert.That(button.name, Is.EqualTo("SideRightEmergency"));
            var skin = CampaignSaveTests.Field<Renderer[]>(button, "targetRenderers")[0].material;
            Color beforePress = skin.GetColor("_EmissionColor");
            Assert.That(CampaignSaveTests.Field<Coroutine>(button, "pressFlash"), Is.Null);
            yield return PressAimedButton();
            Assert.That(skin.GetColor("_EmissionColor").r, Is.GreaterThan(beforePress.r + .5f));
            Assert.That(CampaignSaveTests.Get(wire, "HasStartedStrongCreak"), Is.False);
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"));
            Assert.That(StoryInt(story, "HomeRide"), Is.EqualTo(homeRide), "Pre-cue clicks carry no travel penalty");

            yield return Until(() => CampaignSaveTests.Field<bool>(Find("BeatStateMachine"), "cueReady"), "the first strong snap is decisive");
            Assert.That(CampaignSaveTests.Get(wire, "HasStartedStrongCreak"), Is.True);
            Assert.That(skin.GetColor("_EmissionColor"), Is.EqualTo(beforePress));
            var hatch = Find("WireCreakHatch");
            var hinge = CampaignSaveTests.Field<Transform>(hatch, "cover");
            var dust = CampaignSaveTests.Field<ParticleSystem>(hatch, "dust");
            Quaternion closed = hinge.localRotation;
            if (SessionState.GetBool("SYS-005.fix1.Capture", false))
            {
                yield return Aim(hatch.transform.position);
                yield return CaptureGameViewEvidence("01-closed.png", "artifacts/captures/SYS-005-fix1");
            }
            yield return ClickAt(Control("SideRightEmergency"));
            yield return Until(() => EncounterState() == "Reveal", "the physical stop command reveals the anomaly");
            var speaker = VerifyWireReveal(wire);
            yield return Until(() => Mathf.Abs(Quaternion.Angle(closed, hinge.localRotation) - 13f) < .1f,
                "the inspection hatch opens");
            Assert.That(dust.particleCount, Is.Positive);
            if (SessionState.GetBool("SYS-005.fix1.Capture", false))
            {
                yield return Aim(hatch.transform.position);
                yield return CaptureGameViewEvidence("02-reveal.png", "artifacts/captures/SYS-005-fix1");
            }
            yield return Until(() => EncounterState() == "Grace", "the physical stop command was a mistake");
            Assert.That(StoryInt(story, "HomeRide"), Is.EqualTo(homeRide));
            Assert.That(speaker.isPlaying && speaker.loop, Is.True);
            Assert.That(Quaternion.Angle(closed, hinge.localRotation), Is.EqualTo(13f).Within(.1f));
            yield return Until(() => EncounterState() == "Resolve", "doing nothing in grace recovers");
            Assert.That(speaker.isPlaying, Is.False);
            Assert.That(hinge.localRotation, Is.EqualTo(closed));
            Assert.That(dust.particleCount, Is.Zero);
            yield return Until(() => Find("WireCreakAnomaly") == null, "the same provocation grace rule recovers on no input");
            Assert.That(StoryInt(story, "CurrentRide"), Is.EqualTo(3));
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_WireCreak_IgnoresDoorAndFloorButtons_CallThenStopKills()
        {
            yield return StartWireCreak();
            yield return Until(() => CampaignSaveTests.Field<bool>(Find("BeatStateMachine"), "cueReady"), "the first strong snap is decisive");
            var story = Find("HomecomingCampaign");
            int homeRide = StoryInt(story, "HomeRide");
            foreach (string button in new[] { "SideRightOpen", "SideRightClose", "Floor8" })
            {
                yield return Aim(Control(button));
                Assert.That(((Component)CampaignSaveTests.Get(Find("InteractionRaycaster"), "CurrentTarget")).name, Is.EqualTo(button));
                yield return PressAimedButton();
                Assert.That(EncounterState(), Is.EqualTo("Diagnosis"), button);
                Assert.That(DoorOpen() || DoorMoving(), Is.False, button);
                Assert.That(StoryInt(story, "HomeRide"), Is.EqualTo(homeRide), button);
            }
            var hatch = Find("WireCreakHatch");
            var hinge = CampaignSaveTests.Field<Transform>(hatch, "cover");
            var dust = CampaignSaveTests.Field<ParticleSystem>(hatch, "dust");
            Quaternion closed = hinge.localRotation;
            yield return ClickAt(Control("Intercom"));
            yield return Until(() => EncounterState() == "Grace", "intercom is wrong and starts grace");
            var speaker = VerifyWireReveal(Find("WireCreakAnomaly"));
            Assert.That(Quaternion.Angle(closed, hinge.localRotation), Is.EqualTo(13f).Within(.1f));
            yield return ClickAt(Control("SideRightEmergency"));
            yield return Until(() => CampaignSaveTests.Field<bool>(Find("RunManager"), "deathRestartInProgress"),
                "a second error is fatal");
            Assert.That(hinge.localRotation, Is.EqualTo(closed));
            Assert.That(dust.particleCount, Is.Zero);
            Assert.That(speaker == null || !speaker.isPlaying, Is.True);
            yield return Until(() => State == "WaitingForCall" && StoryInt(story, "HomeRide") == 0,
                "death resets the ride");
            Assert.That(StoryInt(story, "CurrentNight"), Is.EqualTo(4));
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_ClosedDoorProvocationResetsDriveOnFollowingRide()
            => VerifyDriveAfterProvocation(otherHome: false);

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_ClosedDoorProvocationAcceleratesOnTheWayToAnotherFloor()
            => VerifyDriveAfterProvocation(otherHome: true);

        private IEnumerator VerifyDriveAfterProvocation(bool otherHome)
        {
            yield return LoadSavedNight(2);
            using (var settings = new SerializedObject(Find("HomecomingCampaign")))
            {
                // The long route has a replaceable Lure immediately after the provocation.
                var night = settings.FindProperty("nights").GetArrayElementAtIndex(2);
                night.FindPropertyRelative("homeRideRange").vector2IntValue = new Vector2Int(5, 5);
                night.FindPropertyRelative("otherHomeChance").floatValue = otherHome ? 1f : 0f;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            yield return BoardFromHall();
            yield return Until(() => EncounterState() == "Diagnosis", "night two enters the first closed-door provocation", 45f);
            var elevator = Find("ElevatorController");
            var motor = CampaignSaveTests.Field<AudioSource>(elevator, "travelLoopAudioSource");
            Assert.That(CampaignSaveTests.Field<float>(elevator, "driveTarget"), Is.EqualTo(.15f).Within(.001f));
            Assert.That(DoorOpen() || DoorMoving(), Is.False);
            yield return FinishEncounter();
            Assert.That(State, Is.EqualTo("Travelling"));
            float target = CampaignSaveTests.Field<float>(elevator, "driveTarget");
            if (otherHome)
            {
                int destination = (int)CampaignSaveTests.Get(elevator, "TravelDestination");
                Assert.That(destination, Is.EqualTo(3).Or.EqualTo(5));
                var tuning = Find("ElevatorTuning");
                float seconds = (float)GameAccess.Call(tuning, "TravelSeconds", (float)(8 - destination));
                float elapsed = (float)CampaignSaveTests.Get(elevator, "TravelSample") * seconds;
                float ramp = CampaignSaveTests.Field<float>(tuning, "rampSeconds");
                Assert.That(elapsed, Is.LessThan(ramp));
                Assert.That(target, Is.EqualTo(Mathf.Lerp(.15f, 1f, elapsed / ramp)).Within(.001f));
            }
            else Assert.That(target, Is.EqualTo(1f));
            yield return Until(() => motor.pitch >= .99f, "the normal motor rises to cruising pitch");
        }

        private IEnumerator PressAimedButton()
        {
            Press(mouse.leftButton, queueEventOnly: true);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
            yield return null;
        }

        private static AudioSource VerifyWireReveal(Component wire)
        {
            var speaker = CampaignSaveTests.Field<AudioSource>(wire, "speaker");
            Assert.That(speaker.clip.name, Is.EqualTo("WireCreakRoofDrag"));
            Assert.That(speaker.isPlaying, Is.True);
            Assert.That(CampaignSaveTests.Field<AudioSource>(wire, "transientSpeaker").isPlaying, Is.False);
            return speaker;
        }

        private IEnumerator StartWireCreak(bool captureHall = false)
        {
            yield return LoadSavedNight(4);
            if (captureHall)
            {
                yield return Aim(new Vector3(0, 1.7f, 1.85f));
                yield return CaptureGameViewEvidence("01-first-floor-baked.png", "artifacts/captures/SYS-005");
            }
            var story = Find("HomecomingCampaign");
            SelectWireCreakPair(story, allowOtherHome: false);
            yield return BoardFromHall();
            yield return Until(EntrapmentCue, "the first stop is still entrapment");
            yield return ResolveEntrapmentByIntercom();
            yield return Aim(Control("SideRightEmergency"));
            var floors = new List<int> { DisplayedFloor() };
            yield return Until(() =>
            {
                if (DisplayedFloor() != floors[floors.Count - 1]) floors.Add(DisplayedFloor());
                return Find("WireCreakAnomaly") != null && EncounterState() == "Diagnosis";
            }, "the wire creaks while the car is moving");
            Assert.That(floors, Does.Contain(5), "The resumed ride progresses to 5 before the weak sound");
            Assert.That(StoryInt(story, "CurrentRide"), Is.EqualTo(2));
        }

        private static void SelectWireCreakPair(Component story, bool allowOtherHome)
        {
            using (var setup = new SerializedObject(story))
            {
                var night = setup.FindProperty("nights").GetArrayElementAtIndex(4);
                if (!allowOtherHome) night.FindPropertyRelative("otherHomeChance").floatValue = 0;
                var pairs = night.FindPropertyRelative("confusablePairs");
                Assert.That(pairs.arraySize, Is.EqualTo(2));
                pairs.GetArrayElementAtIndex(0).FindPropertyRelative("weight").floatValue = 0;
                pairs.GetArrayElementAtIndex(1).FindPropertyRelative("weight").floatValue = 1;
                setup.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private IEnumerator VerifyWireCreakTravel()
        {
            var wire = Find("WireCreakAnomaly");
            var meter = Find("FloorIndicator");
            var elevator = Find("ElevatorController");
            var shaft = Find("ShaftWindowPresentation");
            var motor = CampaignSaveTests.Field<AudioSource>(elevator, "travelLoopAudioSource");
            var clip = motor.clip;
            var speaker = CampaignSaveTests.Field<AudioSource>(wire, "speaker");
            var transient = CampaignSaveTests.Field<AudioSource>(wire, "transientSpeaker");
            var tuning = Find("ElevatorTuning");
            float cruisingVolume = CampaignSaveTests.Field<float>(tuning, "走行音");
            float ramp = CampaignSaveTests.Field<float>(tuning, "rampSeconds");
            float rideSeconds = CampaignSaveTests.Field<float>(journey, "activeTravelSeconds");
            double firstShaftPosition = CampaignSaveTests.Field<double>(shaft, "carFloor");
            var floors = new List<int> { DisplayedFloor() };
            bool heardCue = false;
            bool sawEscalation = false;
            bool sawFade = false;
            yield return Until(() =>
            {
                int floor = DisplayedFloor();
                Assert.That(floor, Is.InRange(1, 8));
                if (floor != floors[floors.Count - 1]) floors.Add(floor);
                if (EncounterState() != "Diagnosis") return true;
                Assert.That(CampaignSaveTests.Get(elevator, "IsTravelling"), Is.True);
                Assert.That(CampaignSaveTests.Get(meter, "IsShowingFloor"), Is.True);
                Assert.That(motor.clip, Is.EqualTo(clip));
                // The normal motor still follows its standard arrival braking envelope.
                float progress = (float)CampaignSaveTests.Get(elevator, "TravelSample");
                float drive = CampaignSaveTests.Field<float>(elevator, "driveEnvelope");
                float remaining = (1f - progress) * rideSeconds;
                float target = Mathf.Lerp(.15f, 1f, Mathf.Clamp01(Mathf.Min(progress * rideSeconds, remaining) / ramp));
                Assert.That(CampaignSaveTests.Field<float>(elevator, "driveTarget"), Is.EqualTo(target).Within(.001f));
                Assert.That(motor.volume, Is.EqualTo(cruisingVolume * drive).Within(.001f));
                Assert.That(motor.pitch, Is.EqualTo(Mathf.Lerp(.65f, 1f, drive)).Within(.001f));
                Assert.That(motor.isPlaying, Is.True);
                Assert.That(DoorOpen() || DoorMoving(), Is.False);
                Assert.That(speaker.spatialBlend, Is.EqualTo(1));
                Assert.That(speaker.transform.position.y, Is.GreaterThan(2.4f));
                heardCue |= transient.isPlaying && (bool)CampaignSaveTests.Get(wire, "HasStartedStrongCreak");
                sawEscalation |= speaker.volume > .45f;
                sawFade |= sawEscalation && speaker.volume < .1f;
                return false;
            }, "the strain builds, fades and resolves passively", 12f);
            Assert.That(floors, Is.EqualTo(new[] { 5, 6, 7, 8 }));
            Assert.That(CampaignSaveTests.Field<double>(shaft, "carFloor"), Is.GreaterThan(firstShaftPosition + 2));
            Assert.That(heardCue && sawEscalation && sawFade, Is.True);
            Assert.That(EncounterState(), Is.EqualTo("Resolve"));
        }
    }
}
#endif
