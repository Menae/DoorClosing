#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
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

        [UnityTest]
        public IEnumerator Exhibition_ClearKeyAfterThreeSecondsReturnsToTitle()
        {
            SessionState.SetBool(ExhibitionPreviewKey, true);
            try
            {
                yield return LoadPersistentScene();
                yield return Ui("はじめる");
                yield return Until(() => !Flag("IsTransitioning"), "intro before clear");
                // Arrange the result screen. The dismissal itself uses a real Input System key event.
                CampaignSaveTests.Call(demo, "ShowExhibitionClear");
                Assert.That(CampaignSaveTests.Field<Image>(demo, "dimmer").color, Is.EqualTo(Color.black));
                var old = demo;
                double started = CampaignSaveTests.Field<double>(demo, "clearStarted");
                yield return new WaitForSecondsRealtime(3f);
                Assert.That(old != null && Flag("IsComplete"), Is.True);
                Press(keyboard.escapeKey, queueEventOnly: true);
                yield return Until(() => old == null, "the clear key starts a scene reload", 6);
                Assert.That(Time.unscaledTimeAsDouble - started, Is.LessThan(15d));
                RebindPersistentScene();
                yield return null;
                AssertTitleOpening();
                Release(keyboard.escapeKey, queueEventOnly: true);
                yield return Until(() => TitleCard.alpha is > .2f and < 1f, "the returned title fades in", 4);
                var leftVisual = CampaignSaveTests.Field<Transform>(TitleShot, "leftVisual");
                var closedDoor = CampaignSaveTests.Field<Transform>(TitleShot, "leftDoor");
                Assert.That(leftVisual.localPosition, Is.Not.EqualTo(closedDoor.localPosition));
            }
            finally { ResetExhibitionFixture(); }
        }

        [UnityTest]
        public IEnumerator Exhibition_ReloadFailureReturnsToTitleAndCanRetry()
        {
            SessionState.SetBool(ExhibitionPreviewKey, true);
            var loadHook = DemoTestField("LoadSceneForTests");
            try
            {
                yield return LoadPersistentScene();
                yield return Ui("はじめる");
                yield return Until(() => !Flag("IsTransitioning"), "intro before leaving");
                yield return Escape();
                loadHook.SetValue(null, (Func<string, AsyncOperation>)(_ => null));
                LogAssert.Expect(LogType.Error, new Regex(@"\[DemoSession\] Could not reload .*: no load operation\."));
                yield return Ui("タイトルへ");
                AssertReloadFailureTitle();

                loadHook.SetValue(null, (Func<string, AsyncOperation>)(_ => throw new InvalidOperationException("Fixture load error")));
                LogAssert.Expect(LogType.Error, new Regex(@"\[DemoSession\] Could not reload .*: System\.InvalidOperationException: Fixture load error"));
                yield return Ui("再読み込み");
                AssertReloadFailureTitle();

                loadHook.SetValue(null, null);
                var old = demo;
                yield return Ui("再読み込み");
                yield return Until(() => old == null, "retry loads the title", 6);
                RebindPersistentScene();
                AssertTitleOpening();
            }
            finally
            {
                loadHook.SetValue(null, null);
                ResetExhibitionFixture();
            }
        }

        private void AssertReloadFailureTitle()
        {
            Assert.That(CampaignSaveTests.Field<bool>(demo, "reloading"), Is.False);
            Assert.That(Flag("IsPaused"), Is.True);
            Assert.That(Flag("IsTransitioning"), Is.False);
            Assert.That(Time.timeScale, Is.Zero);
            Assert.That(CampaignSaveTests.Field<string>(demo, "page"), Is.EqualTo("Title"));
            Assert.That(HasExhibitionText("読み込みに失敗しました。再読み込みをお試しください。"), Is.True);
        }

        [UnityTest, Category(SlowCategory), Category(RealTimeCategory), Timeout(240000)]
        public IEnumerator Exhibition_ZeroToTwoAndClear_UseInputSystem()
        {
            SessionState.SetBool(ExhibitionPreviewKey, true);
            try
            {
                yield return LoadPersistentScene();
                double started = Time.realtimeSinceStartupAsDouble;
                yield return PlayExhibitionThroughSecondNight();
                yield return Until(() => Flag("IsComplete"), "exhibition clear");
                TestContext.WriteLine($"Exhibition unaccelerated start to clear: {Time.realtimeSinceStartupAsDouble - started:F1}s.");
                Assert.That(StoryInt(Find("HomecomingCampaign"), "CurrentNight"), Is.EqualTo(2));
                Assert.That(HasExhibitionText("クリア！"), Is.True);
                Assert.That(HasExhibitionText("感想をお願いします！"), Is.True);
                Assert.That(CampaignSaveTests.Field<TMP_Text>(Find("RunManager"), "nightClearText").gameObject.activeInHierarchy,
                    Is.False, "The normal home HUD is hidden during exhibition clear.");
                Assert.That(Save, Is.Null);

                var old = demo;
                double clearStarted = CampaignSaveTests.Field<double>(demo, "clearStarted");
                if (SessionState.GetBool("EXH-001.Fix1.Capture", false))
                    yield return CaptureGameViewEvidence("clear-fix1.png");
                Press(mouse.leftButton, queueEventOnly: true);
                yield return null;
                Release(mouse.leftButton, queueEventOnly: true);
                yield return null;
                Assert.That(old != null && Flag("IsComplete"), Is.True, "Click during the first three seconds is ignored.");
                yield return Until(() => old == null, "clear returns to title without input", 18f);
                double elapsed = Time.unscaledTimeAsDouble - clearStarted;
                Assert.That(elapsed, Is.InRange(15d, 17d), "Default clear timeout including scene reload.");
                TestContext.WriteLine($"Automatic return from clear took {elapsed:F2}s.");
                RebindPersistentScene();
                yield return null;
                AssertTitleOpening();
                yield return SkipTitleForMenu();
                AssertExhibitionTitle();
                yield return AssertTitleStartsZero();
            }
            finally { ResetExhibitionFixture(); }
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Exhibition_FirstRideThirdFloorDeathAndReturn_UseInputSystem() =>
            VerifyExhibitionFirstRide(3, retryAfterDeath: true);

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Exhibition_FirstRideFifthFloorAndReturn_UseInputSystem() =>
            VerifyExhibitionFirstRide(5, retryAfterDeath: false);

        private IEnumerator VerifyExhibitionFirstRide(int floor, bool retryAfterDeath)
        {
            SessionState.SetBool(ExhibitionPreviewKey, true);
            try
            {
                yield return LoadPersistentScene();
                yield return PlayExhibitionZero(story => SetExhibitionFirstNightEncounter(story, floor, retryAfterDeath));
                var story = Find("HomecomingCampaign");
                var start = player.position;
                Assert.That(ExhibitionNoticeBody(), Does.Contain("廊下がいつもどおり"));
                Assert.That(ExhibitionNoticeBody(), Does.Not.Contain("非常停止"));
                yield return ReachExhibitionOtherHome(floor);

                if (retryAfterDeath)
                {
                    yield return ClickAt(Control("SideRightEmergency"));
                    yield return Until(() => EncounterState() == "Grace", "first mistake starts grace");
                    yield return ClickAt(Control("SideRightEmergency"));
                    yield return Until(() => State == "WaitingForCall" &&
                        !CampaignSaveTests.Field<bool>(Find("RunManager"), "deathRestartInProgress"), "death returns to the lobby");
                    Assert.That(StoryInt(story, "CurrentNight"), Is.EqualTo(1));
                    Assert.That(Vector3.Distance(player.position, start), Is.LessThan(.15f));
                    Assert.That(StoryInt(story, "Attempt"), Is.EqualTo(2));
                    Assert.That(ExhibitionPlanNames(story), Is.EqualTo(new[] { "hijack" }));
                    Assert.That(ExhibitionNoticeBody(), Does.Contain("走行中に表示が8を越えたら「非常停止」"));
                    yield return BoardFromHall();
                    Assert.That(StoryInt(story, "Attempt"), Is.EqualTo(2), "Boarding uses the draw announced in the hall");
                    yield return Until(() => DisplayedFloor() > 8 && EncounterState() == "Diagnosis", "the redrawn encounter is a hijack", 45);
                }

                yield return FinishEncounter();
                yield return WaitState("Travelling");
                Assert.That(StoryInt(story, "CurrentRide"), Is.EqualTo(2));
                if (!retryAfterDeath) yield return VerifyExhibitionRideFloors(floor, 8);
                yield return WaitState("Arrived");
                Assert.That(Find("AnomalyBehaviour"), Is.Null);
                yield return EnterExhibitionHome();
                yield return Until(() => StoryInt(story, "CurrentNight") == 2 && !Flag("IsTransitioning"), "night two starts");
                var next = ExhibitionPlanNames(story);
                Assert.That(next, Has.Length.EqualTo(2));
                Assert.That(next[0].Split('_')[0], Is.Not.EqualTo(next[1].Split('_')[0]));
                Assert.That(next.Count(name => name is "lure" or "lure_wet"), Is.LessThanOrEqualTo(1));
                Assert.That(ExhibitionNoticeBody().Contains("走行中に表示が8を越えたら「非常停止」"),
                    Is.EqualTo(next.Any(name => name.StartsWith("hijack", StringComparison.Ordinal))));
            }
            finally { ResetExhibitionFixture(); }
        }

        [UnityTest, Category(SlowCategory), Timeout(180000)]
        public IEnumerator Exhibition_TitleDuringFinalFade_NextStartAdvancesTime_UseInputSystem()
        {
            SessionState.SetBool(ExhibitionPreviewKey, true);
            try
            {
                yield return LoadPersistentScene();
                yield return PlayExhibitionThroughSecondNight();
                var run = Find("RunManager");
                var fade = CampaignSaveTests.Field<Image>(run, "blackFadeImage");
                Assert.That(fade.gameObject.activeInHierarchy && fade.color.a < 1f && !Flag("IsComplete"), Is.True,
                    "Pause while 805's final fade is in progress.");
                yield return Escape();
                Assert.That(Flag("IsPaused") && !Flag("IsComplete"), Is.True);

                var old = demo;
                var lateCompletion = CampaignSaveTests.Field<Action>(run, "HomeRunCompleted");
                var title = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b => b.name == "タイトルへ");
                string pageAfterLateCompletion = null;
                float timeScaleAfterLateCompletion = 0;
                // Deliver the pending fade callback after the real UI click starts the async reload.
                // This makes the old scene's callback order independent of asset-loading speed.
                title.onClick.AddListener(() =>
                {
                    lateCompletion();
                    pageAfterLateCompletion = CampaignSaveTests.Field<string>(old, "page");
                    timeScaleAfterLateCompletion = Time.timeScale;
                });
                yield return Ui("タイトルへ");
                Assert.That(pageAfterLateCompletion, Is.EqualTo("Loading"));
                Assert.That(timeScaleAfterLateCompletion, Is.EqualTo(gameSpeed));
                yield return Until(() => old == null, "title scene loads");
                RebindPersistentScene();
                yield return null;
                AssertTitleOpening();
                yield return SkipTitleForMenu();
                AssertExhibitionTitle();
                yield return Ui("はじめる");
                double began = Time.timeAsDouble;
                yield return Until(() => !Flag("IsTransitioning"), "the reloaded introduction reveals");
                Assert.That(Time.timeScale, Is.EqualTo(gameSpeed));
                Assert.That(Time.timeAsDouble - began, Is.GreaterThan(1d));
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
                AssertTitleOpening();
                yield return SkipTitleForMenu();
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

                yield return Ui("設定");
                yield return ClickUi("上下反転：オフ");
                yield return ClickUi("戻る");
                Assert.That(CampaignSaveTests.Field<bool>(demo, "inverted"), Is.True);
                yield return Until(() => !CampaignSaveTests.Field<bool>(demo, "inverted"), "title idle clears visitor settings");
                Assert.That(old == demo && old != null, Is.True, "Title idle clears settings without replaying the introduction.");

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
                yield return null;
                yield return Escape();
                Assert.That(keyboard.anyKey.isPressed, Is.False);
                Assert.That(Flag("IsPaused"), Is.True);
                yield return Until(() => HasExhibitionText(warning), "warning before the timeout");
                Assert.That(Time.timeScale, Is.Zero);
                yield return Until(() => old == null, "timeout from pause returns to title");
                RebindPersistentScene();
                yield return null;
                AssertTitleOpening();
                yield return SkipTitleForMenu();
                AssertExhibitionTitle();
                Assert.That(File.ReadAllText(progress), Is.EqualTo(existing));
                Assert.That(File.GetLastWriteTimeUtc(progress), Is.EqualTo(before));
                Assert.That(Directory.GetFiles(saveDirectory), Is.EqualTo(new[] { progress }));
                yield return AssertTitleStartsZero();
            }
            finally
            {
                if (timings != null) UnityEngine.Object.Destroy(timings);
                ResetExhibitionFixture();
            }
        }

        private IEnumerator PlayExhibitionThroughSecondNight(bool verifyOrientation = false)
        {
            yield return PlayExhibitionZero(verifyOrientation && IsOrientationCaptureRequested
                ? SetExhibitionReadabilityPlan : null, verifyOrientation);
            var story = Find("HomecomingCampaign");
            for (int night = 1; night <= 2; night++)
            {
                Assert.That(StoryInt(story, "CurrentNight"), Is.EqualTo(night));
                if (verifyOrientation)
                {
                    yield return WaitUnscaled(1.5f);
                    Assert.That(VisibleIntroductionHint, Is.EqualTo("None"));
                    Assert.That(HasExhibitionText("部屋番号を入力"), Is.False);
                    var notice = CampaignSaveTests.Field<Component>(demo, "exhibitionNotice");
                    yield return CaptureNotice(CampaignSaveTests.Field<TMP_Text>(notice, "bodyView"), $"night-{night}-notice.png");
                }
                yield return BoardFromHall();
                Assert.That(StoryInt(story, "HomeRide"), Is.EqualTo(night + 1));
                yield return VerifyPhysicalArrivals(story, night + 1, recoverHijack: false);
                yield return EnterExhibitionHome();
                if (night == 1)
                {
                    if (verifyOrientation) yield return VerifyExhibitionNightTitle(2);
                    yield return Until(() => StoryInt(story, "CurrentNight") == 2 && !Flag("IsTransitioning"), "night two starts");
                }
            }
        }

        [UnityTest, Category(SlowCategory), Timeout(60000)]
        public IEnumerator Exhibition_KeypadHintReturnsTwentySecondsAfterCancellingDigits_UseInputSystem()
        {
            const string prompt = "部屋番号を入力";
            SessionState.SetBool(ExhibitionPreviewKey, true);
            try
            {
                yield return LoadPersistentScene();
                yield return Ui("はじめる");
                yield return Until(() => !Flag("IsTransitioning"), "exhibition introduction opens");
                yield return WalkTo(new Vector3(-2.05f, .95f, Control("805_郵便受け").z));
                yield return ClickAt(Control("805_郵便受け"));
                yield return WalkTo(new Vector3(1.48f, .95f, -6.2f));
                yield return Until(() => HasExhibitionText(prompt), "initial keypad hint", 21f);
                yield return ClickAt(Control("EntranceKey_8"));
                Assert.That(FindSceneText("入力番号").text, Is.EqualTo("8--"));
                yield return ClickAt(Control("EntranceKey_C"));
                Assert.That(FindSceneText("入力番号").text, Is.EqualTo("---"));
                float elapsed = CampaignSaveTests.Field<float>(demo, "hintElapsed");
                Assert.That(elapsed, Is.LessThan(.25f), "Cancelling the entered digit starts a fresh wait.");
                double sinceCancel = Time.timeAsDouble - elapsed;
                yield return Until(() => Time.timeAsDouble - sinceCancel >= 19.75, "wait just under twenty seconds", 21f);
                Assert.That(HasExhibitionText(prompt), Is.False);
                yield return Until(() => HasExhibitionText(prompt), "keypad hint returns");
                Assert.That(Time.timeAsDouble - sinceCancel, Is.InRange(19.95d, 20.2d));
            }
            finally { ResetExhibitionFixture(); }
        }

        private IEnumerator PlayExhibitionZero(Action<Component> setPlan = null, bool verifyOrientation = false)
        {
            yield return SkipTitleForMenu();
            AssertExhibitionTitle();
            if (verifyOrientation)
            {
                yield return CaptureOrientation("title.png");
                yield return Ui("設定");
                yield return CaptureOrientation("settings.png");
                yield return Ui("戻る");
            }
            yield return Ui("はじめる");
            if (verifyOrientation) yield return VerifyExhibitionNightTitle(0);
            yield return Until(() => !Flag("IsTransitioning"), "exhibition introduction opens");
            var story = Find("HomecomingCampaign");
            setPlan?.Invoke(story);
            if (verifyOrientation)
            {
                Assert.That(VisibleIntroductionHint, Is.EqualTo("None"), "The handoff does not immediately highlight the mailbox.");
                yield return WaitForHint("Mailbox", "exhibitionMailboxLight");
                var plate = FindSceneText("部屋番号_805").transform;
                var light = HintLight("exhibitionMailboxLight");
                yield return CaptureHintPair("mailbox-start", light, plate);
                yield return CaptureHintPair("mailbox-near", light, plate, plate.position + Vector3.right * .72f);
            }
            yield return WalkTo(new Vector3(-2.05f, .95f, Control("805_郵便受け").z));
            if (verifyOrientation)
            {
                yield return Aim(Control("805_郵便受け"));
                yield return Until(() => GameObject.Find("805_郵便受け_▲") != null, "the normal marker still appears with the delayed light");
            }
            yield return ClickAt(Control("805_郵便受け"));
            if (verifyOrientation) Assert.That(HintLight("exhibitionMailboxLight").enabled, Is.False);
            yield return WalkTo(new Vector3(1.48f, .95f, -6.2f));
            if (verifyOrientation)
            {
                yield return WaitForHint("Keypad");
                Assert.That(HasExhibitionText("部屋番号を入力"), Is.True);
                yield return CaptureNotice(FindSceneText("入力番号"), "keypad-hint.png");
                yield return ClickAt(Control("EntranceKey_C"));
                Assert.That(HasExhibitionText("部屋番号を入力"), Is.True, "Cancel with an empty input keeps the keypad hint.");
            }
            yield return ClickAt(Control("EntranceKey_8"));
            if (verifyOrientation)
            {
                Assert.That(VisibleIntroductionHint, Is.EqualTo("None"));
                Assert.That(FindSceneText("入力番号").text, Is.EqualTo("8--"));
            }
            foreach (string digit in new[] { "0", "5" }) yield return ClickAt(Control("EntranceKey_" + digit));
            var access = Find("EntranceAccessController");
            yield return Until(() => (bool)CampaignSaveTests.Get(access, "DoorOpen"), "entrance doors open");
            yield return WalkTo(new Vector3(0, .95f, -6.2f));
            yield return WalkTo(new Vector3(0, .95f, -3.5f));
            if (verifyOrientation)
            {
                yield return CaptureNotice(FindSceneText("Body", "01_帰宅の手順_文章編集"), "lobby-notice.png");
                yield return WaitForHint("Call", "exhibitionCallLight");
                yield return CaptureNotice(FindSceneText("CallLegend"), "call-hint.png");
                yield return BoardCabin();
                Assert.That(HintLight("exhibitionCallLight").enabled, Is.False);
                var cabinNotice = fixtureScene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<MeshRenderer>())
                    .Single(r => r.name == "Notice" && r.sharedMaterial != null && r.sharedMaterial.name == "VIS003Notice");
                yield return CaptureNoticeAt(cabinNotice.transform, "cabin-notice.png");
                yield return ClickAt(Control("Floor8"));
                yield return WaitState("Travelling");
            }
            else yield return BoardFromHall();
            yield return WaitState("Arrived");
            Assert.That(StoryInt(story, "HomeRide"), Is.EqualTo(1));
            if (verifyOrientation)
            {
                yield return WaitForHint("Home", "exhibitionHomeLight");
                if (IsOrientationCaptureRequested)
                {
                    yield return WalkTo(new Vector3(0, .95f, .7f));
                    var plate = FindSceneText("室番号_805").transform;
                    var light = HintLight("exhibitionHomeLight");
                    yield return CaptureHintPair("home-landing", light, plate);
                    yield return CaptureHintPair("home-near", light, plate, plate.position + Vector3.forward * 2.2f);
                }
            }
            yield return EnterExhibitionHome(verifyOrientation);
            if (verifyOrientation)
            {
                yield return VerifyExhibitionNightTitle(1);
            }
            yield return Until(() => StoryInt(story, "CurrentNight") == 1 && !Flag("IsTransitioning"), "night one starts");
        }

        private IEnumerator EnterExhibitionHome(bool verifyHintClears = false)
        {
            yield return WalkTo(new Vector3(0, .95f, -10.7f));
            if (verifyHintClears)
                Assert.That(HintLight("exhibitionHomeLight").enabled, Is.False, "Approaching 805 clears the cue.");
            yield return ClickAt(Control("HomeDoor"));
        }

        private static string[] ExhibitionPlanNames(Component story) =>
            ((System.Collections.IEnumerable)CampaignSaveTests.Get(story, "ExhibitionEncounters"))
                .Cast<UnityEngine.Object>().Select(encounter => encounter.name).ToArray();

        private static void SetExhibitionFirstNightEncounter(Component story, int floor, bool retryAfterDeath)
        {
            var settings = CampaignSaveTests.Get(story, "Exhibition");
            var sample = (UnityEngine.Object[][])CampaignSaveTests.Call(settings, "Draw", new System.Random(0));
            for (int seed = 0; seed < 1024; seed++)
            {
                var random = new System.Random(seed);
                var first = (UnityEngine.Object[])CampaignSaveTests.Call(settings, "DrawNight", random, 1, sample);
                if (first[0].name != $"other_home_{floor}") continue;
                if (retryAfterDeath)
                {
                    sample[1] = first;
                    var retry = (UnityEngine.Object[])CampaignSaveTests.Call(settings, "DrawNight", random, 1, sample);
                    if (retry[0].name != "hijack") continue;
                }
                CampaignSaveTests.Set(story, "random", new System.Random(seed));
                return;
            }
            Assert.Fail("The exhibition configuration cannot draw the seeded first ride and retry.");
        }

        private IEnumerator ReachExhibitionOtherHome(int floor)
        {
            yield return BoardFromHall();
            Assert.That(StoryInt(Find("HomecomingCampaign"), "HomeRide"), Is.EqualTo(2));
            yield return VerifyExhibitionRideFloors(1, floor);
            yield return Until(() => OtherHomeShowing() && EncounterState() == "Diagnosis", "first ride arrives at the other home");
            Assert.That(DisplayedFloor(), Is.EqualTo(floor));
        }

        private IEnumerator VerifyExhibitionRideFloors(int start, int end)
        {
            float rideSeconds = CampaignSaveTests.Field<float>(journey, "activeTravelSeconds");
            float expected = (float)GameAccess.Call(Find("ElevatorTuning"), "TravelSeconds", (float)(end - start));
            Assert.That(rideSeconds, Is.EqualTo(expected).Within(.03f));
            var visited = new List<int>();
            yield return Until(() =>
            {
                int floor = DisplayedFloor();
                if (visited.Count == 0 || visited[visited.Count - 1] != floor) visited.Add(floor);
                return State != "Travelling";
            }, $"ride from {start} to {end}");
            Assert.That(visited, Is.EqualTo(Enumerable.Range(start, end - start + 1)));
            TestContext.WriteLine($"{start} → {end}: {rideSeconds:F2}s.");
        }

        private string ExhibitionNoticeBody()
        {
            var notice = CampaignSaveTests.Field<Component>(demo, "exhibitionNotice");
            return CampaignSaveTests.Field<TMP_Text>(notice, "bodyView").text;
        }

        private void AssertExhibitionTitle()
        {
            var buttons = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Select(b => b.name);
            Assert.That(buttons, Does.Contain("はじめる"));
            Assert.That(buttons, Does.Not.Contain("続きから"));
            Assert.That(buttons, Does.Not.Contain("終了"));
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
