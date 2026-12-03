#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GraduationProject.Tests
{
    public partial class PlayableDemoTests
    {
        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_OverloadFirstDepartureAndRelease_UseInputSystem()
        {
            yield return StartThirdNightOverload(captureCue: true);
            var display = Find("FloorIndicator");
            Assert.That(StoryInt(display, "CurrentDisplayedFloor"), Is.EqualTo(1));
            Assert.That(GameObject.Find("OverloadNotice"), Is.Not.Null);
            if (CaptureOverloadGameView)
            {
                yield return Aim(GameObject.Find("OverloadNotice").transform.position);
                yield return CaptureOverload("05-notice.png");
            }
            yield return CaptureEntrapmentNotice("OverloadNotice", "06-night3-notice.png");
            yield return CompleteOverloadHold("Open", captureHolding: true);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_OverloadEarlyReleaseAndLookAway_RestartHold()
        {
            yield return StartThirdNightOverload();
            yield return Aim(Control("SideRightOpen"));
            Press(mouse.leftButton, queueEventOnly: true);
            yield return new WaitForSeconds(1.35f);
            Assert.That(OpenHeld(), Is.True);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => !OpenHeld() && DoorMoving(), "another closing attempt after early release");
            yield return Until(() => !DoorMoving() && DoorOpen(), "doors reopen after early release");
            AssertOverloadCue(true);
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"));

            yield return Aim(Control("SideRightOpen"));
            Press(mouse.leftButton, queueEventOnly: true);
            yield return new WaitForSeconds(.8f);
            Assert.That(OpenHeld(), Is.True);
            yield return Aim(new Vector3(0, 1.5f, 2.03f));
            yield return Until(() => !OpenHeld(), "look away ends the hold");
            yield return Aim(Control("SideRightOpen"));
            Assert.That(OpenHeld(), Is.False, "A held click cannot be picked up again by aiming");
            Release(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => !DoorMoving() && DoorOpen(), "doors reopen after losing aim");
            yield return CompleteOverloadHold("SideRightOpen");
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_OverloadUnattendedThirdAttempt_GraceRecovery()
        {
            yield return StartThirdNightOverload();
            for (int retry = 0; retry < 2; retry++)
            {
                yield return Until(DoorMoving, "automatic closing attempt");
                yield return Until(() => !DoorMoving() && DoorOpen(), "unattended doors reopen");
                AssertOverloadCue(true);
                Assert.That(EncounterState(), Is.EqualTo("Diagnosis"));
            }
            yield return VerifyOverloadGrace();
            yield return CompleteOverloadHold("SideRightOpen", inGrace: true);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_OverloadCloseForcesDepartureAndGrace()
        {
            yield return StartThirdNightOverload();
            yield return ClickAt(Control("Floor7"));
            AssertOverloadCue(true);
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"));
            yield return ClickAt(Control("SideRightClose"));
            yield return VerifyOverloadGrace();
            if (CaptureOverloadGameView)
            {
                yield return Aim(new Vector3(.07f, 1.48f, 2f));
                yield return CaptureOverload("04-stopped-in-shaft.png");
            }
            yield return null;
            var shaft = Find("ShaftWindowPresentation");
            double heldAt = CampaignSaveTests.Field<double>(shaft, "carFloor");
            Assert.That(heldAt, Is.GreaterThan(1.2));
            yield return CompleteOverloadHold("Open", inGrace: true);
            Assert.That(CampaignSaveTests.Field<double>(shaft, "carFloor"), Is.EqualTo(heldAt).Within(.04),
                "The first resumed frame keeps the window at the stopped physical position");
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_OverloadHoldStartsAtGraceWithoutRepressing()
        {
            yield return StartThirdNightOverload();
            yield return ClickAt(Control("SideRightClose"));
            yield return Aim(Control("SideRightOpen"));
            Press(mouse.leftButton, queueEventOnly: true);
            yield return null;
            Assert.That(DoorMoving(), Is.True, "Press while the incorrect departure is closing the doors");
            Assert.That(OpenHeld(), Is.False);
            Assert.That(OpenButtonLit("SideRightOpen"), Is.True, "The rim lights as soon as the aimed button is pressed");
            yield return VerifyOverloadGrace();
            float graceObserved = Time.time;
            yield return Until(OpenHeld, "the continuous press is accepted in grace");
            yield return Until(() => !OverloadCue(), "hold recovers without a second press", 6f);
            Assert.That(Time.time - graceObserved, Is.InRange(3.8f, 4.2f), "Only time in Grace counts");
            Assert.That(OpenButtonLit("SideRightOpen"), Is.True, "The rim stays lit while the button is held and aimed");
            Assert.That(mouse.leftButton.isPressed, Is.True);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
            Assert.That(OpenButtonLit("SideRightOpen"), Is.False, "Release extinguishes the rim");
            yield return WaitState("Travelling");
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_OverloadHoldStartsAtDecisiveCueWithoutRepressing()
        {
            yield return LoadSavedNight(3);
            yield return BoardFromHall(waitForTravel: false);
            yield return Aim(Control("Open"));
            Press(mouse.leftButton, queueEventOnly: true);
            yield return null;
            Assert.That(DoorMoving(), Is.True);
            Assert.That(OverloadCue(), Is.False);
            Assert.That(OpenHeld(), Is.False);
            yield return Until(OverloadCue, "the decisive cue starts");
            float cueObserved = Time.time;
            yield return Until(OpenHeld, "continuous press starts counting when the cue starts");
            yield return Until(() => !OverloadCue(), "full hold after the cue", 6f);
            Assert.That(Time.time - cueObserved, Is.InRange(3.8f, 4.2f));
            Release(mouse.leftButton, queueEventOnly: true);
            yield return WaitState("Travelling");
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_OverloadClosedDoorShowsCueBeforeOpening()
        {
            yield return LoadSavedNight(3);
            yield return BoardCabin();
            yield return ClickAt(Control("SideRightClose"));
            yield return Until(() => !DoorMoving() && !DoorOpen(), "doors are fully closed with no destination");
            var panel = Find("ElevatorController");
            var door = CampaignSaveTests.Field<Transform>(panel, "leftDoor");
            var closedPosition = door.localPosition;
            yield return ClickAt(Control("Floor8"));
            yield return Until(() =>
            {
                if (OverloadCue()) return true;
                Assert.That(door.localPosition, Is.EqualTo(closedPosition), "The door stays closed until the decisive cue");
                Assert.That(State, Is.EqualTo("Closing"));
                return false;
            }, "decisive cue appears with the door opening");
            AssertOverloadCue(true);
            yield return Until(() => DoorOpen() && !DoorMoving(), "opens after the decisive cue");
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_OverloadSecondWrongInputDies()
        {
            yield return StartThirdNightOverload();
            yield return ClickAt(Control("Intercom"));
            var callAudio = CampaignSaveTests.Field<AudioSource>(Find("CabinPowerPresentation"), "callAudio");
            Assert.That(callAudio.isPlaying, Is.True, "Intercom starts when accepted, while doors are closing");
            Assert.That(DoorMoving(), Is.True);
            yield return VerifyOverloadGrace();
            yield return ClickAt(Control("SideRightEmergency"));
            yield return Until(() => State == "WaitingForCall" && !CampaignSaveTests.Field<bool>(Find("RunManager"), "deathRestartInProgress"),
                "second wrong input restarts the night");
            Assert.That(CampaignSaveTests.Field<int>(Progress, "deaths"), Is.EqualTo(1));
            Assert.That(OverloadCue(), Is.False);
            yield return BoardFromHall(waitForTravel: false);
            yield return Until(OverloadCue, "first-floor overload is drawn on the retry");
            Assert.That(StoryInt(Find("HomecomingCampaign"), "Attempt"), Is.EqualTo(2));
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_OverloadExitDuringWrongDepartureCanRestart()
        {
            yield return StartThirdNightOverload();
            GameAccess.Set(Find("ElevatorTuning"), "speedMetresPerMinute", 72f);
            yield return ClickAt(Control("SideRightClose"));
            Assert.That(DoorMoving(), Is.True);
            yield return ExitAndReboardOverload();
            Assert.That(CampaignSaveTests.Field<int>(Progress, "deaths"), Is.Zero);
            yield return CompleteOverloadHold("SideRightOpen");
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_OverloadReturnsForPassengerAndWetLureCanChain()
        {
            yield return StartThirdNightOverload(firstWetArrival: true);
            yield return ExitAndReboardOverload();
            yield return CompleteOverloadHold("SideRightOpen");
            yield return Until(() => Find("LureAnomaly") != null && EncounterState() == "Diagnosis", "wet corridor arrival", 45);
            var corridor = fixtureScene.GetRootGameObjects().Single(root => root.name == "HomeCorridor").transform.Find("InteriorVisuals");
            var farLamp = corridor.Find("FixtureLight2").GetComponent<Light>();
            var nearLamp = corridor.Find("FixtureLight1").GetComponent<Light>();
            float farOriginal = farLamp.intensity;
            float nearOriginal = nearLamp.intensity;
            if (CaptureOverloadGameView)
            {
                yield return Aim(new Vector3(0, 1.5f, -8f));
                yield return CaptureOverload("fix1-corridor-before.png");
            }
            yield return ClickAt(Control("SideRightClose"));
            yield return Until(() => OverloadCue() && !DoorMoving(), "eligible fake arrival chains an overload");
            yield return Until(() => CampaignSaveTests.Field<AudioSource>(Find("LureAnomaly"), "wetSplash") != null,
                "the wet chain gives a splash cue");
            Assert.That(farLamp.intensity, Is.EqualTo(farOriginal).Within(.001f));
            Assert.That(nearLamp.intensity, Is.EqualTo(nearOriginal).Within(.001f));
            var presentation = Find("OverloadPresentation");
            var prints = CampaignSaveTests.Field<GameObject[]>(presentation, "wetPrints");
            yield return Until(() => prints.Count(print => print.activeSelf) >= 4, "wet footprints accumulate after a retry");
            if (CaptureOverloadGameView)
            {
                yield return Until(() => DoorOpen() && !DoorMoving(), "the wet corridor is visible through the open doors");
                yield return Aim(new Vector3(0, 1.5f, -8f));
                yield return CaptureOverload("fix1-corridor-lit.png");
            }
            int original = prints.Count(print => print.activeSelf);
            Assert.That(original, Is.GreaterThan(0));
            yield return Aim(Control("SideRightOpen"));
            Press(mouse.leftButton, queueEventOnly: true);
            yield return Until(OpenHeld, "the continuous press pauses the escalation clock");
            yield return null;
            var hallway = Find("LureCorridorPresentation");
            float heldElapsed = CampaignSaveTests.Field<float>(hallway, "elapsed");
            float heldIntensity = nearLamp.intensity;
            yield return new WaitForSeconds(1.4f);
            Assert.That(CampaignSaveTests.Field<float>(hallway, "elapsed"), Is.EqualTo(heldElapsed));
            Assert.That(nearLamp.intensity, Is.EqualTo(heldIntensity).Within(.001f));
            Assert.That(prints.Count(print => print.activeSelf), Is.GreaterThanOrEqualTo(original));
            yield return new WaitForSeconds(2.6f);
            Assert.That(OverloadCue(), Is.True, "The wet version needs a longer hold");
            Assert.That(prints.Count(print => print.activeSelf), Is.GreaterThan(original));
            yield return Until(() => !OverloadCue(), "wet overload clears during continuous hold", 5);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return WaitState("Travelling");
            Assert.That(farLamp.intensity, Is.EqualTo(farOriginal).Within(.001f));
            Assert.That(nearLamp.intensity, Is.EqualTo(nearOriginal).Within(.001f));
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_OverloadChainExitPast802ReturnsToLureGrace()
        {
            yield return StartThirdNightOverload(firstWetArrival: true);
            yield return CompleteOverloadHold("SideRightOpen");
            yield return StartMarkedOverloadChain();
            yield return WalkTo(new Vector3(0, .95f, 1.25f));
            yield return WalkTo(new Vector3(0, .95f, -5.65f), true);
            yield return Until(() => EncounterState() == "Grace", "passing 802 returns to lure grace");
            Assert.That(OverloadCue(), Is.False);
            Assert.That(Find("LureAnomaly"), Is.Not.Null);
            yield return WalkTo(CabinStandingPoint, true);
            yield return ClickAt(Control("SideRightClose"));
            yield return WaitState("Travelling");
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_DaylightOverloadChainReachesBlackOnDeath_UseInputSystem()
        {
            yield return LoadSavedNight(3);
            ConfigureMarkedArrival(Find("HomecomingCampaign"), "lure_daylight");
            ShortenHijackTestTrip();
            yield return BoardFromHall(waitForTravel: false);
            yield return Until(OverloadCue, "the first departure overload");
            yield return CompleteOverloadHold("SideRightOpen");
            yield return StartMarkedOverloadChain();
            var corridor = Find("LureCorridorPresentation");
            var fill = GameObject.Find("HomeCorridor/Exterior light 1").GetComponent<Light>();
            float Progress() => (float)CampaignSaveTests.Get(corridor, "WorldProgress");
            yield return Until(() => Progress() > .02f, "the chain starts to dim the daylight");
            yield return ClickAt(Control("SideRightClose"));
            yield return Until(() => EncounterState() == "Grace" && OverloadCue(), "wrong close starts overload grace");
            Assert.That(DoorOpen(), Is.False);
            float earlyProgress = Progress();
            float earlyFill = fill.intensity;
            yield return new WaitForSeconds(4f);
            Assert.That(EncounterState(), Is.EqualTo("Grace"));
            Assert.That(Progress(), Is.GreaterThan(earlyProgress + .15f));
            Assert.That(fill.intensity, Is.Positive.And.LessThan(earlyFill));
            yield return Until(() =>
            {
                if (AudioListener.pause) return true;
                Assert.That(Progress(), Is.LessThan(1f), "daylight remains before the death decision");
                Assert.That(fill.intensity, Is.Positive);
                return false;
            }, "daylight grace expires");
            Assert.That(Progress(), Is.EqualTo(1f));
            Assert.That(fill.intensity, Is.Zero);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_UnusedOverloadChainDoesNotStartAfterWetLureGrace()
        {
            yield return StartThirdNightOverload(firstWetArrival: true);
            yield return CompleteOverloadHold("SideRightOpen");
            var story = Find("HomecomingCampaign");
            yield return Until(() => Find("LureAnomaly") != null && EncounterState() == "Diagnosis", "wet corridor arrival", 45);
            Assert.That(CampaignSaveTests.Field<bool>(story, "usedLureFollowUp"), Is.False);
            yield return WalkTo(new Vector3(0, .95f, 1.25f));
            yield return WalkTo(new Vector3(0, .95f, -5.65f), true);
            yield return Until(() => EncounterState() == "Grace", "passing 802 starts wet lure grace");
            yield return WalkTo(CabinStandingPoint, true);
            yield return ClickAt(Control("SideRightClose"));
            yield return WaitState("Travelling");
            Assert.That(OverloadCue(), Is.False, "the grace recovery does not chain");
            Assert.That(CampaignSaveTests.Field<bool>(story, "usedLureFollowUp"), Is.False);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_ThirdNightGenuineEighthFloorIsFifthArrival()
            => CheckThirdNightArrival(5);

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_ThirdNightGenuineEighthFloorIsSixthArrival()
            => CheckThirdNightArrival(6);

        private IEnumerator CheckThirdNightArrival(int arrival)
        {
            yield return LoadSavedNight(3);
            var story = Find("HomecomingCampaign");
            using (var settings = new UnityEditor.SerializedObject(story))
            {
                settings.FindProperty("nights").GetArrayElementAtIndex(3).FindPropertyRelative("homeRideRange").vector2IntValue =
                    new Vector2Int(arrival, arrival);
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            yield return BoardFromHall(waitForTravel: false);
            yield return Until(OverloadCue, "first departure overload");
            Assert.That(StoryInt(story, "CurrentRide"), Is.EqualTo(1));
            yield return CompleteOverloadHold("SideRightOpen");
            Assert.That(StoryInt(story, "CurrentRide"), Is.EqualTo(1), "same departure and travel");
            yield return VerifyPhysicalArrivals(story, arrival, recoverHijack: false);
        }

        private IEnumerator ExitAndReboardOverload()
        {
            yield return WalkTo(new Vector3(0, .95f, 1.25f));
            yield return Until(() => EncounterState() == "Travel", "cabin departs without the passenger");
            float started = Time.time;
            var tuning = Find("ElevatorTuning");
            float returnSeconds = 2f * (float)GameAccess.Call(tuning, "TravelSeconds", 1f);
            int shown = DisplayedFloor();
            Assert.That(shown, Is.EqualTo(1));
            var floors = new System.Collections.Generic.List<int> { shown };
            yield return Until(() =>
            {
                int floor = DisplayedFloor();
                if (floor != floors[floors.Count - 1]) floors.Add(floor);
                return EncounterState() == "Arrive";
            }, "the empty landing receives the cabin again", returnSeconds + 1f);
            Assert.That(floors, Is.EqualTo(new[] { 1, 2, 1 }));
            Assert.That(Time.time - started, Is.EqualTo(returnSeconds).Within(2f * Time.maximumDeltaTime));
            TestContext.WriteLine($"First-floor cabin return: {Time.time - started:F3}s (tuned for {returnSeconds:F3}s), 1→2→1.");
            float doorSeconds = CampaignSaveTests.Field<float>(tuning, "doorSlideSeconds");
            yield return Until(() => EncounterState() == "Arrive" && !DoorMoving(),
                "cabin opens to pick up the passenger", doorSeconds + 1f);
            yield return WalkTo(CabinStandingPoint);
            yield return Until(() => EncounterState() == "Diagnosis" && !DoorMoving(), "departure cue repeats after re-boarding");
            AssertOverloadCue(true);
        }

        private IEnumerator StartMarkedOverloadChain()
        {
            yield return Until(() => Find("LureAnomaly") != null && EncounterState() == "Diagnosis", "marked false-floor arrival", 45);
            yield return ClickAt(Control("SideRightClose"));
            yield return Until(() => OverloadCue() && DoorOpen() && !DoorMoving(), "the marked fake arrival chains an overload");
        }

        private static void ConfigureMarkedArrival(Component story, string variant)
        {
            using var settings = new UnityEditor.SerializedObject(story);
            var night = settings.FindProperty("nights").GetArrayElementAtIndex(3);
            night.FindPropertyRelative("homeRideRange").vector2IntValue = Vector2Int.one * 2;
            settings.FindProperty("showcaseChance").floatValue = 0;
            foreach (var name in new[] { "shortOrder", "longOrder" })
            {
                var order = night.FindPropertyRelative(name);
                order.arraySize = 1;
                order.GetArrayElementAtIndex(0).enumValueIndex = 0;
            }
            var marked = UnityEditor.AssetDatabase.LoadMainAssetAtPath($"Assets/Data/{variant}.asset");
            settings.FindProperty("firstNight").GetArrayElementAtIndex(0).objectReferenceValue = marked;
            settings.FindProperty("secondNight").GetArrayElementAtIndex(0).objectReferenceValue = marked;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private IEnumerator StartThirdNightOverload(bool captureCue = false, bool firstWetArrival = false)
        {
            yield return LoadSavedNight(3);
            if (firstWetArrival) ConfigureMarkedArrival(Find("HomecomingCampaign"), "lure_wet");
            yield return BoardFromHall(waitForTravel: false);
            if (captureCue && CaptureOverloadGameView)
            {
                yield return Aim(GameObject.Find("OverloadIndicator").transform.position + Vector3.left * .21f);
                yield return Until(OverloadCue, "buzzer and lamp first activate");
                yield return CaptureOverload("01-buzzer-and-lamp.png");
            }
            yield return Until(() => OverloadCue() && !DoorMoving() && DoorOpen(), "first departure overload");
            AssertOverloadCue(true);
        }

        private IEnumerator VerifyOverloadGrace()
        {
            yield return Until(() => EncounterState() == "Grace", "overload recovery window");
            Assert.That(DoorOpen(), Is.False);
            Assert.That(DoorMoving(), Is.False);
            Assert.That((bool)CampaignSaveTests.Get(Find("ElevatorController"), "IsTravelling"), Is.False);
            Assert.That(CampaignSaveTests.Field<bool>(Find("ShaftWindowPresentation"), "held"), Is.True);
            AssertOverloadCue(true);
        }

        private IEnumerator CompleteOverloadHold(string button, bool inGrace = false, bool captureHolding = false)
        {
            yield return Aim(Control(button));
            Press(mouse.leftButton, queueEventOnly: true);
            if (captureHolding && CaptureOverloadGameView)
            {
                yield return Until(OpenHeld, "holding the physical open button");
                yield return CaptureOverload("02-holding-open.png");
            }
            yield return Until(() => !OverloadCue(), "overload buzzer stops after holding", 11);
            AssertOverloadCue(false);
            if (!inGrace)
            {
                yield return new WaitForSeconds(.35f);
                Assert.That(DoorOpen(), Is.True, "Cabin stays open while the completed press is still held");
                Assert.That(State, Is.EqualTo("Closing"));
            }
            Release(mouse.leftButton, queueEventOnly: true);
            yield return WaitState("Travelling");
        }

        // Uses the Unity MCP Game View capture backend without opening or focusing a window.
        private static bool CaptureOverloadGameView => UnityEditor.SessionState.GetBool("SYS-002.CaptureGameView", false);

        private static IEnumerator CaptureOverload(string file)
        {
            const string utility = "MCPForUnity.Runtime.Helpers.ScreenshotUtility";
            var capture = System.AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(utility))
                .First(type => type != null).GetMethod("CaptureToProjectFolder");
            capture.Invoke(null, new object[] { file, 1, true, TestShots.Folder });
            yield return null;
        }

        private bool OverloadCue() => (bool)CampaignSaveTests.Get(Find("OverloadPresentation"), "CueActive");
        private bool OpenHeld() => CampaignSaveTests.Field<bool>(Find("BeatStateMachine"), "holdingOpen");
        private bool OpenButtonLit(string name)
        {
            var button = GameObject.Find(name).GetComponent(GameAccess.Type("Interactable"));
            var rim = CampaignSaveTests.Field<Renderer>(button, "pressLampRim");
            return rim.sharedMaterial == CampaignSaveTests.Field<Material>(button, "litRim");
        }
        private bool DoorMoving() => (bool)CampaignSaveTests.Get(Find("ElevatorController"), "IsDoorMoving");
        private bool DoorOpen() => (bool)CampaignSaveTests.Get(Find("ElevatorController"), "IsDoorOpen");

        private void AssertOverloadCue(bool expected)
        {
            var presentation = Find("OverloadPresentation");
            Assert.That(OverloadCue(), Is.EqualTo(expected));
            Assert.That(CampaignSaveTests.Field<GameObject>(presentation, "litLegend").activeSelf, Is.EqualTo(expected));
            Assert.That(CampaignSaveTests.Field<AudioSource>(presentation, "buzzer").isPlaying, Is.EqualTo(expected));
        }
    }
}
#endif
