#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GraduationProject.Tests
{
    public partial class PlayableDemoTests
    {
        [UnityTest, Category(SlowCategory)] public IEnumerator Blackout_CloseFromCabin() => ShowcaseJourney("lure_blackout", false);
        [UnityTest, Category(SlowCategory)] public IEnumerator Daylight_CloseFromCabin() => ShowcaseJourney("lure_daylight", false);
        [UnityTest, Category(SlowCategory)] public IEnumerator Snow_CloseFromCabin() => ShowcaseJourney("lure_snow", false);
        [UnityTest, Category(SlowCategory)] public IEnumerator Blackout_ReturnFrom802() => ShowcaseJourney("lure_blackout", true);
        [UnityTest, Category(SlowCategory)] public IEnumerator Daylight_ReturnFrom802() => ShowcaseJourney("lure_daylight", true);
        [UnityTest, Category(SlowCategory)] public IEnumerator Snow_ReturnFrom802() => ShowcaseJourney("lure_snow", true);
        [UnityTest, Category(SlowCategory)] public IEnumerator Blackout_DeathFadeAndRetry() => ShowcaseJourney("lure_blackout", true, dies: true);
        [UnityTest, Category(SlowCategory)] public IEnumerator Daylight_DeathFadeAndRetry() => ShowcaseJourney("lure_daylight", true, dies: true);
        [UnityTest, Category(SlowCategory)] public IEnumerator Snow_DeathFadeAndRetry() => ShowcaseJourney("lure_snow", true, dies: true);
        [UnityTest, Category(SlowCategory)] public IEnumerator Snow_OverloadChainRestoresLighting() => ShowcaseJourney("lure_snow", false, chain: true);
        [UnityTest, Category(SlowCategory)] public IEnumerator Blackout_805BeforeGrace() => ShowcaseJourney("lure_blackout", false, fatalDoor: true);
        [UnityTest, Category(SlowCategory)] public IEnumerator Blackout_805DuringGrace() => ShowcaseJourney("lure_blackout", true, fatalDoor: true);
        [UnityTest, Category(SlowCategory)] public IEnumerator Daylight_805BeforeGrace() => ShowcaseJourney("lure_daylight", false, fatalDoor: true);
        [UnityTest, Category(SlowCategory)] public IEnumerator Daylight_805DuringGrace() => ShowcaseJourney("lure_daylight", true, fatalDoor: true);
        [UnityTest, Category(SlowCategory)] public IEnumerator Daylight_805RetryClearsToBlack_UseInputSystem() =>
            ShowcaseJourney("lure_daylight", false, fatalDoor: true, retryToClear: true);

        [UnityTest]
        public IEnumerator WetLure_Cross802SplashesBehindAndRestoresWhenWindowsClear()
        {
            yield return BoardForDebugLure("lure_wet");
            var shaft = Find("ShaftWindowPresentation");
            var lure = Find("LureAnomaly");
            var footsteps = Find("ApartmentFootsteps");
            var wet = CampaignSaveTests.Field<Renderer>(lure, "wetSurface");
            var drone = CampaignSaveTests.Field<AudioSource>(Find("LureCorridorPresentation"), "drone");
            var lamps = GameObject.Find("HomeCorridor").GetComponentsInChildren<Light>();
            var intensities = lamps.Select(l => l.intensity).ToArray();
            Assert.That(lure.GetComponentInChildren<ReflectionProbe>().enabled, Is.False);
            Assert.That(CampaignSaveTests.Field<AudioSource>(footsteps, "wetFoot"), Is.Null, "board on dry flooring");

            yield return WalkTo(new Vector3(0f, .95f, -5.10f), true);
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"), "before the 802 threshold");
            var steps = CampaignSaveTests.Field<AudioSource>(footsteps, "wetFoot");
            Assert.That(steps, Is.Not.Null, "a wet footstep source is played by walking the wet floor");
            Assert.That(steps.clip.name, Is.EqualTo("PuddleStep"));
            Assert.That(CampaignSaveTests.Field<AudioSource>(lure, "wetSplash"), Is.Null);

            yield return WalkTo(new Vector3(0f, .95f, -5.65f), true);
            Assert.That(EncounterState(), Is.EqualTo("Reveal"), "past the 802 threshold");
            var splash = CampaignSaveTests.Field<AudioSource>(lure, "wetSplash");
            Assert.That(splash, Is.Not.Null);
            Assert.That(splash.clip.name, Is.EqualTo("BucketSpill"));
            Assert.That(splash.isPlaying, Is.True);
            Assert.That(splash.spatialBlend, Is.EqualTo(1f));
            Assert.That(splash.transform.position.z, Is.EqualTo(-4.4f).Within(.15f));
            Assert.That(lamps.Select(l => l.intensity), Is.EqualTo(intensities));
            Assert.That(drone.isPlaying, Is.False);

            yield return Until(() => EncounterState() == "Grace", "wet recovery is available");
            yield return new WaitForSeconds(15f);
            Assert.That(EncounterState(), Is.EqualTo("Grace"));
            yield return WalkTo(CabinStandingPoint, true);
            yield return ClickAt(Control("SideRightClose"));
            yield return WaitState("Travelling");
            Assert.That(DoorOpen() || DoorMoving(), Is.False);
            Assert.That((bool)CampaignSaveTests.Get(shaft, "LandingInView"), Is.True);
            Assert.That(wet.gameObject.activeInHierarchy, Is.True, "the outgoing wet floor stays visible");
            yield return Until(() =>
            {
                if (!(bool)CampaignSaveTests.Get(shaft, "LandingInView")) return true;
                Assert.That(wet != null && wet.gameObject.activeInHierarchy, Is.True);
                return false;
            }, "the shaft covers the departing landing");
            yield return Until(() => wet == null, "wet floor is restored while the landing is occluded");
            yield return WaitState("Arrived");
            Assert.That(DisplayedFloor(), Is.EqualTo(8));
        }

        [UnityTest]
        public IEnumerator DaylightLure_DimsPast801AndAcrossGrace()
        {
            yield return BoardForDebugLure("lure_daylight");
            var corridor = GameObject.Find("HomeCorridor");
            var material = corridor.transform.Find("NightView").GetComponent<Renderer>().sharedMaterial;
            var fill = corridor.transform.Find("Exterior light 1").GetComponent<Light>();
            float fullSky = material.GetFloat("_Strength");
            float SkyDarkness() => 1f - Mathf.Sqrt(material.GetFloat("_Strength") / fullSky);
            var fullIntensity = fill.intensity;
            yield return WalkTo(new Vector3(0f, .95f, -1.5f), true);
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"));
            Assert.That(SkyDarkness(), Is.Zero, "the corridor is still bright before 801");
            yield return WalkTo(new Vector3(0f, .95f, -3.9f), true);
            float justPast801 = SkyDarkness();
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"));
            Assert.That(justPast801, Is.Positive);
            Assert.That(fill.intensity, Is.Positive.And.LessThan(fullIntensity));
            yield return WalkTo(new Vector3(0f, .95f, -5.10f), true);
            float before802 = SkyDarkness();
            float fillBefore802 = fill.intensity;
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"), "dimming does not trigger the reveal");
            Assert.That(before802, Is.GreaterThan(justPast801));
            yield return WalkTo(CabinStandingPoint, true);
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"));
            Assert.That(SkyDarkness(), Is.GreaterThan(before802),
                "dimming continues when returning to the lift");
            yield return WalkTo(new Vector3(0f, .95f, -5.65f), true);
            Assert.That(EncounterState(), Is.EqualTo("Reveal"));
            Assert.That(SkyDarkness(), Is.GreaterThanOrEqualTo(before802));
            yield return Until(() => EncounterState() == "Grace", "daylight grace starts");
            float early = fill.intensity;
            float progressAtGraceStart = SkyDarkness();
            Assert.That(progressAtGraceStart, Is.GreaterThanOrEqualTo(.6f));
            Assert.That(early, Is.Positive.And.LessThan(fillBefore802));
            yield return new WaitForSeconds(2f);
            Assert.That(EncounterState(), Is.EqualTo("Grace"));
            Assert.That(fill.intensity, Is.GreaterThan(0f).And.LessThan(early));
            Assert.That(SkyDarkness(), Is.GreaterThan(progressAtGraceStart).And.LessThan(1f));

            var run = Find("RunManager");
            yield return Until(() => (bool)CampaignSaveTests.Get(run, "Restarting"), "daylight grace expires");
            Assert.That(fill.intensity, Is.LessThan(fullIntensity * .01f));
            var fade = CampaignSaveTests.Field<Image>(run, "blackFadeImage");
            yield return Until(() => fade.color.a >= .999f, "daylight death reaches opaque black");
            Assert.That(Vector4.Distance(fade.color, Color.black), Is.LessThanOrEqualTo(.0011f));
        }

        [UnityTest]
        public IEnumerator OtherHome_KeepsDepartureViewAndPreparesBlackoutBehindShaft()
        {
            yield return BoardForDebugLure("other_home_5");
            Assert.That(DisplayedFloor(), Is.EqualTo(5));
            var shaft = Find("ShaftWindowPresentation");
            var corridor = GameObject.Find("HomeCorridor");
            var skyline = corridor.transform.Find("NightView").GetComponent<Renderer>();
            var normalMaterial = skyline.sharedMaterial;
            var next = AssetDatabase.LoadMainAssetAtPath("Assets/Data/lure_blackout.asset");
            var campaign = Find("HomecomingCampaign");
            CampaignSaveTests.Call(CampaignSaveTests.Field<object>(campaign, "upcoming"), "Enqueue", next);

            yield return ClickAt(Control("SideRightClose"));
            yield return WaitState("Travelling");
            Assert.That(DoorOpen() || DoorMoving(), Is.False);
            bool LandingVisible() => (bool)CampaignSaveTests.Get(shaft, "LandingInView");
            Assert.That(LandingVisible(), Is.True);
            yield return Until(() =>
            {
                if (!LandingVisible()) return true;
                Assert.That(OtherHomeShowing(), Is.True);
                Assert.That(skyline.sharedMaterial, Is.SameAs(normalMaterial));
                return false;
            }, "the departing fifth-floor windows clear");
            Assert.That(OtherHomeShowing(), Is.False);
            yield return Until(() => skyline.sharedMaterial != normalMaterial, "blackout prepares while the wall is visible");
            Assert.That(LandingVisible(), Is.False);
            Assert.That(DoorOpen() || DoorMoving(), Is.False);
            var showcase = corridor.transform.Find("805 Showcase");
            Assert.That(showcase.Find("Blackout dark interior").gameObject.activeInHierarchy, Is.True);
            Assert.That(showcase.Find("Void").GetComponent<Renderer>().enabled, Is.False);
            yield return Until(() => LandingVisible(), "the prepared eighth-floor view reaches the windows");
            Assert.That(skyline.sharedMaterial, Is.Not.SameAs(normalMaterial));
        }

        [UnityTest]
        public IEnumerator Blackout_AllFixturesAndDroneAreOffAfterReveal()
        {
            yield return BoardForDebugLure("lure_blackout");
            yield return WalkTo(new Vector3(0, .95f, -5.65f), true);
            yield return new WaitForSeconds(.4f);
            var lamps = GameObject.Find("HomeCorridor").GetComponentsInChildren<Light>()
                .Where(l => l.name.StartsWith("FixtureLight", StringComparison.Ordinal) || l.name == "Reflected fluorescent light").ToArray();
            Assert.That(lamps.Length, Is.GreaterThanOrEqualTo(3));
            Assert.That(lamps.All(l => !l.enabled && l.intensity == 0f), Is.True);
            Assert.That(CampaignSaveTests.Field<AudioSource>(Find("LureCorridorPresentation"), "drone").isPlaying, Is.False);
        }

        [UnityTest]
        public IEnumerator ThirdFloor_WaitWithoutDoorIsSafe()
        {
            yield return BoardForDebugLure("other_home_3");
            yield return WalkTo(new Vector3(0, .95f, -10.6f), true);
            yield return new WaitForSeconds(15f);
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"));
        }

        [UnityTest]
        public IEnumerator Daylight_StationaryPast801ExpiresInBlack()
        {
            yield return BoardForDebugLure("lure_daylight");
            yield return WalkTo(new Vector3(0, .95f, -3.9f), true);
            var run = Find("RunManager");
            var machine = Find("BeatStateMachine");
            float deadline = CampaignSaveTests.Field<float>(machine, "daylightDeadline");
            Assert.That(deadline - Time.time, Is.InRange(28f, 30f));
            yield return new WaitForSeconds(20f);
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"));
            yield return Until(() => (bool)CampaignSaveTests.Get(run, "Restarting"), "stationary daylight expires");
            Assert.That(Time.time, Is.EqualTo(deadline).Within(.15f));
            Assert.That(CampaignSaveTests.Get(machine, "DeathFadeColor"), Is.EqualTo(Color.black));
        }

        // An Editor MCP capture session can attach to the exact gameplay frames.
        public static event Action<string> DaylightCaptureFrame;

        [UnityTest] public IEnumerator Daylight_CloseBefore801DeadlineReleasesCabin() => VerifyLateDaylightClose(false);
        [UnityTest] public IEnumerator Daylight_CloseDuringGraceReleasesCabin() => VerifyLateDaylightClose(true);

        private IEnumerator VerifyLateDaylightClose(bool grace)
        {
            yield return BoardForDebugLure("lure_daylight");
            var machine = Find("BeatStateMachine");
            var floor = GameObject.Find("HomeCorridor").transform;
            var sky = floor.Find("NightView").GetComponent<Renderer>().sharedMaterial;
            var cover = floor.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "LampDiffuser0");
            var block = new MaterialPropertyBlock();
            cover.GetPropertyBlock(block);
            Assert.That(block.HasColor("_BaseColor"), Is.False, "daylight keeps the authored cover surface");
            Assert.That(block.GetColor("_EmissionColor").maxColorComponent, Is.Zero);
            if (!grace)
            {
                yield return WalkTo(new Vector3(0, .95f, -1.25f), true);
                yield return Aim(cover.bounds.center);
                DaylightCaptureFrame?.Invoke("23-daylight-ceiling");
            }
            yield return WalkTo(new Vector3(0, .95f, grace ? -5.65f : -3.9f), true);
            yield return WalkTo(CabinStandingPoint, true);
            yield return Aim(Control("SideRightClose"));
            var volume = floor.Find("昼の暗がり").GetComponent("Volume");
            float Weight() => CampaignSaveTests.Field<float>(volume, "weight");
            float deadline = CampaignSaveTests.Field<float>(machine, "daylightDeadline");
            if (grace)
                yield return Until(() => EncounterState() == "Grace" && Weight() > .72f, "late grace");
            else
                yield return Until(() => Time.time >= deadline - .8f, "last second of diagnosis", 34f);
            Assert.That(Weight(), Is.InRange(.7f, .99f));
            Assert.That(((Component)CampaignSaveTests.Get(Find("InteractionRaycaster"), "CurrentTarget")).name,
                Is.EqualTo("SideRightClose"));
            Press(mouse.leftButton, queueEventOnly: true);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return Until(DoorMoving, "accepted close begins");
            yield return Aim(new Vector3(0f, camera.transform.position.y, .10f));
            yield return Until(() => EncounterState() == "Resolve", "closed cabin survives");
            Assert.That(DoorMoving() || DoorOpen(), Is.False);
            if (!grace)
            {
                Assert.That(Time.time, Is.GreaterThan(deadline), "closing finished after the 801 deadline");
                DaylightCaptureFrame?.Invoke("24-daylight-late-close");
            }
            float atClose = Weight();
            float skyAtClose = sky.GetFloat("_Strength");
            Assert.That(atClose, Is.InRange(.65f, .99f));
            yield return new WaitForSeconds(.22f);
            Assert.That(Weight(), Is.Positive.And.LessThan(atClose), "the cabin filter fades away");
            Assert.That(sky.GetFloat("_Strength"), Is.EqualTo(skyAtClose).Within(.0001f), "the exterior stays dark");
            yield return new WaitForSeconds(.35f);
            Assert.That(Weight(), Is.Zero);
            yield return new WaitForSeconds(1.43f);
            if (!grace) DaylightCaptureFrame?.Invoke("25-daylight-late-close-2s");
            Assert.That(Weight(), Is.Zero);
            yield return WaitState("Arrived");
            Assert.That(DisplayedFloor(), Is.EqualTo(8));
        }

        [UnityTest]
        public IEnumerator Blackout_RecoveryRestoresFixturesCoversLightmapsAndVolumes()
        {
            yield return LoadSavedNight(4);
            var floor = fixtureScene.GetRootGameObjects().Single(g => g.name == "HomeCorridor");
            var lamps = floor.GetComponentsInChildren<Light>(true)
                .Where(l => l.name.StartsWith("FixtureLight", StringComparison.Ordinal) || l.name == "Reflected fluorescent light").ToArray();
            var covers = floor.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.name.StartsWith("LampDiffuser", StringComparison.Ordinal) || r.name == "Diffuser" && r.transform.parent.name == "HallLamp").ToArray();
            var block = new MaterialPropertyBlock();
            Color Surface(Renderer r, string property)
            {
                r.GetPropertyBlock(block);
                return block.HasColor(property) ? block.GetColor(property) : r.sharedMaterial.GetColor(property);
            }
            var lampState = lamps.Select(l => (l.enabled, l.intensity)).ToArray();
            var coverState = covers.Select(r => (Surface(r, "_BaseColor"), Surface(r, "_EmissionColor"))).ToArray();
            var maps = LightmapSettings.lightmaps.Select(m => m.lightmapColor).ToArray();
            var receivers = floor.GetComponentsInChildren<Renderer>(true).Where(r => r.lightmapIndex >= 0 && r.lightmapIndex < maps.Length).ToArray();
            var assignments = receivers.Select(r => (r.lightmapIndex, r.lightmapScaleOffset)).ToArray();
            var volumes = fixtureScene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Component>(true))
                .Where(c => c != null && c.GetType().FullName == "UnityEngine.Rendering.Volume").ToArray();
            var weights = volumes.Select(v => CampaignSaveTests.Field<float>(v, "weight")).ToArray();
            Assert.That(lamps.Length, Is.GreaterThanOrEqualTo(3));
            Assert.That(covers.Length, Is.GreaterThanOrEqualTo(3));
            Assert.That(receivers, Is.Not.Empty);
            Assert.That(volumes, Is.Not.Empty);
            yield return BoardSelectedLure("lure_blackout");
            yield return WalkTo(new Vector3(0, .95f, -5.65f), true);
            yield return Until(() => EncounterState() == "Grace", "blackout is fully revealed");
            Assert.That(lamps.All(l => !l.enabled && l.intensity == 0), Is.True);
            Assert.That(covers.All(r => Surface(r, "_EmissionColor").maxColorComponent == 0), Is.True);
            Assert.That(receivers.All(r => r.lightmapIndex == maps.Length), Is.True);
            yield return WalkTo(CabinStandingPoint, true);
            yield return ClickAt(Control("SideRightClose"));
            yield return WaitState("Arrived");
            Assert.That(lamps.Select(l => (l.enabled, l.intensity)), Is.EqualTo(lampState));
            Assert.That(covers.Select(r => (Surface(r, "_BaseColor"), Surface(r, "_EmissionColor"))), Is.EqualTo(coverState));
            Assert.That(receivers.Select(r => (r.lightmapIndex, r.lightmapScaleOffset)), Is.EqualTo(assignments));
            Assert.That(LightmapSettings.lightmaps.Select(m => m.lightmapColor), Is.EqualTo(maps));
            Assert.That(volumes.Select(v => CampaignSaveTests.Field<float>(v, "weight")), Is.EqualTo(weights));
            var filter = floor.transform.Find("昼の暗がり");
            if (filter != null) Assert.That(CampaignSaveTests.Field<float>(filter.GetComponent("Volume"), "weight"), Is.Zero);
        }

        [UnityTest]
        public IEnumerator Snow_Fatal805TurnsToWhite()
        {
            yield return BoardForDebugLure("lure_snow");
            yield return WalkTo(new Vector3(0, .95f, -10.7f), true);
            yield return ClickAt(Control("HomeDoor") + Vector3.right * .2f);
            var run = Find("RunManager");
            var presentation = Find("LureCorridorPresentation");
            var door = CampaignSaveTests.Field<Renderer>(presentation, "showcaseHomeVoid");
            yield return Until(() => CampaignSaveTests.Field<float>(presentation, "homeDoorAngle") > 87.95f, "snow door opens");
            Assert.That(door.isVisible, Is.True);
            var opening = door.bounds.center;
            opening.y = CampaignSaveTests.Field<GameObject>(presentation, "showcaseHomeFacade").transform.position.y + 1.45f;
            Assert.That(Vector3.Angle(camera.transform.forward, opening - camera.transform.position), Is.LessThan(1f));
            yield return Until(() => (bool)CampaignSaveTests.Get(run, "Restarting"), "snow 805 starts the white fade");
            Assert.That(CampaignSaveTests.Get(Find("BeatStateMachine"), "DeathFadeColor"), Is.EqualTo(Color.white));
        }

        [UnityTest]
        public IEnumerator Snow_GraceExpiryAndDeathFadeTiming()
        {
            yield return BoardForDebugLure("lure_snow");
            yield return WalkTo(new Vector3(0, .95f, -5.65f), true);
            var run = Find("RunManager");
            yield return Until(() => (bool)CampaignSaveTests.Get(run, "Restarting"), "snow grace expires");
            var fade = CampaignSaveTests.Field<Image>(run, "blackFadeImage");
            Assert.That(fade.color.r, Is.EqualTo(1f));
            Assert.That(CampaignSaveTests.Field<float>(run, "deathFadeOutSeconds"), Is.EqualTo(1.125f));
            Assert.That(CampaignSaveTests.Field<float>(run, "deathBlackHoldSeconds"), Is.EqualTo(.75f));
            Assert.That(CampaignSaveTests.Field<float>(run, "deathFadeInSeconds"), Is.EqualTo(1.125f));
        }

        private IEnumerator BoardForDebugLure(string variant)
        {
            yield return LoadSavedNight(4);
            yield return BoardSelectedLure(variant);
        }

        private IEnumerator BoardSelectedLure(string variant)
        {
            var beat = AssetDatabase.LoadMainAssetAtPath("Assets/Data/" + variant + ".asset");
            Assert.That(beat, Is.Not.Null);
            CampaignSaveTests.Call(Find("HomecomingCampaign"), "ConfigureAnomalyDebug", beat, 4);
            yield return BoardFromHall();
            yield return Until(() => EncounterState() == "Diagnosis", "selected fake eighth floor opens", 45f);
        }

        [UnityTest]
        public IEnumerator ShowcaseDraw_UsesTheScenePoolsAlongsideBothRequiredPairs()
        {
            yield return LoadSavedNight(4);
            var campaign = Find("HomecomingCampaign");
            using var setup = new SerializedObject(campaign);
            var night = setup.FindProperty("nights").GetArrayElementAtIndex(4);
            var firstStop = night.FindPropertyRelative("firstEntrapment").objectReferenceValue;
            var laterStop = night.FindPropertyRelative("laterEntrapment").objectReferenceValue;
            var pairs = night.FindPropertyRelative("confusablePairs");
            Assert.That(pairs.arraySize, Is.EqualTo(2));
            var worlds = PoolEntries(setup.FindProperty("showcases"));
            var homes = PoolEntries(setup.FindProperty("otherHomes"));
            var ordinary = AssetDatabase.LoadMainAssetAtPath("Assets/Data/lure.asset");
            night.FindPropertyRelative("otherHomeChance").floatValue = 1;
            setup.FindProperty("showcaseChance").floatValue = 1;
            var together = new bool[pairs.arraySize];
            for (int pairIndex = 0; pairIndex < pairs.arraySize; pairIndex++)
            {
                for (int i = 0; i < pairs.arraySize; i++)
                    pairs.GetArrayElementAtIndex(i).FindPropertyRelative("weight").floatValue = i == pairIndex ? 1 : 0;
                var required = PoolEntries(pairs.GetArrayElementAtIndex(pairIndex).FindPropertyRelative("requiredVariants"));
                foreach (string field in new[] { "showcases", "otherHomes" })
                {
                    var pool = setup.FindProperty(field);
                    var valid = field == "showcases" ? worlds : homes;
                    pool.arraySize = valid.Length + 2;
                    pool.GetArrayElementAtIndex(0).objectReferenceValue = null;
                    pool.GetArrayElementAtIndex(1).objectReferenceValue = ordinary;
                    for (int i = 0; i < valid.Length; i++) pool.GetArrayElementAtIndex(i + 2).objectReferenceValue = valid[i];
                }
                setup.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(CampaignSaveTests.Get(campaign, "BenchmarkOtherHome"), Is.SameAs(homes[0]));
                Assert.That(CampaignSaveTests.Call(campaign, "BenchmarkShowcase", GameAccess.Enum("ShowcaseWorld", "None")), Is.Null);
                foreach (var world in worlds)
                    Assert.That(CampaignSaveTests.Call(campaign, "BenchmarkShowcase", CampaignSaveTests.Get(world, "Showcase")), Is.SameAs(world));

                for (int attempt = 0; attempt < 64; attempt++)
                {
                    CampaignSaveTests.Call(campaign, "StartAttempt");
                    var plan = CampaignSaveTests.Field<IEnumerable>(campaign, "upcoming").Cast<Object>().ToArray();
                    Assert.That(plan, Has.Length.EqualTo(StoryInt(campaign, "HomeRide") - 1));
                    Assert.That(plan, Has.None.Null);
                    Assert.That(plan[0], Is.SameAs(firstStop));
                    foreach (var beat in required.Append(laterStop))
                        Assert.That(plan.Count(b => b == beat), Is.EqualTo(1));
                    for (int i = 1; i < plan.Length; i++)
                        Assert.That(CampaignSaveTests.Get(plan[i], "Category"), Is.Not.EqualTo(CampaignSaveTests.Get(plan[i - 1], "Category")));
                    int worldCount = plan.Count(worlds.Contains);
                    int homeCount = plan.Count(homes.Contains);
                    Assert.That(worldCount, Is.LessThanOrEqualTo(1));
                    Assert.That(homeCount, Is.LessThanOrEqualTo(1));
                    if (worldCount == 1 && homeCount == 1) together[pairIndex] = true;
                }
            }
            Assert.That(together, Is.EqualTo(new[] { true, true }));

            foreach (string field in new[] { "showcases", "otherHomes" }) setup.FindProperty(field).arraySize = 2;
            setup.ApplyModifiedPropertiesWithoutUndo();
            CampaignSaveTests.Call(campaign, "StartAttempt");
            Assert.That(CampaignSaveTests.Get(campaign, "BenchmarkOtherHome"), Is.Null);
            Assert.That(CampaignSaveTests.Call(campaign, "BenchmarkShowcase", GameAccess.Enum("ShowcaseWorld", "Snow")), Is.Null);
            Assert.That(CampaignSaveTests.Field<IEnumerable>(campaign, "upcoming").Cast<Object>(), Has.None.Null);
        }

        private static Object[] PoolEntries(SerializedProperty pool) =>
            Enumerable.Range(0, pool.arraySize).Select(i => pool.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();

        private IEnumerator ShowcaseJourney(string variant, bool crossBoundary, bool dies = false, bool chain = false,
            bool fatalDoor = false, bool retryToClear = false)
        {
            yield return LoadSavedNight(4);
            var campaign = Find("HomecomingCampaign");
            using (var setup = new SerializedObject(campaign))
            {
                var night = setup.FindProperty("nights").GetArrayElementAtIndex(4);
                night.FindPropertyRelative("homeRideRange").vector2IntValue = new Vector2Int(2, 2);
                night.FindPropertyRelative("firstEntrapment").objectReferenceValue = null;
                night.FindPropertyRelative("lureFollowUp").objectReferenceValue =
                    chain ? AssetDatabase.LoadMainAssetAtPath("Assets/Data/overload_wet.asset") : null;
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
            static (Texture2D color, Texture2D directional, Texture2D shadowMask)[] LightmapTextures() =>
                LightmapSettings.lightmaps.Select(m => (m.lightmapColor, m.lightmapDir, m.shadowMask)).ToArray();
            var originalMaps = LightmapTextures();
            var receivers = floor.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.lightmapIndex >= 0 && r.lightmapIndex < originalMaps.Length).ToArray();
            var indices = receivers.Select(r => r.lightmapIndex).ToArray();
            var offsets = receivers.Select(r => r.lightmapScaleOffset).ToArray();
            Assert.That(receivers.Length, Is.GreaterThan(0));
            bool spillEnabled = spill.enabled;
            void AssertShowcaseLighting()
            {
                Assert.That(LightmapSettings.lightmaps.Length, Is.EqualTo(originalMaps.Length + 1));
                Assert.That(LightmapSettings.lightmaps.Last().lightmapColor.width, Is.EqualTo(1));
                Assert.That(receivers.All(r => r.lightmapIndex == originalMaps.Length), Is.True);
                Assert.That(skyline.sharedMaterial, Is.Not.SameAs(originalSkylineMaterial));
            }
            void AssertRestoredLighting()
            {
                Assert.That(nightView.gameObject.activeSelf, Is.EqualTo(originalActive));
                Assert.That(skyline.sharedMaterial, Is.SameAs(originalSkylineMaterial));
                var snow = floor.Find("ShowcaseSnow");
                Assert.That(snow != null && snow.gameObject.activeSelf, Is.False);
                Assert.That(spill.enabled, Is.EqualTo(spillEnabled));
                Assert.That(receivers.Select(r => r.lightmapIndex), Is.EqualTo(indices));
                Assert.That(receivers.Select(r => r.lightmapScaleOffset), Is.EqualTo(offsets));
                Assert.That(lamps.Select(l => l.intensity), Is.EqualTo(intensities));
                Assert.That(lamps.Select(l => l.enabled), Is.EqualTo(enabledLamps));
                Assert.That(LightmapTextures(), Is.EqualTo(originalMaps));
                Assert.That(floor.GetComponentsInChildren<Light>(true)
                    .Any(l => l.name.StartsWith("Exterior light ", StringComparison.Ordinal) && l.enabled), Is.False);
            }
            yield return BoardFromHall();
            yield return Until(() => LightmapSettings.lightmaps.Length > originalMaps.Length,
                "the showcase lightmap is installed before the doors open", 45);
            Assert.That(DoorOpen(), Is.False);
            AssertShowcaseLighting();
            if (variant == "lure_daylight") Assert.That(lamps.All(l => !l.enabled), Is.True);
            yield return Until(() => EncounterState() == "Diagnosis", "doors open at the false eighth floor", 30f);
            Assert.That(DisplayedFloor(), Is.EqualTo(8));
            Assert.That(DoorOpen(), Is.True);
            var presentation = Find("LureCorridorPresentation");
            Assert.That((bool)CampaignSaveTests.Get(presentation, "IsRevealing"), Is.False);
            var beat = CampaignSaveTests.Field<object>(Find("BeatStateMachine"), "currentBeat");
            Assert.That((bool)CampaignSaveTests.Get(beat, "LureCueVisibleOnOpening"), Is.True);
            if (fatalDoor)
            {
                yield return VerifyFatalHomeDoor(variant == "lure_daylight", crossBoundary, floor, retryToClear);
                AssertRestoredLighting();
                if (retryToClear)
                {
                    yield return null;
                    Assert.That(Flag("IsPaused"), Is.True, "Focus loss pauses only after the locked death presentation finishes.");
                    yield return Escape();
                    using var settings = new SerializedObject(campaign);
                    settings.FindProperty("nights").GetArrayElementAtIndex(4).FindPropertyRelative("homeRideRange")
                        .vector2IntValue = Vector2Int.one;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    yield return BoardFromHall();
                    yield return WaitState("Arrived");
                    yield return WalkTo(new Vector3(0, .95f, -10.7f));
                    yield return ClickAt(Control("HomeDoor"));
                    var fade = CampaignSaveTests.Field<Image>(Find("RunManager"), "blackFadeImage");
                    Assert.That(fade.gameObject.activeInHierarchy, Is.True);
                    Assert.That(fade.color, Is.EqualTo(new Color(0, 0, 0, fade.color.a)));
                    yield return Until(() => Flag("IsComplete"), "same night clears after the white death fade");
                    Assert.That(fade.color, Is.EqualTo(Color.black));
                }
                yield break;
            }
            float grace = (float)CampaignSaveTests.Get(beat, "GraceSeconds");
            float crossed = 0;
            float stepLimit = Time.maximumDeltaTime;
            float fixedStep = Time.fixedDeltaTime;
            if (crossBoundary)
            {
                Time.fixedDeltaTime = Mathf.Min(Time.fixedDeltaTime, RecoveryMeasurementStep);
                Time.maximumDeltaTime = Mathf.Min(Time.maximumDeltaTime, RecoveryMeasurementStep);
                yield return WalkTo(new Vector3(0, .95f, -5.65f), true);
                Assert.That(EncounterState(), Is.EqualTo("Reveal"));
                Assert.That((bool)CampaignSaveTests.Get(presentation, "IsRevealing"), Is.True);
                crossed = Time.time;
                if (!dies)
                {
                    yield return WalkTo(CabinStandingPoint, true);
                    yield return Until(() => EncounterState() == "Grace", "recovery becomes available");
                }
                Assert.That(grace, Is.EqualTo(7).Within(.001f));
            }
            if (dies)
            {
                var run = Find("RunManager");
                var fade = CampaignSaveTests.Field<Image>(run, "blackFadeImage");
                bool Restarting() => CampaignSaveTests.Field<bool>(run, "deathRestartInProgress");
                yield return Until(Restarting, "showcase grace expires after crossing 802");
                var intensitiesAtDeath = lamps.Select(l => l.intensity).ToArray();
                var exterior = skyline.sharedMaterial;
                string skyProperty = variant == "lure_daylight" ? "_Strength" : "_Escalation";
                float escalationAtDeath = exterior.GetFloat(skyProperty);
                if (variant == "lure_daylight") Assert.That(escalationAtDeath, Is.Zero);
                else Assert.That(escalationAtDeath, Is.Positive);
                yield return Until(() =>
                {
                    AssertShowcaseLighting();
                    Assert.That(skyline.sharedMaterial, Is.SameAs(exterior));
                    Assert.That(exterior.GetFloat(skyProperty), Is.EqualTo(escalationAtDeath));
                    Assert.That(lamps.Select(l => l.intensity), Is.EqualTo(intensitiesAtDeath));
                    return fade.color.a >= .999f;
                }, "the escalated showcase is held until the death fade is opaque", 4f);
                yield return Until(() => State == "WaitingForCall" && !Restarting(), "death restarts the night");
                AssertRestoredLighting();
                Assert.That(CampaignSaveTests.Field<int>(Progress, "deaths"), Is.EqualTo(1));
                Time.maximumDeltaTime = stepLimit;
                Time.fixedDeltaTime = fixedStep;

                using (var setup = new SerializedObject(campaign))
                {
                    var night = setup.FindProperty("nights").GetArrayElementAtIndex(4);
                    night.FindPropertyRelative("homeRideRange").vector2IntValue = Vector2Int.one;
                    setup.ApplyModifiedPropertiesWithoutUndo();
                }
                yield return BoardFromHall();
                yield return WaitState("Arrived");
                Assert.That(DisplayedFloor(), Is.EqualTo(8));
                AssertRestoredLighting();
                yield break;
            }
            yield return Aim(Control("SideRightClose"));
            Assert.That(((Component)CampaignSaveTests.Get(Find("InteractionRaycaster"), "CurrentTarget")).name, Is.EqualTo("SideRightClose"));
            Press(mouse.leftButton, queueEventOnly: true);
            Release(mouse.leftButton, queueEventOnly: true);
            if (chain)
            {
                yield return Until(() => OverloadCue() && DoorOpen() && !DoorMoving(), "the showcase starts the wet overload chain");
                AssertShowcaseLighting();
                Assert.That(CampaignSaveTests.Field<bool>(campaign, "usedLureFollowUp"), Is.True);
                yield return CompleteOverloadHold("SideRightOpen");
                yield return Until(() => skyline.sharedMaterial == originalSkylineMaterial, "closed windows clear the chain landing");
                AssertRestoredLighting();
                yield return WaitState("Arrived");
                AssertRestoredLighting();
                yield break;
            }
            yield return Until(() => EncounterState() == "Resolve", "the fully closed doors resolve the encounter");
            Assert.That(DoorOpen() || DoorMoving(), Is.False);
            if (crossBoundary)
            {
                float margin = grace - (Time.time - crossed);
                TestContext.WriteLine(FormattableString.Invariant($"{variant}: 802 to fully closed {Time.time - crossed:F2}s, margin {margin:F2}s."));
                Assert.That(margin, Is.GreaterThanOrEqualTo(1f));
                Time.maximumDeltaTime = stepLimit;
                Time.fixedDeltaTime = fixedStep;
            }
            yield return WaitState("Arrived");
            Assert.That(DisplayedFloor(), Is.EqualTo(8));
            AssertRestoredLighting();
        }

        private IEnumerator VerifyFatalHomeDoor(bool daylight, bool grace, Transform corridor, bool loseFocus)
        {
            var replacement = corridor.Find("805 Showcase");
            var hinge = replacement.Find("Hinge");
            var normalDoor = corridor.Find("HomeDoor");
            Assert.That(replacement.gameObject.activeSelf, Is.EqualTo(!daylight));
            if (!daylight) Assert.That(Quaternion.Angle(hinge.localRotation, Quaternion.identity), Is.EqualTo(11).Within(.05f));

            if (!grace)
            {
                // Give the synthetic input time to reach 805 from the earlier 802 threshold during Reveal.
                var activeBeat = CampaignSaveTests.Field<Object>(Find("BeatStateMachine"), "currentBeat");
                using var settings = new SerializedObject(activeBeat);
                settings.FindProperty("revealSeconds").floatValue = 3f;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            yield return WalkTo(new Vector3(0, .95f, -5.65f), true);
            Assert.That(EncounterState(), Is.EqualTo("Reveal"), "Crossing 802 starts the reveal");
            if (grace) yield return Until(() => EncounterState() == "Grace", "802 starts grace");
            yield return WalkTo(new Vector3(0, .95f, -10.7f), true);
            var target = daylight ? normalDoor : hinge.Find("MovingHomeDoor");
            if (daylight) yield return Aim(target.GetComponent<Collider>().bounds.center);
            else
            {
                yield return VerifyHomeDoorMarker(target.name);
                if (!grace) yield return CapturePolish("blackout-805-marker.png");
            }
            var ray = Find("InteractionRaycaster");
            Assert.That(((Component)CampaignSaveTests.Get(ray, "CurrentTarget")).transform, Is.EqualTo(target));
            Assert.That(EncounterState(), Is.EqualTo(grace ? "Grace" : "Reveal"));

            var run = Find("RunManager");
            var fade = CampaignSaveTests.Field<Image>(run, "blackFadeImage");
            float clicked = Time.time;
            Press(mouse.leftButton, queueEventOnly: true);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => replacement.gameObject.activeSelf && EncounterState() == "Committed", "805 starts the death presentation");
            if (loseFocus)
            {
                // Simulate the engine's focus event while the fixture keeps control of input.
                var ignoreFocus = DemoTestField("IgnoreFocusForTests");
                ignoreFocus.SetValue(null, false);
                try { CampaignSaveTests.Call(demo, "OnApplicationFocus", false); }
                finally { ignoreFocus.SetValue(null, true); }
                Assert.That(Flag("IsPaused"), Is.False);
            }
            var origin = player.position;
            Press(keyboard.wKey, queueEventOnly: true);
            yield return Until(() => Quaternion.Angle(hinge.localRotation, Quaternion.identity) > 87.9f, "805 opens before the fade");
            Assert.That(Time.time - clicked, Is.InRange(.78f, 1.08f));
            Assert.That(fade.gameObject.activeSelf, Is.False);
            Assert.That(player.position, Is.EqualTo(origin));
            Release(keyboard.wKey, queueEventOnly: true);
            yield return Until(() => fade.gameObject.activeSelf, "805 fades after the opening");
            Assert.That(Time.time - clicked, Is.InRange(1.41f, 1.72f));
            Assert.That(fade.color.r, Is.EqualTo(daylight ? 1 : 0));
            Assert.That(fade.color.g, Is.EqualTo(fade.color.r));
            Assert.That(fade.color.b, Is.EqualTo(fade.color.r));
            yield return Until(() => State == "WaitingForCall" && !fade.gameObject.activeSelf, "805 death restarts the same night in the hall");
            Assert.That(StoryInt(Find("HomecomingCampaign"), "CurrentNight"), Is.EqualTo(4));
            Assert.That(replacement.gameObject.activeSelf, Is.False);
            Assert.That(normalDoor.gameObject.activeSelf, Is.True);
        }
    }
}
#endif
