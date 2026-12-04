#if UNITY_EDITOR
using System.Collections;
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
        private static void Play005Shot(string file)
        {
            if (SessionState.GetBool("PLAY-005.Capture", false))
                CaptureGameView(file, "artifacts/orchestra/PLAY-005/captures");
        }

        private static bool CaptureReview => SessionState.GetBool("PLAY-005.ReviewCapture", false);
        private static void ReviewShot(string file)
        {
            if (CaptureReview) CaptureGameView("fix-" + file, "artifacts/orchestra/PLAY-005/captures");
        }

        [UnityTest] public IEnumerator Pillar_CabinCallStartsColumnsAndClosingSurvives() => CabinMistake(true);
        [UnityTest] public IEnumerator Pillar_CabinEmergencyStartsColumnsAndCrushesOnDeadline() => CabinMistake(false);

        private IEnumerator CabinMistake(bool escape)
        {
            yield return BoardForDebugLure("lure");
            var pillar = Find("PillarBlockade");
            var run = Find("RunManager");
            var fade = CampaignSaveTests.Field<Image>(run, "blackFadeImage");
            int Count() => CampaignSaveTests.Field<int>(pillar, "placed");
            var deaths = CampaignSaveTests.Field<int>(Progress, "deaths");
            yield return ClickAt(Control(escape ? "Intercom" : "SideRightEmergency"));
            yield return Until(() => EncounterState() == "Grace", "the incorrect cabin input reveals the pillar");
            float first = CampaignSaveTests.Field<float>(pillar, "firstAt");
            Assert.That(first - Time.time, Is.InRange(.80f,1f));
            yield return Aim(new Vector3(0,1.35f,-4.8f));
            yield return Until(() => Count() == 1, "impact outside the open cabin", 2f);
            Assert.That(Time.time - first, Is.InRange(-.005f,.16f));
            var column = pillar.transform.Find("帰り道の柱1");
            Assert.That(column.position.z, Is.LessThan(-2f));
            Assert.That(player.position.z, Is.GreaterThan(0));
            Assert.That(CampaignSaveTests.Field<AudioSource>(pillar, "speaker").isPlaying, Is.True);
            if (escape)
            {
                ReviewShot("pillar-from-cabin.png");
                yield return ClickAt(Control("SideRightClose"));
                yield return Until(() => !DoorOpen() && !DoorMoving(), "shut the cabin before the crush");
                yield return Until(() => pillar == null || Count() == 0, "pillars removed after escape");
                yield return WaitState("Travelling");
                Assert.That(CampaignSaveTests.Field<int>(Progress, "deaths"), Is.EqualTo(deaths));
                yield break;
            }
            yield return ClickAt(Control("Intercom"));
            Assert.That(CampaignSaveTests.Field<float>(pillar, "firstAt"), Is.EqualTo(first));
            yield return Until(() =>
            {
                Assert.That(fade.gameObject.activeSelf, Is.False);
                return Count() == 4;
            }, "the blockade completes before death", 12f);
            Assert.That(Time.time - first, Is.InRange(9.99f,10.16f));
            yield return Until(() => fade.gameObject.activeSelf, "instant crush one second later", 2f);
            Assert.That(fade.color, Is.EqualTo(Color.black));
            Assert.That(Time.time - first, Is.InRange(10.99f,11.16f));
            yield return Until(() => State == "WaitingForCall" && !fade.gameObject.activeSelf, "retry from the hall");
            Assert.That(CampaignSaveTests.Field<int>(Progress, "deaths"), Is.EqualTo(deaths+1));
        }

        [UnityTest] public IEnumerator Pillar_ThreeColumnsLeaveAWalkableLaneToTheCabin()
        {
            yield return BoardForDebugLure("lure");
            var pillar = Find("PillarBlockade");
            var body = player.GetComponent<CharacterController>();
            int Count() => CampaignSaveTests.Field<int>(pillar, "placed");
            yield return WalkTo(new Vector3(-.30f,.95f,-5.8f),true);
            yield return WalkTo(new Vector3(-.30f,.95f,-6.68f),true);
            yield return WalkTo(new Vector3(-.14f,.95f,-5.52f),true);
            yield return WalkTo(new Vector3(.32f,.95f,-5.03f),true);
            yield return Until(() => Count()==3, "third column narrows the lane", 9f);
            var obstacle = pillar.transform.Find("帰り道の柱3").GetComponent<BoxCollider>().bounds;
            Assert.That(.73f-obstacle.max.x, Is.EqualTo(.76f).Within(.01f));
            Assert.That(body.bounds.max.z, Is.LessThan(obstacle.min.z));
            yield return WalkTo(new Vector3(.32f,.95f,-1.5f),true);
            Assert.That(Count(), Is.EqualTo(3));
            Assert.That(body.bounds.min.z, Is.GreaterThan(obstacle.max.z));
        }

        [UnityTest] public IEnumerator Pillar_FixedClockLocks805ThenCrushes() => PillarWalk(false);
        [UnityTest] public IEnumerator Pillar_ReturnThroughGapAndCloseClearsColumns() => PillarWalk(true);

        private IEnumerator PillarWalk(bool escape)
        {
            yield return BoardForDebugLure("lure");
            var pillar = Find("PillarBlockade");
            int Count() => CampaignSaveTests.Field<int>(pillar,"placed");
            yield return WalkTo(new Vector3(-.30f,.95f,-5.8f),true);
            yield return new WaitForSeconds(1.1f);
            Assert.That(EncounterState(), Is.EqualTo("Diagnosis"));
            Assert.That(Count(), Is.Zero);
            yield return WalkTo(new Vector3(-.30f,.95f,-6.68f),true);
            float first = CampaignSaveTests.Field<float>(pillar,"firstAt");
            Assert.That(first - Time.time, Is.InRange(.55f,1f));
            yield return Aim(new Vector3(.2f,1.3f,-3f));
            yield return Until(() => Count()==1, "first impact");
            Assert.That(Time.time-first, Is.InRange(-.005f,.15f));
            if (!escape) Play005Shot("01-pillar-first.png");
            if (escape)
            {
                yield return WalkTo(new Vector3(-.14f,.95f,-5.52f),true);
                yield return WalkTo(new Vector3(.18f,.95f,-4.96f),true);
                yield return WalkTo(new Vector3(.18f,.95f,-3f),true);
                yield return WalkTo(CabinStandingPoint,true);
                yield return ClickAt(Control("SideRightClose"));
                yield return Until(() => !DoorMoving() && !DoorOpen(), "recovery closes the lift");
                yield return Until(() => pillar == null || Count()==0, "columns cleared after recovery");
                yield return WaitState("Travelling");
                yield break;
            }
            yield return WalkTo(new Vector3(-.16f,.95f,-10.65f),true);
            yield return ClickAt(Control("HomeDoor"));
            Assert.That(UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
                .Any(s => s.clip != null && s.clip.name == "LockedHandle" && s.isPlaying), Is.True);
            Assert.That(EncounterState(), Is.EqualTo("Grace"));
            Assert.That(OtherHomeShowing(), Is.False);
            yield return Aim(new Vector3(0,1.2f,-3.8f));
            yield return Until(() => Count()==2, "second impact");
            Play005Shot("02-pillar-half.png");
            var fade=CampaignSaveTests.Field<Image>(Find("RunManager"),"blackFadeImage");
            while (Count()<4)
            {
                foreach (var c in pillar.GetComponentsInChildren<BoxCollider>().Where(c=>c.name.StartsWith("帰り道の柱")))
                    Assert.That(.73f - c.bounds.max.x, Is.GreaterThan(.60f), "passable lane on the apartment side");
                Assert.That(fade.gameObject.activeSelf, Is.False);
                yield return null;
            }
            Assert.That(Time.time-first, Is.InRange(9.99f,10.16f));
            var seal = pillar.transform.Find("帰り道の柱4").GetComponent<BoxCollider>().bounds;
            var partners = pillar.GetComponentsInChildren<BoxCollider>().Where(c=>c.name!="帰り道の柱4" &&
                Mathf.Abs(c.bounds.center.z - seal.center.z)<.01f).ToArray();
            Assert.That(partners, Has.Length.EqualTo(1));
            Assert.That(partners[0].bounds.min.x,Is.LessThanOrEqualTo(-.729f));
            Assert.That(seal.min.x,Is.EqualTo(partners[0].bounds.max.x).Within(.001f));
            Assert.That(seal.max.x,Is.GreaterThanOrEqualTo(.73f));
            Play005Shot("03-pillar-sealed.png");
            yield return Until(() => fade.gameObject.activeSelf,"instant crush");
            Assert.That(Time.time-first, Is.InRange(10.99f,11.18f));
            Assert.That(fade.color, Is.EqualTo(Color.black));
            yield return Until(() => State=="WaitingForCall" && !fade.gameObject.activeSelf,"ordinary death restart");
            Assert.That(Find("PillarBlockade"), Is.Null);
        }

        private static void Fix2Shot(string file)
        {
            if (SessionState.GetBool("PLAY-005.Fix2Capture", false))
                CaptureGameView("fix2-" + file + ".png", "artifacts/orchestra/PLAY-005/captures");
        }

        [UnityTest] public IEnumerator OtherHome_305DecayThenBlackDeathAtHallSpawn() => VerifyAbandonedDeath(true);
        [UnityTest] public IEnumerator OtherHome_505DecayThenBlackDeathAtHallSpawn() => VerifyAbandonedDeath(false);

        private IEnumerator VerifyAbandonedDeath(bool inviting)
        {
            string room = inviting ? "305" : "505";
            yield return BoardForDebugLure(inviting ? "other_home_3" : "other_home_5");
            var set = Find("OtherHomePresentation");
            var decay = CampaignSaveTests.Field<GameObject>(set, "decay");
            var portal = CampaignSaveTests.Field<Renderer>(set, "hallView");
            var lamp = CampaignSaveTests.Field<Light>(set, "warmLight");
            var hinge = CampaignSaveTests.Field<Transform>(Find("DoorwayReturn"), "hinge");
            var foot = Find("ApartmentFootsteps");
            var run = Find("RunManager");
            var fade = CampaignSaveTests.Field<Image>(run, "blackFadeImage");
            var start = CampaignSaveTests.Field<Vector3>(journey, "nightStartPosition");
            int deaths = CampaignSaveTests.Field<int>(Progress, "deaths");
            yield return WalkTo(new Vector3(0, .95f, -10.55f), true);
            if (inviting)
            {
                yield return Until(() => CampaignSaveTests.Field<float>(set, "angle") > 8f, "warm invitation");
                Assert.That(lamp.intensity, Is.Positive);
            }
            else
            {
                yield return ClickAt(Control("MovingHomeDoor"));
                yield return Until(() => EncounterState() == "Grace", "the first click rattles the lock");
                Assert.That(CampaignSaveTests.Field<float>(set, "angle"), Is.Zero);
                Assert.That(CampaignSaveTests.Field<AudioSource>(set, "doorImpact").clip.name, Is.EqualTo("ForcedLatch"));
            }
            Assert.That(decay.activeInHierarchy || portal.gameObject.activeInHierarchy, Is.False);
            yield return ClickAt(Control("MovingHomeDoor"));
            Assert.That(lamp.intensity, Is.Zero);
            Assert.That(decay.activeInHierarchy, Is.True, "the room changes on contact");
            yield return Until(() => decay.activeInHierarchy && CampaignSaveTests.Field<float>(set, "angle") == 88f, "abandoned entrance visible");
            Assert.That(portal.gameObject.activeInHierarchy, Is.False);
            Vector3 origin = player.position;
            float visibleAt = Time.time;
            Fix2Shot(room + "-decay");
            yield return Until(() =>
            {
                Assert.That(fade.gameObject.activeSelf, Is.False);
                Assert.That((bool)CampaignSaveTests.Get(foot, "GuidedWalk"), Is.False);
                Assert.That(Vector3.Distance(player.position, origin), Is.LessThan(.025f));
                return Time.time >= visibleAt + .82f;
            }, "the player stays outside to see the room");
            Fix2Shot(room + "-before-dark");
            yield return Until(() => fade.gameObject.activeSelf, "normal death fade begins");
            Assert.That(Time.time - visibleAt, Is.EqualTo(1f).Within(.16f));
            Assert.That(fade.color.a, Is.LessThan(1f));
            Assert.That(fade.color.r + fade.color.g + fade.color.b, Is.Zero);
            Assert.That((bool)CampaignSaveTests.Get(run, "SilencesDeathAudio"), Is.True);
            yield return Until(() => fade.color.a >= .999f, "black hold");
            Assert.That(Vector3.Distance(player.position, origin), Is.LessThan(.025f));
            yield return Until(() =>
            {
                Assert.That(hinge.localRotation, Is.EqualTo(Quaternion.identity));
                Assert.That((bool)CampaignSaveTests.Get(foot, "GuidedWalk"), Is.False);
                return State == "WaitingForCall" && !fade.gameObject.activeSelf;
            }, "normal hall restart after fade-in");
            Assert.That(Vector3.Distance(player.position, start), Is.LessThan(.15f));
            Assert.That(CampaignSaveTests.Field<int>(Progress, "deaths"), Is.EqualTo(deaths + 1));
        }

        [UnityTest] public IEnumerator Return_Wet805OpensOntoHallAndCrossesWithoutFade()
        {
            Time.maximumDeltaTime = .02f;
            yield return BoardForDebugLure("lure_wet");
            var set = Find("OtherHomePresentation");
            var route = Find("DoorwayReturn");
            var threshold = CampaignSaveTests.Field<Transform>(route, "threshold");
            var hall = CampaignSaveTests.Field<Transform>(route, "hallDoor");
            var hinge = CampaignSaveTests.Field<Transform>(route, "hinge");
            var elevator = CampaignSaveTests.Field<Transform>(route, "elevator");
            var decay = CampaignSaveTests.Field<GameObject>(set, "decay");
            var genkan = CampaignSaveTests.Field<GameObject>(set, "genkan");
            var portal = CampaignSaveTests.Field<Renderer>(set, "hallView");
            var run = Find("RunManager");
            var fade = CampaignSaveTests.Field<Image>(run, "blackFadeImage");
            int deaths = CampaignSaveTests.Field<int>(Progress, "deaths");
            int night = CampaignSaveTests.Field<int>(Progress, "night");
            yield return WalkTo(new Vector3(0, .95f, -10.55f), true);
            yield return Until(() => EncounterState() == "Grace", "wet floor grace");
            yield return ClickAt(Control("HomeDoor"));
            yield return Until(() => CampaignSaveTests.Field<float>(set, "angle") >= 88f, "805 opens");
            Assert.That(portal.enabled && portal.gameObject.activeInHierarchy, Is.True);
            Assert.That(portal.sharedMaterial.GetTexture("_HallFaces").name, Is.EqualTo("WetDoorHall"));
            var view = new MaterialPropertyBlock();
            portal.GetPropertyBlock(view);
            Assert.That(view.GetFloat("_MailNight"), Is.EqualTo(night));
            Assert.That(portal.sharedMaterial.GetTexture("_HallMail").name, Is.EqualTo("WetDoorHallMail"));
            Assert.That(genkan.activeInHierarchy || decay.activeInHierarchy, Is.False);
            Fix2Shot("wet805-open");
            bool approached = false;
            Vector3 mapped = default;
            Quaternion rotation = default;
            double last = Time.realtimeSinceStartupAsDouble;
            yield return Until(() =>
            {
                if (!portal.gameObject.activeInHierarchy) return true;
                Assert.That(decay.activeInHierarchy || fade.gameObject.activeSelf, Is.False);
                Vector3 eye = threshold.InverseTransformPoint(camera.transform.position);
                if (!approached && eye.z < .045f)
                {
                    approached = true;
                    Fix2Shot("wet805-before-cross");
                }
                mapped = hall.TransformPoint(eye);
                rotation = hall.rotation * Quaternion.Inverse(threshold.rotation) * camera.transform.rotation;
                last = Time.realtimeSinceStartupAsDouble;
                return false;
            }, "the camera crosses the opening");
            TestContext.WriteLine($"Threshold frame including test overhead: {(Time.realtimeSinceStartupAsDouble-last)*1000:F1} ms.");
            Assert.That(approached, Is.True);
            Assert.That(Vector3.Distance(camera.transform.position, mapped), Is.LessThan(.14f));
            Assert.That(Quaternion.Angle(camera.transform.rotation, rotation), Is.LessThan(1f));
            Assert.That(State, Is.EqualTo("WaitingForCall"));
            Assert.That(Quaternion.Angle(hinge.localRotation, Quaternion.identity), Is.GreaterThan(80));
            Assert.That(fade.gameObject.activeSelf, Is.False);
            Fix2Shot("wet805-across");
            yield return Until(() =>
            {
                Assert.That(fade.gameObject.activeSelf, Is.False);
                return !(bool)CampaignSaveTests.Get(run, "LocksGameplayForDeath");
            }, "regain control on the hall side");
            Fix2Shot("wet805-control");
            Assert.That(Vector3.Dot(player.position - hall.position, -hall.forward), Is.EqualTo(1.35f).Within(.08f));
            Assert.That(Vector3.Angle(player.forward, Vector3.ProjectOnPlane(elevator.position-player.position, Vector3.up)), Is.LessThan(1f));
            Assert.That(hinge.localRotation, Is.EqualTo(Quaternion.identity));
            Assert.That(CampaignSaveTests.Field<int>(Progress, "deaths"), Is.EqualTo(deaths + 1));
            Assert.That(CampaignSaveTests.Field<int>(Progress, "night"), Is.EqualTo(night));
            yield return ClickAt(hinge.GetComponent<BoxCollider>().bounds.center);
            Assert.That(hinge.GetComponentsInChildren<AudioSource>().Any(s => s.clip != null && s.clip.name == "LockedHandle" && s.isPlaying), Is.True);
            Assert.That(hinge.localRotation, Is.EqualTo(Quaternion.identity));
            yield return BoardFromHall();
        }

        [UnityTest] public IEnumerator Runaway_RemainsLitWhenStopped() => ObserveRunaway(false);
        [UnityTest] public IEnumerator Runaway2_RemainsLitThroughGraceAndDiesInBlack() => ObserveRunaway(true);
        private IEnumerator ObserveRunaway(bool fail)
        {
            yield return LoadSavedNight(1);
            ConfigureFirstHijack(fail ? "hijack2" : "hijack");
            ShortenHijackTestTrip();
            var lamp=CampaignSaveTests.Field<Light>(Find("CabinPowerPresentation"),"cabinLight");
            float initial=lamp.intensity;
            yield return BoardFromHall();
            yield return Until(()=>DisplayedFloor()>9 && EncounterState()=="Diagnosis","runaway passes nine");
            yield return Aim(Control("SideRightEmergency")+Vector3.up*.45f);
            Assert.That(lamp.enabled,Is.True);
            Assert.That(lamp.intensity,Is.EqualTo(initial).Within(.001f));
            if (!fail) Play005Shot("09-runaway-moving.png");
            yield return ClickAt(Control(fail?"Intercom":"SideRightEmergency"));
            yield return Until(()=>EncounterState()==(fail?"Grace":"Resolve"),"reaches grace or brake");
            if(!fail) Play005Shot("10-runaway-stopped.png");
            var fade=CampaignSaveTests.Field<Image>(Find("RunManager"),"blackFadeImage");
            yield return Until(() =>
            {
                Assert.That(lamp.enabled,Is.True);
                Assert.That(lamp.intensity,Is.EqualTo(initial).Within(.001f));
                return fail ? fade.gameObject.activeSelf : Find("HijackAnomaly")==null;
            },"runaway outcome");
            if(fail)
            {
                Assert.That(fade.color.r,Is.Zero);
                yield return Until(()=>fade.color.a>=.999f,"black death");
            }
        }
    }
}
#endif
