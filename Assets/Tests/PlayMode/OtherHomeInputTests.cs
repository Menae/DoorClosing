#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace GraduationProject.Tests
{
    public partial class PlayableDemoTests
    {
        private bool OtherHomeShowing() => (bool)CampaignSaveTests.Get(Find("OtherHomePresentation"), "Showing");

        private IEnumerator ReachOtherHome(int floor, int nightIndex = 2, bool lastEncounter = false)
        {
            yield return LoadSavedNight(nightIndex);
            using (var so = new SerializedObject(Find("HomecomingCampaign")))
            {
                var nights = so.FindProperty("nights");
                var night = nights.GetArrayElementAtIndex(nightIndex);
                // Use the second night's first three slots, keeping the selected night's grace scale.
                if (nightIndex == 4)
                {
                    var source = nights.GetArrayElementAtIndex(2).FindPropertyRelative("longOrder");
                    var order = night.FindPropertyRelative("longOrder");
                    order.arraySize = lastEncounter ? 2 : 3;
                    for (int i = 0; i < order.arraySize; i++)
                        order.GetArrayElementAtIndex(i).enumValueIndex = source.GetArrayElementAtIndex(i).enumValueIndex;
                    night.FindPropertyRelative("firstEntrapment").objectReferenceValue = null;
                    night.FindPropertyRelative("lureFollowUp").objectReferenceValue = null;
                }
                int rideCount = nightIndex == 2 ? 5 : lastEncounter ? 3 : 4;
                night.FindPropertyRelative("homeRideRange").vector2IntValue = new Vector2Int(rideCount, rideCount);
                night.FindPropertyRelative("otherHomeChance").floatValue = 1;
                var options = so.FindProperty("otherHomes");
                options.arraySize = 1;
                options.GetArrayElementAtIndex(0).objectReferenceValue =
                    AssetDatabase.LoadMainAssetAtPath("Assets/Data/other_home_" + floor + ".asset");
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            yield return BoardFromHall();
            yield return FinishEncounter();
            var story = Find("HomecomingCampaign");
            int homeRide = StoryInt(story, "HomeRide");
            int stops = StoryInt(journey, "AcceptedEmergencyStops");
            yield return Until(() => State == "Travelling" && DisplayedFloor() == 7, "descending from 8");
            var motor = Find("ElevatorController");
            Assert.That(CampaignSaveTests.Field<float>(motor, "driveTarget"), Is.EqualTo(1f));
            yield return ClickAt(Control("SideRightEmergency"));
            yield return ClickAt(Control("Intercom"));
            Assert.That(State, Is.EqualTo("Travelling"));
            Assert.That(StoryInt(journey, "AcceptedEmergencyStops"), Is.EqualTo(stops));
            Assert.That(StoryInt(story, "HomeRide"), Is.EqualTo(homeRide));
            yield return Until(() => (float)CampaignSaveTests.Get(motor, "TravelSample") >= .95f, "last part of descent");
            Assert.That(CampaignSaveTests.Field<float>(motor, "driveTarget"), Is.LessThan(.55f));
            yield return Until(() => OtherHomeShowing() && EncounterState() == "Arrive",
                "the second ride arrives at the other home", 25);
            Assert.That(DisplayedFloor(), Is.EqualTo(floor));
            yield return Until(DoorMoving, "car doors start opening");
            Assert.That(EncounterState(), Is.EqualTo("Arrive"));
            yield return ClickAt(Control("SideRightEmergency"));
            Assert.That(EncounterState(), Is.EqualTo("Arrive"), "Emergency click is delivered before the decisive cue");
            Assert.That(StoryInt(story, "HomeRide"), Is.EqualTo(homeRide));
            if (SessionState.GetBool("SYS-004.Capture", false))
                yield return Aim(new Vector3(.22f, 1.84f, 1.63f));
            yield return Until(() => EncounterState() == "Diagnosis", "the doors finish opening");
            Assert.That(DoorOpen() && !DoorMoving() && DisplayVisible(), Is.True);
            Assert.That(CampaignSaveTests.Field<int>(Find("ShaftWindowPresentation"), "landingFloor"), Is.EqualTo(floor));
            Assert.That(StoryInt(journey, "AcceptedEmergencyStops"), Is.EqualTo(stops));
            Assert.That(CampaignSaveTests.Field<TMP_Text>(Find("OtherHomePresentation"), "landingSign").text, Is.EqualTo("８階"));
        }

        private IEnumerator VerifyReturnFloors(bool trueHome)
        {
            var shaft = Find("ShaftWindowPresentation");
            var visited = new List<int> { DisplayedFloor() };
            Assert.That(visited[0], Is.EqualTo(5));
            yield return Until(() =>
            {
                int floor = DisplayedFloor();
                if (floor != visited.Last()) visited.Add(floor);
                return State != "Travelling";
            }, "arrival from the fifth floor");
            Assert.That(visited, Is.EqualTo(new[] { 5, 6, 7, 8 }));
            yield return null; // ShaftWindowPresentation positions the landing in LateUpdate.
            Assert.That(CampaignSaveTests.Field<int>(shaft, "landingFloor"), Is.EqualTo(8));
            if (trueHome) yield return WaitState("Arrived");
            else Assert.That(Find("ProvocationAnomaly") != null || Find("VoiceProvocationAnomaly") != null, Is.True);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator OtherHome_EntrapmentResumesFromDisplayedFloorToThirdFloor()
        {
            yield return LoadSavedNight(4);
            using (var so = new SerializedObject(Find("HomecomingCampaign")))
            {
                // Fixed entrapments on rides 1 and 3 leave the single free slot on ride 2.
                var night = so.FindProperty("nights").GetArrayElementAtIndex(4);
                night.FindPropertyRelative("homeRideRange").vector2IntValue = new Vector2Int(4, 4);
                night.FindPropertyRelative("lureFollowUp").objectReferenceValue = null;
                night.FindPropertyRelative("confusablePairs").arraySize = 0;
                night.FindPropertyRelative("otherHomeChance").floatValue = 1f;
                var mix = night.FindPropertyRelative("extensionPool");
                mix.arraySize = 1;
                var family = mix.GetArrayElementAtIndex(0);
                family.enumValueIndex = System.Array.IndexOf(family.enumNames, "Lure");
                var options = so.FindProperty("otherHomes");
                options.arraySize = 1;
                options.GetArrayElementAtIndex(0).objectReferenceValue = AssetDatabase.LoadMainAssetAtPath("Assets/Data/other_home_3.asset");
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            yield return BoardFromHall();
            yield return Until(EntrapmentCue, "first ride stops between floors");
            Assert.That(DisplayedFloor(), Is.EqualTo(4));
            yield return null; // Observe the stationary window after LateUpdate.
            var shaft = Find("ShaftWindowPresentation");
            double heldAt = CampaignSaveTests.Field<double>(shaft, "carFloor");
            yield return ResolveEntrapmentByIntercom();
            Assert.That(CampaignSaveTests.Field<double>(shaft, "carFloor"), Is.EqualTo(heldAt).Within(.04),
                "The window resumes from its stopped physical position");
            var car = Find("ElevatorController");
            yield return Until(() => CampaignSaveTests.Field<double>(shaft, "carFloor") is > 3.2 and < 3.8,
                "window moves from the resumed storey toward the third-floor landing");
            Assert.That(CampaignSaveTests.Get(car, "TravelOrigin"), Is.EqualTo(4));
            Assert.That(CampaignSaveTests.Get(car, "TravelDestination"), Is.EqualTo(3));
            yield return Until(() => OtherHomeShowing() && DoorOpen() && !DoorMoving(), "doors open at the third floor");
            Assert.That(DisplayedFloor(), Is.EqualTo(3));
            Assert.That(CampaignSaveTests.Field<int>(shaft, "landingFloor"), Is.EqualTo(3));
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator OtherHome_FifthFloorWaitsWithDoorClosedThenDeparts()
        {
            yield return ReachOtherHome(5);
            yield return CaptureOtherHome("01-arrival-floor-5.png");
            var set = Find("OtherHomePresentation");
            var audio = CampaignSaveTests.Field<AudioSource>(set, "domesticSound");
            yield return new WaitForSeconds(12);
            Assert.That(CampaignSaveTests.Field<float>(set, "angle"), Is.Zero);
            Assert.That(audio.clip.name, Is.EqualTo("TelevisionBehindDoor"));
            Assert.That(audio.isPlaying, Is.False);
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"));
            Assert.That(DoorOpen(), Is.True);
            yield return ClickAt(Control("SideRightClose"));
            yield return Until(() => !OtherHomeShowing(), "close alone leaves the landing");
            Assert.That(State, Is.EqualTo("Travelling"));
            Assert.That(audio.isPlaying, Is.False);
            yield return VerifyReturnFloors(false);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator OtherHome_805ClickChangesNumberAndReturnCloseRecovers()
        {
            yield return ReachOtherHome(5, 4);
            yield return WalkTo(new Vector3(0, .95f, -11.2f));
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"), "Walking past 802 to 805 is safe");
            var beat = CampaignSaveTests.Field<object>(Find("BeatStateMachine"), "currentBeat");
            float grace = (float)CampaignSaveTests.Get(beat, "GraceSeconds");
            Assert.That(grace, Is.EqualTo(7.7f).Within(.001f));
            var number = CampaignSaveTests.Field<TMP_Text>(Find("OtherHomePresentation"), "number");
            Assert.That(number.text, Is.EqualTo("805"));
            // Use the 802 test's step bound and count everything from the initiating input to fully closed.
            Time.fixedDeltaTime = Mathf.Min(Time.fixedDeltaTime, RecoveryMeasurementStep);
            Time.maximumDeltaTime = Mathf.Min(Time.maximumDeltaTime, RecoveryMeasurementStep);
            yield return Aim(Control("MovingHomeDoor"));
            float touchedAt = Time.time;
            Press(mouse.leftButton, queueEventOnly: true);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => number.text == "505", "touching 805 reveals the false landing");
            Assert.That(number.text, Is.EqualTo("505"));
            if (SessionState.GetBool("SYS-004.Capture", false))
            {
                yield return Aim(number.transform.position + Vector3.down * .065f);
                yield return CaptureOtherHome("03-number-505.png");
            }
            Vector3 start = player.position;
            float sprintAt = Time.time;
            yield return WalkTo(CabinStandingPoint, true);
            float distance = Vector2.Distance(new Vector2(start.x, start.z), new Vector2(player.position.x, player.position.z));
            float sprintTime = Time.time - sprintAt;
            Assert.That(EncounterState(), Is.EqualTo("Grace"), "805 initiates recovery");
            yield return Aim(Control("SideRightClose"));
            float closeAt = Time.time;
            Press(mouse.leftButton, queueEventOnly: true);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => EncounterState() == "Resolve", "returning and fully closing recovers");
            Assert.That(DoorOpen() || DoorMoving(), Is.False);
            float elapsed = Time.time - touchedAt;
            float margin = grace - elapsed;
            TestContext.WriteLine(System.FormattableString.Invariant(
                $"Night 4, Left Shift sprint: {distance:F2} m / {sprintTime:F2} s. Click to closed: {Time.time - closeAt:F2} s. 805 click to closed: {elapsed:F2} s. Grace: {grace:F2} s. Conservative margin (excluding reveal allowance): {margin:F2} s."));
            Assert.That(margin, Is.GreaterThanOrEqualTo(1f));
            var shaft = Find("ShaftWindowPresentation");
            var plaque = CampaignSaveTests.Field<GameObject>(Find("OtherHomePresentation"), "abnormalNameplate");
            yield return Until(() =>
            {
                if (!(bool)CampaignSaveTests.Get(shaft, "LandingInView")) return true;
                Assert.That(number.text, Is.EqualTo("505"));
                Assert.That(plaque.activeSelf, Is.True);
                return false;
            }, "departure hides the changed number and plaque from the windows");
            yield return Until(() => !OtherHomeShowing(), "recovered behind closed doors");
            AssertRestoredEntrance(Find("OtherHomePresentation"));
            Assert.That(State, Is.EqualTo("Travelling"));
        }

        [UnityTest]
        public IEnumerator OtherHome_ThirdFloorDoorCreaksAsTheKitchenIsRevealed()
        {
            yield return BoardForDebugLure("other_home_3");
            var set = Find("OtherHomePresentation");
            var door = CampaignSaveTests.Field<AudioSource>(set, "doorImpact");
            yield return Until(() => CampaignSaveTests.Field<float>(set, "angle") > 0, "805 starts opening", 12);
            Assert.That(door.clip.name, Is.EqualTo("DoorAjar"));
            var kitchen = CampaignSaveTests.Field<AudioSource>(set, "domesticSound");
            Assert.That(kitchen.clip.name, Is.EqualTo("KitchenBehindDoor"));
            Assert.That(kitchen.isPlaying, Is.True);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator OtherHome_ThirdFloorInvitationIsQuietAndFirst805ClickIsFatal()
        {
            yield return BoardForDebugLure("other_home_3");
            var set = Find("OtherHomePresentation");
            var voice = CampaignSaveTests.Field<AudioSource>(set, "domesticSound");
            Assert.That(CampaignSaveTests.Field<GameObject>(set, "umbrella").activeInHierarchy, Is.True);
            Assert.That(voice.clip.name, Is.EqualTo("KitchenBehindDoor"));
            yield return WalkTo(new Vector3(0, .95f, -8.5f));
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"), "Crossing 802 is safe");
            yield return WalkTo(new Vector3(0, .95f, -10.7f));
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"));
            yield return Until(() => CampaignSaveTests.Field<float>(set, "angle") >= 42.9f, "805 reaches the invitation angle", 16f);
            Assert.That(voice.isPlaying && voice.spatialBlend == 1f, Is.True);
            Assert.That(voice.volume, Is.EqualTo(.14f).Within(.002f));
            yield return VerifyHomeDoorMarker("MovingHomeDoor");
            yield return ClickAt(Control("MovingHomeDoor"));
            var impact = CampaignSaveTests.Field<AudioSource>(set, "doorImpact");
            Assert.That(impact.clip.name, Is.EqualTo("SharpDoorSlam"));
            var run = Find("RunManager");
            yield return Until(() =>
            {
                Assert.That(EncounterState(), Is.EqualTo("Committed"), "The door kill skips reveal and grace");
                return CampaignSaveTests.Field<GameObject>(set, "decay").activeSelf;
            }, "the first click exposes the abandoned entrance", 1f);
            yield return Until(() => CampaignSaveTests.Field<float>(set, "angle") == 88f, "opening finishes on the abandoned home");
            Assert.That(CampaignSaveTests.Field<TMP_Text>(set, "number").text, Is.EqualTo("805"));
            yield return Until(() => State == "WaitingForCall" && !OtherHomeShowing(), "death restarts the night");
            AssertRestoredEntrance(set);
        }

        [UnityTest]
        public IEnumerator OtherHome_FifthFloorWarnsBeforeSprintClickAndTurnsDuringFatalOpening()
        {
            Time.maximumDeltaTime = .02f;
            yield return BoardForDebugLure("other_home_5");
            var set = Find("OtherHomePresentation");
            var plaque = CampaignSaveTests.Field<GameObject>(set, "abnormalNameplate");
            var impact = CampaignSaveTests.Field<AudioSource>(set, "doorImpact");
            var number = CampaignSaveTests.Field<TMP_Text>(set, "number");
            yield return WalkTo(new Vector3(0, .95f, -8.4f), sprint: true);
            Assert.That(plaque.activeSelf, Is.False);
            Vector3 doorPoint = Control("MovingHomeDoor");
            yield return Aim(doorPoint);
            var raycaster = Find("InteractionRaycaster");
            bool DoorTargeted() => (CampaignSaveTests.Get(raycaster, "CurrentTarget") as Component)?.name == "MovingHomeDoor";
            bool warnedBeforeTargeting = false;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftShift, Key.W));
            yield return Until(() =>
            {
                if (DoorTargeted()) return true;
                warnedBeforeTargeting |= plaque.activeInHierarchy && impact.clip != null &&
                    impact.clip.name == "DoorPound";
                var wanted = Quaternion.LookRotation(doorPoint - camera.transform.position).eulerAngles;
                var actual = camera.transform.eulerAngles;
                QueueLook(Mathf.DeltaAngle(actual.y, wanted.y), Mathf.DeltaAngle(actual.x, wanted.x));
                return false;
            }, "the running player's ray first reaches 805", 3f);
            Assert.That(warnedBeforeTargeting, Is.True);
            Assert.That(plaque.activeInHierarchy, Is.True);
            Assert.That(plaque.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("尹淘"));
            Assert.That(impact.clip.name, Is.EqualTo("DoorPound"));
            Assert.That(number.text, Is.EqualTo("805"));
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"));
            Assert.That(CampaignSaveTests.Field<float>(set, "angle"), Is.Zero);

            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Press(mouse.leftButton, queueEventOnly: true);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => EncounterState() == "Grace", "the first 805 click gives grace");
            Assert.That(impact.clip.name, Is.EqualTo("ForcedLatch"));
            AssertOtherHomeReveal(set, 5);
            yield return new WaitForSeconds(15f);
            Assert.That(EncounterState(), Is.EqualTo("Grace"));
            yield return WalkTo(new Vector3(0, .95f, -10.86f), sprint: true);
            var aimedPoint = Control("MovingHomeDoor") + new Vector3(-.24f, -.20f, 0);
            yield return Aim(aimedPoint);
            Vector3 before = camera.transform.forward;
            Press(mouse.leftButton, queueEventOnly: true);
            Release(mouse.leftButton, queueEventOnly: true);
            var run = Find("RunManager");
            yield return Until(() => (bool)CampaignSaveTests.Get(run, "LocksGameplayForDeath"), "the second click locks the view");
            Assert.That(impact.clip.name, Is.EqualTo("HeavyDoorSlam"));
            var entrance = CampaignSaveTests.Field<GameObject>(set, "entrance");
            Vector3 direction = entrance.transform.position + Vector3.up * 1.45f - camera.transform.position;
            float turn = Vector3.Angle(before, direction);
            Assert.That(turn, Is.GreaterThan(10));
            Assert.That(Vector3.Angle(before, camera.transform.forward), Is.LessThan(turn * .5f));
            yield return Until(() =>
            {
                float moved = Vector3.Angle(before, camera.transform.forward);
                float angle = CampaignSaveTests.Field<float>(set, "angle");
                return moved > turn * .2f && moved < turn * .8f && angle > 0f && angle < 88f;
            }, "the camera turns partway while the door is still opening", 1f);
            yield return Until(() => CampaignSaveTests.Field<float>(set, "angle") >= 88f, "the fatal door reaches the end of its turn", 1f);
            Assert.That(Vector3.Angle(direction, camera.transform.forward), Is.LessThan(.5f));
            Assert.That((bool)CampaignSaveTests.Get(run, "SilencesDeathAudio"), Is.False);
            Assert.That(CampaignSaveTests.Field<float>(set, "angle"), Is.EqualTo(88f));
            Assert.That(plaque.activeInHierarchy, Is.True);
            yield return Until(() => State == "WaitingForCall" && !OtherHomeShowing(), "death restores the landing");
            AssertRestoredEntrance(set);
        }

        [UnityTest]
        public IEnumerator OtherHome_FifthFloorDoesNotWarnAfterEmergencyReveal()
        {
            yield return BoardForDebugLure("other_home_5");
            var set = Find("OtherHomePresentation");
            var plaque = CampaignSaveTests.Field<GameObject>(set, "abnormalNameplate");
            var impact = CampaignSaveTests.Field<AudioSource>(set, "doorImpact");
            yield return ClickAt(Control("SideRightEmergency"));
            yield return Until(() => EncounterState() == "Grace", "emergency reveals the fifth floor before approaching 805");
            AssertOtherHomeReveal(set, 5);
            yield return WalkTo(new Vector3(0, .95f, -10.86f), sprint: true);
            Assert.That(EncounterState(), Is.EqualTo("Grace"));
            Assert.That(plaque.activeSelf, Is.False);
            Assert.That(impact.clip == null || impact.clip.name != "DoorPound", Is.True);
        }

        [UnityTest]
        public IEnumerator Homecoming_CabinNoticeRemovedAndLaterNoticesRetained()
        {
            yield return LoadPersistentScene();
            var cabin = GameObject.Find("Building/CabinFittings").transform;
            Assert.That(cabin.Find("ArrivalFloorNotice"), Is.Null);
            Assert.That(cabin.Find("OverloadNotice"), Is.Not.Null);
            Assert.That(cabin.Find("EntrapmentNotice"), Is.Not.Null);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator OtherHome_EmergencyStopStartsGrace()
        {
            yield return ReachOtherHome(5, 4, lastEncounter: true);
            var set = Find("OtherHomePresentation");
            var sign = CampaignSaveTests.Field<TMP_Text>(set, "landingSign");
            yield return Aim(Control("SideRightEmergency"));
            Press(mouse.leftButton, queueEventOnly: true);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => sign.text == "５階", "the reveal identifies the fifth floor");
            Assert.That(CampaignSaveTests.Field<float>(set, "angle"), Is.Zero, "The locked door remains shut during reveal");
            yield return Until(() => EncounterState() == "Grace", "a physical emergency-stop click starts grace");
            AssertOtherHomeReveal(set, 5);
            yield return Aim(sign.transform.position);
            Assert.That(CampaignSaveTests.Get(journey, "IsBodyInside"), Is.True);
            yield return CaptureOtherHome("07-reveal-floor-5-from-cabin.png");
            if (SessionState.GetBool("SYS-005.Capture", false))
                yield return CaptureGameViewEvidence("05-other-home-reveal.png");
            yield return ClickAt(Control("SideRightClose"));
            yield return Until(() => !OtherHomeShowing(), "closed car recovers");
            AssertRestoredEntrance(set);
            yield return VerifyReturnFloors(true);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator OtherHome_EmergencyGraceExpiresAndRestoresEntrance()
        {
            yield return ReachOtherHome(5);
            var set = Find("OtherHomePresentation");
            yield return ClickAt(Control("SideRightEmergency"));
            yield return Until(() => EncounterState() == "Grace", "emergency starts grace");
            AssertOtherHomeReveal(set, 5);
            yield return Until(() => State == "WaitingForCall" && !OtherHomeShowing(), "grace expires and restarts the night", 18);
            Assert.That(CampaignSaveTests.Field<int>(Progress, "deaths"), Is.EqualTo(1));
            AssertRestoredEntrance(set);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator OtherHome_IntercomRevealsThirdFloor()
        {
            yield return ReachOtherHome(3);
            var set = Find("OtherHomePresentation");
            yield return ClickAt(Control("Intercom"));
            yield return Until(() => EncounterState() == "Grace", "intercom starts grace");
            AssertOtherHomeReveal(set, 3);
        }

        private static void AssertOtherHomeReveal(Component set, int floor)
        {
            Assert.That(CampaignSaveTests.Field<TMP_Text>(set, "landingSign").text, Is.EqualTo($"{(char)('０' + floor)}階"));
            Assert.That(CampaignSaveTests.Field<TMP_Text>(set, "number").text, Is.EqualTo(floor + "05"));
            Assert.That(CampaignSaveTests.Field<float>(set, "angle"), Is.EqualTo(floor == 5 ? 0f : 12f));
            Assert.That(CampaignSaveTests.Field<Light>(set, "warmLight").intensity, Is.Zero);
            Assert.That(CampaignSaveTests.Field<Light>(set, "thresholdLight").intensity, Is.Zero);
            Assert.That(CampaignSaveTests.Field<AudioSource>(set, "domesticSound").isPlaying, Is.False);
        }

        private static void AssertRestoredEntrance(Component set)
        {
            Assert.That(CampaignSaveTests.Field<TMP_Text>(set, "landingSign").text, Is.EqualTo("８階"));
            Assert.That(CampaignSaveTests.Field<TMP_Text>(set, "number").text, Is.EqualTo("805"));
            Assert.That(CampaignSaveTests.Field<GameObject>(set, "entrance").activeSelf, Is.False);
            Assert.That(CampaignSaveTests.Field<GameObject>(set, "abnormalNameplate").activeSelf, Is.False);
            Assert.That(CampaignSaveTests.Field<GameObject[]>(set, "closedFacade").All(part => part.activeSelf), Is.True);
            Assert.That(CampaignSaveTests.Field<Renderer>(set, "lampDiffuser").HasPropertyBlock(), Is.False);
        }

        private static IEnumerator CaptureOtherHome(string file)
        {
            if (!SessionState.GetBool("SYS-004.Capture", false)) yield break;
            yield return CaptureGameViewEvidence(file);
        }

        private static IEnumerator CaptureGameViewEvidence(string file)
        {
            CaptureGameView(file, TestShots.Folder);
            yield return null;
        }

        private const string VisualCaptureKey = "PLAY-003-visual.CaptureFolder";
        private static bool CaptureVisualsRequested => SessionState.GetString(VisualCaptureKey, "").Length > 0;

        private static void CaptureVisual(string file)
        {
            string folder = SessionState.GetString(VisualCaptureKey, "");
            if (folder.Length > 0) CaptureGameView(file, folder);
        }

        private static void CaptureGameView(string file, string folder)
        {
            // MCP's asynchronous Game View backend keeps the Editor in the background.
            var capture = System.AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("MCPForUnity.Runtime.Helpers.ScreenshotUtility"))
                .First(t => t != null).GetMethod("CaptureToProjectFolder");
            capture.Invoke(null, new object[] { file, 1, false, folder });
        }
    }
}
#endif
