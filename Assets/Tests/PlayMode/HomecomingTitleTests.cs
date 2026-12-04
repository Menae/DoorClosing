#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace GraduationProject.Tests
{
    public partial class PlayableDemoTests
    {
        private const string TitleSkipControl = "タイトル演出をスキップ";
        private const string TitleCopy = "ドアが閉まります";
        private const string TitleCredit = "音声: VOICEVOX:冥鳴ひまり、VOICEVOX:白上虎太郎";
        private bool TitleOpening => CampaignSaveTests.Field<bool>(demo, "titleOpening");
        private Component TitleShot => CampaignSaveTests.Field<Component>(demo, "titleShot");
        private static bool CaptureTitleEvidence => SessionState.GetBool("TITLE-001.Capture", false);
        private double TitleShotStarted => CampaignSaveTests.Field<double>(TitleShot, "shotStarted");
        private float TitleShotElapsed => CampaignSaveTests.Field<float>(TitleShot, "shotElapsed");
        private CanvasGroup TitleCard => CampaignSaveTests.Field<CanvasGroup>(demo, "titleCard");

        [UnityTest]
        public IEnumerator Homecoming_TitleSettingsReturnKeepsClosedDoorsAndFullCard()
        {
            yield return LoadPersistentScene();
            yield return Until(() => !TitleOpening, "the title shot closes naturally", 12);
            Assert.That(TitleShot.GetComponent<AudioSource>(), Is.Null);
            yield return VerifyTitleSettingsReturn("main-menu.png");
        }

        [UnityTest]
        public IEnumerator Exhibition_TitleSettingsReturnKeepsClosedDoorsAndFullCard()
        {
            SessionState.SetBool(ExhibitionPreviewKey, true);
            try
            {
                yield return LoadPersistentScene();
                yield return SkipTitleForMenu();
                yield return VerifyTitleSettingsReturn("exhibition-menu.png");
                AssertExhibitionTitle();
            }
            finally { ResetExhibitionFixture(); }
        }

        private IEnumerator VerifyTitleSettingsReturn(string screenshot)
        {
            double started = TitleShotStarted;
            yield return ClickUi("設定");
            Assert.That(HasExhibitionText(TitleCredit), Is.False);
            yield return ClickUi("戻る");
            AssertTitleStillClosed(started);
            if (SessionState.GetBool("TITLE-001.Fix2.Capture", false))
                yield return CaptureGameViewEvidence(screenshot);
        }

        private void AssertTitleStillClosed(double started)
        {
            Assert.That(TitleOpening, Is.False);
            Assert.That(TitleShotStarted, Is.EqualTo(started), "Returning must not begin a new shot.");
            foreach (var (door, visual) in new[] { ("leftDoor", "leftVisual"), ("rightDoor", "rightVisual") })
                Assert.That(CampaignSaveTests.Field<Transform>(TitleShot, visual).localPosition,
                    Is.EqualTo(CampaignSaveTests.Field<Transform>(TitleShot, door).localPosition));
            Assert.That(TitleShot.GetComponent<AudioSource>(), Is.Null);
            Assert.That(HasExhibitionText(TitleCredit), Is.False);
            Assert.That(TitleCard.alpha, Is.EqualTo(1f));
            Assert.That(UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Select(b => b.name),
                Does.Contain("はじめる").And.Not.Contain(TitleSkipControl));
        }

        [UnityTest]
        public IEnumerator Homecoming_TitleClickCannotSkipOpening_UseInputSystem()
        {
            yield return LoadPersistentScene();
            AssertTitleOpening();
            var original = CampaignSaveTests.Field<Transform>(TitleShot, "leftDoor");
            var pose = original.localPosition;
            var renderer = original.GetComponentsInChildren<MeshRenderer>().First(r => r.enabled);
            Assert.That(renderer.forceRenderingOff, Is.True);
            var copy = CampaignSaveTests.Field<Transform>(TitleShot, "leftVisual");
            Assert.That(copy.GetComponentsInChildren<Collider>(true), Is.Empty);
            yield return ClickUi("はじめる");
            Assert.That(TitleOpening, Is.True);
            Assert.That(TitleCard.interactable, Is.False);
            Assert.That(Flag("IsPaused"), Is.True);
            yield return SkipTitleForMenu();
            Assert.That(original.localPosition, Is.EqualTo(pose));
            Assert.That(copy.localPosition, Is.EqualTo(pose));
            Assert.That(TitleShot.GetComponent<AudioSource>(), Is.Null);
            Assert.That(TitleCard.alpha, Is.EqualTo(1f));
            if (CaptureTitleEvidence) yield return CaptureGameViewEvidence("03-main-menu.png");
            yield return AssertTitleStartsZero();
            Assert.That(original.localPosition, Is.EqualTo(pose));
            Assert.That(renderer.forceRenderingOff, Is.False);
            Assert.That(copy.gameObject.activeInHierarchy, Is.False);
            if (CaptureTitleEvidence) yield return CaptureGameViewEvidence("05-zero-entry.png");
        }

        [UnityTest]
        public IEnumerator Homecoming_TitleFullyVisibleStartsWithOneClick_UseInputSystem()
        {
            yield return LoadPersistentScene();
            yield return Until(() => TitleCard.alpha is > .4f and < 1f, "title card is fading", 12);
            var button = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b => b.name == "はじめる");
            var disabledTint = button.targetGraphic.canvasRenderer.GetColor();
            Assert.That(button.IsInteractable(), Is.False);
            Assert.That(button.colors.disabledColor, Is.EqualTo(button.colors.normalColor));
            yield return CapturePolish("title-fading.png");
            yield return Until(() => TitleCard.alpha == 1f, "title card is fully visible", 3);
            Assert.That(TitleOpening, Is.True);
            Assert.That(button.IsInteractable(), Is.True);
            Assert.That(button.targetGraphic.canvasRenderer.GetColor(), Is.EqualTo(disabledTint));
            yield return CapturePolish("title-full.png");
            var copy = CampaignSaveTests.Field<Transform>(TitleShot, "leftVisual");
            var original = CampaignSaveTests.Field<Transform>(TitleShot, "leftDoor");
            Assert.That(copy.localPosition, Is.Not.EqualTo(original.localPosition));
            yield return ClickUi("はじめる");
            Assert.That(TitleOpening, Is.False);
            Assert.That(Flag("IsTransitioning"), Is.True, "The first click on the finished card begins the opening.");
            Assert.That(copy.localPosition, Is.EqualTo(original.localPosition));
        }

        [UnityTest]
        public IEnumerator Exhibition_TitleKeyboardCannotSkipOpening_UseInputSystem()
        {
            SessionState.SetBool(ExhibitionPreviewKey, true);
            try
            {
                yield return LoadPersistentScene();
                AssertTitleOpening();
                yield return Escape();
                Assert.That(TitleOpening, Is.True);
                Assert.That(TitleCard.interactable, Is.False);
                yield return SkipTitleForMenu();
                Assert.That(HasExhibitionText(TitleCopy), Is.True);
                Assert.That(TitleCard.alpha, Is.EqualTo(1f));
                AssertExhibitionTitle();
                Play005Shot("11-title.png");
                var nights = new[]{"零夜","一夜","二夜","三夜","四夜"};
                for (int i=0;i<nights.Length;i++)
                    Assert.That(GameAccess.Type("GameTextCollection").GetMethod("NightName",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                        .Invoke(null,new object[]{demo,i}), Is.EqualTo(nights[i]));
                if (CaptureTitleEvidence) yield return CaptureGameViewEvidence("04-exhibition-menu.png");
                yield return AssertTitleStartsZero();
                Assert.That(Save, Is.Null);
            }
            finally { ResetExhibitionFixture(); }
        }

        [UnityTest]
        public IEnumerator Homecoming_TitleLongFrameStillShowsOpening()
        {
            yield return LoadPersistentScene();
            AssertTitleOpening();

            // Model a single blocked main-thread frame after the scene has initialized.
            // The old wall-clock timeline consumed the whole 4.4-second shot here.
            System.Threading.Thread.Sleep(4600);
            yield return null;
            yield return null;

            AssertTitleOpening();
        }

        [UnityTest]
        public IEnumerator Homecoming_TitleDoorsCloseAndRevealTitleWithoutInput()
        {
            yield return LoadPersistentScene();
            AssertTitleOpening();
            var original = CampaignSaveTests.Field<Transform>(TitleShot, "leftDoor");
            var copy = CampaignSaveTests.Field<Transform>(TitleShot, "leftVisual");
            var opened = copy.localPosition;
            var closed = original.localPosition;
            yield return Until(() => TitleShotElapsed >= .75f, "open hold", 2);
            Assert.That(TitleCard.alpha, Is.Zero);
            Assert.That(copy.localPosition, Is.EqualTo(opened));
            yield return Until(() => TitleCard.alpha > 0f, "card begins fading with the closing doors", 3);
            float firstVisible = TitleShotElapsed;
            Assert.That(firstVisible, Is.InRange(1f, 1.11f));
            yield return Until(() => TitleShotElapsed >= 1.5f, "half a second into closing", 2);
            Assert.That(TitleCard.alpha, Is.EqualTo((TitleShotElapsed - 1f) / 1.5f).Within(.015f));
            Fix3Shot("title-1p5s");
            Assert.That(copy.localPosition.x, Is.GreaterThan(opened.x).And.LessThan(closed.x));
            Assert.That(original.localPosition, Is.EqualTo(closed));
            Assert.That(TitleCard.interactable, Is.False);
            yield return Until(() => TitleCard.interactable && TitleCard.blocksRaycasts, "card accepts input", 2);
            Assert.That(TitleCard.alpha, Is.EqualTo(1f));
            Assert.That(TitleShotElapsed, Is.InRange(2.5f, 2.61f));
            TestContext.WriteLine($"Card starts at {firstVisible:F3} s, accepts input at {TitleShotElapsed:F3} s.");
            Assert.That(TitleOpening, Is.True);
            yield return SkipTitleForMenu();
            Assert.That(TitleShotElapsed, Is.GreaterThanOrEqualTo(4.39f));
            Assert.That(copy.localPosition, Is.EqualTo(closed));
            Assert.That(HasExhibitionText(TitleCopy), Is.True);
            Assert.That(TitleShot.GetComponent<AudioSource>(), Is.Null);
            Assert.That(HasExhibitionText(TitleCredit), Is.False);
            var credits = CampaignSaveTests.Field<System.Array>(Find("HomecomingCredits"), "pages");
            var voices = credits.Cast<object>().Select(p => CampaignSaveTests.Field<string>(p, "body"))
                .Single(body => body.Contains("VOICEVOX:"));
            Assert.That(voices, Does.Contain("VOICEVOX:冥鳴ひまり").And.Contain("VOICEVOX:白上虎太郎"));
            Assert.That(UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .Select(button => button.name), Does.Contain("はじめる"));
            Assert.That(StoryInt(Find("HomecomingCampaign"), "CurrentNight"), Is.Zero);
            Assert.That(State, Is.EqualTo("WaitingForCall"));
            if (CaptureTitleEvidence) yield return CaptureGameViewEvidence("02-doors-closed.png");
        }

        private void AssertTitleOpening()
        {
            Assert.That(TitleOpening, Is.True);
            Assert.That(Flag("IsPaused"), Is.True);
            Assert.That(camera.enabled, Is.False);
            Assert.That(CampaignSaveTests.Field<Camera>(TitleShot, "titleCamera").enabled, Is.True);
            Assert.That(CampaignSaveTests.Field<Canvas>(TitleShot, "gameplayHud").enabled, Is.False);
            Assert.That(TitleCard.alpha, Is.Zero);
            var activeButtons = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b => b.IsInteractable()).Select(b => b.name);
            Assert.That(activeButtons, Does.Not.Contain(TitleSkipControl).And.Not.Contain("はじめる"));
        }

        private IEnumerator SkipTitleForMenu()
        {
            if (TitleOpening) yield return Until(() => !TitleOpening, "title finishes without input", 15);
        }

        private IEnumerator AssertTitleStartsZero()
        {
            var position = player.position;
            var viewPose = camera.transform.localPosition;
            float fov = camera.fieldOfView;
            yield return Ui("はじめる");
            Assert.That(Flag("IsTransitioning"), Is.True, "Start uses the existing black opening.");
            Assert.That(player.position, Is.EqualTo(position), "The title leaves the spawn pose intact during the fade.");
            yield return Until(() => !Flag("IsTransitioning"), "zero night opens");
            Assert.That(Flag("IsIntroduction") && !Flag("IsPaused"), Is.True);
            Assert.That(StoryInt(Find("HomecomingCampaign"), "CurrentNight"), Is.Zero);
            Assert.That(State, Is.EqualTo("WaitingForCall"));
            Assert.That(player.position.x, Is.EqualTo(position.x).Within(.001f));
            Assert.That(player.position.z, Is.EqualTo(position.z).Within(.001f));
            Assert.That(player.position.y, Is.EqualTo(position.y).Within(.03f), "The controller can settle onto the entrance floor.");
            Assert.That(player.position.z, Is.LessThan(-8f));
            Assert.That(camera.enabled, Is.True);
            Assert.That(camera.transform.localPosition, Is.EqualTo(viewPose));
            Assert.That(camera.fieldOfView, Is.EqualTo(fov));
            Assert.That(CampaignSaveTests.Field<Camera>(TitleShot, "titleCamera").enabled, Is.False);
            Assert.That(CampaignSaveTests.Field<Behaviour>(TitleShot, "grade").enabled, Is.False);
            Assert.That(CampaignSaveTests.Field<Canvas>(TitleShot, "gameplayHud").enabled, Is.True);
            Assert.That(TitleShot.GetComponent<AudioSource>(), Is.Null);
        }
    }
}
#endif
