#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GraduationProject.Tests
{
    public partial class PlayableDemoTests
    {
        [UnityTest]
        public IEnumerator Homecoming_CreditsLongCopyFadesAndReturnsAutomatically()
        {
            yield return LoadPersistentScene();
            var credits = Find("HomecomingCredits"); var so = new UnityEditor.SerializedObject(credits);
            so.FindProperty("secondsPerPage").floatValue = 1;
            so.FindProperty("fadeSeconds").floatValue = .15f;
            var pages = so.FindProperty("pages"); pages.arraySize = 2;
            pages.GetArrayElementAtIndex(0).FindPropertyRelative("body").stringValue = string.Join("\n", Enumerable.Repeat("作者の長いスタッフロール", 40));
            pages.GetArrayElementAtIndex(1).FindPropertyRelative("heading").stringValue = "最後のページ";
            so.ApplyModifiedPropertiesWithoutUndo();
            // Presentation-only fixture; the result->credits input path is tested after a real final night.
            demo.GetType().GetMethod("ShowCredits", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(demo, null);
            yield return new WaitForSecondsRealtime(.3f);
            var skip = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None).Single(b => b.name == "タイトルへ");
            var rect = (RectTransform)skip.transform;
            var screen = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            Assert.That(screen.x, Is.InRange(0, Screen.width)); Assert.That(screen.y, Is.InRange(0, Screen.height));
            Assert.That(skip.GetComponentInParent<UnityEngine.UI.ScrollRect>(), Is.Null, "Long copy cannot scroll the skip control offscreen");
            var fade = UnityEngine.Object.FindObjectsByType<CanvasGroup>(FindObjectsSortMode.None).Single(g => g.name == "内容");
            Assert.That(fade.alpha, Is.EqualTo(1).Within(.01f));
            yield return Until(() => UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Any(t => t.text == "最後のページ"), "credits second page", 8);
            var old = demo; yield return Until(() => old == null, "credits auto title", 8); RebindPersistentScene();
            Assert.That(Flag("IsPaused"), Is.True);
        }

        [UnityTest]
        public IEnumerator MailboxClick_PlaysLidAtTheMailboxesWithEntranceAmbience()
        {
            yield return LoadPersistentScene();
            yield return Ui("はじめる");
            yield return Until(() => !Flag("IsPaused") && !Flag("IsTransitioning"), "zero-night entrance opens");
            var sounds = Find("ApartmentRoomTone").GetComponentsInChildren<AudioSource>(true);
            var entrance = sounds.Single(s => s.name == "入口の換気口");
            Assert.That(entrance.clip.name, Is.EqualTo("EntranceAir"));
            Assert.That(entrance.isPlaying, Is.True);
            Assert.That(sounds.Single(s => s.name == "ホールの換気口").clip.name, Is.EqualTo("HallAir"));
            Assert.That(sounds.Single(s => s.name == "かごの天井").clip.name, Is.EqualTo("CabinFan"));
            Assert.That(sounds.Single(s => s.name == "廊下の設備室").clip.name, Is.EqualTo("NightLanding"));
            var access = Find("EntranceAccessController");
            var lid = CampaignSaveTests.Field<AudioSource>(access, "mailboxSpeaker");
            Assert.That(lid.clip, Is.Null);
            var mailbox = Control("805_郵便受け");
            yield return WalkTo(new Vector3(-2.05f, .95f, -9.0f));
            yield return WalkTo(new Vector3(-2.05f, .95f, mailbox.z));
            yield return ClickAt(mailbox);
            Assert.That(lid.clip.name, Is.EqualTo("MailboxLid"));
            Assert.That(lid.isPlaying, Is.True);
            Assert.That(lid.transform, Is.SameAs(CampaignSaveTests.Field<Transform>(access, "mailboxLid")));
        }

        [UnityTest, Category(SlowCategory), Timeout(180000)]
        public IEnumerator Homecoming_ClosedEntranceAndStairLoopPreserveInputAndRoomTone()
        {
            const string path = "Assets/Scenes/Homecoming.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
            RebindPersistentScene();
            string evidence = TestShots.Folder;
            yield return Ui("はじめる");
            yield return Until(() => !Flag("IsPaused") && !Flag("IsTransitioning"), "zero-night card and opening fade complete");
            var tone = Find("ApartmentRoomTone"); Assert.That(tone, Is.Not.Null);
            var sounds = tone.GetComponentsInChildren<AudioSource>();
            Assert.That(sounds.Single(s => s.name == "入口の換気口").isPlaying, Is.True);
            Assert.That(sounds.Single(s => s.name == "廊下の設備室").isPlaying, Is.False, "Hidden destination cannot leak audio into entrance");
            Assert.That(player.GetComponents<AudioSource>().Where(s => s.loop).All(s => !s.isPlaying), Is.True, "No duplicated listener-following ventilation");

            var loops = fixtureScene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren(GameAccess.Type("HallwayLoop"), true)).Cast<Component>().ToArray();
            var hall = fixtureScene.GetRootGameObjects().Single(r => r.name == "EntranceHall");
            var stairs = loops.Single();
            Assert.That(stairs.name, Is.EqualTo("階段通路_同じホールへ"));
            var vestibule = hall.transform.Find("入口_集合ポストとオートロック");
            var exterior = vestibule.Find("風除室の外扉");
            Assert.That(exterior.GetComponentsInChildren(GameAccess.Type("Interactable"), true), Is.Empty);
            Assert.That(hall.GetComponentsInChildren<TMPro.TMP_Text>(true).Any(t => t.text.Contains("階段")), Is.False);
            var bank = vestibule.Find("集合郵便受け_45戸_201-1005");
            Assert.That(bank.Find("805内部番号"), Is.Null);
            Assert.That(bank.Find("805_扉ヒンジ/部屋番号_805").GetComponent<TMPro.TMP_Text>().text, Is.EqualTo("805"));
            var entranceView = exterior.TransformPoint(new Vector3(0, 1.34f, 0));
            yield return WalkTo(new Vector3(.65f, .95f, -6.1f));
            yield return Aim(entranceView);
            CaptureVisual("01-entrance.png");
            yield return WalkTo(new Vector3(.25f, .95f, -8.55f));
            yield return Aim(entranceView);
            CaptureVisual("02-entrance-close.png");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return new WaitForSeconds(1.2f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Assert.That(player.position.z, Is.InRange(exterior.position.z + .05f, exterior.position.z + .6f),
                "Walking into the closed glass stops the body inside the vestibule");
            Assert.That(State, Is.EqualTo("WaitingForCall"));
            Assert.That(Flag("IsIntroduction"), Is.True);

            var mailbox = Control("805_郵便受け");
            yield return WalkTo(new Vector3(-2.05f, .95f, -9.0f)); yield return WalkTo(new Vector3(-2.05f, .95f, mailbox.z));
            yield return ClickAt(mailbox);
            yield return new WaitForSeconds(.5f);
            Assert.That(CampaignSaveTests.Get(Find("EntranceAccessController"), "MailboxInspected"), Is.True);
            if (CaptureVisualsRequested)
            {
                yield return WalkTo(mailbox + new Vector3(.54f, 0, .44f));
                yield return Aim(mailbox + Vector3.left * .12f);
                CaptureVisual("04-mailbox-open.png");
            }
            yield return WalkTo(new Vector3(1.48f, .95f, -6.2f));
            yield return ClickAt(Control("パネル"));
            yield return Until(() => (bool)Find("EntranceAccessController").GetType().GetProperty("DoorOpen").GetValue(Find("EntranceAccessController")), "autolock opens");
            yield return WalkTo(new Vector3(0, .95f, -6.2f)); yield return WalkTo(new Vector3(0, .95f, -2.8f));
            yield return Aim(stairs.transform.TransformPoint(new Vector3(0, 1.65f, 0)));
            CaptureVisual("03-first-floor-hall.png");
            yield return TraverseStairs(stairs, evidence);
            yield return WalkTo(new Vector3(0, .95f, -2.8f));
            yield return Aim(Control("Call"));
            ScreenCapture.CaptureScreenshot(Path.Combine(evidence, "returned-hall.png")); yield return null;
            yield return WalkTo(new Vector3(0, .95f, .5f)); yield return ClickAt(Control("Call"));
            yield return WaitState("Boarding"); yield return WaitForDoors(); yield return WalkTo(CabinStandingPoint);
            yield return new WaitForSeconds(1);
            Assert.That(sounds.Single(s => s.name == "かごの天井").isPlaying, Is.True);
            Assert.That(sounds.Single(s => s.name == "入口の換気口").isPlaying, Is.False);
            yield return ClickAt(Control("Floor8")); yield return WaitState("Arrived");
            yield return WalkTo(new Vector3(0, .95f, -4)); yield return new WaitForSeconds(1);
            Assert.That(sounds.Single(s => s.name == "廊下の設備室").isPlaying, Is.True);
            Assert.That(sounds.Single(s => s.name == "ホールの換気口").isPlaying, Is.False);
            ScreenCapture.CaptureScreenshot(Path.Combine(evidence, "normal-corridor.png")); yield return null;
            yield return WalkTo(new Vector3(0, .95f, -10.7f)); yield return ClickAt(new Vector3(0, 1.35f, -11.85f));
            yield return Until(() => !Flag("IsIntroduction") && State == "WaitingForCall", "following night", 20);
            File.WriteAllText(Path.Combine(evidence, "context.txt"), "Homecoming. Input System keyboard/mouse, raycast clicks and CharacterController movement. Closed exterior door, mailbox, stair loop, pause, pitch continuity, room tone and next night. " + Screen.width + "x" + Screen.height);
        }

        private IEnumerator TraverseStairs(Component loop, string evidence)
        {
            var root = loop.transform;
            int Count() => (int)loop.GetType().GetProperty("Traversals").GetValue(loop);
            int initial = Count();
            yield return WalkTo(root.TransformPoint(new Vector3(0, .95f, -.65f)));
            yield return Aim(root.TransformPoint(new Vector3(0, 1.6f, 2)));
            ScreenCapture.CaptureScreenshot(Path.Combine(evidence, loop.name + "-approach-" + initial + ".png")); yield return null;
            yield return WalkTo(root.TransformPoint(new Vector3(0, .95f, 3)));
            yield return WalkTo(root.TransformPoint(new Vector3(1.4f, .95f, 3)));
            yield return Aim(root.TransformPoint(new Vector3(4, 1.8f, 3)));
            float pitch = camera.transform.localEulerAngles.x;
            Press(keyboard.escapeKey, queueEventOnly: true); yield return null; Release(keyboard.escapeKey, queueEventOnly: true); yield return null;
            var pausedAt = player.position; Press(keyboard.wKey, queueEventOnly: true); yield return WaitUnscaled(.3f);
            Release(keyboard.wKey, queueEventOnly: true); yield return null;
            Assert.That(player.position, Is.EqualTo(pausedAt)); Assert.That(Count(), Is.EqualTo(initial));
            yield return Ui("再開");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftShift, Key.W));
            yield return Until(() => Count() == initial + 1, "passage crossing", 5);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(pitch, camera.transform.localEulerAngles.x)), Is.LessThan(.01f), "Loop preserves look pitch");
            Assert.That(Vector3.Dot(player.forward, root.right), Is.LessThan(-.95f), "Forward movement connects to returning half");
            ScreenCapture.CaptureScreenshot(Path.Combine(evidence, loop.name + "-joined-" + initial + ".png")); yield return null;
            yield return WalkTo(root.TransformPoint(new Vector3(0, .95f, 3)));
            yield return WalkTo(root.TransformPoint(new Vector3(0, .95f, -.65f)));
            Assert.That(Count(), Is.EqualTo(initial + 1), "One crossing cannot bounce repeatedly");
        }
    }
}
#endif
