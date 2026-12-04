#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GraduationProject.Tests
{
    public partial class PlayableDemoTests
    {
        private const string ExhibitionObjective = "自宅がある8階に辿り着き、無事に帰宅してください。";
        private const string ExhibitionCaptureKey = "EXH-003.CaptureFolder";
        private LogType? enduranceLogFilter;
        private static bool IsOrientationCaptureRequested =>
            !string.IsNullOrEmpty(SessionState.GetString(ExhibitionCaptureKey, ""));
        private string VisibleIntroductionHint => CampaignSaveTests.Field<object>(demo, "visibleHint").ToString();
        private Light HintLight(string field) => CampaignSaveTests.Field<Light>(demo, field);

        [UnityTest]
        public IEnumerator Homecoming_EntrancePanelRequiresMailbox_UseInputSystem()
        {
            yield return LoadPersistentScene();
            Assert.That(CampaignSaveTests.Field<Object>(demo, "exhibition"), Is.Null);
            yield return Ui("はじめる");
            yield return Until(() => HasExhibitionText("零夜"), "the regular night title appears");
            Assert.That(HasExhibitionText(ExhibitionObjective), Is.False);
            yield return Until(() => !Flag("IsTransitioning"), "regular mode starts");
            Assert.That(VisibleIntroductionHint, Is.EqualTo("None"));
            Assert.That(HintLight("exhibitionCallLight").enabled, Is.False);
            Assert.That(HintLight("exhibitionHomeLight").enabled, Is.False);
            yield return VerifyEntrancePanel();
        }

        private IEnumerator WaitWithoutEntranceHint()
        {
            var settings = CampaignSaveTests.Field<Object>(demo, "exhibition");
            if (settings != null)
            {
                var hintSeconds = (float)CampaignSaveTests.Get(settings, "IntroductionHintSeconds");
                yield return new WaitForSeconds(hintSeconds + .1f);
            }
            var display = CampaignSaveTests.Field<TMP_Text>(Find("EntranceAccessController"), "display");
            Assert.That(display.text, Is.EqualTo("---"));
            Assert.That(VisibleIntroductionHint, Is.EqualTo("None"));
            Assert.That(HintLight("exhibitionCallLight").enabled, Is.False);
            Assert.That(HintLight("exhibitionHomeLight").enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator EntrancePanel_MissingRejectedClipIsGeneratedAndReleased()
        {
            var panel = new GameObject("EntrancePanelFallback");
            try
            {
                var access = panel.AddComponent(GameAccess.Type("EntranceAccessController"));
                var clip = CampaignSaveTests.Field<AudioClip>(access, "rejectedSound");
                Assert.That(clip, Is.Not.Null);
                Assert.That(clip.samples, Is.Positive);
                Object.Destroy(panel);
                yield return null;
                yield return null;
                Assert.That(clip == null, Is.True, "the panel owns the generated clip");
            }
            finally
            {
                if (panel != null) Object.Destroy(panel);
            }
        }

        private IEnumerator OpenEntranceMailbox()
        {
            var mailbox = Control("805_郵便受け");
            yield return WalkTo(new Vector3(-2.05f, .95f, mailbox.z));
            yield return ClickAt(mailbox);
        }

        private IEnumerator VerifyEntrancePanel()
        {
            var access = Find("EntranceAccessController");
            var leftDoor = CampaignSaveTests.Field<Transform>(access, "leftDoor");
            var original = leftDoor.localPosition;
            yield return WaitWithoutEntranceHint();
            Assert.That(CampaignSaveTests.Get(access, "MailboxInspected"), Is.False);
            yield return WalkTo(new Vector3(1.48f, .95f, -6.2f));
            var speaker = CampaignSaveTests.Field<AudioSource>(access, "audioSource");
            Assert.That(CampaignSaveTests.Field<AudioClip>(access, "rejectedSound").name, Is.EqualTo("RejectedBuzz"));
            for (int i = 0; i < 2; i++)
            {
                yield return ClickAt(Control("パネル"));
                Assert.That(speaker.isPlaying, Is.True);
                Assert.That(CampaignSaveTests.Get(access, "Unlocked"), Is.False);
                yield return new WaitForSeconds(.8f);
                Assert.That(leftDoor.localPosition, Is.EqualTo(original));
            }
            yield return OpenEntranceMailbox();
            yield return WalkTo(new Vector3(1.48f, .95f, -6.2f));
            yield return Aim(Control("パネル"));
            var clickTime = Time.time;
            Press(mouse.leftButton, queueEventOnly: true);
            yield return null;
            Assert.That(CampaignSaveTests.Get(access, "Unlocked"), Is.True);
            Assert.That(CampaignSaveTests.Field<AudioSource>(access, "audioSource").isPlaying, Is.True);
            Assert.That(leftDoor.localPosition, Is.EqualTo(original), "The beep precedes the opening.");
            Assert.That(HasExhibitionText("触れる"), Is.False);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => leftDoor.localPosition != original, "the entrance starts opening");
            Assert.That(Time.time - clickTime, Is.InRange(.5f, 1f));
            yield return Until(() => (bool)CampaignSaveTests.Get(access, "DoorOpen"), "entrance doors open");
            Assert.That(CampaignSaveTests.Get(access, "MailboxInspected"), Is.True);
        }

        [UnityTest, Category(SlowCategory), Timeout(180000)]
        public IEnumerator Exhibition_ZeroHintsAndAllNightTitles_UseInputSystem()
        {
            SessionState.SetBool(ExhibitionPreviewKey, true);
            Object settings = null;
            try
            {
                yield return LoadPersistentScene();
                Assert.That(AudioListener.volume, Is.EqualTo(.8f).Within(.001f));
                settings = Object.Instantiate(CampaignSaveTests.Field<Object>(demo, "exhibition"));
                CampaignSaveTests.Set(settings, "introductionHintSeconds", 1.1f);
                CampaignSaveTests.Set(demo, "exhibition", settings);
                ShortenExhibitionTravel();
                yield return PlayExhibitionThroughSecondNight(verifyOrientation: true);
                yield return Until(() => Flag("IsComplete"), "night two reaches exhibition clear");
                yield return CaptureOrientation("clear.png");
            }
            finally
            {
                if (settings != null) Object.Destroy(settings);
                ResetExhibitionFixture();
            }
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Exhibition_IdleTitleDoorsStaySilentAndMenuResponds()
        {
            SessionState.SetBool(ExhibitionPreviewKey, true);
            try
            {
                yield return LoadPersistentScene();
                yield return Until(() => !TitleOpening, "the natural first closing finishes", 12f);
                Assert.That(TitleShot.GetComponent<AudioSource>(), Is.Null);
                var left = CampaignSaveTests.Field<Transform>(TitleShot, "leftVisual");
                var closed = left.localPosition;
                var start = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b => b.name == "はじめる");
                CampaignSaveTests.Set(demo, "titleActivity", Time.unscaledTimeAsDouble - 61d);
                yield return Until(() => left.localPosition.x < closed.x - .02f, "idle title opens while the menu stays up", 3f);
                Assert.That(TitleShot.GetComponent<AudioSource>(), Is.Null);
                Assert.That(start.isActiveAndEnabled && start.IsInteractable(), Is.True);
                yield return Until(() => !CampaignSaveTests.Field<bool>(demo, "titleDoorsCycling"), "idle title closes", 7f);
                Assert.That(left.localPosition, Is.EqualTo(closed));
                Assert.That(TitleShot.GetComponent<AudioSource>(), Is.Null);

                // A second attract cycle moves the same visual while the player clicks Start.
                CampaignSaveTests.Set(demo, "titleActivity", Time.unscaledTimeAsDouble - 61d);
                yield return Until(() => left.localPosition.x < closed.x - .02f, "idle title repeats", 3f);
                yield return ClickUi("はじめる");
                Assert.That(Flag("IsTransitioning"), Is.True);
                Assert.That(Flag("IsPaused"), Is.False);
                Assert.That(left.gameObject.activeInHierarchy, Is.False);
                Assert.That(TitleShot.GetComponent<AudioSource>(), Is.Null);
            }
            finally { ResetExhibitionFixture(); }
        }

        [UnityTest, Category(EnduranceCategory), Timeout(2400000)]
        public IEnumerator Exhibition_ThirtyClearAndIdleReturns_UseInputSystem()
        {
            const int repeats = 30;
            string folder = Path.Combine("artifacts", "test-results", "endurance");
            Directory.CreateDirectory(folder);
            var csv = Path.Combine(folder, "latest.csv");
            TestContext.WriteLine("Endurance measurements: " + csv);
            File.WriteAllText(csv, "cycle,return,elapsed_seconds,unity_allocated_bytes,managed_live_bytes,scene_objects,materials,audioclips,render_textures\n");
            var clear = new List<EnduranceSample>();
            var idle = new List<EnduranceSample>();
            SessionState.SetBool(ExhibitionPreviewKey, true);
            double started = Time.realtimeSinceStartupAsDouble;
            try
            {
                // The Editor and NUnit keep informational messages in memory. Keep warnings and errors
                // visible while measuring the scene reloads independently of the growing log history.
                enduranceLogFilter = Debug.unityLogger.filterLogType;
                Debug.unityLogger.filterLogType = LogType.Warning;
                yield return LoadPersistentScene();
                for (int cycle = 1; cycle <= repeats; cycle++)
                {
                    ShortenExhibitionTravel();
                    yield return PlayExhibitionThroughSecondNight();
                    yield return Until(() => Flag("IsComplete"), "exhibition clear in cycle " + cycle);
                    Assert.That(HasExhibitionText("クリア！"), Is.True);
                    var fade = CampaignSaveTests.Field<Image>(Find("RunManager"), "blackFadeImage");
                    Assert.That(fade.gameObject.activeInHierarchy && fade.color == Color.black, Is.True);
                    Assert.That(CampaignSaveTests.Field<Image>(demo, "dimmer").color, Is.EqualTo(Color.black));
                    // Keep the production clear check and real key dismissal, advancing only the elapsed delay.
                    CampaignSaveTests.Set(demo, "clearStarted", Time.unscaledTimeAsDouble - 3.2d);
                    var before = demo;
                    yield return Escape();
                    yield return Until(() => before == null, "clear reload in cycle " + cycle, 10);
                    yield return BindEnduranceTitle(cycle is 5 or 15 or 30);
                    clear.Add(RecordEnduranceSample(csv, cycle, "clear", started));

                    yield return Ui("はじめる");
                    yield return Until(() => !Flag("IsTransitioning"), "idle check starts after the night handoff");
                    CampaignSaveTests.Set(demo, "lastActivity", Time.unscaledTimeAsDouble - 111d);
                    yield return Until(() => HasExhibitionText("操作がないため、まもなくタイトルに戻ります"), "idle warning in cycle " + cycle);
                    before = demo;
                    CampaignSaveTests.Set(demo, "lastActivity", Time.unscaledTimeAsDouble - 121d);
                    yield return Until(() => before == null, "idle reload in cycle " + cycle, 10);
                    yield return BindEnduranceTitle();
                    idle.Add(RecordEnduranceSample(csv, cycle, "idle", started));
                }
                AssertEnduranceStability(clear);
                AssertEnduranceStability(idle);
            }
            finally
            {
                RestoreEnduranceLogging();
                ResetExhibitionFixture();
            }
        }

        private void ShortenExhibitionTravel()
        {
            // In-memory timings only. The random exhibit candidate pool and all actions still run.
            var tuning = Find("ElevatorTuning");
            GameAccess.Set(tuning, "speedMetresPerMinute", 420f);
            GameAccess.Set(tuning, "rampSeconds", .5f);
            GameAccess.Set(tuning, "sameFloorReturnSeconds", 1f);
        }

        private void RestoreEnduranceLogging()
        {
            if (!enduranceLogFilter.HasValue) return;
            Debug.unityLogger.filterLogType = enduranceLogFilter.Value;
            enduranceLogFilter = null;
        }

        private IEnumerator BindEnduranceTitle(bool watchDoors = false)
        {
            RebindPersistentScene();
            yield return null;
            AssertTitleOpening();
            if (watchDoors)
            {
                Assert.That(EditorUtility.audioMasterMute, Is.True);
                yield return Until(() => !TitleOpening, "the title finishes closing silently", 7f);
                Assert.That(TitleShot.GetComponent<AudioSource>(), Is.Null);
                CampaignSaveTests.Set(demo, "titleActivity", Time.unscaledTimeAsDouble - 61d);
                yield return Until(() => CampaignSaveTests.Field<bool>(demo, "titleDoorsCycling"), "idle title starts opening", 3f);
                var left = CampaignSaveTests.Field<Transform>(TitleShot, "leftVisual");
                var closed = CampaignSaveTests.Field<Transform>(TitleShot, "leftDoor").localPosition;
                yield return Until(() => left.localPosition.x < closed.x - .02f, "idle title door moves", 3f);
                yield return Until(() =>
                {
                    Assert.That(TitleShot.GetComponent<AudioSource>(), Is.Null);
                    return !CampaignSaveTests.Field<bool>(demo, "titleDoorsCycling");
                }, "the silent cycle finishes", 7f);
                Assert.That(left.localPosition, Is.EqualTo(closed));
                TestContext.WriteLine("Silent opening and idle title cycles completed.");
            }
            else yield return SkipTitleForMenu();
            AssertExhibitionTitle();
            yield return null;
        }

        private EnduranceSample RecordEnduranceSample(string csv, int cycle, string reason, double started)
        {
            // Sample the same loaded title state after its visual copies and menu have been built.
            var sample = new EnduranceSample(Profiler.GetTotalAllocatedMemoryLong(), GC.GetTotalMemory(true),
                fixtureScene.GetRootGameObjects().Sum(root => root.GetComponentsInChildren<Transform>(true).Length),
                Resources.FindObjectsOfTypeAll<Material>().Length, Resources.FindObjectsOfTypeAll<AudioClip>().Length,
                Resources.FindObjectsOfTypeAll<RenderTexture>().Length);
            var row = FormattableString.Invariant(
                $"{cycle},{reason},{Time.realtimeSinceStartupAsDouble - started:F1},{sample.UnityBytes},{sample.ManagedBytes},{sample.SceneObjects},{sample.Materials},{sample.AudioClips},{sample.RenderTextures}");
            File.AppendAllText(csv, row + Environment.NewLine);
            return sample;
        }

        private static void AssertEnduranceStability(List<EnduranceSample> samples)
        {
            const long mib = 1024 * 1024;
            var early = samples.Skip(5).Take(5).ToArray();
            var late = samples.Skip(samples.Count - 5).ToArray();
            Assert.That(late.Max(s => s.UnityBytes), Is.LessThanOrEqualTo(early.Max(s => s.UnityBytes) + 16 * mib));
            Assert.That(late.Max(s => s.ManagedBytes), Is.LessThanOrEqualTo(early.Max(s => s.ManagedBytes) + 4 * mib));
            Assert.That(samples.Select(s => s.SceneObjects).Distinct().Count(), Is.EqualTo(1));
            Assert.That(late.Max(s => s.Materials), Is.LessThanOrEqualTo(early.Max(s => s.Materials) + 12));
            Assert.That(late.Max(s => s.AudioClips), Is.LessThanOrEqualTo(early.Max(s => s.AudioClips) + 4));
            Assert.That(late.Max(s => s.RenderTextures), Is.LessThanOrEqualTo(early.Max(s => s.RenderTextures) + 4));
        }

        private readonly struct EnduranceSample
        {
            internal readonly long UnityBytes, ManagedBytes;
            internal readonly int SceneObjects, Materials, AudioClips, RenderTextures;
            internal EnduranceSample(long unity, long managed, int sceneObjects, int materials, int audio, int textures)
            {
                UnityBytes = unity;
                ManagedBytes = managed;
                SceneObjects = sceneObjects;
                Materials = materials;
                AudioClips = audio;
                RenderTextures = textures;
            }
        }

        private IEnumerator VerifyExhibitionNightTitle(int night)
        {
            var name = new[]{"零夜","一夜","二夜","三夜","四夜"}[night];
            yield return Until(() => HasExhibitionText(name), "night title appears for " + name);
            Assert.That(HasExhibitionText(ExhibitionObjective), Is.True);
            Assert.That(VisibleIntroductionHint, Is.EqualTo("None"));
            yield return CaptureOrientation($"night-{night}-title.png");
        }

        private IEnumerator WaitForHint(string expected, string lightField = null)
        {
            yield return Until(() => VisibleIntroductionHint == expected, "the delayed " + expected + " cue");
            if (lightField != null) Assert.That(HintLight(lightField).isActiveAndEnabled, Is.True);
        }

        private static void SetExhibitionReadabilityPlan(Component story)
        {
            // Capture the longest approved version of the board in each night.
            var settings = CampaignSaveTests.Get(story, "Exhibition");
            for (int seed = 0; seed < 1024; seed++)
            {
                var plan = (Object[][])CampaignSaveTests.Call(settings, "Draw", new System.Random(seed));
                if (plan[1][0].name != "hijack" || plan[2][0].name != "lure_snow" || plan[2][1].name != "hijack_space")
                    continue;
                CampaignSaveTests.Set(story, "random", new System.Random(seed));
                return;
            }
            Assert.Fail("The exhibition configuration cannot draw the orientation scenarios.");
        }

        private TMP_Text FindSceneText(string name, string parent = null) => fixtureScene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<TMP_Text>(true))
            .Single(t => t.name == name && (parent == null || t.transform.parent.name == parent));

        private IEnumerator CaptureNotice(TMP_Text text, string file, Vector3? viewerDirection = null) =>
            CaptureNoticeAt(text.transform, file, viewerDirection);

        private IEnumerator CaptureNoticeAt(Transform text, string file, Vector3? viewerDirection = null)
        {
            if (!IsOrientationCaptureRequested) yield break;
            var oldPosition = player.position;
            var subject = text.position;
            var direction = viewerDirection ?? Vector3.back;
            float distance = file switch
            {
                "cabin-notice.png" => .50f,
                "home-hint.png" => 2.1f,
                _ => .65f
            };
            var position = subject + direction * distance;
            position.y = oldPosition.y;
            MoveCaptureFixture(position);
            yield return Aim(subject);
            yield return CaptureOrientation(file);
            MoveCaptureFixture(oldPosition);
            yield return null;
        }

        private IEnumerator CaptureHintPair(string fileName, Light lamp, Transform target, Vector3? nearPosition = null)
        {
            if (!IsOrientationCaptureRequested) yield break;
            var originalPosition = player.position;
            float speed = Time.timeScale;
            float elapsed = CampaignSaveTests.Field<float>(demo, "hintElapsed");
            float wait = CampaignSaveTests.Field<float>(CampaignSaveTests.Field<Object>(demo, "exhibition"), "introductionHintSeconds");
            try
            {
                if (nearPosition.HasValue)
                {
                    var position = nearPosition.Value;
                    position.y = originalPosition.y;
                    MoveCaptureFixture(position);
                }
                yield return Aim(target.position);
                Time.timeScale = 0f;
                CampaignSaveTests.Set(demo, "hintElapsed", wait + 1.5f);
                lamp.enabled = false;
                yield return null;
                yield return CaptureOrientation(fileName + "-off.png");
                yield return null;
                lamp.enabled = true;
                yield return null;
                yield return CaptureOrientation(fileName + "-peak.png");
                yield return null;
            }
            finally
            {
                Time.timeScale = speed;
                CampaignSaveTests.Set(demo, "hintElapsed", elapsed);
                lamp.enabled = true;
                if (nearPosition.HasValue) MoveCaptureFixture(originalPosition);
            }
        }

        private void MoveCaptureFixture(Vector3 position)
        {
            var body = player.GetComponent<CharacterController>();
            body.enabled = false;
            player.position = position;
            body.enabled = true;
            Physics.SyncTransforms();
        }

        private static IEnumerator CaptureOrientation(string file)
        {
            if (IsOrientationCaptureRequested) yield return CaptureGameViewEvidence(file);
        }
    }
}
#endif
