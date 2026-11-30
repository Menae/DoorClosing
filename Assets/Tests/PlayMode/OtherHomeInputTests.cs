#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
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
            yield return Until(OtherHomeShowing, "the second ride arrives at the other home", 25);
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
        public IEnumerator OtherHome_WaitForInvitationThenClose()
        {
            yield return ReachOtherHome(5);
            yield return CaptureOtherHome("01-arrival-floor-5.png");
            var set = Find("OtherHomePresentation");
            var audio = CampaignSaveTests.Field<AudioSource>(set, "domesticSound");
            yield return Until(() => CampaignSaveTests.Field<float>(set, "angle") >= 42.9f, "half-open 805", 20);
            Assert.That(audio.clip.name, Is.EqualTo("OtherHomeTV"));
            Assert.That(audio.isPlaying, Is.True);
            yield return new WaitForSeconds(4);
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
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"), "Walking past 803 to 805 is safe");
            var beat = CampaignSaveTests.Field<object>(Find("BeatStateMachine"), "currentBeat");
            float grace = (float)CampaignSaveTests.Get(beat, "GraceSeconds");
            Assert.That(grace, Is.EqualTo(7.7f).Within(.001f));
            var number = CampaignSaveTests.Field<TMP_Text>(Find("OtherHomePresentation"), "number");
            Assert.That(number.text, Is.EqualTo("805"));
            // Use the 803 test's step bound and count everything from the initiating input to fully closed.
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
            yield return Until(() => !OtherHomeShowing(), "recovered behind closed doors");
            Assert.That(State, Is.EqualTo("Travelling"));
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator OtherHome_WalkingPast803IsSafeAndSecond805ClickIsFatal()
        {
            yield return ReachOtherHome(3);
            var set = Find("OtherHomePresentation");
            Assert.That(CampaignSaveTests.Field<GameObject>(set, "umbrella").activeInHierarchy, Is.True);
            Assert.That(CampaignSaveTests.Field<AudioSource>(set, "domesticSound").clip.name, Is.EqualTo("OtherHomeKitchen"));
            yield return WalkTo(new Vector3(0, .95f, -8.5f));
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"), "Crossing 803 is safe");
            yield return WalkTo(new Vector3(0, .95f, -10.7f));
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"));
            yield return ClickAt(Control("MovingHomeDoor"));
            yield return Until(() => EncounterState() == "Grace", "only touching 805 starts grace");
            Assert.That(CampaignSaveTests.Field<TMP_Text>(set, "number").text, Is.EqualTo("305"));
            yield return ClickAt(Control("MovingHomeDoor"));
            yield return Until(() => State == "WaitingForCall" && !OtherHomeShowing(), "second mistake restarts the night");
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator OtherHome_FirstNightArrivalNotice()
        {
            yield return LoadSavedNight(1);
            yield return BoardCabin();
            var board = GameObject.Find("Building/CabinFittings/ArrivalFloorNotice");
            Assert.That(board, Is.Not.Null);
            yield return Aim(board.transform.position);
            var heading = board.transform.Find("Heading").GetComponent<TMP_Text>();
            var body = board.transform.Find("Body").GetComponent<TMP_Text>();
            Assert.That(heading.text, Is.EqualTo("ご利用の皆さまへ"));
            Assert.That(body.text.Replace("\n", ""), Is.EqualTo("お降りの際は、表示が『8』であることをお確かめください"));
            var paper = board.transform.Find("Paper").GetComponent<MeshFilter>();
            var sheet = paper.sharedMesh.bounds;
            float headingBottom = 0f;
            foreach (var label in new[] { heading, body })
            {
                label.ForceMeshUpdate();
                var ink = label.textBounds;
                var low = paper.transform.InverseTransformPoint(label.transform.TransformPoint(ink.min));
                var high = paper.transform.InverseTransformPoint(label.transform.TransformPoint(ink.max));
                Assert.That(low.x, Is.GreaterThanOrEqualTo(sheet.min.x));
                Assert.That(low.y, Is.GreaterThanOrEqualTo(sheet.min.y));
                Assert.That(high.x, Is.LessThanOrEqualTo(sheet.max.x));
                Assert.That(high.y, Is.LessThanOrEqualTo(sheet.max.y));
                if (label == heading) headingBottom = low.y;
                else Assert.That(high.y, Is.LessThan(headingBottom), "Body must clear the heading");
            }
            yield return CaptureOtherHome("05-first-night-notice.png");
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator OtherHome_EmergencyStopStartsGrace()
        {
            yield return ReachOtherHome(5, 4, lastEncounter: true);
            var set = Find("OtherHomePresentation");
            var sign = CampaignSaveTests.Field<TMP_Text>(set, "landingSign");
            var sound = CampaignSaveTests.Field<AudioSource>(set, "domesticSound");
            var warm = CampaignSaveTests.Field<Light>(set, "warmLight");
            yield return Until(() => sound.isPlaying && warm.intensity > 0 &&
                CampaignSaveTests.Field<float>(set, "angle") > 22f, "lit entrance at a wider opening");
            yield return Aim(Control("SideRightEmergency"));
            Press(mouse.leftButton, queueEventOnly: true);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => sign.text == "５階", "the reveal identifies the fifth floor");
            float revealAt = CampaignSaveTests.Field<float>(set, "revealAt");
            Assert.That(CampaignSaveTests.Field<float>(set, "angle"), Is.GreaterThan(12f), "The hinge does not snap on reveal");
            yield return Until(() => CampaignSaveTests.Field<float>(set, "angle") == 12f, "the hinge settles at its reveal angle");
            Assert.That(Time.time - revealAt, Is.InRange(.37f, .65f));
            yield return Until(() => EncounterState() == "Grace", "a physical emergency-stop click starts grace");
            AssertOtherHomeReveal(set, 5);
            yield return Aim(sign.transform.position);
            Assert.That(CampaignSaveTests.Get(journey, "IsBodyInside"), Is.True);
            yield return CaptureOtherHome("07-reveal-floor-5-from-cabin.png");
            if (SessionState.GetBool("SYS-005.Capture", false))
                yield return CaptureGameViewEvidence("05-other-home-reveal.png", "artifacts/captures/SYS-005");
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
            Assert.That(CampaignSaveTests.Field<float>(set, "angle"), Is.EqualTo(12f));
            Assert.That(CampaignSaveTests.Field<Light>(set, "warmLight").intensity, Is.Zero);
            Assert.That(CampaignSaveTests.Field<Light>(set, "thresholdLight").intensity, Is.Zero);
            Assert.That(CampaignSaveTests.Field<AudioSource>(set, "domesticSound").isPlaying, Is.False);
        }

        private static void AssertRestoredEntrance(Component set)
        {
            Assert.That(CampaignSaveTests.Field<TMP_Text>(set, "landingSign").text, Is.EqualTo("８階"));
            Assert.That(CampaignSaveTests.Field<TMP_Text>(set, "number").text, Is.EqualTo("805"));
            Assert.That(CampaignSaveTests.Field<GameObject>(set, "entrance").activeSelf, Is.False);
            Assert.That(CampaignSaveTests.Field<GameObject[]>(set, "closedFacade").All(part => part.activeSelf), Is.True);
            Assert.That(CampaignSaveTests.Field<Renderer>(set, "lampDiffuser").HasPropertyBlock(), Is.False);
        }

        private static IEnumerator CaptureOtherHome(string file)
        {
            if (!SessionState.GetBool("SYS-004.Capture", false)) yield break;
            yield return CaptureGameViewEvidence(file, "artifacts/captures/SYS-004");
        }

        private static IEnumerator CaptureGameViewEvidence(string file, string folder)
        {
            // MCP's asynchronous Game View backend keeps the Editor in the background.
            var capture = System.AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("MCPForUnity.Runtime.Helpers.ScreenshotUtility"))
                .First(t => t != null).GetMethod("CaptureToProjectFolder");
            capture.Invoke(null, new object[] { file, 1, false, folder });
            yield return null;
        }
    }
}
#endif
