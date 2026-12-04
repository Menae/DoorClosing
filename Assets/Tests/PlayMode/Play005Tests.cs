#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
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

        private static void Fix3Shot(string file)
        {
            if (SessionState.GetBool("PLAY-005.Fix3Capture", false))
                CaptureGameView("fix3-" + file + ".png", "artifacts/orchestra/PLAY-005/captures");
        }

        private static void Fix4Shot(string file)
        {
            if (SessionState.GetBool("PLAY-005.Fix4Capture", false))
                CaptureGameView("fix4-" + file + ".png", "artifacts/orchestra/PLAY-005/captures");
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
            if (escape) yield return WalkTo(new Vector3(-.26f, .95f, 2.84f));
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
                yield return Aim(new Vector3(column.position.x, 1.52f, column.position.z));
                yield return VerifyPillarsLeaveWindow(pillar, true);
                yield return WaitState("Travelling");
                Assert.That(CampaignSaveTests.Field<int>(Progress, "deaths"), Is.EqualTo(deaths));
                yield break;
            }
            var call = CampaignSaveTests.Field<AudioSource>(Find("CabinPowerPresentation"), "callAudio");
            foreach (string control in new[] { "SideRightOpen", "SideRightEmergency", "Floor8", "Intercom" })
            {
                yield return ClickAt(Control(control));
                var button = (Component)CampaignSaveTests.Get(Find("InteractionRaycaster"), "CurrentTarget");
                Assert.That(button.name, Is.EqualTo(control));
                var click = CampaignSaveTests.Field<AudioSource>(button, "feedbackAudio");
                Assert.That(click != null && click.clip.name == "PanelClick" && click.isPlaying, Is.True);
                Assert.That(call.isPlaying, Is.EqualTo(control == "Intercom"));
                Assert.That(EncounterState(), Is.EqualTo("Grace"));
                Assert.That(DoorOpen() && !DoorMoving(), Is.True);
                Assert.That(CampaignSaveTests.Field<float>(pillar, "firstAt"), Is.EqualTo(first));
            }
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

        private IEnumerator VerifyPillarsLeaveWindow(Component pillar, bool capture)
        {
            yield return Until(() => !DoorOpen() && !DoorMoving() && !(bool)CampaignSaveTests.Get(pillar, "Running"),
                "fully closing the cabin stops the clock");
            var shaft = Find("ShaftWindowPresentation");
            bool Visible() => (bool)CampaignSaveTests.Get(shaft, "LandingInView");
            int count = CampaignSaveTests.Field<int>(pillar, "placed");
            Assert.That(count, Is.Positive);
            Assert.That(Visible(), Is.True);
            var columns = CampaignSaveTests.Field<Transform[]>(pillar, "columns");
            CampaignSaveTests.Call(pillar, "StartClosing", player.GetComponent<CharacterController>());
            Assert.That(CampaignSaveTests.Get(pillar, "Running"), Is.False, "a stopped landing cannot restart before cleanup");
            Assert.That(CampaignSaveTests.Field<Transform[]>(pillar, "columns"), Is.SameAs(columns));
            if (capture) Fix3Shot("pillar-closed-window");
            yield return Until(() =>
            {
                if (!Visible()) return true;
                Assert.That(pillar != null && CampaignSaveTests.Field<int>(pillar, "placed") == count, Is.True);
                Assert.That(pillar.transform.Find("帰り道の柱1").gameObject.activeInHierarchy, Is.True);
                return false;
            }, "columns remain until the landing leaves the windows");
            yield return Until(() => pillar == null || CampaignSaveTests.Field<int>(pillar, "placed") == 0,
                "deferred landing cleanup removes the columns");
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
                yield return VerifyPillarsLeaveWindow(pillar, false);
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
            var wetHinge = CampaignSaveTests.Field<Transform>(set, "hinge");
            Vector3 originalScale = wetHinge.localScale, originalPosition = wetHinge.localPosition;
            var run = Find("RunManager");
            var fade = CampaignSaveTests.Field<Image>(run, "blackFadeImage");
            int deaths = CampaignSaveTests.Field<int>(Progress, "deaths");
            int night = CampaignSaveTests.Field<int>(Progress, "night");
            yield return WalkTo(new Vector3(0, .95f, -10.55f), true);
            yield return Until(() => EncounterState() == "Grace", "wet floor grace");
            yield return ClickAt(Control("HomeDoor"));
            yield return Until(() => CampaignSaveTests.Field<float>(set, "angle") >= 94f, "805 opens");
            var wetLeaf = wetHinge.Find("MovingHomeDoor").GetComponent<Renderer>();
            Vector3 wetNormal = threshold.InverseTransformDirection(wetLeaf.transform.forward);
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
                    Assert.That(GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(camera), wetLeaf.bounds), Is.False,
                        "the open 805 leaf has passed out of view before the threshold");
                    Fix4Shot("wet805-before-cross");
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
            var hallLeaf = hinge.Find("SteelLeaf");
            Assert.That(Mathf.Abs(Vector3.Dot(wetNormal, hall.InverseTransformDirection(hallLeaf.forward))), Is.GreaterThan(.999f),
                "open leaf planes match across the threshold");
            Assert.That(GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(camera),
                hallLeaf.GetComponent<Renderer>().bounds), Is.False, "the hall leaf also starts outside the crossing view");
            Assert.That(fade.gameObject.activeSelf, Is.False);
            Fix2Shot("wet805-across");
            yield return Until(() =>
            {
                Assert.That(fade.gameObject.activeSelf, Is.False);
                return !(bool)CampaignSaveTests.Get(run, "LocksGameplayForDeath");
            }, "regain control on the hall side");
            Fix2Shot("wet805-control");
            Assert.That(wetHinge.localPosition, Is.EqualTo(originalPosition));
            Assert.That(wetHinge.localScale, Is.EqualTo(originalScale));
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

        [UnityTest] public IEnumerator Wet805_ClosestCenterClearsNearPlane() => WalkThroughCloseWetDoor(0);
        [UnityTest] public IEnumerator Wet805_ClosestHingeClearsNearPlane() => WalkThroughCloseWetDoor(.40f);
        [UnityTest] public IEnumerator Wet805_ClosestLatchClearsNearPlane() => WalkThroughCloseWetDoor(-.40f);

        private IEnumerator WalkThroughCloseWetDoor(float side)
        {
            Time.maximumDeltaTime = .02f;
            yield return BoardForDebugLure("lure_wet");
            var set = Find("OtherHomePresentation");
            var entrance = CampaignSaveTests.Field<GameObject>(set, "entrance").transform;
            var leaf = CampaignSaveTests.Field<Transform>(set, "hinge").Find("MovingHomeDoor").GetComponent<BoxCollider>();
            var portal = CampaignSaveTests.Field<Renderer>(set, "hallView");
            var localBox = new Bounds(leaf.center, leaf.size);
            yield return WalkTo(new Vector3(side, .95f, -10.75f), true);
            yield return Aim(player.position - entrance.forward, true);
            var closedDoor = Control("HomeDoor");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return new WaitForSeconds(.75f);
            var atWall = player.position;
            yield return new WaitForSeconds(.15f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Assert.That(Vector3.Distance(atWall, player.position), Is.LessThan(.01f), "walking is stopped by the closed door");
            Assert.That(Mathf.Abs(player.position.x - side), Is.LessThan(.08f));
            float depth = entrance.InverseTransformPoint(camera.transform.position).z;
            Assert.That(depth, Is.InRange(.15f, .35f));
            var target = new Vector3(Mathf.Clamp(player.position.x,-.38f,.38f), camera.transform.position.y, closedDoor.z);
            yield return Aim(target);
            Press(mouse.leftButton, queueEventOnly: true);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => portal.gameObject.activeInHierarchy, "the ray click opens wet 805");

            var corners = new Vector3[4];
            camera.CalculateFrustumCorners(new Rect(0,0,1,1), camera.nearClipPlane, Camera.MonoOrStereoscopicEye.Mono, corners);
            float nearRadius = corners.Max(p => p.magnitude);
            float clearance = float.PositiveInfinity;
            int mostCovered = 0;
            bool sawOpening = false;
            bool sawFullyOpen = false;
            bool viewPartlyClear = false;
            yield return Until(() =>
            {
                if (!portal.gameObject.activeInHierarchy) return true;
                Vector3 eye = camera.transform.position;
                Vector3 closest = leaf.transform.TransformPoint(localBox.ClosestPoint(leaf.transform.InverseTransformPoint(eye)));
                clearance = Mathf.Min(clearance, Vector3.Distance(eye, closest));
                Assert.That(clearance, Is.GreaterThan(nearRadius), "the entire near plane stays clear of the leaf");
                float angle = CampaignSaveTests.Field<float>(set, "angle");
                if (!sawFullyOpen && angle >= 94f)
                {
                    sawFullyOpen = true;
                    Fix4Shot(side == 0 ? "wet805-open-center" : side > 0 ? "wet805-open-hinge" : "wet805-open-latch");
                    AssertWetDoorSweepClearsStructure(entrance, leaf, angle);
                }
                if (!sawOpening && angle >= 55f)
                {
                    sawOpening = true;
                    if (side > 0) Fix3Shot("wet805-hinge-opening");
                }
                int covered = 0;
                for (int y=0; y<5; ++y)
                    for (int x=0; x<5; ++x)
                    {
                        var ray = camera.ViewportPointToRay(new Vector3((x+.5f)/5f, (y+.5f)/5f));
                        var local = new Ray(leaf.transform.InverseTransformPoint(ray.origin), leaf.transform.InverseTransformDirection(ray.direction));
                        if (localBox.IntersectRay(local)) covered++;
                    }
                if (covered < 20) viewPartlyClear = true;
                if (viewPartlyClear) Assert.That(covered, Is.LessThan(25), "the opening leaf never fills the screen again");
                if (angle >= 75f)
                {
                    mostCovered = Mathf.Max(mostCovered, covered);
                    Assert.That(covered, Is.LessThan(20), "the leaf leaves a visible opening");
                }
                return false;
            }, "the camera walks through 805 without clipping the leaf");
            Assert.That(sawOpening, Is.True);
            Assert.That(sawFullyOpen, Is.True);
            TestContext.WriteLine($"At x={atWall.x:F3} m, z={depth:F3} m from threshold: minimum leaf distance {clearance:F3} m, near plane radius {nearRadius:F3} m, maximum coverage from 75 degrees {mostCovered}/25.");
            yield return Until(() => !(bool)CampaignSaveTests.Get(Find("RunManager"), "LocksGameplayForDeath"), "hall control returns");
        }

        private static void AssertWetDoorSweepClearsStructure(Transform entrance, BoxCollider leaf, float openAngle)
        {
            var frame = entrance.Find("FrameFittingsAndMat").gameObject;
            var frameCollider = frame.AddComponent<MeshCollider>();
            var probe = new GameObject("805 sweep test").AddComponent<BoxCollider>();
            probe.isTrigger = true;
            try
            {
                frameCollider.sharedMesh = frame.GetComponent<MeshFilter>().sharedMesh;
                var walkway = entrance.parent.Find("ExteriorWalkway");
                var obstacles = new Collider[] { frameCollider, entrance.Find("Facade/WestPier").GetComponent<BoxCollider>(),
                    entrance.Find("Facade/EastPier").GetComponent<BoxCollider>(), entrance.Find("Facade/Lintel").GetComponent<BoxCollider>(),
                    walkway.Find("ApartmentWall").GetComponent<BoxCollider>(), walkway.Find("Parapet").GetComponent<BoxCollider>(),
                    walkway.Find("Floor").GetComponent<BoxCollider>(), walkway.Find("SlabAbove").GetComponent<BoxCollider>() };
                // Enclose the rendered slab, including the sweep between consecutive 0.2-degree samples.
                // The farthest corner travels under 1.5 mm from its nearest sample.
                var meshBounds = leaf.GetComponent<MeshFilter>().sharedMesh.bounds;
                var scale = leaf.transform.lossyScale;
                probe.transform.position = entrance.position + Vector3.up * 20;
                probe.transform.localScale = scale;
                probe.center = meshBounds.center;
                probe.size = meshBounds.size + new Vector3(.004f / scale.x, .004f / scale.y, .004f / scale.z);
                Physics.SyncTransforms();
                var hinge = leaf.transform.parent;
                Vector3 arm = leaf.transform.position - hinge.position;
                Assert.That(entrance.InverseTransformPoint(leaf.transform.position).z, Is.GreaterThan(.35f), "the leaf swings into the corridor");
                Assert.That(Physics.ComputePenetration(probe, entrance.TransformPoint(new Vector3(.45f, 1.02f, -.04f)), entrance.rotation,
                    frameCollider, frame.transform.position, frame.transform.rotation, out _, out _), Is.True, "probe detects the actual jamb mesh");
                int steps = Mathf.CeilToInt(openAngle / .2f);
                for (int i = 0; i <= steps; i++)
                {
                    float angle = openAngle * i / steps;
                    Quaternion delta = Quaternion.AngleAxis(angle - openAngle, entrance.up);
                    Vector3 position = hinge.position + delta * arm;
                    foreach (var obstacle in obstacles)
                    {
                        if (Physics.ComputePenetration(probe, position, delta * leaf.transform.rotation,
                            obstacle, obstacle.transform.position, obstacle.transform.rotation, out _, out float distance))
                            Assert.Fail($"805 leaf intersects {obstacle.name} by {distance:F4} m at {angle:F1} degrees");
                    }
                }
                TestContext.WriteLine($"Wet 805 sweep: {steps + 1} poses, 2 mm clearance probe, {obstacles.Length} obstructions.");
            }
            finally
            {
                frameCollider.enabled = probe.enabled = false;
                Object.Destroy(frameCollider);
                Object.Destroy(probe.gameObject);
            }
        }

        [UnityTest] public IEnumerator Wet805_MissingDoorReferenceFallsBackAndWarnsOnce()
        {
            yield return BoardForDebugLure("lure_wet");
            var route = Find("DoorwayReturn");
            var run = Find("RunManager");
            var fade = CampaignSaveTests.Field<Image>(run, "blackFadeImage");
            var foot = Find("ApartmentFootsteps");
            int night = CampaignSaveTests.Field<int>(Progress,"night");
            using (var refs = new SerializedObject(route))
            {
                foreach (string field in new[] { "threshold", "hallDoor", "hinge", "elevator", "player", "slam" })
                {
                    var reference = refs.FindProperty(field);
                    var original = reference.objectReferenceValue;
                    reference.objectReferenceValue = null;
                    refs.ApplyModifiedPropertiesWithoutUndo();
                    Assert.That(CampaignSaveTests.Get(route, "CanWalk"), Is.False, field);
                    reference.objectReferenceValue = original;
                    refs.ApplyModifiedPropertiesWithoutUndo();
                }
                refs.FindProperty("hinge").objectReferenceValue = null;
                refs.ApplyModifiedPropertiesWithoutUndo();
            }
            const string warning = "[DoorwayReturn] 805の自動歩行の参照が不足しています。通常の暗転で夜を再開します。";
            int warnings = 0;
            void CountWarning(string message, string stack, LogType type)
            {
                if (type == LogType.Warning && message == warning) warnings++;
            }
            Application.logMessageReceived += CountWarning;
            try
            {
                LogAssert.Expect(LogType.Warning, warning);
                for (int attempt = 0; attempt < 2; ++attempt)
                {
                    if (attempt > 0) yield return BoardSelectedLure("lure_wet");
                    int deaths = CampaignSaveTests.Field<int>(Progress,"deaths");
                    yield return WalkTo(new Vector3(0,.95f,-10.55f),true);
                    yield return Until(() => EncounterState() == "Grace", "wet door is ready");
                    yield return ClickAt(Control("HomeDoor"));
                    yield return Until(() =>
                    {
                        Assert.That(CampaignSaveTests.Get(foot, "GuidedWalk"), Is.False);
                        return fade.gameObject.activeSelf;
                    }, "missing reference takes the ordinary death path");
                    Assert.That(fade.color.r + fade.color.g + fade.color.b, Is.Zero);
                    yield return Until(() => fade.color.a >= .999f, "black hold");
                    yield return Until(() => State == "WaitingForCall" && !fade.gameObject.activeSelf &&
                        !(bool)CampaignSaveTests.Get(run, "LocksGameplayForDeath"), "control returns at the ordinary hall spawn");
                    Assert.That(Vector3.Distance(player.position, CampaignSaveTests.Field<Vector3>(journey,"nightStartPosition")), Is.LessThan(.15f));
                    Assert.That(CampaignSaveTests.Field<int>(Progress,"deaths"), Is.EqualTo(deaths+1));
                    Assert.That(CampaignSaveTests.Field<int>(Progress,"night"), Is.EqualTo(night));
                }
                Assert.That(warnings, Is.EqualTo(1));
                yield return Escape();
                Assert.That(Flag("IsPaused"), Is.True);
                yield return Ui("再開");
                Assert.That(Flag("IsPaused"), Is.False);
            }
            finally { Application.logMessageReceived -= CountWarning; }
        }

        [UnityTest] public IEnumerator Runaway_EmergencyStopBlacksOutForTwoSecondsThenResumesLit() => ObserveRunaway(false);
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
            var fade=CampaignSaveTests.Field<Image>(Find("RunManager"),"blackFadeImage");
            if (!fail)
            {
                var elevator = Find("ElevatorController");
                yield return Until(() => !(bool)CampaignSaveTests.Get(elevator, "IsTravelling"), "the emergency brake stops the drive");
                float brakeTime = CampaignSaveTests.Field<float>(elevator, "brakeShakeStarted");
                Assert.That(lamp.enabled, Is.False, "the brake cuts cabin power immediately");
                Play005Shot("10-runaway-stopped.png");
                yield return Until(() =>
                {
                    bool moving = (bool)CampaignSaveTests.Get(elevator, "IsTravelling");
                    Assert.That(lamp.enabled, Is.EqualTo(moving));
                    Assert.That(CampaignSaveTests.Get(journey, "EmergencyBlackout"), Is.EqualTo(!moving));
                    Assert.That(fade.gameObject.activeSelf, Is.False);
                    return moving;
                }, "the lights and panel return as the recovery ride starts", 3f);
                float stoppedSeconds = Time.time - brakeTime;
                Assert.That(stoppedSeconds, Is.InRange(2f - .01f, 2f + 3f * Time.maximumDeltaTime));
                TestContext.WriteLine($"Brake blackout lasted {stoppedSeconds:F3} game seconds.");
            }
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
