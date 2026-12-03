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

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Ceiling_ClosedAtEightAndEmergencyRecoversFromWrongCall_UseInputSystem()
        {
            yield return LoadSavedNight(1);
            ConfigureFirstHijack("hijack_space");
            ShortenHijackTestTrip();
            var light = CampaignSaveTests.Field<Light>(Find("CabinPowerPresentation"), "cabinLight");
            float intensity = light.intensity;
            yield return BoardFromHall();
            yield return Until(() => EncounterState() == "Diagnosis" && DisplayedFloor() == 8, "ceiling encounter arrives at eight");
            var ceiling = Find("SpatialCabinPresentation");
            yield return Until(() => (float)CampaignSaveTests.Get(ceiling, "CurrentRise") > .4f, "ceiling visibly rises");
            Assert.That(light.intensity, Is.LessThan(intensity));
            Assert.That(CampaignSaveTests.Get(Find("ElevatorController"), "IsTravelling"), Is.False);
            foreach (string control in new[] { "SideRightOpen", "SideRightClose", "SideRightFloor8" })
            {
                yield return ClickAt(Control(control));
                Assert.That(EncounterState(), Is.EqualTo("Diagnosis"), control);
                Assert.That(DoorOpen() || DoorMoving(), Is.False, control);
                Assert.That(DisplayedFloor(), Is.EqualTo(8));
            }
            yield return ClickAt(Control("Intercom"));
            yield return Until(() => EncounterState() == "Grace", "wrong call leads to grace");
            Assert.That(DisplayedFloor(), Is.EqualTo(8));
            Assert.That(light.enabled, Is.False);
            Assert.That(CampaignSaveTests.Get(journey, "EmergencyBlackout"), Is.False);
            yield return Aim(Control("SideRightEmergency"));
            yield return Until(() => GameObject.Find("SideRightEmergency_▲") != null,
                "the emergency interaction marker is visible during ceiling grace");
            yield return ClickAt(Control("SideRightEmergency"));
            yield return WaitState("Arrived");
            Assert.That(DisplayedFloor(), Is.EqualTo(8));
            Assert.That(DoorOpen(), Is.True);
            Assert.That(ceiling == null, Is.True);
            Assert.That(light.isActiveAndEnabled, Is.True);
            Assert.That(light.intensity, Is.EqualTo(intensity).Within(.001f));
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Ceiling_TimeoutKeepsBlackThroughDeathAndRestoresUnderFade_UseInputSystem()
        {
            yield return LoadSavedNight(1);
            ConfigureFirstHijack("hijack_space");
            ShortenHijackTestTrip();
            var run = Find("RunManager");
            var death = CampaignSaveTests.Field<UnityEngine.UI.Image>(run, "blackFadeImage");
            var light = CampaignSaveTests.Field<Light>(Find("CabinPowerPresentation"), "cabinLight");
            float normalLight = light.intensity;
            yield return BoardFromHall();
            yield return Until(() => EncounterState() == "Diagnosis", "closed eighth-floor arrival");
            var ceiling = Find("SpatialCabinPresentation");
            float arrived = Time.time;
            if (CaptureVisualsRequested)
                yield return Aim(Control("Emergency") + new Vector3(-.15f, .75f, 0));
            while (EncounterState() != "Grace")
            {
                Assert.That(Time.time - arrived, Is.LessThan(8.5f));
                Assert.That(DisplayedFloor(), Is.EqualTo(8));
                Assert.That(DoorOpen() || DoorMoving(), Is.False);
                yield return null;
            }
            Assert.That(Time.time - arrived, Is.InRange(7.90f, 8.35f));
            Assert.That(light.enabled, Is.False);
            Assert.That(CampaignSaveTests.Get(journey, "EmergencyBlackout"), Is.False);
            Assert.That(CampaignSaveTests.Field<UnityEngine.UI.Image>(journey, "fade").gameObject.activeSelf, Is.False);
            CaptureVisual("07-raised-ceiling.png");
            float grace = Time.time;
            yield return Until(() => AudioListener.pause, "ignored ceiling times out and silences the death fade", 4);
            Assert.That(Time.time - grace, Is.InRange(2.9f, 3.2f));
            yield return Until(() => death.gameObject.activeSelf, "death fade is visible");
            while (death.color.a < .999f)
            {
                Assert.That(light.enabled, Is.False);
                Assert.That(ceiling != null, Is.True);
                yield return null;
            }
            yield return Until(() => ceiling == null, "restore ceiling under full black");
            Assert.That(light.intensity, Is.EqualTo(normalLight).Within(.001f));
            Assert.That(AudioListener.pause, Is.True);
            yield return Until(() => !AudioListener.pause, "audio resumes after the entrance fade");
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_SecondNightShortOrderOpensAfterRunaway_UseInputSystem()
        {
            yield return LoadSavedNight(2);
            var story = Find("HomecomingCampaign");
            int seed = Enumerable.Range(0, 32).First(value => new System.Random(value).Next(4, 6) == 4);
            CampaignSaveTests.Set(story, "random", new System.Random(seed));
            ShortenHijackTestTrip();
            yield return BoardFromHall();
            Assert.That(StoryInt(story, "HomeRide"), Is.EqualTo(4));
            for (int ride = 1; ride <= 2; ride++)
            {
                yield return Until(() => EncounterState() == "Diagnosis" && StoryInt(story, "CurrentRide") == ride,
                    "provocation before the runaway");
                var beat = CampaignSaveTests.Field<UnityEngine.Object>(Find("BeatStateMachine"), "currentBeat");
                Assert.That(CampaignSaveTests.Get(beat, "Category").ToString(), Is.EqualTo("Provocation"));
                yield return FinishEncounter();
            }
            yield return FinishEncounter();
            yield return WaitState("Arrived");
            Assert.That(StoryInt(story, "CurrentRide"), Is.EqualTo(4));
            Assert.That(DisplayedFloor(), Is.EqualTo(8));
            Assert.That(DoorOpen(), Is.True);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_ExtendingTrueReturnPreparesRunaway_UseInputSystem()
        {
            yield return LoadSavedNight(1);
            ConfigureFirstHijack("hijack");
            ShortenHijackTestTrip();
            var story = Find("HomecomingCampaign");
            using (var settings = new UnityEditor.SerializedObject(story))
            {
                var night = settings.FindProperty("nights").GetArrayElementAtIndex(1);
                night.FindPropertyRelative("longOrder").GetArrayElementAtIndex(0).intValue =
                    System.Convert.ToInt32(GameAccess.Enum("AnomalyCategory", "Lure"));
                var extension = night.FindPropertyRelative("extensionPool");
                extension.arraySize = 1;
                extension.GetArrayElementAtIndex(0).intValue =
                    System.Convert.ToInt32(GameAccess.Enum("AnomalyCategory", "Hijack"));
                settings.FindProperty("firstNight").GetArrayElementAtIndex(1).objectReferenceValue =
                    UnityEditor.AssetDatabase.LoadMainAssetAtPath("Assets/Data/other_home_5.asset");
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            var shaft = Find("ShaftWindowPresentation");
            yield return BoardFromHall();
            yield return Until(OtherHomeShowing, "the fifth-floor false home appears");
            yield return FinishEncounter();
            yield return WaitState("Travelling");
            Assert.That(CampaignSaveTests.Get(story, "NextEncounter"), Is.Null);
            Assert.That(CampaignSaveTests.Field<int>(journey, "travelStartFloor"), Is.EqualTo(5));
            Assert.That(CampaignSaveTests.Get(shaft, "HideEighthLanding"), Is.False);

            yield return ClickAt(Control("Intercom"));
            var target = (UnityEngine.Object)CampaignSaveTests.Get(story, "NextEncounter");
            Assert.That(target.name, Is.EqualTo("hijack"));
            Assert.That(CampaignSaveTests.Get(shaft, "HideEighthLanding"), Is.True);
            var profile = CampaignSaveTests.Field<object>(journey, "travelProfile");
            Assert.That(CampaignSaveTests.Field<bool>(profile, "stopAtDestination"), Is.False);

            yield return FinishEncounter();
            yield return WaitState("Arrived");
            Assert.That(DisplayedFloor(), Is.EqualTo(8));
            Assert.That(DoorOpen(), Is.True);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Homecoming_FourthNightCeilingOpensWithOneChime_UseInputSystem()
        {
            yield return LoadSavedNight(4);
            var story = Find("HomecomingCampaign");
            SelectWireCreakPair(story, allowOtherHome: false);
            var chime = CampaignSaveTests.Field<AudioSource>(Find("ElevatorController"), "arrivalAudioSource");
            var shaft = Find("ShaftWindowPresentation");
            int ceilingRide = 0;
            for (int seed = 0; seed < 32; seed++)
            {
                CampaignSaveTests.Set(story, "random", new System.Random(seed));
                CampaignSaveTests.Call(story, "StartAttempt");
                var queued = CampaignSaveTests.Field<IEnumerable>(story, "upcoming").Cast<UnityEngine.Object>().ToArray();
                int index = System.Array.FindIndex(queued, beat => beat.name == "hijack_space");
                CampaignSaveTests.Call(story, "RestoreNight", 4);
                if (index < 2 || index + 1 == queued.Length) continue;
                ceilingRide = index + 1;
                CampaignSaveTests.Set(story, "random", new System.Random(seed));
                break;
            }
            Assert.That(ceilingRide, Is.GreaterThan(2), "the fourth-night draw has a false landing after the ceiling");
            yield return BoardFromHall();
            for (int ride = 1; ride < ceilingRide; ride++) yield return FinishEncounter();
            yield return Until(() => EncounterState() == "Diagnosis" && Find("SpatialCabinPresentation") != null,
                "the ceiling has arrived at the eighth floor");
            Assert.That(DisplayedFloor(), Is.EqualTo(8));
            Assert.That(chime.isPlaying, Is.True);
            Assert.That(DoorOpen() || DoorMoving(), Is.False);
            yield return Until(() => !chime.isPlaying, "the first chime finishes");
            Assert.That(CampaignSaveTests.Get(shaft, "LandingInView"), Is.False);
            yield return ClickAt(Control("SideRightEmergency"));
            yield return Until(() =>
            {
                Assert.That(chime.isPlaying, Is.False, "opening the doors does not replay the arrival");
                return DoorOpen() && !DoorMoving();
            }, "recovery opens at the prepared false floor");
            Assert.That(StoryInt(story, "CurrentRide"), Is.EqualTo(ceilingRide + 1));
            Assert.That(DisplayedFloor(), Is.EqualTo(8));
            Assert.That(Find("LureAnomaly"), Is.Not.Null);
        }

        [UnityTest, Category(SlowCategory)]
        public IEnumerator Hijack_DeathEscapeTitleStartRestoresAudio_UseInputSystem()
        {
            yield return LoadSavedNight(1);
            ConfigureFirstHijack("hijack");
            ShortenHijackTestTrip();
            yield return BoardFromHall();
            yield return Until(() => DisplayedFloor() > 8 && EncounterState() == "Diagnosis", "runaway diagnosis");
            yield return ClickAt(Control("Intercom"));
            yield return Until(() => EncounterState() == "Grace", "wrong call leads to grace");
            var light = CampaignSaveTests.Field<Light>(Find("CabinPowerPresentation"), "cabinLight");
            float beforeDeath = light.intensity;
            yield return ClickAt(Control("Intercom"));
            yield return Until(() => AudioListener.pause, "death immediately silences audio");
            Assert.That(light.intensity, Is.LessThanOrEqualTo(beforeDeath + .001f));
            Assert.That((bool)GameAccess.Type("DemoSession").GetProperty("BlocksGameplay").GetValue(null), Is.True);
            var old = demo;
            yield return Escape();
            Assert.That(Flag("IsPaused"), Is.True);
            yield return ClickUi("タイトルへ");
            yield return ClickUi("タイトルへ");
            yield return Until(() => old == null, "reload during the death fade returns to title");
            RebindPersistentScene();
            yield return Ui("はじめる");
            yield return Ui("新しく始める");
            yield return Until(() => !Flag("IsTransitioning"), "the new game has started");
            Assert.That(Flag("IsPaused"), Is.False);
            Assert.That(AudioListener.pause, Is.False);
        }

        [UnityTest]
        public IEnumerator Homecoming_TitleAcceptsNewKeyWhileAnotherKeyStaysHeld_UseInputSystem()
        {
            Press(keyboard.capsLockKey, queueEventOnly: true);
            Press(mouse.leftButton, queueEventOnly: true);
            yield return null;
            yield return LoadPersistentScene();
            Assert.That(keyboard.capsLockKey.isPressed, Is.True);
            AssertTitleOpening();
            Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
            Assert.That(TitleOpening, Is.True, "The mouse release from the previous screen does not skip");
            yield return Escape();
            Assert.That(TitleOpening, Is.False);
            Release(keyboard.capsLockKey, queueEventOnly: true);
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
