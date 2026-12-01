#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace GraduationProject.Tests
{
    public partial class PlayableDemoTests
    {
        private const string ExhibitionPreviewKey = "GraduationProject.Exhibition.Preview";

        [UnityTest, Category(SlowCategory), Category(RealTimeCategory), Timeout(240000)]
        public IEnumerator Exhibition_ZeroToTwoAndClear_UseInputSystem()
        {
            SessionState.SetBool(ExhibitionPreviewKey, true);
            try
            {
                yield return LoadPersistentScene();
                double started = Time.realtimeSinceStartupAsDouble;
                yield return PlayExhibitionZero();
                var story = Find("HomecomingCampaign");
                for (int night = 1; night <= 2; night++)
                {
                    Assert.That(StoryInt(story, "CurrentNight"), Is.EqualTo(night));
                    yield return BoardFromHall();
                    Assert.That(StoryInt(story, "HomeRide"), Is.EqualTo(night + 1));
                    yield return VerifyPhysicalArrivals(story, night + 1, recoverHijack: false);
                    yield return EnterExhibitionHome();
                    if (night == 1)
                        yield return Until(() => StoryInt(story, "CurrentNight") == 2 && !Flag("IsTransitioning"), "night two starts");
                }
                yield return Until(() => Flag("IsComplete"), "exhibition clear");
                TestContext.WriteLine($"Exhibition unaccelerated start to clear: {Time.realtimeSinceStartupAsDouble - started:F1}s.");
                Assert.That(StoryInt(story, "CurrentNight"), Is.EqualTo(2));
                Assert.That(HasExhibitionText("クリア！"), Is.True);
                Assert.That(HasExhibitionText("感想をお願いします！"), Is.True);
                Assert.That(Save, Is.Null);

                var old = demo;
                Press(mouse.leftButton, queueEventOnly: true);
                yield return null;
                Release(mouse.leftButton, queueEventOnly: true);
                yield return null;
                Assert.That(old != null && Flag("IsComplete"), Is.True, "Click during the first three seconds is ignored.");
                yield return new WaitForSecondsRealtime(3.05f);
                Press(keyboard.enterKey, queueEventOnly: true);
                yield return null;
                Release(keyboard.enterKey, queueEventOnly: true);
                yield return Until(() => old == null, "clear returns to title");
                RebindPersistentScene();
                yield return null;
                AssertExhibitionTitle();
            }
            finally { ResetExhibitionFixture(); }
        }

        [UnityTest, Category(SlowCategory), Timeout(180000)]
        public IEnumerator Exhibition_CloseAtHomeAndStopInTravel_DoNotExtend_UseInputSystem()
        {
            SessionState.SetBool(ExhibitionPreviewKey, true);
            try
            {
                yield return LoadPersistentScene();
                yield return PlayExhibitionZero();
                var story = Find("HomecomingCampaign");
                var feedback = Find("CabinPowerPresentation");
                var lamp = CampaignSaveTests.Field<Light>(feedback, "cabinLight");
                var tone = CampaignSaveTests.Field<AudioSource>(feedback, "penaltyAudio");
                yield return BoardFromHall();
                yield return FinishEncounter();
                yield return WaitState("Travelling");
                Assert.That(StoryInt(story, "CurrentRide"), Is.EqualTo(2));
                Assert.That(StoryInt(story, "HomeRide"), Is.EqualTo(2));
                float baseline = lamp.intensity;
                yield return ClickAt(Control("SideRightEmergency"));
                Assert.That(State, Is.EqualTo("EmergencyStopped"));
                yield return Until(() => lamp.intensity < baseline, "unneeded stop pulses the light");
                Assert.That(tone.isPlaying, Is.True);
                Assert.That(StoryInt(story, "HomeRide"), Is.EqualTo(2));
                yield return WaitState("Arrived");
                Assert.That(Find("AnomalyBehaviour"), Is.Null);
                Assert.That(StoryInt(Find("FloorIndicator"), "CurrentDisplayedFloor"), Is.EqualTo(8));

                yield return ClickAt(Control("Intercom"));
                yield return Until(() => lamp.intensity < baseline, "unneeded intercom pulses the light");
                Assert.That(tone.isPlaying, Is.True);
                Assert.That(StoryInt(story, "HomeRide"), Is.EqualTo(2));
                yield return Until(() => Mathf.Abs(lamp.intensity - baseline) < .001f, "intercom cue restores cabin light");

                yield return ClickAt(Control("SideRightClose"));
                yield return WaitState("Travelling");
                yield return Until(() => lamp.intensity < baseline, "closing at home pulses the light");
                Assert.That(tone.isPlaying, Is.True);
                Assert.That(StoryInt(story, "RemainingRides"), Is.Zero);
                yield return WaitState("Arrived");
                Assert.That(Find("AnomalyBehaviour"), Is.Null);
                Assert.That(StoryInt(Find("FloorIndicator"), "CurrentDisplayedFloor"), Is.EqualTo(8));
                yield return EnterExhibitionHome();
                yield return Until(() => StoryInt(story, "CurrentNight") == 2 && !Flag("IsTransitioning"), "retry arrival clears night one");
            }
            finally { ResetExhibitionFixture(); }
        }

        [UnityTest, Category(SlowCategory), Timeout(90000)]
        public IEnumerator Exhibition_IdleWarningCanBeCancelledAndTitleHasNoTimerOrSave()
        {
            const float idleSeconds = 4f;
            const float warningSeconds = 2f;
            SessionState.SetBool(ExhibitionPreviewKey, true);
            Directory.CreateDirectory(saveDirectory);
            var progress = Path.Combine(saveDirectory, "progress.json");
            const string existing = "{\"hasRun\":true,\"night\":4,\"elapsedSeconds\":42}";
            File.WriteAllText(progress, existing);
            var before = File.GetLastWriteTimeUtc(progress);
            UnityEngine.Object timings = null;
            try
            {
                yield return LoadPersistentScene();
                AssertExhibitionTitle();
                timings = UnityEngine.Object.Instantiate(CampaignSaveTests.Field<UnityEngine.Object>(demo, "exhibition"));
                using (var data = new SerializedObject(timings))
                {
                    data.FindProperty("idleSeconds").floatValue = idleSeconds;
                    data.FindProperty("idleWarningSeconds").floatValue = warningSeconds;
                    data.ApplyModifiedPropertiesWithoutUndo();
                }
                CampaignSaveTests.Set(demo, "exhibition", timings);
                var old = demo;
                yield return new WaitForSecondsRealtime(idleSeconds + .1f);
                Assert.That(old == demo && old != null, Is.True);
                AssertExhibitionTitle();

                yield return Ui("はじめる");
                const string warning = "操作がないため、まもなくタイトルに戻ります";
                yield return Until(() => !Flag("IsTransitioning") && HasExhibitionText(warning), "warning appears");
                InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(3, 0));
                yield return null;
                yield return null;
                Assert.That(HasExhibitionText(warning), Is.False, "Mouse movement cancels the idle warning.");
                yield return Until(() => HasExhibitionText(warning), "warning returns after inactivity");
                Press(keyboard.wKey, queueEventOnly: true);
                yield return null;
                yield return null;
                Release(keyboard.wKey, queueEventOnly: true);
                Assert.That(HasExhibitionText(warning), Is.False, "Keyboard activity cancels the idle warning.");
                yield return Until(() => HasExhibitionText(warning), "warning before the timeout");
                yield return Until(() => old == null, "timeout returns to title");
                RebindPersistentScene();
                yield return null;
                AssertExhibitionTitle();
                Assert.That(File.ReadAllText(progress), Is.EqualTo(existing));
                Assert.That(File.GetLastWriteTimeUtc(progress), Is.EqualTo(before));
                Assert.That(Directory.GetFiles(saveDirectory), Is.EqualTo(new[] { progress }));
            }
            finally
            {
                if (timings != null) UnityEngine.Object.Destroy(timings);
                ResetExhibitionFixture();
            }
        }

        private IEnumerator PlayExhibitionZero()
        {
            AssertExhibitionTitle();
            yield return Ui("はじめる");
            yield return Until(() => !Flag("IsTransitioning"), "exhibition introduction opens");
            var story = Find("HomecomingCampaign");
            yield return WalkTo(new Vector3(-2.05f, .95f, Control("805_郵便受け").z));
            yield return ClickAt(Control("805_郵便受け"));
            yield return WalkTo(new Vector3(1.48f, .95f, -6.2f));
            foreach (string digit in new[] { "8", "0", "5" }) yield return ClickAt(Control("EntranceKey_" + digit));
            var access = Find("EntranceAccessController");
            yield return Until(() => (bool)CampaignSaveTests.Get(access, "DoorOpen"), "entrance doors open");
            yield return WalkTo(new Vector3(0, .95f, -6.2f));
            yield return WalkTo(new Vector3(0, .95f, -3.5f));
            yield return BoardFromHall();
            yield return WaitState("Arrived");
            Assert.That(StoryInt(story, "HomeRide"), Is.EqualTo(1));
            yield return EnterExhibitionHome();
            yield return Until(() => StoryInt(story, "CurrentNight") == 1 && !Flag("IsTransitioning"), "night one starts");
        }

        private IEnumerator EnterExhibitionHome()
        {
            yield return WalkTo(new Vector3(0, .95f, -10.7f));
            yield return ClickAt(Control("HomeDoor"));
        }

        private void AssertExhibitionTitle()
        {
            var buttons = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Select(b => b.name);
            Assert.That(buttons, Does.Contain("はじめる"));
            Assert.That(buttons, Does.Not.Contain("続きから"));
            Assert.That(Save, Is.Null, "Exhibition never opens a campaign save store.");
            Assert.That(StoryInt(Find("HomecomingCampaign"), "CurrentNight"), Is.Zero);
        }

        private static bool HasExhibitionText(string text) =>
            UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsSortMode.None).Any(label => label.text == text);

        private static void ResetExhibitionFixture()
        {
            SessionState.EraseBool(ExhibitionPreviewKey);
            GameAccess.Type("DemoSession").GetMethod("ResetExhibitionSettingsForTests", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, null);
        }
    }
}
#endif
