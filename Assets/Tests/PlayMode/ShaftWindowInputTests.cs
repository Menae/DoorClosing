#if UNITY_EDITOR
using System;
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
        public IEnumerator Homecoming_WindowSillsFollowDisplayAndEmergencyStop_UseInputSystem()
        {
            // A sampled frame at 4× can otherwise move the sill farther than the
            // geometric tolerance before the test reads the LateUpdate result.
            Time.maximumDeltaTime = Mathf.Min(Time.maximumDeltaTime, .028f);
            yield return LoadSavedNight(1);
            var story = Find("HomecomingCampaign");
            using (var settings = new SerializedObject(story))
            {
                var night = settings.FindProperty("nights").GetArrayElementAtIndex(1);
                night.FindPropertyRelative("homeRideRange").vector2IntValue = new Vector2Int(2, 2);
                int hijack = Convert.ToInt32(GameAccess.Enum("AnomalyCategory", "Hijack"));
                foreach (string name in new[] { "shortOrder", "longOrder" })
                {
                    var order = night.FindPropertyRelative(name);
                    order.arraySize = 1;
                    order.GetArrayElementAtIndex(0).intValue = hijack;
                }
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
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
            yield return WaitState("Travelling");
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
