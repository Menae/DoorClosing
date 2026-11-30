#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace GraduationProject.Tests
{
    public partial class PlayableDemoTests
    {
        [UnityTest, Category(SlowCategory)] public IEnumerator Blackout_CloseFromCabin() => ShowcaseJourney("lure_blackout", false);
        [UnityTest, Category(SlowCategory)] public IEnumerator Daylight_CloseFromCabin() => ShowcaseJourney("lure_daylight", false);
        [UnityTest, Category(SlowCategory)] public IEnumerator Snow_CloseFromCabin() => ShowcaseJourney("lure_snow", false);
        [UnityTest, Category(SlowCategory)] public IEnumerator Blackout_ReturnFrom803() => ShowcaseJourney("lure_blackout", true);
        [UnityTest, Category(SlowCategory)] public IEnumerator Daylight_ReturnFrom803() => ShowcaseJourney("lure_daylight", true);
        [UnityTest, Category(SlowCategory)] public IEnumerator Snow_ReturnFrom803() => ShowcaseJourney("lure_snow", true);

        private IEnumerator ShowcaseJourney(string variant, bool crossBoundary)
        {
            yield return LoadSavedNight(4);
            var campaign = Find("HomecomingCampaign");
            using (var setup = new SerializedObject(campaign))
            {
                var night = setup.FindProperty("nights").GetArrayElementAtIndex(4);
                night.FindPropertyRelative("homeRideRange").vector2IntValue = new Vector2Int(2, 2);
                night.FindPropertyRelative("firstEntrapment").objectReferenceValue = null;
                night.FindPropertyRelative("lureFollowUp").objectReferenceValue = null;
                night.FindPropertyRelative("otherHomeChance").floatValue = 0;
                var order = night.FindPropertyRelative("longOrder");
                order.arraySize = 1;
                order.GetArrayElementAtIndex(0).intValue = Convert.ToInt32(GameAccess.Enum("AnomalyCategory", "Lure"));
                var pool = setup.FindProperty("showcases");
                pool.arraySize = 1;
                pool.GetArrayElementAtIndex(0).objectReferenceValue = AssetDatabase.LoadMainAssetAtPath("Assets/Data/" + variant + ".asset");
                setup.FindProperty("showcaseChance").floatValue = 1;
                setup.ApplyModifiedPropertiesWithoutUndo();
            }
            var floor = fixtureScene.GetRootGameObjects().Single(g => g.name == "HomeCorridor").transform;
            var nightView = floor.Find("NightView");
            var skyline = nightView.GetComponentInChildren<Renderer>(true);
            var originalSkylineMaterial = skyline.sharedMaterial;
            bool originalActive = nightView.gameObject.activeSelf;
            var spill = floor.Find("Streetlight spill").GetComponent<Light>();
            var lamps = Enumerable.Range(0, 3).Select(i => floor.Find("InteriorVisuals/FixtureLight" + i).GetComponent<Light>()).ToArray();
            var intensities = lamps.Select(l => l.intensity).ToArray();
            var enabledLamps = lamps.Select(l => l.enabled).ToArray();
            var originalMaps = LightmapSettings.lightmaps.Select(m => m.lightmapColor).ToArray();
            var receivers = floor.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.lightmapIndex >= 0 && r.lightmapIndex < LightmapSettings.lightmaps.Length).ToArray();
            var indices = receivers.Select(r => r.lightmapIndex).ToArray();
            Assert.That(receivers.Length, Is.GreaterThan(0));
            Assert.That(spill.enabled, Is.True);
            yield return BoardFromHall();
            yield return Until(() => !spill.enabled, "night lighting is removed before opening", 45);
            Assert.That(DoorOpen(), Is.False);
            Assert.That(receivers.All(r => r.lightmapIndex == originalMaps.Length), Is.True);
            Assert.That(LightmapSettings.lightmaps.Last().lightmapColor.width, Is.EqualTo(1));
            if (variant == "lure_daylight") Assert.That(lamps.All(l => !l.enabled), Is.True);
            yield return Until(() => EncounterState() == "Diagnosis", "doors open at the false eighth floor");
            Assert.That(DisplayedFloor(), Is.EqualTo(8));
            Assert.That(DoorOpen(), Is.True);
            var presentation = Find("LureCorridorPresentation");
            Assert.That((bool)CampaignSaveTests.Get(presentation, "IsRevealing"), Is.False);
            var beat = CampaignSaveTests.Field<object>(Find("BeatStateMachine"), "currentBeat");
            Assert.That((bool)CampaignSaveTests.Get(beat, "LureCueVisibleOnOpening"), Is.True);
            float grace = (float)CampaignSaveTests.Get(beat, "GraceSeconds");
            float crossed = 0;
            float stepLimit = Time.maximumDeltaTime;
            float fixedStep = Time.fixedDeltaTime;
            if (crossBoundary)
            {
                Time.fixedDeltaTime = Mathf.Min(Time.fixedDeltaTime, RecoveryMeasurementStep);
                Time.maximumDeltaTime = Mathf.Min(Time.maximumDeltaTime, RecoveryMeasurementStep);
                yield return WalkTo(new Vector3(0, .95f, -8.4f), true);
                Assert.That(EncounterState(), Is.EqualTo("Reveal"));
                Assert.That((bool)CampaignSaveTests.Get(presentation, "IsRevealing"), Is.True);
                crossed = Time.time;
                yield return WalkTo(CabinStandingPoint, true);
                Assert.That(EncounterState(), Is.EqualTo("Grace"));
                Assert.That(grace, Is.EqualTo(7).Within(.001f));
            }
            yield return Aim(Control("SideRightClose"));
            Assert.That(((Component)CampaignSaveTests.Get(Find("InteractionRaycaster"), "CurrentTarget")).name, Is.EqualTo("SideRightClose"));
            Press(mouse.leftButton, queueEventOnly: true);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => EncounterState() == "Resolve", "the fully closed doors resolve the encounter");
            Assert.That(DoorOpen() || DoorMoving(), Is.False);
            if (crossBoundary)
            {
                float margin = grace - (Time.time - crossed);
                TestContext.WriteLine(FormattableString.Invariant($"{variant}: 803 to fully closed {Time.time - crossed:F2}s, margin {margin:F2}s."));
                Assert.That(margin, Is.GreaterThanOrEqualTo(1f));
                Time.maximumDeltaTime = stepLimit;
                Time.fixedDeltaTime = fixedStep;
            }
            yield return WaitState("Arrived");
            Assert.That(DisplayedFloor(), Is.EqualTo(8));
            Assert.That(nightView.gameObject.activeSelf, Is.EqualTo(originalActive));
            Assert.That(skyline.sharedMaterial, Is.SameAs(originalSkylineMaterial));
            var snow = floor.Find("ShowcaseSnow");
            Assert.That(snow != null && snow.gameObject.activeSelf, Is.False);
            Assert.That(spill.enabled, Is.True);
            Assert.That(receivers.Select(r => r.lightmapIndex), Is.EqualTo(indices));
            Assert.That(lamps.Select(l => l.intensity), Is.EqualTo(intensities));
            Assert.That(lamps.Select(l => l.enabled), Is.EqualTo(enabledLamps));
            Assert.That(LightmapSettings.lightmaps.Select(m => m.lightmapColor), Is.EqualTo(originalMaps));
            Assert.That(floor.GetComponentsInChildren<Light>().Any(l => l.name.StartsWith("Exterior light ") && l.enabled), Is.False);
        }
    }
}
#endif
