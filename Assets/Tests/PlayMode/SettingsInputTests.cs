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
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace GraduationProject.Tests
{
    public partial class PlayableDemoTests
    {
        private bool FpsVisible => CampaignSaveTests.Field<TMP_Text>(demo, "fpsText") is { isActiveAndEnabled: true };
        private string SettingsPage => CampaignSaveTests.Field<string>(demo, "page");
        private Vector2Int AppliedDisplaySize => CampaignSaveTests.Field<Vector2Int>(demo, "displaySize");
        private bool AppliedFullscreen => CampaignSaveTests.Field<bool>(demo, "displayFullscreen");
        private const string ToggleFullscreen = "全画面／ウィンドウを切り替える";

        [UnityTest, Timeout(30000)]
        public IEnumerator Homecoming_DisplaySettings_ApplyAndPersist_UseInputSystem()
        {
            yield return LoadPersistentScene();
            yield return Ui("設定");
            int initialQuality = QualitySettings.GetQualityLevel();
            string qualityButton = ActiveButtonWithPrefix("画質：");
            yield return ClickUi(qualityButton);
            int selectedQuality = QualitySettings.GetQualityLevel();
            Assert.That(selectedQuality, Is.EqualTo((initialQuality + 1) % QualitySettings.names.Length));
            Assert.That(ActiveButtonWithPrefix("画質："), Is.Not.EqualTo(qualityButton));

            yield return ClickUi("fps表示：オフ");
            Assert.That(FpsVisible, Is.True);
            yield return ClickUi("fps表示：オン");
            Assert.That(FpsVisible, Is.False);
            yield return ClickUi("fps表示：オフ");

            yield return ClickUi(ActiveButtonWithPrefix("解像度："));
            Assert.That(SettingsPage, Is.EqualTo("Resolutions"));
            var expected = Screen.resolutions.Select(res => new Vector2Int(res.width, res.height)).Distinct().Take(6).ToArray();
            if (expected.Length == 0) expected = new[] { new Vector2Int(Screen.width, Screen.height) };
            var candidates = ActiveButtonNames().Where(label => label.StartsWith("解像度：", StringComparison.Ordinal));
            Assert.That(candidates, Is.EquivalentTo(expected.Select(size => $"解像度：{size.x} × {size.y}")));
            var selectedSize = expected[0];
            yield return ClickUi($"解像度：{selectedSize.x} × {selectedSize.y}");
            Assert.That(SettingsPage, Is.EqualTo("Settings"));
            Assert.That(CampaignSaveTests.Field<Vector2Int>(demo, "displaySize"), Is.EqualTo(selectedSize));
            Assert.That(File.Exists(Path.Combine(saveDirectory, "profile.json")), Is.True);

            yield return LoadPersistentScene();
            Assert.That(QualitySettings.GetQualityLevel(), Is.EqualTo(selectedQuality));
            Assert.That(FpsVisible, Is.True);
            Assert.That(CampaignSaveTests.Field<Vector2Int>(demo, "displaySize"), Is.EqualTo(selectedSize));
        }

        [Test]
        public void ExhibitionResolutionChoices_AddDefaultAndCapEachDimension()
        {
            var desktop = new Vector2Int(2560, 1440);
            var defaults = new Vector2Int(1920, 1200);
            var one = new Vector2Int(1280, 800);
            var modes = new[] { one, one, desktop, new Vector2Int(3840, 1080), new Vector2Int(1600, 1600) };
            var choose = GameAccess.Type("DemoSession").GetMethod("ExhibitionResolutionChoices", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(choose.Invoke(null, new object[] { modes, desktop, defaults }), Is.EqualTo(new[] { defaults, one, desktop }));
            Assert.That(choose.Invoke(null, new object[] { modes, one, defaults }), Is.EqualTo(new[] { defaults, one }));
        }

        [Test]
        public void WindowSize_CapsBothDimensionsAndPrefersDesktopAspect()
        {
            var desktop = new Vector2Int(1920, 1080);
            var preferred = new Vector2Int(1600, 900);
            var modes = new[] { new Vector2Int(1680, 1050), new Vector2Int(1824, 912), new Vector2Int(1728, 972),
                new Vector2Int(1650, 960), preferred };
            var choose = GameAccess.Type("DemoSession").GetMethod("WindowSize", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(choose.Invoke(null, new object[] { desktop, desktop, modes }), Is.EqualTo(new Vector2Int(1728, 972)));
            Assert.That(choose.Invoke(null, new object[] { desktop, desktop, modes.Where(mode => mode.x != 1728) }),
                Is.EqualTo(preferred), "A larger mismatched aspect does not outrank a native-aspect mode.");
            Assert.That(choose.Invoke(null, new object[] { desktop, desktop, new[] { modes[0], modes[1] } }),
                Is.EqualTo(new Vector2Int(1632, 918)), "Fallback preserves the original aspect.");
        }

        [UnityTest]
        public IEnumerator Homecoming_FullscreenRoundTrip_RestoresSavedSize()
        {
            yield return VerifyFullscreenRoundTrip(saveDirectory, owner: false);
        }

        [UnityTest]
        public IEnumerator Exhibition_OwnerFullscreenRoundTrip_RestoresSavedSize()
        {
            string ownerDirectory = Path.Combine(saveDirectory, "Exhibition");
            SessionState.SetBool(ExhibitionPreviewKey, true);
            DemoTestField("TestExhibitionSettingsDirectory").SetValue(null, ownerDirectory);
            try { yield return VerifyFullscreenRoundTrip(ownerDirectory, owner: true); }
            finally { ResetExhibitionFixture(); }
        }

        private IEnumerator VerifyFullscreenRoundTrip(string profileDirectory, bool owner)
        {
            var desktop = Screen.currentResolution;
            var full = new Vector2Int(desktop.width * 19 / 20, desktop.height * 19 / 20);
            CampaignSaveTests.WriteLegacyFullscreenProfile(profileDirectory, full);
            yield return LoadPersistentScene();
            Assert.That(AppliedFullscreen, Is.True);
            Assert.That(AppliedDisplaySize, Is.EqualTo(full));
            yield return OpenDisplayMenu(owner);
            yield return ClickUi(ToggleFullscreen);
            AssertWindowFits();

            if (owner)
            {
                var oversizedDefault = new Vector2Int(desktop.width + 100, desktop.height + 100);
                CampaignSaveTests.Set(demo, "defaultDisplaySize", oversizedDefault);
                yield return ClickUi(ActiveButtonWithPrefix("解像度："));
                yield return ClickUi($"解像度：{oversizedDefault.x} × {oversizedDefault.y}");
                AssertWindowFits();
            }
            var window = AppliedDisplaySize;
            yield return LoadPersistentScene();
            Assert.That(AppliedFullscreen, Is.False);
            Assert.That(AppliedDisplaySize, Is.EqualTo(window));
            yield return OpenDisplayMenu(owner);
            yield return ClickUi(ToggleFullscreen);
            Assert.That(AppliedFullscreen, Is.True);
            Assert.That(AppliedDisplaySize, Is.EqualTo(full));

            yield return LoadPersistentScene();
            Assert.That(AppliedFullscreen, Is.True);
            Assert.That(AppliedDisplaySize, Is.EqualTo(full), "The fullscreen dimensions survive reloading the saved profile.");
            yield return OpenDisplayMenu(owner);
            yield return ClickUi(ToggleFullscreen);
            Assert.That(AppliedDisplaySize, Is.EqualTo(window));
        }

        private IEnumerator OpenDisplayMenu(bool owner)
        {
            if (owner)
            {
                yield return SkipTitleForMenu();
                yield return HoldOwnerKeys();
            }
            else yield return Ui("設定");
        }

        [UnityTest]
        public IEnumerator Exhibition_OwnerIdleWarningAndShutdownConfirmation_UseInputSystem()
        {
            SessionState.SetBool(ExhibitionPreviewKey, true);
            try
            {
                yield return LoadPersistentScene();
                yield return SkipTitleForMenu();
                yield return HoldOwnerKeys();
                CampaignSaveTests.Set(demo, "fullscreenSize", new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height));
                CampaignSaveTests.Set(demo, "displayFullscreen", true);
                yield return ClickUi(ToggleFullscreen);
                AssertWindowFits();
                yield return ClickUi(ActiveButtonWithPrefix("解像度："));
                Assert.That(SettingsPage, Is.EqualTo("Resolutions"));
                var desktop = Screen.currentResolution;
                var defaults = CampaignSaveTests.Field<Vector2Int>(demo, "defaultDisplaySize");
                const string prefix = "解像度：";
                var choices = ActiveButtonNames().Where(label => label.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
                string defaultLabel = $"{prefix}{defaults.x} × {defaults.y}";
                Assert.That(choices, Does.Contain(defaultLabel));
                foreach (string label in choices.Where(label => label != defaultLabel))
                {
                    var dimensions = label.Substring(prefix.Length).Split('×');
                    Assert.That(int.Parse(dimensions[0]), Is.LessThanOrEqualTo(desktop.width));
                    Assert.That(int.Parse(dimensions[1]), Is.LessThanOrEqualTo(desktop.height));
                }
                yield return ClickUi("戻る");
                yield return ClickUi("終了");
                Assert.That(HasExhibitionText("本当に終了しますか？"), Is.True);
                Assert.That(ExhibitionQuitAllowed(), Is.False);
                yield return CaptureOrientation("owner-quit-confirmation.png");
                yield return ClickUi("戻る");
                Assert.That(SettingsPage, Is.EqualTo("ExhibitionOwner"));
                Assert.That(ExhibitionQuitAllowed(), Is.False);

                const string warning = "操作がないため、まもなくタイトルに戻ります";
                foreach (string submenu in new[] { "owner", "resolutions", "confirmation" })
                {
                    if (submenu == "resolutions") yield return ClickUi(ActiveButtonWithPrefix(prefix));
                    if (submenu == "confirmation") yield return ClickUi("終了");
                    CampaignSaveTests.Set(demo, "lastActivity", Time.unscaledTimeAsDouble - 51d);
                    yield return Until(() => HasExhibitionText(warning), "owner idle shows the warning in " + submenu);
                    CampaignSaveTests.Set(demo, "lastActivity", Time.unscaledTimeAsDouble - 61d);
                    yield return Until(() => SettingsPage == "Title", "owner idle returns to title in " + submenu);
                    Assert.That(HasExhibitionText(warning), Is.False);
                    Assert.That(ExhibitionQuitAllowed(), Is.False);
                    if (submenu != "confirmation") yield return HoldOwnerKeys();
                }
            }
            finally { ResetExhibitionFixture(); }
        }

        private void AssertWindowFits()
        {
            var desktop = Screen.currentResolution;
            Assert.That(AppliedFullscreen, Is.False);
            Assert.That(AppliedDisplaySize.x, Is.Positive.And.LessThanOrEqualTo(desktop.width * 9 / 10));
            Assert.That(AppliedDisplaySize.y, Is.Positive.And.LessThanOrEqualTo(desktop.height * 9 / 10));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Exhibition_OwnerHoldQuitAndResetAcrossReload_UseInputSystem()
        {
            string ownerDirectory = Path.Combine(saveDirectory, "Exhibition");
            SessionState.SetBool(ExhibitionPreviewKey, true);
            DemoTestField("TestExhibitionSettingsDirectory").SetValue(null, ownerDirectory);
            try
            {
                yield return LoadPersistentScene();
                yield return SkipTitleForMenu();
                Assert.That(ExhibitionQuitAllowed(), Is.False);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftShift, Key.O));
                yield return new WaitForSecondsRealtime(.2f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                Assert.That(SettingsPage, Is.EqualTo("Title"));

                yield return HoldOwnerKeys();
                yield return ClickUi("fps表示：オフ");
                yield return SettingsSlider("音量", .3f);
                Assert.That(AudioListener.volume, Is.InRange(.25f, .35f));
                float ownerVolume = AudioListener.volume;
                yield return ClickUi("戻る");
                Assert.That(File.Exists(Path.Combine(ownerDirectory, "profile.json")), Is.True);
                Assert.That(File.Exists(Path.Combine(ownerDirectory, "progress.json")), Is.False);
                Assert.That(ExhibitionQuitAllowed(), Is.False);

                yield return Ui("設定");
                Assert.That(ActiveButtonNames(), Has.None.StartsWith("画質："));
                Assert.That(ActiveButtonNames(), Has.None.StartsWith("解像度："));
                Assert.That(ActiveButtonNames(), Has.None.StartsWith("fps表示："));
                yield return SettingsSlider("音量", .7f);
                yield return ClickUi("上下反転：オフ");
                yield return ClickUi("戻る");
                Assert.That(AudioListener.volume, Is.InRange(.65f, .75f));
                yield return Ui("はじめる");
                yield return Escape();
                var previous = demo;
                yield return ClickUi("タイトルへ");
                yield return Until(() => previous == null, "exhibition reloads to title");
                RebindPersistentScene();
                Assert.That(AudioListener.volume, Is.EqualTo(ownerVolume).Within(.001f));
                Assert.That(CampaignSaveTests.Field<bool>(demo, "inverted"), Is.False);
                Assert.That(FpsVisible, Is.True);
                Assert.That(Save, Is.Null);

                yield return SkipTitleForMenu();
                yield return HoldOwnerKeys();
                Assert.That(ExhibitionQuitAllowed(), Is.False);
                yield return ClickUi("終了");
                Assert.That(ExhibitionQuitAllowed(), Is.False);
                yield return ClickUi("終了する");
                Assert.That(ExhibitionQuitAllowed(), Is.True);
            }
            finally { ResetExhibitionFixture(); }
        }

        private static bool ExhibitionQuitAllowed() =>
            (bool)GameAccess.Type("DemoSession").GetMethod("AllowExhibitionQuit", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, null);

        private IEnumerator HoldOwnerKeys()
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightShift, Key.O));
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.That(SettingsPage, Is.EqualTo("Title"));
            yield return Until(() => SettingsPage == "ExhibitionOwner", "Shift and O open owner settings after two seconds");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private static string[] ActiveButtonNames() =>
            UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Select(button => button.name).ToArray();

        private static string ActiveButtonWithPrefix(string prefix) =>
            ActiveButtonNames().Single(label => label.StartsWith(prefix, StringComparison.Ordinal));

        private IEnumerator SettingsSlider(string label, float position)
        {
            var slider = UnityEngine.Object.FindObjectsByType<Slider>(FindObjectsSortMode.None)
                .Single(control => control.transform.parent.name == label);
            var rect = (RectTransform)slider.transform;
            var point = rect.TransformPoint(new Vector3(Mathf.Lerp(rect.rect.xMin, rect.rect.xMax, position), rect.rect.center.y));
            InputSystem.QueueDeltaStateEvent(mouse.position, RectTransformUtility.WorldToScreenPoint(null, point));
            yield return null;
            yield return null;
            Press(mouse.leftButton, queueEventOnly: true);
            yield return null;
            Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
        }
    }
}
#endif
