#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace GraduationProject.Tests
{
    public partial class PlayableDemoTests
    {
        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_FalseLandingCleansUpAndStopsAudio_UseInputSystem() =>
            VerifyFollowingFalseLanding(slowShaft: false);

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_SlowTravelClearsFalseLanding_UseInputSystem() =>
            VerifyFollowingFalseLanding(slowShaft: true);

        private IEnumerator VerifyFollowingFalseLanding(bool slowShaft)
        {
            yield return LoadSavedNight(1);
            var story = Find("HomecomingCampaign");
            using (var settings = new SerializedObject(story))
            {
                var night = settings.FindProperty("nights").GetArrayElementAtIndex(1);
                night.FindPropertyRelative("homeRideRange").vector2IntValue = Vector2Int.one * 3;
                var order = night.FindPropertyRelative("longOrder");
                order.arraySize = 2;
                for (int i = 0; i < order.arraySize; i++) order.GetArrayElementAtIndex(i).enumValueIndex = 0;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            yield return BoardFromHall();
            yield return Until(() => EncounterState() == "Diagnosis", "the first false floor appears", 45f);
            var first = Find("LureAnomaly");
            var pillar = Find("PillarBlockade");
            Assert.That(pillar, Is.Not.Null, "night one's first false landing is the pillar");
            var shaft = Find("ShaftWindowPresentation");
            var tuning = Find("ElevatorTuning");
            if (slowShaft)
            {
                GameAccess.Set(tuning, "speedMetresPerMinute", 26f);
                GameAccess.Set(tuning, "rampSeconds", 2.2f);
            }

            yield return ClickAt(Control("SideRightEmergency"));
            yield return Until(() => EncounterState() == "Grace" && CampaignSaveTests.Field<int>(pillar, "placed") == 1,
                "wrong input starts the pillar sequence outside the cabin");
            var impact = CampaignSaveTests.Field<AudioSource>(pillar, "speaker");
            Assert.That(impact.isPlaying, Is.True, "the first column lands audibly");
            yield return ClickAt(Control("SideRightClose"));
            yield return WaitState("Travelling");
            Assert.That(impact == null || !impact.isPlaying, Is.True, "landing sound stops on departure");
            Assert.That(first != null, Is.True, "the previous visuals are held until the window clears");
            Assert.That(CampaignSaveTests.Get(shaft, "LandingInView"), Is.True);
            float travel = CampaignSaveTests.Field<float>(journey, "activeTravelSeconds");
            if (slowShaft) Assert.That(travel, Is.GreaterThan(2f));
            yield return Until(() => !(bool)CampaignSaveTests.Get(shaft, "LandingInView"), "the window clears while travelling");
            yield return Until(() => first == null, "the previous false floor is cleaned up");
            yield return Until(() => EncounterState() == "Diagnosis" && StoryInt(story, "CurrentRide") == 2,
                "the second false floor opens");
            Assert.That(DisplayedFloor(), Is.EqualTo(8));
            Assert.That(DoorOpen(), Is.True);
            Assert.That(Find("LureAnomaly"), Is.Not.Null);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_ChangingSpeedAppliesToTheNextRide_UseInputSystem()
        {
            yield return LoadSavedNight(1);
            using (var settings = new SerializedObject(Find("HomecomingCampaign")))
            {
                settings.FindProperty("nights").GetArrayElementAtIndex(1).FindPropertyRelative("homeRideRange")
                    .vector2IntValue = Vector2Int.one;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            var tuning = Find("ElevatorTuning");
            var shaft = Find("ShaftWindowPresentation");
            float ramp = CampaignSaveTests.Field<float>(tuning, "rampSeconds");
            float firstSpeed = CampaignSaveTests.Field<float>(tuning, "speedMetresPerMinute");
            yield return BoardFromHall();
            double started = Time.timeAsDouble;
            float faster = firstSpeed * 2f;
            GameAccess.Set(tuning, "speedMetresPerMinute", faster);
            yield return VerifyArrival(started, firstSpeed);

            // Arrange the same route again in this Play instance, keeping the Inspector change.
            CampaignSaveTests.Call(journey, "RestartNightAtEntrance");
            yield return BoardFromHall();
            yield return VerifyArrival(Time.timeAsDouble, faster);

            IEnumerator VerifyArrival(double start, float metresPerMinute)
            {
                float expected = 21f * 60f / metresPerMinute + ramp;
                yield return Until(() => State != "Travelling", "ride reaches 8", expected + 2f);
                double measured = Time.timeAsDouble - start;
                Assert.That(measured, Is.EqualTo(expected).Within(2f * Time.maximumDeltaTime));
                yield return null; // Read the final position written by LateUpdate.
                Assert.That(DisplayedFloor(), Is.EqualTo(8));
                Assert.That(CampaignSaveTests.Field<int>(shaft, "landingFloor"), Is.EqualTo(8));
                Assert.That(CampaignSaveTests.Field<double>(shaft, "carFloor"), Is.EqualTo(8d).Within(.001d));
                yield return WaitState("Arrived");
                Assert.That(CampaignSaveTests.Field<double>(shaft, "carFloor"), Is.EqualTo(8d).Within(.001d));
                TestContext.WriteLine($"{metresPerMinute:F1} m/min: {measured:F3} s, expected {expected:F3} s.");
            }
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_WindowSillsFollowDisplayAndEmergencyStop_UseInputSystem()
        {
            // A sampled frame at 4× can otherwise move the sill farther than the
            // geometric tolerance before the test reads the LateUpdate result.
            Time.maximumDeltaTime = Mathf.Min(Time.maximumDeltaTime, .028f);
            yield return LoadSavedNight(1);
            ConfigureFirstHijack("hijack");
            var shaft = Find("ShaftWindowPresentation");
            var centre = CampaignSaveTests.Field<Transform[]>(shaft, "storeys")[1];
            var indicator = Find("FloorIndicator");
            int Display() => (int)CampaignSaveTests.Get(indicator, "CurrentDisplayedFloor");
            yield return BoardFromHall();
            yield return Aim(new Vector3(.17f, 1.72f, 1.95f));
            foreach (int floor in new[] { 2, 3, 4, 5, 6, 7, 9, 10 })
            {
                yield return Until(() => Display() >= floor, "Window passage at " + floor, 40);
                Assert.That(Display(), Is.EqualTo(floor));
                yield return null; // Read the geometry written by LateUpdate for that numeral.
                Assert.That(centre.gameObject.activeInHierarchy, Is.True);
                Assert.That(centre.position.y, Is.EqualTo(1.46f).Within(.22f), "Sill at window on floor " + floor);
                TestContext.WriteLine($"Floor {floor}: sill y={centre.position.y:F3} m");
            }
            yield return ClickAt(Control("SideRightEmergency"));
            yield return Until(() => !(bool)CampaignSaveTests.Get(Find("ElevatorController"), "IsTravelling"), "motor stops");
            yield return null;
            Vector3 stopped = centre.position;
            yield return null;
            yield return null;
            Assert.That(centre.gameObject.activeInHierarchy, Is.True);
            Assert.That(centre.position, Is.EqualTo(stopped), "The shaft freezes at the actual stop position.");
            yield return Until(() => (bool)CampaignSaveTests.Get(Find("ElevatorController"), "IsTravelling"), "motor resumes");
            yield return Aim(new Vector3(.16f, 1.65f, 1.95f));
            yield return WaitState("Arrived");
            var leaves = CampaignSaveTests.Field<Transform[]>(shaft, "landingLeaves");
            Assert.That(centre.gameObject.activeSelf, Is.False);
            foreach (var leaf in leaves)
            {
                Assert.That(leaf.gameObject.activeInHierarchy, Is.True);
                Assert.That(leaf.position.y, Is.EqualTo(1.05f).Within(.001f));
            }
        }
    }
}
#endif
