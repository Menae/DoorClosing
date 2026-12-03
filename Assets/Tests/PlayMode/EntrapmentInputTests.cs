#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace GraduationProject.Tests
{
    public partial class PlayableDemoTests
    {
        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_EntrapmentAbruptStopIntercomAndRestart()
        {
            yield return LoadSavedNight(4);
            // This test follows the intercom stop specifically to floor eight.
            using (var setup = new SerializedObject(Find("HomecomingCampaign")))
            {
                var night = setup.FindProperty("nights").GetArrayElementAtIndex(4);
                night.FindPropertyRelative("otherHomeChance").floatValue = 0;
                night.FindPropertyRelative("confusablePairs").GetArrayElementAtIndex(1)
                    .FindPropertyRelative("weight").floatValue = 0;
                setup.ApplyModifiedPropertiesWithoutUndo();
            }
            yield return BoardFromHall();
            yield return CaptureEntrapmentNotice("EntrapmentNotice", "05-night4-notice.png");
            var motor = CampaignSaveTests.Field<AudioSource>(Find("ElevatorController"), "travelLoopAudioSource");
            if (CaptureEntrapmentGameView) yield return WalkTo(new Vector3(0, .95f, 3.36f));
            yield return Aim(new Vector3(.3f, 1.94f, 2f));
            yield return Until(EntrapmentCue, "the first ride stops between floors");
            Assert.That(StoryInt(Find("HomecomingCampaign"), "CurrentRide"), Is.EqualTo(1));
            AssertEntrapmentStopped();
            Assert.That(motor.isPlaying, Is.False);
            Assert.That(CampaignSaveTests.Field<bool>(Find("ApartmentRoomTone"), "powerCut"), Is.True);
            yield return CaptureEntrapment("01-emergency-and-display.png");
            if (CaptureEntrapmentGameView)
            {
                yield return WalkTo(new Vector3(.1f, .95f, 2.47f));
                yield return Aim(new Vector3(.185f, 1.46f, 1.96f));
                yield return CaptureEntrapment("02-window-concrete.png");
                yield return WalkTo(CabinStandingPoint);
            }
            yield return ClickAt(Control("SideRightClose"));
            yield return ClickAt(Control("Floor8"));
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"), "Close and floor selection are ignored");
            var visitedFloors = new List<int> { DisplayedFloor() };
            yield return ResolveEntrapmentByIntercom(verifyLockedInputs: true);
            yield return Until(() =>
            {
                int floor = DisplayedFloor();
                if (floor != visitedFloors.Last()) visitedFloors.Add(floor);
                return State != "Travelling";
            }, "the resumed elevator reaches the next arrival", 30f);
            Assert.That(visitedFloors, Is.EqualTo(new[] { 4, 5, 6, 7, 8 }), "The first stop continues to floor 8 one floor at a time");
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_EntrapmentGraceExpiryKeepsCabinDarkUnderDeathFade()
        {
            yield return StartFourthNightEntrapment();
            yield return ClickAt(Control("SideRightEmergency"));
            yield return Until(() => EncounterState() == "Grace", "a physical emergency press starts the grace timer");
            var run = Find("RunManager");
            var fade = CampaignSaveTests.Field<Image>(run, "blackFadeImage");
            bool Restarting() => CampaignSaveTests.Field<bool>(run, "deathRestartInProgress");
            yield return Until(Restarting, "grace expires with no input", 16f);
            yield return Until(() =>
            {
                AssertEntrapmentStopped();
                Assert.That(CampaignSaveTests.Field<bool>(Find("ApartmentRoomTone"), "powerCut"), Is.True);
                return fade.color.a >= .999f;
            }, "the elevator stays unlit and silent until the fade is opaque", 4f);
            yield return Until(() => State == "WaitingForCall" && !Restarting(), "death restarts the night");
            Assert.That(CampaignSaveTests.Field<int>(Progress, "deaths"), Is.EqualTo(1));
            Assert.That(DisplayVisible(), Is.True);
            Assert.That(DisplayedFloor(), Is.EqualTo(1));
            Assert.That(CampaignSaveTests.Field<bool>(Find("ApartmentRoomTone"), "powerCut"), Is.False);
            Assert.That(CampaignSaveTests.Field<Light>(Find("EntrapmentPresentation"), "cabinLight").intensity, Is.Positive);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_EntrapmentTimeoutDimmingAndGraceIntercom()
        {
            yield return StartFourthNightEntrapment();
            var lamp = CampaignSaveTests.Field<Light>(Find("EntrapmentPresentation"), "emergencyLight");
            float initial = lamp.intensity;
            yield return Until(() => lamp.intensity < initial, "emergency light dims before the deadline", 12f);
            float dimmed = lamp.intensity;
            yield return Until(() => EncounterState() == "Grace", "no call leads to grace", 22f);
            Assert.That(lamp.intensity, Is.LessThan(dimmed));
            yield return new WaitForSeconds(8.1f);
            yield return ResolveEntrapmentByIntercom(recovering: true);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_EntrapmentWrongOpenShowsWallAndGraceIntercom()
        {
            yield return StartFourthNightEntrapment();
            yield return ClickAt(Control("SideRightOpen"));
            yield return Until(() => EncounterState() == "Grace", "Open starts grace");
            yield return VerifyAndCaptureEntrapmentGap("04-wrong-open-wall.png");
            yield return ResolveEntrapmentByIntercom(recovering: true);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_EntrapmentSecondWrongInputDiesAndRetryHasShorterIntroduction()
        {
            yield return StartFourthNightEntrapment();
            yield return ClickAt(Control("SideRightEmergency"));
            yield return Until(() => EncounterState() == "Grace", "the first stop starts grace");
            yield return ClickAt(Control("SideRightOpen"));
            yield return Until(() => State == "WaitingForCall" &&
                !CampaignSaveTests.Field<bool>(Find("RunManager"), "deathRestartInProgress"), "second wrong press restarts night");
            Assert.That(CampaignSaveTests.Field<int>(Progress, "deaths"), Is.EqualTo(1));
            Assert.That(StoryInt(Find("HomecomingCampaign"), "CurrentNight"), Is.EqualTo(4));
            Assert.That((bool)CampaignSaveTests.Get(Find("FloorIndicator"), "IsShowingFloor"), Is.True);
            yield return BoardFromHall();
            yield return Until(EntrapmentCue, "the next attempt begins with the abrupt stop again");
            float stopped = Time.time;
            yield return Until(() => EncounterState() == "Grace", "retry uses the normal timeout", 16f);
            Assert.That(Time.time - stopped, Is.InRange(12.5f, 14.5f));
            yield return ResolveEntrapmentByIntercom(recovering: true);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_EntrapmentSlowStopIgnoresEarlyPressesAndShowsWallDuringRingback()
        {
            // Reproduce a runaway, its immediate false landing, then the slow stop.
            yield return StartFourthNightEntrapment(seed: 9);
            yield return ResolveEntrapmentByIntercom();
            var story = Find("HomecomingCampaign");
            int planned = StoryInt(story, "HomeRide");
            bool reachedSlow = false;
            for (int ride = 2; ride < planned; ride++)
            {
                // A recovery can start the next false arrival immediately, consuming its queue entry.
                if (State == "Travelling" && (bool)CampaignSaveTests.Get(story, "NextEncounterStopsDuringTravel"))
                {
                    yield return Aim(Control("SideRightEmergency"));
                    yield return Until(() => EncounterState() == "Travel" && State == "Closing", "slow stop begins braking");
                    Press(mouse.leftButton, queueEventOnly: true);
                    Release(mouse.leftButton, queueEventOnly: true);
                    yield return null;
                    Assert.That(EncounterState(), Is.EqualTo("Travel"), "Emergency stop is ignored while braking");
                    yield return ClickAt(Control("SideRightOpen"));
                    Assert.That(EncounterState(), Is.EqualTo("Travel"), "Open is ignored while braking");
                    if (CaptureEntrapmentGameView) yield return Aim(new Vector3(.6f, 2.13f, 2.15f));
                    var elevator = Find("ElevatorController");
                    bool seenLit = false, seenDark = false;
                    while (EncounterState() == "Travel")
                    {
                        if ((float)CampaignSaveTests.Get(elevator, "EntrapmentBrakeScale") < .48f)
                        {
                            bool lit = DisplayVisible();
                            if (lit && !seenLit)
                            {
                                seenLit = true;
                                yield return CaptureEntrapment("07-late-flicker-lit.png");
                            }
                            if (!lit && !seenDark)
                            {
                                seenDark = true;
                                yield return CaptureEntrapment("08-late-flicker-dark.png");
                            }
                        }
                        yield return null;
                    }
                    Assert.That(seenLit && seenDark, Is.True, "The display still flickers in the second half of braking");
                    yield return Until(EntrapmentCue, "flicker ends and the display stays off");
                    AssertEntrapmentStopped();
                    Assert.That(CampaignSaveTests.Field<int>(story, "intercomAnswers"), Is.EqualTo(1));
                    yield return ClickAt(Control("Intercom"));
                    yield return Until(() => EncounterState() == "Resolve", "intercom accepts the second click");
                    yield return VerifyAndCaptureEntrapmentGap("03-intercom-door-gap.png");
                    yield return Until(() => State == "Travelling", "the later call restores travel", 16f);
                    Assert.That(CampaignSaveTests.Field<int>(story, "intercomAnswers"), Is.EqualTo(2));
                    reachedSlow = true;
                    break;
                }
                yield return FinishEncounter();
                yield return Until(() => StoryInt(story, "CurrentRide") > ride, "the next ride begins");
            }
            Assert.That(reachedSlow, Is.True, "the later closure must be drawn");
        }

        private bool DisplayVisible() => (bool)CampaignSaveTests.Get(Find("FloorIndicator"), "IsShowingFloor");
        private int DisplayedFloor() => StoryInt(Find("FloorIndicator"), "CurrentDisplayedFloor");

        private IEnumerator StartFourthNightEntrapment(int? seed = null)
        {
            yield return LoadSavedNight(4);
            if (seed.HasValue) CampaignSaveTests.Set(Find("HomecomingCampaign"), "random", new System.Random(seed.Value));
            yield return BoardFromHall();
            yield return Until(EntrapmentCue, "fourth night's first decisive cue");
        }

        private bool EntrapmentCue()
        {
            var presentation = Find("EntrapmentPresentation");
            return presentation != null && (bool)CampaignSaveTests.Get(presentation, "Active") && EncounterState() == "Diagnosis";
        }

        private void AssertEntrapmentStopped()
        {
            var presentation = Find("EntrapmentPresentation");
            Assert.That((bool)CampaignSaveTests.Get(Find("FloorIndicator"), "IsShowingFloor"), Is.False);
            Assert.That((bool)CampaignSaveTests.Get(Find("ElevatorController"), "IsTravelling"), Is.False);
            Assert.That(CampaignSaveTests.Field<bool>(Find("ShaftWindowPresentation"), "held"), Is.True);
            Assert.That(CampaignSaveTests.Field<Light>(presentation, "cabinLight").intensity, Is.Zero);
            Assert.That(CampaignSaveTests.Field<Light>(presentation, "emergencyLight").intensity, Is.Positive);
            Assert.That(DoorOpen(), Is.False);
        }

        private IEnumerator ResolveEntrapmentByIntercom(bool recovering = false, bool verifyLockedInputs = false)
        {
            yield return ClickAt(Control("Intercom"));
            yield return Until(() => EncounterState() == "Resolve", "the physical intercom starts the call");
            float started = Time.time;
            float answerStarted = 0f, minimumAnswerLength = 0f;
            Assert.That((bool)CampaignSaveTests.Get(Find("FloorIndicator"), "IsShowingFloor"), Is.False);
            if (recovering)
            {
                var presentation = Find("EntrapmentPresentation");
                var speaker = CampaignSaveTests.Field<AudioSource>(presentation, "intercomAudio");
                yield return Until(() => speaker.isPlaying, "the management reply starts", 5f);
                answerStarted = Time.time;
                var clips = CampaignSaveTests.Field<AudioClip[]>(presentation, "answers");
                var story = Find("HomecomingCampaign");
                minimumAnswerLength = clips[CampaignSaveTests.Field<int>(story, "intercomAnswers") - 1].length;
            }
            if (verifyLockedInputs)
            {
                yield return ClickAt(Control("SideRightEmergency"));
                yield return ClickAt(Control("SideRightOpen"));
                Assert.That(EncounterState(), Is.EqualTo("Resolve"), "the running call ignores other inputs");
            }
            yield return Until(() => State == "Travelling", "the car resumes motion after the answer", 16f);
            Assert.That(Time.time - started, Is.InRange(recovering ? 6f : 10f, recovering ? 8.6f : 15f));
            if (recovering)
                Assert.That(Time.time - answerStarted, Is.GreaterThanOrEqualTo(minimumAnswerLength + .12f));
            Assert.That((bool)CampaignSaveTests.Get(Find("FloorIndicator"), "IsShowingFloor"), Is.True);
            Assert.That((bool)CampaignSaveTests.Get(Find("ElevatorController"), "IsTravelling"), Is.True);
            Assert.That(CampaignSaveTests.Field<bool>(Find("ShaftWindowPresentation"), "held"), Is.False);
        }

        private IEnumerator VerifyAndCaptureEntrapmentGap(string file)
        {
            var wall = CampaignSaveTests.Field<GameObject>(Find("EntrapmentPresentation"), "gapWall");
            var lift = Find("ElevatorController");
            if (CaptureEntrapmentGameView) yield return Aim(new Vector3(0, 1.46f, 1.91f));
            float Gap() => (float)CampaignSaveTests.Get(lift, "EntrapmentDoorGap");
            yield return Until(() => Gap() >= .1f && !DoorMoving(), "the door gap reveals concrete", 3f);
            Assert.That(wall.activeInHierarchy, Is.True);
            Assert.That((float)CampaignSaveTests.Get(lift, "EntrapmentDoorGap"), Is.InRange(.1f, .15f));
            Assert.That(DoorOpen(), Is.False, "The slit is never a fully open door");
            yield return CaptureEntrapment(file);
            yield return Until(() => Gap() <= .001f && !DoorMoving(), "the gap closes again", 3f);
        }

        private static bool CaptureEntrapmentGameView => SessionState.GetBool("SYS-003.CaptureGameView", false);

        private IEnumerator CaptureEntrapmentNotice(string notice, string file)
        {
            if (!CaptureEntrapmentGameView) yield break;
            var board = GameObject.Find(notice);
            Assert.That(board, Is.Not.Null);
            yield return WalkTo(new Vector3(0, .95f, board.transform.position.z));
            yield return Aim(board.transform.position);
            yield return CaptureEntrapment(file);
        }

        // Same backend as manage_camera(capture_source=game_view), without focusing a window.
        private static IEnumerator CaptureEntrapment(string file)
        {
            if (!CaptureEntrapmentGameView) yield break;
            const string utility = "MCPForUnity.Runtime.Helpers.ScreenshotUtility";
            var capture = System.AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(utility))
                .First(type => type != null).GetMethod("CaptureToProjectFolder");
            var result = capture.Invoke(null, new object[] { file, 1, true, TestShots.Folder });
            Assert.That(result, Is.Not.Null);
            yield return null;
        }
    }
}
#endif
