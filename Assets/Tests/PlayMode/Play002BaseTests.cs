#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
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
        public IEnumerator Homecoming_WalkAndBothShiftsSprint_UseInputSystem()
        {
            yield return LoadSavedNight(2);
            yield return Aim(player.position + Vector3.forward * 2f, true);
            var look = Find("PlayerLook");
            float walk = CampaignSaveTests.Field<float>(look, "moveSpeed");
            float sprint = CampaignSaveTests.Field<float>(look, "sprintSpeed");
            Assert.That(sprint, Is.GreaterThan(walk));

            yield return VerifySpeed(walk, Key.W);
            yield return VerifySpeed(sprint, Key.W, Key.LeftShift);
            yield return VerifySpeed(walk, Key.W);
            yield return VerifySpeed(sprint, Key.W, Key.RightShift);
            yield return VerifySpeed(walk, Key.W);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        }

        private IEnumerator VerifySpeed(float expected, params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            yield return null; // Let the queued key state reach PlayerLook.
            var start = player.position;
            float startTime = Time.time;
            yield return null;
            yield return null;
            var movement = player.position - start;
            float speed = new Vector2(movement.x, movement.z).magnitude / (Time.time - startTime);
            Assert.That(speed, Is.EqualTo(expected).Within(.05f));
        }

        [UnityTest]
        public IEnumerator Homecoming_PauseDisplaysCurrentNight_UseInputSystem()
        {
            yield return LoadSavedNight(2);
            yield return Escape();
            AssertPauseNight("2夜");
            yield return Escape();
            Assert.That(Flag("IsPaused"), Is.False);
            Assert.That(HasExhibitionText("2夜"), Is.False);
        }

        [UnityTest]
        public IEnumerator Exhibition_PauseDisplaysZeroNight_UseInputSystem()
        {
            SessionState.SetBool(ExhibitionPreviewKey, true);
            try
            {
                yield return LoadPersistentScene();
                yield return Ui("はじめる");
                yield return Until(() => !Flag("IsTransitioning"), "night zero has started");
                yield return Escape();
                AssertPauseNight("零夜");
            }
            finally { ResetExhibitionFixture(); }
        }

        private void AssertPauseNight(string expected)
        {
            Assert.That(Flag("IsPaused"), Is.True);
            Assert.That(CampaignSaveTests.Field<string>(demo, "page"), Is.EqualTo("Pause"));
            var panel = CampaignSaveTests.Field<RectTransform>(demo, "panel");
            var label = panel.GetComponentsInChildren<TMP_Text>().Single(t => t.text == expected);
            Canvas.ForceUpdateCanvases();
            var screen = RectTransformUtility.WorldToScreenPoint(null, label.rectTransform.TransformPoint(label.rectTransform.rect.center));
            Assert.That(screen.x, Is.EqualTo(Screen.width * .5f).Within(2f));
            Assert.That(screen.y, Is.InRange(Screen.height * .5f, Screen.height * .75f));
        }

        [UnityTest]
        public IEnumerator AnomalyDebug_FirstRideAndDeathRetryKeepSelectionAndRestoreAudio()
        {
            const string debugScene = "Assets/Scenes/Debug/AnomalyDebug.unity";
            var selected = AssetDatabase.LoadMainAssetAtPath("Assets/Data/other_home_3.asset");
            Assert.That(selected, Is.Not.Null);
            SceneManager.sceneLoaded += ConfigureSelection;
            try
            {
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(debugScene, new LoadSceneParameters(LoadSceneMode.Single));
                yield return Until(() => SceneManager.GetActiveScene().name == "Homecoming", "the debug launcher loads Homecoming");
                RebindPersistentScene();
                yield return null;
                Assert.That(Flag("IsIntroduction") || Flag("IsPaused") || TitleOpening, Is.False);
                Assert.That(Save, Is.Null);
                var story = Find("HomecomingCampaign");
                Assert.That(StoryInt(story, "CurrentNight"), Is.EqualTo(4));
                var tuning = Find("ElevatorTuning");
                GameAccess.Set(tuning, "speedMetresPerMinute", 900f);
                GameAccess.Set(tuning, "rampSeconds", .1f);
                GameAccess.Set(tuning, "doorSlideSeconds", .15f);
                GameAccess.Set(tuning, "チャイムから開扉まで", .05f);
                var run = Find("RunManager");
                var fade = CampaignSaveTests.Field<UnityEngine.UI.Image>(run, "blackFadeImage");

                yield return CheckFirstDebugRide();
                Assert.That(AudioListener.pause, Is.False);
                yield return ClickAt(Control("SideRightEmergency"));
                yield return Until(() => EncounterState() == "Grace", "the first wrong press enters grace");
                yield return ClickAt(Control("SideRightEmergency"));
                yield return Until(() => fade.gameObject.activeInHierarchy, "the second wrong press starts death fade");
                Assert.That(AudioListener.pause, Is.True);
                yield return Until(() => fade.color.a >= .99f, "the death fade reaches black");
                Assert.That(AudioListener.pause, Is.True);
                yield return Until(() => !fade.gameObject.activeInHierarchy, "the entrance is visible again");
                Assert.That(AudioListener.pause, Is.False);
                Assert.That(State, Is.EqualTo("WaitingForCall"));
                yield return CheckFirstDebugRide();
                Assert.That(StoryInt(story, "Attempt"), Is.EqualTo(2));
            }
            finally
            {
                SceneManager.sceneLoaded -= ConfigureSelection;
            }

            void ConfigureSelection(Scene scene, LoadSceneMode mode)
            {
                if (scene.path != debugScene) return;
                var launcher = scene.GetRootGameObjects().Select(g => g.GetComponent(GameAccess.Type("AnomalyDebugStart")))
                    .Single(c => c != null);
                GameAccess.Set(launcher, "anomaly", selected);
                GameAccess.Set(launcher, "night", 4);
            }

            IEnumerator CheckFirstDebugRide()
            {
                yield return BoardFromHall();
                yield return Until(() => EncounterState() == "Diagnosis" && OtherHomeShowing(), "the selected other-home encounter appears");
                var current = CampaignSaveTests.Field<UnityEngine.Object>(Find("BeatStateMachine"), "currentBeat");
                Assert.That(current, Is.Not.SameAs(selected));
                Assert.That(current.name, Does.StartWith(selected.name));
                Assert.That(DisplayedFloor(), Is.EqualTo(3));
                Assert.That(StoryInt(Find("HomecomingCampaign"), "CurrentRide"), Is.EqualTo(1));
            }
        }
    }
}
#endif
