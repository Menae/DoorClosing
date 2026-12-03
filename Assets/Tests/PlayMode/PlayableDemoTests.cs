#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
namespace GraduationProject.Tests
{
 public partial class PlayableDemoTests : InputTestFixture
 {
  private const string SlowCategory = "Slow";
  private const string RealTimeCategory = "RealTime";
  private const string EnduranceCategory = "Endurance";
  private const float FastForward = 4f;
  // At Homecoming's 4 m/s sprint speed, each step stays inside the 0.24 m waypoint diameter.
  private const float MaxFastForwardStep = .05f;
  private const float RecoveryMeasurementStep = .008f;
  private const string PolishCaptureKey = "PLAY-001.polish.Capture";
  private static bool CapturePlay001UIEnabled => UnityEditor.SessionState.GetBool("PLAY-001.ui.Capture", false);
  private static readonly Vector3 CabinStandingPoint = new Vector3(0, .95f, 2.89f);
  private Scene fixtureScene;
  private Mouse mouse;
  private Keyboard keyboard;
  private Transform player;
  private Camera camera;
  private Component journey, demo;
  private string State => journey.GetType().GetProperty("State").GetValue(journey).ToString();
  private bool Flag(string name) => (bool)demo.GetType().GetProperty(name).GetValue(demo);
  private string saveDirectory;
  private float gameSpeed, previousTimeScale, previousFixedDeltaTime, previousMaximumDeltaTime;
  private static FieldInfo DemoTestField(string name) =>
   GameAccess.Type("DemoSession").GetField(name, BindingFlags.Static | BindingFlags.NonPublic);

  public override void Setup()
  {
   UnityEditor.SessionState.EraseBool(ExhibitionPreviewKey);
   previousTimeScale = Time.timeScale;
   previousFixedDeltaTime = Time.fixedDeltaTime;
   previousMaximumDeltaTime = Time.maximumDeltaTime;
   base.Setup(); mouse=InputSystem.AddDevice<Mouse>(); keyboard=InputSystem.AddDevice<Keyboard>();
   // The UI module also gates input on focus. InputTestFixture restores these isolated settings.
   InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
   var categories = TestContext.CurrentContext.Test.Properties["Category"];
   gameSpeed = (categories.Contains(SlowCategory) || categories.Contains(EnduranceCategory)) &&
    !categories.Contains(RealTimeCategory) ? FastForward : 1f;
   if (gameSpeed > 1f)
   {
    // Leave room for the frame-by-frame input and coroutine steps in tight timing and walking checks.
    gameSpeed = TestContext.CurrentContext.Test.MethodName switch
    {
     nameof(Homecoming_LureDarkeningAndRecovery_UseInputSystem) => 1.25f,
     nameof(Homecoming_ContinueFinalNightToResults_UseInputSystem) or
      nameof(Homecoming_ClosedEntranceAndStairLoopPreserveInputAndRoomTone) => 2f,
     _ => FastForward
    };
    Time.timeScale = gameSpeed;
    float stepLimit = Mathf.Max(Time.fixedDeltaTime, MaxFastForwardStep * gameSpeed / FastForward);
    Time.maximumDeltaTime = Mathf.Min(previousMaximumDeltaTime, stepLimit);
   }
   DemoTestField("UnscaledTimeMultiplierForTests").SetValue(null, gameSpeed);
   TestShots.Prepare();
   saveDirectory = TestArtifactPaths.Reset("test-temp");
   DemoTestField("TestSaveDirectory").SetValue(null, saveDirectory);
   DemoTestField("IgnoreFocusForTests").SetValue(null, true);
  }
  [UnityTearDown] public IEnumerator Cleanup()
  {
   try
   {
    if(fixtureScene.IsValid() && fixtureScene.isLoaded)
    {
     var fallback=SceneManager.CreateScene("DemoTestCleanup"); SceneManager.SetActiveScene(fallback);
     yield return SceneManager.UnloadSceneAsync(fixtureScene);
    }
   }
   finally
   {
    RestoreEnduranceLogging();
    Time.timeScale = previousTimeScale;
    Time.fixedDeltaTime = previousFixedDeltaTime;
    Time.maximumDeltaTime = previousMaximumDeltaTime;
    DemoTestField("UnscaledTimeMultiplierForTests").SetValue(null, 1f);
    DemoTestField("IgnoreFocusForTests").SetValue(null, false);
    DemoTestField("TestSaveDirectory").SetValue(null, null);
   }
   TestArtifactPaths.RemoveTempOnSuccess(saveDirectory);
  }
  private double GameplayDeadlineClock => gameSpeed > 1f ? Time.timeAsDouble : Time.realtimeSinceStartupAsDouble;
  private WaitForSecondsRealtime WaitUnscaled(float seconds) => new WaitForSecondsRealtime(seconds / gameSpeed);

  private IEnumerator Ui(string label)
  {
   if (label is "はじめる" or "続きから" or "設定") yield return SkipTitleForMenu();
   yield return ClickUi(label);
  }
  private IEnumerator ClickUi(string label)
  {
   yield return null;
   var button=UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b=>b.name==label);
   var rect=(RectTransform)button.transform;
   InputSystem.QueueDeltaStateEvent(mouse.position,RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center)));
   yield return null; yield return null;
   Press(mouse.leftButton,queueEventOnly:true); yield return null;
   Release(mouse.leftButton,queueEventOnly:true); yield return null; yield return null; yield return null;
  }
  private IEnumerator Until(Func<bool> predicate,string message,float timeout=15)
  {
   double end = GameplayDeadlineClock + timeout;
   // Keep a wall-clock limit if a regression leaves the game paused or stops its clock.
   double watchdog = Time.realtimeSinceStartupAsDouble + Math.Max(timeout, 60);
   while (!predicate() && GameplayDeadlineClock < end && Time.realtimeSinceStartupAsDouble < watchdog)
    yield return null;
   if (!predicate())
   {
    _ = TestDiagnosticCapture.TryCapture(TestContext.CurrentContext.Test.Name + "-timeout.png");
    yield return null;
    Assert.Fail(message+" timeScale="+Time.timeScale+" paused="+(demo!=null && Flag("IsPaused")));
   }
  }
  private Component Find(string type) => UnityEngine.Object.FindFirstObjectByType(GameAccess.Type(type)) as Component;
        private IEnumerator Aim(Vector3 point, bool horizontal = false)
        {
            Cursor.lockState = CursorLockMode.Locked;
            var look = player.GetComponent(GameAccess.Type("PlayerLook"));
            float pitchLimit = CampaignSaveTests.Field<float>(look, "pitchLimit");
            double deadline = Time.realtimeSinceStartupAsDouble + 2;
            do
            {
                var direction = point - (horizontal ? player.position : camera.transform.position);
                if (horizontal) direction.y = 0;
                var angles = Quaternion.LookRotation(direction).eulerAngles;
                var actual = camera.transform.eulerAngles;
                float pitch = Mathf.Clamp(Mathf.DeltaAngle(0, angles.x), -pitchLimit, pitchLimit);
                float yawError = Mathf.DeltaAngle(actual.y, angles.y);
                float pitchError = Mathf.DeltaAngle(actual.x, pitch);
                if (Mathf.Abs(yawError) < .1f && Mathf.Abs(pitchError) < .1f)
                {
                    if (!horizontal) yield return null; // Allow the raycaster to scan from the updated view.
                    yield break;
                }
                QueueLook(yawError, pitchError);
                yield return null;
            }
            while (Time.realtimeSinceStartupAsDouble < deadline);
            Assert.Fail($"Mouse input did not turn the camera toward {point}");
        }

        private void QueueLook(float yaw, float pitch) =>
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(yaw / .12f, -pitch / .12f));

        private IEnumerator WalkTo(Vector3 point, bool sprint = false)
        {
            yield return Aim(point, true);
            // Deliver both keys in one state so queued deltas cannot restore stale keys.
            InputSystem.QueueStateEvent(keyboard, sprint ? new KeyboardState(Key.LeftShift, Key.W) : new KeyboardState(Key.W));
            double end = GameplayDeadlineClock + 10;
            double watchdog = Time.realtimeSinceStartupAsDouble + 60;
            while (GameplayDeadlineClock < end && Time.realtimeSinceStartupAsDouble < watchdog)
            {
                var offset = point - player.position;
                if (new Vector2(offset.x, offset.z).magnitude <= .12f) break;
                // Floor and door collisions can slide the body away from the initial heading.
                float yaw = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
                float error = Mathf.DeltaAngle(player.eulerAngles.y, yaw);
                if (Mathf.Abs(error) > .5f) QueueLook(error, 0);
                yield return null;
            }
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            Assert.That(Vector2.Distance(new Vector2(player.position.x, player.position.z), new Vector2(point.x, point.z)),
                Is.LessThan(0.25f), $"WASD route obstructed at {player.position}, heading to {point}");
        }

        private Vector3 Control(string name) => fixtureScene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Transform>())
            .Single(t => t.name == name).GetComponent<Collider>().bounds.center;

        private IEnumerator WaitForDoors()
        {
            var elevator = journey.GetComponent(GameAccess.Type("ElevatorController"));
            double end = GameplayDeadlineClock + 4;
            double watchdog = Time.realtimeSinceStartupAsDouble + 60;
            while ((bool)elevator.GetType().GetProperty("IsDoorMoving").GetValue(elevator)
                && GameplayDeadlineClock < end && Time.realtimeSinceStartupAsDouble < watchdog) yield return null;
            Assert.That((bool)elevator.GetType().GetProperty("IsDoorMoving").GetValue(elevator), Is.False);
        }

        private IEnumerator ClickAt(Vector3 point)
        {
            yield return Aim(point);
            Press(mouse.leftButton, queueEventOnly: true);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
            yield return null;
        }

        private IEnumerator WaitState(string expected)
        {
            // Gameplay timers use scaled time. Shader/import stalls can make wall time
            // exceed the authored journey duration without advancing those timers.
            float end = Time.time + (expected == "Arrived" ? 35 : 8);
            float watchdog = Time.realtimeSinceStartup + 60;
            while (State != expected && Time.time < end && Time.realtimeSinceStartup < watchdog) yield return null;
            Assert.That(State, Is.EqualTo(expected), "timeScale=" + Time.timeScale + " paused=" + Flag("IsPaused"));
            yield return null;
        }

  [UnityTest, Category(SlowCategory)] public IEnumerator Homecoming_OptionalPostboxAndContinuousNight_UseInputSystem()
   => HomecomingRoute(false,fullStory:true);

  private static IEnumerator CapturePlay001UI(string file)
  {
   if (CapturePlay001UIEnabled) yield return CaptureGameViewEvidence(file);
  }

  private static IEnumerator CapturePolish(string file)
  {
   if (UnityEditor.SessionState.GetBool(PolishCaptureKey, false))
    yield return CaptureGameViewEvidence(file);
  }

  private IEnumerator CaptureCabinTravel()
  {
   yield return WaitState("Travelling");
   yield return Aim(new Vector3(0f, 1.64f, 2.1f));
   yield return CapturePlay001UI("cabin-travel-start.png");
   var lift = Find("ElevatorController");
   foreach (float progress in new[] { .38f, .72f, .9f })
   {
    yield return Until(() => (float)CampaignSaveTests.Get(lift, "TravelSample") >= progress, "travel capture progress", 35);
    yield return CapturePlay001UI("cabin-travel-" + Mathf.RoundToInt(100 * progress) + ".png");
   }
  }

  private IEnumerator VerifyHomeDoorMarker(string name)
  {
   var target = fixtureScene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>())
    .Single(t => t.name == name).GetComponent(GameAccess.Type("Interactable"));
   var anchor = CampaignSaveTests.Field<Transform>(target, "markerAnchor");
   Assert.That(anchor.position.y, Is.InRange(1f, 1.1f), "Marker stays just above the handle");
   yield return VerifyHoverColor(name, changes:false, aimPoint:anchor.position);
   yield return new WaitForSeconds(.25f);
   var marker = UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None)
    .Single(t => t.name == name + "_▲");
   Assert.That(marker.alpha, Is.GreaterThan(.9f));
   var screen = camera.WorldToScreenPoint(anchor.position);
   Assert.That(marker.transform.position.y, Is.InRange(screen.y, screen.y + Screen.height * .04f));
   yield return CapturePlay001UI(name + "-marker.png");
  }

  private IEnumerator VerifyHoverColor(string name, bool changes, Vector3? aimPoint = null)
  {
   yield return Aim(camera.transform.position + Vector3.up);
   var raycaster = Find("InteractionRaycaster");
   var target = fixtureScene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>())
    .Single(t => t.name == name).GetComponent(GameAccess.Type("Interactable"));
   var meshes = CampaignSaveTests.Field<Renderer[]>(target, "targetRenderers").Where(r => r != null).ToArray();
   Assert.That(meshes, Is.Not.Empty);
   Color[] Colors() => meshes.SelectMany(r => r.sharedMaterials).Select(m => m.color).ToArray();
   var before = Colors();
   yield return Aim(aimPoint ?? Control(name));
   Assert.That(CampaignSaveTests.Field<Component>(raycaster, "currentTarget"), Is.SameAs(target), name);
   if (changes) Assert.That(Colors(), Is.Not.EqualTo(before), name);
   else Assert.That(Colors(), Is.EqualTo(before), name);
  }

  [UnityTest, Category(SlowCategory)]
  public IEnumerator Homecoming_OpenButtonRimsFollowPressAndAim_UseInputSystem()
  {
   yield return LoadSavedNight(1);
   yield return BoardCabin();
   var raycaster = Find("InteractionRaycaster");
   var building = GameObject.Find("Building").transform;
   var certificate = building.Find("CabinFittings/InspectionCertificateCase");
   var header = building.Find("InnerHeader").GetComponent<Renderer>();
   Assert.That(certificate.position.y, Is.InRange(2.2f, 2.25f));
   Assert.That(certificate.position.x, Is.Positive);
   Assert.That(certificate.position.z - header.bounds.max.z, Is.GreaterThanOrEqualTo(.0015f));
   if (CapturePlay001UIEnabled)
   {
    yield return Aim(certificate.position);
    yield return CapturePlay001UI("inspection-certificate.png");
   }
   var reference = building.Find("RealismDetails/EntrancePanel/Floor8").GetComponent(GameAccess.Type("DestinationButtonLamp"));
   var orange = CampaignSaveTests.Field<Material>(reference, "lightMaterial").GetColor("_BaseColor");
   foreach (var name in new[] { "Open", "SideLeftOpen", "SideRightOpen" })
   {
    yield return Aim(Control(name));
    var target = CampaignSaveTests.Field<Component>(raycaster, "currentTarget");
    Assert.That(target.name, Is.EqualTo(name));
    var rim = CampaignSaveTests.Field<Renderer>(target, "pressLampRim");
    var unlit = rim.sharedMaterial;
    Press(mouse.leftButton, queueEventOnly: true);
    yield return null;
    Assert.That(rim.sharedMaterial, Is.Not.SameAs(unlit));
    Assert.That(rim.sharedMaterial.GetColor("_BaseColor"), Is.EqualTo(orange));
    if (name == "Open") yield return CapturePlay001UI(name + "-lit.png");
    yield return Aim(camera.transform.position + Vector3.up);
    Assert.That(rim.sharedMaterial, Is.SameAs(unlit), "Aiming away turns the rim off while held");
    yield return Aim(Control(name));
    Assert.That(rim.sharedMaterial, Is.Not.SameAs(unlit), "Aiming back with the button held lights the rim");
    Release(mouse.leftButton, queueEventOnly: true);
    yield return null;
    Assert.That(rim.sharedMaterial, Is.SameAs(unlit), "Releasing turns the rim off");
   }
  }

  [UnityTest, Category(SlowCategory)] public IEnumerator Homecoming_LureDarkeningAndRecovery_UseInputSystem()
   => HomecomingRoute(true);

  [UnityTest, Category(SlowCategory)] public IEnumerator Homecoming_WetLureSafeObservation_UseInputSystem()
   => HomecomingRoute(false,true);

  [UnityTest, Category(SlowCategory)] public IEnumerator Homecoming_WetLureRecovery_UseInputSystem()
   => HomecomingRoute(true,true);

  [UnityTest, Category(SlowCategory)] public IEnumerator Homecoming_OutsideVoicePassiveRecoveryAndDeath_UseInputSystem()
   => HomecomingRoute(false,true,true);

  [UnityTest, Category(SlowCategory)] public IEnumerator Homecoming_SpatialHijackStopRecoveryDeath_UseInputSystem()
   => HomecomingRoute(false,true,false,true);

  [UnityTest, Category(SlowCategory), Category(RealTimeCategory), Timeout(600000)] public IEnumerator Homecoming_FiveNightsAndFinalNightRetry_UseInputSystem()
  {
   yield return LoadSavedNight(1);
   yield return VerifyFiveNights(Find("HomecomingCampaign"),1,true);
  }

  [UnityTest, Category(SlowCategory)] public IEnumerator Homecoming_AnnouncementSubtitlePreservesCueTiming_UseInputSystem()
   => VerifyAnnouncementCue(subtitlesEnabled: true);

  [UnityTest, Category(SlowCategory)] public IEnumerator Homecoming_AnnouncementCueWorksWithSubtitleObjectDisabled()
   => VerifyAnnouncementCue(subtitlesEnabled: false);

  private IEnumerator VerifyAnnouncementCue(bool subtitlesEnabled)
  {
   yield return LoadSavedNight(2);
   // Draw the short order, which needs two consecutive provocation encounters.
   var story = Find("HomecomingCampaign");
   CampaignSaveTests.Set(story, "random", new System.Random(1));
   using (var settings = new UnityEditor.SerializedObject(story))
   {
    var announcement = UnityEditor.AssetDatabase.LoadMainAssetAtPath("Assets/Data/provocation.asset");
    Assert.That(announcement, Is.Not.Null);
    foreach (string name in new[] { "firstNight", "secondNight" })
    {
     var bank = settings.FindProperty(name);
     for (int i = 0; i < bank.arraySize; i++)
     {
      var entry = bank.GetArrayElementAtIndex(i);
      if (entry.objectReferenceValue?.name == "provocation_voice") entry.objectReferenceValue = announcement;
     }
    }
    settings.ApplyModifiedPropertiesWithoutUndo();
   }
   yield return BoardFromHall();
   Assert.That(StoryInt(story, "HomeRide"), Is.EqualTo(4));
   var machine = Find("BeatStateMachine");
   var subtitle = CampaignSaveTests.Field<TMPro.TMP_Text>(machine, "announcementSubtitle");
   Assert.That(subtitle.GetComponentInParent<Canvas>().renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
   subtitle.gameObject.SetActive(subtitlesEnabled);
   Assert.That(GameObject.Find("Building/RealismDetails/CabinInformation"), Is.Null);
   yield return Until(() => EncounterState() == "Diagnosis" && Find("ProvocationAnomaly") != null, "announcement diagnosis", 45);
   float diagnosisAt = Time.time;
   var source = Find("ProvocationAnomaly").GetComponent<AudioSource>();
   Assert.That(source.GetComponentsInChildren<Collider>(true), Is.Empty);
   Assert.That(source.GetComponentsInChildren<Renderer>(true), Is.Empty);
   Assert.That(subtitle.text, Is.Empty);
   yield return Aim(Control("Emergency"));
   yield return Until(() => source.isPlaying, "Japanese announcement starts");
   float audioAt = Time.time;
   Assert.That(audioAt - diagnosisAt, Is.EqualTo(3f).Within(.15f));
   Assert.That(source.clip.name, Is.EqualTo("CabinProvocation"));
   Assert.That(CampaignSaveTests.Field<bool>(machine, "cueReady"), Is.False);
   yield return Until(() => CampaignSaveTests.Field<bool>(machine, "cueReady"), "the announcement becomes decisive");
   float cueDelay = Time.time - audioAt;
   Assert.That(cueDelay, Is.InRange(.27f, .30f + 4f * Time.maximumDeltaTime));
   TestContext.WriteLine($"Announcement starts {audioAt - diagnosisAt:F3}s after diagnosis, then cue becomes ready after {cueDelay:F3}s (subtitles enabled: {subtitlesEnabled}).");
   if (!subtitlesEnabled)
   {
    Assert.That(subtitle.gameObject.activeInHierarchy, Is.False);
    yield return WaitState("Travelling");
    Assert.That(CampaignSaveTests.Field<int>(Progress, "deaths"), Is.Zero);
    yield break;
   }
   Assert.That(subtitle.alpha, Is.EqualTo(1f));
   Assert.That(subtitle.text, Is.EqualTo("安全確認のため、非常停止を押してください。"));
   subtitle.ForceMeshUpdate();
   Assert.That(subtitle.font.HasCharacters(subtitle.text), Is.True);
   Assert.That(subtitle.isTextOverflowing, Is.False);
   yield return CapturePlay001UI("announcement-subtitle.png");
   yield return CapturePolish("announcement-subtitle.png");
   Assert.That(EncounterState(), Is.EqualTo("Diagnosis"));
   yield return ClickAt(Control("Emergency"));
   yield return Until(() => EncounterState() == "Grace", "physical emergency button triggers the revealed announcement");
   Assert.That(subtitle.text, Is.EqualTo("押して。押して。押して。"));
  }

  [UnityTest, Category(SlowCategory)] public IEnumerator Homecoming_NormalStopAndIntercom_ExtendReturnByOneEach_UseInputSystem()
  {
   yield return LoadSavedNight(1);
   var story=Find("HomecomingCampaign");
   yield return BoardFromHall();
   yield return ClickEmergencyInTravel(story,false);
   int planned=StoryInt(story,"HomeRide");
   yield return ClickAt(Control("Intercom"));
   var ringing=CampaignSaveTests.Field<AudioSource>(Find("CabinPowerPresentation"),"callAudio");
   Assert.That(ringing.isPlaying,Is.True,"The physical intercom rings");
   Assert.That(StoryInt(story,"HomeRide"),Is.EqualTo(planned+1));
   Assert.That(Find("AnomalyBehaviour"),Is.Null);
  }

  [UnityTest, Category(SlowCategory)]
  public IEnumerator Homecoming_EmergencyStopResumesDriveWithoutAJump_UseInputSystem()
  {
   yield return LoadSavedNight(1);
   yield return BoardFromHall();
   var elevator = Find("ElevatorController");
   float Envelope() => CampaignSaveTests.Field<float>(elevator, "driveEnvelope");
   var wall = GameObject.Find("Building/RightLaminate").GetComponent<MeshRenderer>();
   uint normalLayer = wall.renderingLayerMask;
   var normalProbe = wall.lightProbeUsage;
   yield return Until(() => Envelope() >= .99f, "normal motor reaches cruise");
   yield return ClickAt(Control(CaptureVisualsRequested ? "Emergency" : "SideRightEmergency"));
   Assert.That(State, Is.EqualTo("EmergencyStopped"));
   Assert.That(CampaignSaveTests.Field<Image>(journey, "fade").gameObject.activeSelf, Is.False);
   Assert.That(CampaignSaveTests.Field<Light>(Find("CabinPowerPresentation"), "cabinLight").enabled, Is.False);
   Assert.That(wall.renderingLayerMask, Is.Not.EqualTo(normalLayer));
   CaptureVisual("05-emergency-stop.png");
   float beforeResume = Envelope();
   yield return Until(() =>
   {
    if (State != "EmergencyStopped") return true;
    beforeResume = Envelope();
    return false;
   }, "the emergency stop releases");
   Assert.That(State, Is.EqualTo("Travelling"));
   Assert.That(wall.renderingLayerMask, Is.EqualTo(normalLayer));
   Assert.That(wall.lightProbeUsage, Is.EqualTo(normalProbe));
   Assert.That(beforeResume, Is.InRange(.15f, .55f));
   float previous = beforeResume;
   for (int frame = 0; frame < 5; frame++)
   {
    float current = Envelope();
    Assert.That(Mathf.Abs(current - previous), Is.LessThanOrEqualTo(Time.maximumDeltaTime / 1.5f + .005f),
     "Update can report resumed travel before LateUpdate applies the resumed audio");
    previous = current;
    yield return null;
   }
   Assert.That(previous, Is.GreaterThan(beforeResume));
   yield return Until(() => Envelope() >= .99f, "normal motor returns to cruise");
  }

  [UnityTest, Category(SlowCategory), Timeout(180000)] public IEnumerator Homecoming_TrueEighthFloorClose_ExtendsReturnByTwo_UseInputSystem()
  {
   yield return LoadSavedNight(1);
   yield return VerifyClosePenalty(Find("HomecomingCampaign"));
  }

  [UnityTest, Category(SlowCategory)] public IEnumerator Homecoming_CloseWithoutFloor_HoldsThenOpensAndDeparts_UseInputSystem()
   => HomecomingRoute(false,closeWithoutFloor:true);

  private IEnumerator HomecomingRoute(bool recoverLure, bool wetLure=false, bool outsideVoices=false, bool spatialHijacks=false, bool fullStory=false, bool closeWithoutFloor=false)
  {
   if(recoverLure) yield return LoadSavedNight(4);
   else yield return LoadPersistentScene();
   var entrance=Find("EntranceAccessController");
   bool EntryFlag(string name)=>(bool)entrance.GetType().GetProperty(name).GetValue(entrance);
   var story=Find("HomecomingCampaign");
   if(story!=null) ((Behaviour)story).enabled=fullStory||recoverLure;
   if(fullStory) Assert.That(story,Is.Not.Null);
   if(recoverLure) ConfigureLateLure(story,wetLure);
   // Explicit fixture sequence: the author may be comparing a single encounter locally.
   // Only this Play instance is changed; no saved scene or author tuning is overwritten.
   var sequence=new UnityEditor.SerializedObject(Find("RunManager"));
   var definitions=sequence.FindProperty("beatDefinitions"); definitions.arraySize=3;
   var standard=new[]{"lure","provocation","hijack"};
   for(int i=0;i<3;i++) definitions.GetArrayElementAtIndex(i).objectReferenceValue=UnityEditor.AssetDatabase.LoadMainAssetAtPath("Assets/Data/"+standard[i]+".asset");
   sequence.ApplyModifiedPropertiesWithoutUndo();
   if(wetLure)
   {
    // Configure the variant before play actions, just as the author Inspector does. No gameplay action is injected.
    var setup=new UnityEditor.SerializedObject(Find("RunManager"));
    var wet=UnityEditor.AssetDatabase.LoadMainAssetAtPath("Assets/Data/lure_wet.asset"); Assert.That(wet,Is.Not.Null);
    setup.FindProperty("beatDefinitions").GetArrayElementAtIndex(0).objectReferenceValue=wet; setup.ApplyModifiedPropertiesWithoutUndo();
   }
   if(outsideVoices)
   {
    // Three authored encounters exercise passive success, recovery and death without debug commits.
    var setup=new UnityEditor.SerializedObject(Find("RunManager"));
    var list=setup.FindProperty("beatDefinitions"); list.arraySize=5;
    var voice=UnityEditor.AssetDatabase.LoadMainAssetAtPath("Assets/Data/provocation_voice.asset"); Assert.That(voice,Is.Not.Null);
    for(int i=1;i<=3;i++) list.GetArrayElementAtIndex(i).objectReferenceValue=voice;
    list.GetArrayElementAtIndex(4).objectReferenceValue=UnityEditor.AssetDatabase.LoadMainAssetAtPath("Assets/Data/hijack.asset");
    setup.ApplyModifiedPropertiesWithoutUndo();
   }
   if(spatialHijacks)
   {
    var setup=new UnityEditor.SerializedObject(Find("RunManager"));
    var list=setup.FindProperty("beatDefinitions"); list.arraySize=7;
    list.GetArrayElementAtIndex(1).objectReferenceValue=UnityEditor.AssetDatabase.LoadMainAssetAtPath("Assets/Data/provocation_voice.asset");
    var spatial=UnityEditor.AssetDatabase.LoadMainAssetAtPath("Assets/Data/hijack_space.asset"); Assert.That(spatial,Is.Not.Null);
    for(int i=2;i<6;i++) list.GetArrayElementAtIndex(i).objectReferenceValue=spatial;
    list.GetArrayElementAtIndex(6).objectReferenceValue=UnityEditor.AssetDatabase.LoadMainAssetAtPath("Assets/Data/hijack.asset");
    setup.ApplyModifiedPropertiesWithoutUndo();
   }
   string evidence = TestShots.Folder;
   var presentation=Find("LureCorridorPresentation");
   Assert.That(presentation,Is.Not.Null);
   bool Revealing() => (bool)presentation.GetType().GetProperty("IsRevealing").GetValue(presentation);
   var fixtures=fixtureScene.GetRootGameObjects().Single(r=>r.name=="HomeCorridor").transform.Find("InteriorVisuals");
   var lights=Enumerable.Range(0,3).Select(i=>fixtures.Find("FixtureLight"+i).GetComponent<Light>()).ToArray();
   var baseline=lights.Select(l=>l.intensity).ToArray();
   int originalProbeCount=UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None).Length;
   var drone=presentation.GetComponentInChildren<AudioSource>();
   float authoredDroneVolume=new UnityEditor.SerializedObject(presentation).FindProperty("droneVolume").floatValue;
   if(!recoverLure)
   {
   yield return null;
   Assert.That(UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Any(t=>t.text.Contains("初日は何も")),Is.False);
   yield return Ui("はじめる");
   Press(keyboard.escapeKey,queueEventOnly:true); yield return null; Release(keyboard.escapeKey,queueEventOnly:true); yield return null;
   Assert.That(Flag("IsPaused"),Is.True,"Opening fade must allow pause");
   yield return WaitUnscaled(.2f);
   Assert.That(Flag("IsTransitioning"),Is.True,"Paused fade must not advance");
   yield return Ui("再開"); yield return Until(()=>!Flag("IsTransitioning"),"opening fade");
   var boxes=fixtureScene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>()).Where(t=>t.name.EndsWith("_郵便受け")).ToArray();
   Assert.That(boxes.Length,Is.EqualTo(45),"Five apartments on each residential floor");
   foreach(int floor in Enumerable.Range(2,9)) foreach(int unit in Enumerable.Range(1,5))
    Assert.That(boxes.Count(t=>t.name==(floor*100+unit)+"_郵便受け"),Is.EqualTo(1));
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"01-entrance.png"));
   yield return WalkTo(new Vector3(0,.95f,-6.3f)); yield return Aim(new Vector3(0,.95f,-3.5f),true);
   Press(keyboard.wKey,queueEventOnly:true); yield return new WaitForSeconds(.8f); Release(keyboard.wKey,queueEventOnly:true); yield return null;
   Assert.That(player.position.z,Is.LessThan(-5.1f),"Closed glass doors physically block entry");
   var mailbox=Control("805_郵便受け");
   yield return WalkTo(new Vector3(-2.05f,.95f,mailbox.z));
   yield return VerifyHoverColor("805_郵便受け", changes:false);
   yield return new WaitForSeconds(.3f); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"02-postbox-marker.png"));
   var marker=UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Single(t=>t.name=="805_郵便受け_▲");
   Assert.That(marker.color.a,Is.GreaterThan(.9f)); Assert.That(marker.transform.localScale.x,Is.GreaterThan(1.1f),"Focused target uses shape/size as well as color");
   Assert.That(marker.transform.position.y,Is.LessThan(camera.WorldToScreenPoint(mailbox+Vector3.up*.056f).y),"Mailbox cue must stay in its own row, not point at 905");
   Vector2 initialMarkPosition=marker.rectTransform.anchoredPosition;
   float floatObservationEnd=Time.time+.6f, greatestMarkMovement=0f;
   while(Time.time<floatObservationEnd)
   {
    yield return null;
    greatestMarkMovement=Mathf.Max(greatestMarkMovement,Vector2.Distance(initialMarkPosition,marker.rectTransform.anchoredPosition));
   }
   Assert.That(greatestMarkMovement,Is.GreaterThan(.05f),"A stationary view has a subtle floating cue throughout the observation window");
   yield return Aim(mailbox+new Vector3(0,.28f,0)); yield return new WaitForSeconds(.3f);
   Assert.That(marker.transform.localScale.x,Is.EqualTo(1).Within(.02f),"Unfocused near target remains discoverable without focus emphasis");
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"02b-near-marker.png"));
   Press(keyboard.escapeKey,queueEventOnly:true); yield return null; Release(keyboard.escapeKey,queueEventOnly:true); yield return null;
   Assert.That(marker.gameObject.activeSelf,Is.False,"No world prompts over pause menu");
   yield return Ui("再開");
   yield return ClickAt(Control("805_郵便受け"));
   Assert.That(EntryFlag("MailboxInspected"),Is.True);
   yield return new WaitForSeconds(.5f); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"03-postbox-open.png"));
   Assert.That(marker.gameObject.activeSelf,Is.False,"Examined mailbox no longer advertises an action");
   yield return WalkTo(new Vector3(1.48f,.95f,-6.2f));
   yield return Aim(Control("パネル")); yield return new WaitForSeconds(.3f);
   Assert.That(GameObject.Find("パネル_▲"),Is.Not.Null);
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"03b-panel-marker.png"));
   yield return ClickAt(Control("パネル"));
   Assert.That(EntryFlag("Unlocked"),Is.True);
   yield return Until(()=>EntryFlag("DoorOpen"),"entrance opens");
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"04-unlocked.png"));
   yield return WalkTo(new Vector3(0,.95f,-6.2f)); yield return WalkTo(new Vector3(0,.95f,-3.5f));
   yield return Aim(new Vector3(-2.55f,1.75f,1.85f)); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"05-hall.png"));
   yield return WalkTo(new Vector3(0,.95f,.5f));
   yield return VerifyHoverColor("Call", changes:true);
   yield return ClickAt(Control("Call"));
   yield return WaitState("Boarding"); yield return WaitForDoors(); yield return WalkTo(CabinStandingPoint);
   yield return VerifyHoverColor("Intercom", changes:false);
   if(closeWithoutFloor)
   {
    var lift=Find("ElevatorController");
    bool DoorOpen()=>(bool)lift.GetType().GetProperty("IsDoorOpen").GetValue(lift);
    yield return ClickAt(Control("SideRightClose")); yield return WaitState("Boarding"); yield return WaitForDoors();
    yield return Aim(new Vector3(0,1.4f,1.9f)); yield return new WaitForSeconds(2);
    Assert.That(DoorOpen(),Is.False,"Manual close without a floor holds closed");
    Assert.That((bool)lift.GetType().GetProperty("IsTravelling").GetValue(lift),Is.False);
    Assert.That((bool)lift.GetType().GetProperty("DestinationSelected").GetValue(lift),Is.False);
    yield return VerifyCabinWalls();
    ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"closed-without-destination.png"));
    yield return ClickAt(Control("SideRightOpen")); yield return WaitForDoors(); Assert.That(DoorOpen(),Is.True);
    yield return ClickAt(Control("SideRightClose")); yield return WaitState("Boarding"); yield return WaitForDoors();
    Assert.That(DoorOpen(),Is.False);
   }
   yield return VerifyHoverColor("Floor8", changes:true);
   yield return ClickAt(Control("Floor8"));
   if (fullStory && CapturePlay001UIEnabled) yield return CaptureCabinTravel();
   if(fullStory) { yield return WaitState("Travelling"); yield return ClickEmergencyInTravel(story,true); }
   yield return WaitState("Arrived");
   if (fullStory && CapturePlay001UIEnabled)
   {
    yield return Aim(new Vector3(0f,1.63f,2.1f));
    yield return CapturePlay001UI("cabin-arrived.png");
   }
   yield return Aim(new Vector3(0,1.6f,-10)); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"06-normal-corridor.png"));
   if(closeWithoutFloor)
   {
    File.WriteAllText(Path.Combine(evidence,"context.txt"),"Homecoming: manual close without destination, hold, open, close, select 8, normal arrival. Synthetic Input System -> Raycast -> click; no gameplay calls or teleport. "+Screen.width+"x"+Screen.height);
    yield return null; yield break;
   }
   yield return WalkTo(new Vector3(0,.95f,-10.7f));
   yield return VerifyHomeDoorMarker("HomeDoor");
   yield return ClickAt(new Vector3(0,1.35f,-11.85f));
   if(fullStory)
   {
    bool NightTitleShowing() => UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None)
     .Any(t=>t.name=="夜の区切り" && t.text=="1夜");
    yield return Until(NightTitleShowing,"black night-one card");
    Assert.That(Flag("IsTransitioning"),Is.True);
    Assert.That(CampaignSaveTests.Field<int>(Progress,"night"),Is.EqualTo(1));
    Assert.That(UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Any(b=>b.name=="夜を始める"),Is.False);
   }
   yield return Until(()=>!Flag("IsIntroduction")&&!Flag("IsTransitioning"),"continuous next night",20);
   Assert.That(Flag("IsPaused"),Is.False,"No next-night explanation/menu interrupt");
   Assert.That(player.position.z,Is.GreaterThan(-2),"Following night begins in the hall, no repeated postbox chore");
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"07-following-night.png"));
   if(fullStory)
   {
    File.WriteAllText(Path.Combine(evidence,"context.txt"),"Homecoming zero-night route and automatic night boundary. Synthetic Input System -> Raycast -> click; no gameplay calls/teleport. "+Screen.width+"x"+Screen.height);
    yield break;
   }
   }
   else
   {
    var tuning = Find("ElevatorTuning");
    GameAccess.Set(tuning, "speedMetresPerMinute", 840f);
    GameAccess.Set(tuning, "rampSeconds", .5f);
   }
   yield return WalkTo(new Vector3(0,.95f,.5f)); yield return ClickAt(Control("Call"));
   yield return WaitState("Boarding"); yield return WaitForDoors(); yield return WalkTo(CabinStandingPoint);
   yield return ClickAt(Control("Floor8")); yield return Until(()=>Find("LureAnomaly")!=null,"first anomaly",40);
   if(wetLure)
   {
    var arrivingLure=Find("LureAnomaly");
    Assert.That(arrivingLure.GetComponentsInChildren<Renderer>().Any(r=>r.enabled),Is.True,"Wet corridor must be prepared BEFORE the door starts opening, not at Diagnosis");
    yield return Aim(new Vector3(0,.05f,-4));
    var elevator=Find("ElevatorController");
    yield return Until(()=>(bool)elevator.GetType().GetProperty("IsDoorMoving").GetValue(elevator),"arrival starts opening");
    yield return new WaitForSeconds(.65f);
    Assert.That(Revealing(),Is.False,"Preparing the visible corridor must not start danger");
    ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"07b-wet-during-opening.png"));
   }
   yield return Until(()=>Find("BeatStateMachine").GetType().GetField("currentState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(Find("BeatStateMachine")).ToString()=="Diagnosis","lure diagnosis");
   yield return Aim(new Vector3(0,1.6f,-6)); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"08-first-lure.png"));
   if(wetLure)
   {
    var lure=Find("LureAnomaly");
    Assert.That(lure.name,Does.StartWith("Lure_WetCorridor"));
    Assert.That(lure.GetComponentsInChildren<Collider>(true),Is.Empty,"Water must not add a movement barrier");
    Assert.That(lure.GetComponentsInChildren<Renderer>().Single().sharedMaterial.shader.name,Is.EqualTo("GraduationProject/Wet Floor"));
    var reflection=lure.GetComponentInChildren<ReflectionProbe>();
    Assert.That(reflection.mode,Is.EqualTo(UnityEngine.Rendering.ReflectionProbeMode.Custom));
    Assert.That(reflection.customBakedTexture,Is.Not.Null,"Indoor reflection must not silently fall back to the sky");
    yield return Aim(new Vector3(0,.05f,-4)); yield return new WaitForSeconds(.4f);
    ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"08b-water-from-cabin.png")); yield return null;
    string wetCapture = UnityEditor.SessionState.GetString("PLAY-001.polish.WetCapture", "");
    if (wetCapture.Length > 0) yield return CaptureGameViewEvidence(wetCapture);
   }
   yield return new WaitForSeconds(6);
   Assert.That(Revealing(),Is.False,"Observation from inside must not start the danger cue or deadline");
   for(int i=0;i<3;i++) Assert.That(lights[i].intensity,Is.EqualTo(baseline[i]).Within(.001f));
   float thresholdObservedAt=0f, returnSeconds=0f, returnDistance=0f, graceSeconds=0f;
   bool measureWithSmallSteps = recoverLure && !wetLure && gameSpeed > 1f;
   float recoveryStepLimit = Time.maximumDeltaTime;
   if (measureWithSmallSteps)
   {
    // Frame waits for sprint, Escape and the door click contribute to the measured margin.
    // Bound their simulated duration even when the background Editor draws slowly.
    Time.fixedDeltaTime = Mathf.Min(previousFixedDeltaTime, RecoveryMeasurementStep);
    Time.maximumDeltaTime = Mathf.Min(recoveryStepLimit, RecoveryMeasurementStep);
   }
   if(recoverLure)
   {
    var activeBeat=CampaignSaveTests.Field<object>(Find("BeatStateMachine"),"currentBeat");
    graceSeconds=(float)CampaignSaveTests.Get(activeBeat,"GraceSeconds");
    Assert.That(graceSeconds,Is.EqualTo(7f).Within(.001f),"4夜の0.7倍を使用");
    yield return WalkTo(new Vector3(0,.95f,1.5f));
    Assert.That(Revealing(),Is.False,"Walking out of the cabin is safe");
    // Pass the solid false-floor obstacle on the railing side of the exterior corridor.
    float lane = wetLure ? 0 : -.28f;
    if(!wetLure) yield return WalkTo(new Vector3(lane,.95f,-4.7f),true);
    yield return WalkTo(new Vector3(lane,.95f,-5.65f),true);
    yield return Until(Revealing,"Passing 802 starts the presentation");
    thresholdObservedAt=Time.time;
    yield return new WaitForSeconds(.15f);
    if (!wetLure)
     Assert.That(lights[2].intensity/baseline[2],Is.LessThan(lights[1].intensity/baseline[1]),"Darkening travels from far to near");
    Press(keyboard.escapeKey,queueEventOnly:true); yield return null; Release(keyboard.escapeKey,queueEventOnly:true); yield return null;
    Assert.That(Flag("IsPaused"),Is.True);
    float pausedLight=lights[2].intensity; yield return WaitUnscaled(.3f);
    Assert.That(lights[2].intensity,Is.EqualTo(pausedLight).Within(.001f),"Presentation freezes with gameplay");
    yield return Ui("再開");
    var returnPath=wetLure ? new[]{CabinStandingPoint} : new[]
    {
     new Vector3(lane,.95f,-4.7f),new Vector3(0,.95f,.5f),CabinStandingPoint
    };
    float returningAt=Time.time;
    foreach(var waypoint in returnPath)
    {
     var from=player.position;
     yield return WalkTo(waypoint,!wetLure);
     var segment=player.position-from;
     returnDistance+=new Vector2(segment.x,segment.z).magnitude;
    }
    returnSeconds=Time.time-returningAt;
    yield return Aim(new Vector3(0,1.6f,-6)); yield return new WaitForSeconds(.1f);
    Assert.That(lights[0].intensity,Is.EqualTo(baseline[0]).Within(.001f),"Return path lamp stays unchanged");
    if (wetLure)
    {
     Assert.That(lights.Select(l=>l.intensity),Is.EqualTo(baseline));
     Assert.That(drone.isPlaying,Is.False);
    }
    else
    {
     Assert.That(lights[2].intensity,Is.LessThan(baseline[2]*.2f));
     Assert.That(drone.isPlaying,Is.True);
     Assert.That(drone.volume,Is.EqualTo(authoredDroneVolume).Within(.001f),"Completed fade respects the author's Inspector volume");
    }
    ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"09-reveal-from-cabin.png")); yield return null;
    // Reveal deliberately rejects input; recovery is accepted only once Grace starts.
    yield return Until(()=>Find("BeatStateMachine").GetType().GetField("currentState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(Find("BeatStateMachine")).ToString()=="Grace","recovery input becomes available");
   }
   yield return Aim(Control("SideRightClose"));
   Assert.That(((Component)CampaignSaveTests.Get(Find("InteractionRaycaster"),"CurrentTarget"))?.name,
    Is.EqualTo("SideRightClose"),"Raycast finds the close control from inside");
   if(recoverLure) Assert.That(EncounterState(),Is.EqualTo("Grace"));
   float closeRequestedAt=Time.time;
   Press(mouse.leftButton,queueEventOnly:true); Release(mouse.leftButton,queueEventOnly:true);
   yield return null;
   if(recoverLure)
   {
    yield return Until(()=>EncounterState()=="Resolve","recovery completes when the doors finish closing");
    float closeSeconds=Time.time-closeRequestedAt;
    float thresholdToClose=Time.time-thresholdObservedAt;
    float conservativeMargin=graceSeconds-thresholdToClose;
    float configuredSpeed=CampaignSaveTests.Field<float>(Find("PlayerLook"),wetLure?"moveSpeed":"sprintSpeed");
    string measured=FormattableString.Invariant(
     $"Night 4, {(wetLure?"walk":"Left Shift sprint")}: configured {configuredSpeed:F2} m/s, measured {returnDistance:F2} m / {returnSeconds:F2} s = {returnDistance/returnSeconds:F2} m/s. Click to closed: {closeSeconds:F2} s. 802 trigger observed to closed: {thresholdToClose:F2} s. Grace: {graceSeconds:F2} s. Conservative margin (excluding reveal allowance): {conservativeMargin:F2} s.");
    File.WriteAllText(Path.Combine(evidence,"802-recovery.txt"),measured);
    TestContext.WriteLine(measured);
    if(!wetLure) Assert.That(conservativeMargin,Is.GreaterThanOrEqualTo(1f));
    if (measureWithSmallSteps)
    {
     Time.fixedDeltaTime = previousFixedDeltaTime;
     Time.maximumDeltaTime = recoveryStepLimit;
    }
   }
   yield return Until(() => outsideVoices || spatialHijacks
    ? Find("VoiceProvocationAnomaly") != null
    : Find("ProvocationAnomaly") != null || (recoverLure && Find("VoiceProvocationAnomaly") != null),
    "Lure closes and progresses to the next provocation",20);
   Assert.That(Revealing(),Is.False); Assert.That(drone.isPlaying,Is.False);
   if(wetLure)
   {
    Assert.That(UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Any(r=>r.sharedMaterial!=null && r.sharedMaterial.shader.name=="GraduationProject/Wet Floor"),Is.False,"No wet surface leaks into next encounter");
    Assert.That(UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None).Length,Is.EqualTo(originalProbeCount),"Encounter reflection probe is released");
   }
   for(int i=0;i<3;i++) Assert.That(lights[i].intensity,Is.EqualTo(baseline[i]).Within(.001f),"No lighting state leaks into the following encounter");
   if(outsideVoices) yield return VerifyOutsideVoices(evidence);
   if(spatialHijacks) yield return VerifySpatialHijacks(evidence);
   File.WriteAllText(Path.Combine(evidence,"context.txt"),"Homecoming: synthetic Input System Keyboard/Mouse -> world/UI raycast clicks; no teleport/SubmitAction. "+Screen.width+"x"+Screen.height);
  }

  private static void ConfigureLateLure(Component campaign,bool wet)
  {
   using var settings=new UnityEditor.SerializedObject(campaign);
   settings.FindProperty("showcaseChance").floatValue=0;
   var night=settings.FindProperty("nights").GetArrayElementAtIndex(4);
   night.FindPropertyRelative("firstEntrapment").objectReferenceValue=null;
   int lure=Convert.ToInt32(GameAccess.Enum("AnomalyCategory","Lure"));
   int voice=Convert.ToInt32(GameAccess.Enum("AnomalyCategory","Provocation"));
   foreach(string property in new[]{"shortOrder","longOrder"})
   {
    var order=night.FindPropertyRelative(property);
    order.arraySize=2;
    order.GetArrayElementAtIndex(0).intValue=lure;
    order.GetArrayElementAtIndex(1).intValue=voice;
   }
   var variant=UnityEditor.AssetDatabase.LoadMainAssetAtPath("Assets/Data/"+(wet?"lure_wet":"lure")+".asset");
   settings.FindProperty("firstNight").GetArrayElementAtIndex(0).objectReferenceValue=variant;
   settings.FindProperty("secondNight").GetArrayElementAtIndex(0).objectReferenceValue=variant;
   settings.ApplyModifiedPropertiesWithoutUndo();
  }

  private IEnumerator VerifyCabinWalls()
  {
   var controller = player.GetComponent<CharacterController>();
   var cabin = fixtureScene.GetRootGameObjects().Single(r => r.name == "NormalJourney")
    .transform.Find("CabinBodyVolume").GetComponent<BoxCollider>().bounds;
   var building = fixtureScene.GetRootGameObjects().Single(r => r.name == "Building").transform;
   foreach (string name in new[] { "CabLeft", "CabRight", "CabBack", "DoorLeft" })
   {
    var wall = building.Find(name).GetComponent<BoxCollider>().bounds;
    yield return Aim(wall.center, true);
    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
    yield return new WaitForSeconds(.85f);
    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
    yield return null;
    var body = controller.bounds;
    float gap = name switch {
     "CabLeft" => body.min.x - wall.max.x, "CabRight" => wall.min.x - body.max.x,
     "CabBack" => wall.min.z - body.max.z, _ => body.min.z - wall.max.z
    };
    Assert.That(gap, Is.GreaterThanOrEqualTo(-controller.skinWidth - .015f), "Capsule cannot cross " + name);
    // The side buttons project inward from the wall and are solid at the player's shoulder.
    var sidePanel = name == "CabLeft" ? building.Find("RealismDetails/SideLeftPanel") :
     name == "CabRight" ? building.Find("RealismDetails/SideRightPanel") : null;
    var axis = Vector3.up * (body.extents.y - controller.radius);
    var contacts = Physics.OverlapCapsule(body.center - axis, body.center + axis,
     controller.radius + controller.skinWidth + .015f, ~0, QueryTriggerInteraction.Ignore);
    Assert.That(contacts.Any(c => c.transform == building.Find(name) ||
     (sidePanel != null && c.transform.IsChildOf(sidePanel))), Is.True, "WASD reached the physical surface of " + name);
    Assert.That(cabin.Contains(body.center), Is.True, "Capsule centre remains inside " + name);
    yield return WalkTo(CabinStandingPoint);
   }
  }

  private IEnumerator VerifySpatialHijacks(string evidence)
  {
   string BeatState()=>Find("BeatStateMachine").GetType().GetField("currentState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(Find("BeatStateMachine")).ToString();
   var building=fixtureScene.GetRootGameObjects().Single(r=>r.name=="Building");
   var ceiling=building.transform.Find("CabCeiling").GetComponent<Renderer>();
   var light=building.transform.Find("CeilingLight").GetComponent<Light>();
   float intensity=light.intensity;
   var controls=building.GetComponentsInChildren<Collider>().ToDictionary(c=>c,c=>(c.transform.position,c.transform.localScale));
   yield return Aim(new Vector3(0,2.4f,3.32f));
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"11-normal-ceiling.png"));
   for(int scenario=0;scenario<4;scenario++)
   {
    yield return Until(()=>Find("SpatialCabinPresentation")!=null,"next spatial hijack",20);
    var spatial=Find("SpatialCabinPresentation");
    float Height()=>(float)spatial.GetType().GetProperty("CurrentRise").GetValue(spatial);
    yield return Until(()=>Height()>1,"ceiling rises");
    Assert.That(ceiling.enabled,Is.False);
    Assert.That(spatial.GetComponentsInChildren<Collider>(true),Is.Empty,"Visual expansion adds no collision or inaccessible controls");
    Assert.That(DisplayedFloor(), Is.EqualTo(8));
    Assert.That(DoorOpen() || DoorMoving(), Is.False);
    foreach(var pair in controls)
    {
     Assert.That(pair.Key.transform.position,Is.EqualTo(pair.Value.Item1),"Control/collider position remains fixed");
     Assert.That(pair.Key.transform.localScale,Is.EqualTo(pair.Value.Item2));
    }
    Assert.That(light.intensity,Is.LessThan(intensity),"The rising ceiling reduces the light reaching the cabin");
    if(scenario==0)
    {
     Press(keyboard.escapeKey,queueEventOnly:true); yield return null; Release(keyboard.escapeKey,queueEventOnly:true); yield return null;
     Assert.That(Flag("IsPaused"),Is.True); float pausedHeight=Height();
     yield return WaitUnscaled(.2f); Assert.That(Height(),Is.EqualTo(pausedHeight).Within(.001f));
     yield return Ui("再開");
     yield return Until(()=>Height()>3.12f,"diagnosis reaches full height");
     Assert.That(light.intensity,Is.LessThan(intensity*.25f));
     yield return Aim(new Vector3(0,5.6f,3.32f)); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"12-spatial-diagnosis.png"));
     yield return null;
     yield return Aim(Control("SideRightEmergency"));
     yield return StopHijackAndMeasure(spatial, light);
    }
    else
    {
     if(scenario>=2) yield return ClickAt(Control("Intercom"));
     yield return Until(()=>BeatState()=="Grace","timeout or wrong call enters recovery");
     Assert.That(Height(),Is.GreaterThan(3.28f),"Reveal deepens the spatial distortion");
    Assert.That(light.enabled, Is.False);
     yield return Aim(new Vector3(0,7.2f,3.32f)); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"13-spatial-grace-"+scenario+".png"));
     if (scenario == 3) yield return ClickAt(Control("Intercom"));
     else
     {
      yield return Aim(Control("SideRightEmergency"));
      yield return StopHijackAndMeasure(spatial, light);
     }
    }
    yield return Until(()=>spatial==null,"spatial encounter ends",8);
    Assert.That(ceiling.enabled,Is.True,"Original ceiling restored immediately on stop/death");
    Assert.That(light.intensity,Is.EqualTo(intensity));
    if(scenario<3)
    {
     yield return Aim(new Vector3(0,2.4f,3.32f)); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"14-restored-"+scenario+".png"));
     Assert.That(Find("HijackAnomaly"),Is.Null,"Motor source stops during resolve");
    }
    else yield return Until(()=>State=="WaitingForCall","death returns to hall",12);
   }
  }

  private int StoryInt(Component story,string property)=>(int)story.GetType().GetProperty(property).GetValue(story);

  private string EncounterState() => CampaignSaveTests.Field<object>(Find("BeatStateMachine"),"currentState").ToString();

  [UnityTest]
  public IEnumerator Homecoming_UnusedCabinButtonsAndLockedDoorsHaveSoundOnly_UseInputSystem()
  {
      yield return LoadSavedNight(1);
      var story = Find("HomecomingCampaign");
      var elevator = Find("ElevatorController");
      var raycaster = Find("InteractionRaycaster");
      var corridor = fixtureScene.GetRootGameObjects().Single(root => root.name == "HomeCorridor");
      PlacePlayerForSoundTest(new Vector3(0, .95f, .5f));
      yield return ClickAt(Control("Call"));
      var callButton = CampaignSaveTests.Field<Component>(raycaster, "currentTarget");
      var click = CampaignSaveTests.Field<AudioSource>(callButton, "feedbackAudio");
      Assert.That(click.clip.name, Is.EqualTo("PanelClick"));
      Assert.That(click.isPlaying, Is.True);
      yield return WaitForDoors();
      Assert.That(State, Is.EqualTo("Boarding"));
      PlacePlayerForSoundTest(CabinStandingPoint);
      var building = GameObject.Find("Building").transform;
      int homeRide = StoryInt(story, "HomeRide");
      int currentRide = StoryInt(story, "CurrentRide");
      var encounter = EncounterState();

      foreach (string path in new[] { "EntrancePanel/Floor7", "SideLeftPanel/SideLeftFloor1", "SideRightPanel/SideRightFloor9" })
      {
          var button = building.Find("RealismDetails/" + path);
          var face = button.GetComponent<Renderer>();
          var material = face.sharedMaterial;
          yield return CheckSoundOnly(button, "RejectedBuzz");
          Assert.That(face.sharedMaterial, Is.SameAs(material));
          Assert.That(CampaignSaveTests.Get(elevator, "DestinationSelected"), Is.False);
          Assert.That(CampaignSaveTests.Get(elevator, "IsDoorOpen"), Is.True);
      }

      // Set up the corridor view without advancing the selected encounter.
      CampaignSaveTests.Call(journey, "PrepareEncounterEnvironment");
      Assert.That(corridor.activeSelf, Is.True);
      var doors = corridor.GetComponentsInChildren<Transform>().Single(t => t.name == "ExteriorCorridorArt");
      foreach (string room in new[] { "801", "802", "803", "804" })
      {
          var door = doors.Find(room + "/Door");
          var pose = door.localToWorldMatrix;
          PlacePlayerForSoundTest(new Vector3(-.2f, .95f, door.position.z));
          yield return CheckSoundOnly(door, "LockedHandle");
          Assert.That(door.localToWorldMatrix, Is.EqualTo(pose));
      }
      Assert.That(State, Is.EqualTo("Boarding"));
      Assert.That(EncounterState(), Is.EqualTo(encounter));
      Assert.That(StoryInt(story, "HomeRide"), Is.EqualTo(homeRide));
      Assert.That(StoryInt(story, "CurrentRide"), Is.EqualTo(currentRide));

      IEnumerator CheckSoundOnly(Transform target, string clipName)
      {
          yield return ClickAt(target.GetComponent<Collider>().bounds.center);
          Assert.That(CampaignSaveTests.Field<Component>(raycaster, "currentTarget")?.transform, Is.SameAs(target));
          var audio = target.GetComponentInChildren<AudioSource>();
          Assert.That(audio, Is.Not.Null);
          Assert.That(audio.clip.name, Is.EqualTo(clipName));
          Assert.That(audio.isPlaying, Is.True);
          Assert.That(UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)
              .Any(t => t.name == target.name + "_▲"), Is.False);
      }
  }

  private void PlacePlayerForSoundTest(Vector3 position)
  {
      var body = player.GetComponent<CharacterController>();
      body.enabled = false;
      player.position = position;
      body.enabled = true;
      Physics.SyncTransforms();
  }

  private IEnumerator BoardFromHall(bool waitForTravel = true)
  {
   yield return BoardCabin();
   yield return ClickAt(Control("Floor8"));
   if (waitForTravel) yield return WaitState("Travelling");
  }

  private IEnumerator BoardCabin()
  {
   yield return WalkTo(new Vector3(0,.95f,.5f));
   yield return ClickAt(Control("Call"));
   yield return WaitState("Boarding");
   yield return WaitForDoors();
   yield return WalkTo(CabinStandingPoint);
  }

  private IEnumerator FinishEncounter(bool recoverHijack=false)
  {
   yield return Until(()=>EncounterState()=="Diagnosis" && (Find("AnomalyBehaviour")!=null || OtherHomeShowing() || OverloadCue() || EntrapmentCue()),"encounter diagnosis",45);
   if (OtherHomeShowing())
   {
    yield return ClickAt(Control("SideRightClose"));
    yield return Until(()=>!OtherHomeShowing(),"depart other home");
    yield break;
   }
   if (EntrapmentCue())
   {
    yield return ResolveEntrapmentByIntercom();
    yield break;
   }
   if (OverloadCue())
   {
    yield return CompleteOverloadHold("SideRightOpen");
    yield break;
   }
   var anomaly=Find("AnomalyBehaviour");
   var machine=Find("BeatStateMachine");
   yield return Until(()=>CampaignSaveTests.Field<bool>(machine,"cueReady"),"identifying cue");
   if(Find("LureAnomaly")!=null)
   {
    yield return ClickAt(Control("SideRightClose"));
    yield return Until(()=>anomaly==null || OverloadCue(),"lure closes or presents a departure cue");
    if (OverloadCue()) yield return CompleteOverloadHold("SideRightOpen");
   }
   else if(Find("HijackAnomaly")!=null)
   {
    var floor=Find("FloorIndicator");
    var power=Find("CabinPowerPresentation");
    var lamp=CampaignSaveTests.Field<Light>(power,"cabinLight");
    var spatial=Find("SpatialCabinPresentation");
    bool mechanical=spatial==null;
    if(mechanical) Assert.That(anomaly.GetComponentsInChildren<Renderer>(true).All(r=>!r.enabled),Is.True,"Debug cube is hidden");
    Assert.That(lamp.isActiveAndEnabled,Is.True);
    Assert.That(lamp.intensity,Is.GreaterThan(0));
    float baseline=mechanical ? CampaignSaveTests.Field<float>(power,"originalIntensity") :
     CampaignSaveTests.Field<float[]>(spatial,"cabinLightIntensities")[0];
    if (mechanical) Assert.That(StoryInt(floor,"CurrentDisplayedFloor"), Is.GreaterThan(8));
    else Assert.That(StoryInt(floor,"CurrentDisplayedFloor"), Is.EqualTo(8));
    yield return Aim(Control("Emergency"));
    if(recoverHijack) yield return Until(()=>EncounterState()=="Grace","late-night hijack grace after timeout",14);
    float previousStepLimit = Time.maximumDeltaTime, previousFixedStep = Time.fixedDeltaTime;
    try
    {
     // Keep coroutine wake-up and the queued click within the same frame budget as a normal run.
     if (gameSpeed > 1f)
     {
      Time.fixedDeltaTime = Mathf.Min(previousFixedStep, RecoveryMeasurementStep);
      Time.maximumDeltaTime = Mathf.Min(previousStepLimit, RecoveryMeasurementStep);
     }
     yield return StopHijackAndMeasure(spatial, lamp);
    }
    finally
    {
     Time.maximumDeltaTime = previousStepLimit;
     Time.fixedDeltaTime = previousFixedStep;
    }
    Assert.That(StoryInt(floor,"CurrentDisplayedFloor"),Is.EqualTo(8));
    Assert.That(CampaignSaveTests.Get(floor,"IsShowingFloor"),Is.True);
    Assert.That(lamp.intensity,Is.EqualTo(baseline).Within(.001f));
   }
   yield return Until(()=>anomaly==null,"encounter resolves",15);
  }

  [UnityTest, Category(SlowCategory)] public IEnumerator Hijack_EmergencyBrake_UseInputSystem() => VerifyMechanicalBrake("hijack", false);
  [UnityTest, Category(SlowCategory)] public IEnumerator Hijack2_EmergencyBrake_UseInputSystem() => VerifyMechanicalBrake("hijack2", true);

  [UnityTest, Category(SlowCategory)]
  public IEnumerator SpatialHijack_RestoresCabinLightWhenIntercomPenaltyOverlapsArrival_UseInputSystem()
  {
   yield return LoadSavedNight(1);
   ConfigureFirstHijack("hijack_space");
   var power = Find("CabinPowerPresentation");
   var lamp = CampaignSaveTests.Field<Light>(power, "cabinLight");
   float baseline = lamp.intensity;
   yield return BoardFromHall();
   yield return Aim(Control("Intercom"));
   float trip = CampaignSaveTests.Field<float>(journey, "activeTravelSeconds");
   yield return Until(() => CampaignSaveTests.Field<float>(journey, "travelRemaining") <= .24f,
    "approach the spatial hijack", trip);
   yield return PressAimedButton();
   yield return Until(() => lamp.intensity < baseline * .97f, "the intercom penalty dims the cabin before the encounter");
   Assert.That(State, Is.EqualTo("Travelling"));
   yield return Until(() => EncounterState() == "Diagnosis", "the rising ceiling takes over the cabin lights");
   Assert.That(CampaignSaveTests.Field<bool>(power, "pulsing"), Is.False);
   yield return FinishEncounter();
   Assert.That(lamp.intensity, Is.EqualTo(baseline).Within(.001f));
  }

  private IEnumerator VerifyMechanicalBrake(string variant, bool falseArrival)
  {
   yield return LoadSavedNight(1);
   ConfigureFirstHijack(variant, falseArrival);
   ShortenHijackTestTrip();
   var elevator = Find("ElevatorController");
   var shaft = Find("ShaftWindowPresentation");
   var leaves = CampaignSaveTests.Field<Transform[]>(shaft, "landingLeaves");
   var number = CampaignSaveTests.Field<TMPro.TMP_Text>(Find("FloorIndicator"), "floorText");
   var lamp = CampaignSaveTests.Field<Light>(Find("CabinPowerPresentation"), "cabinLight");
   float baseline = lamp.intensity;
   yield return BoardFromHall();
   yield return Until(() => CampaignSaveTests.Field<float>(journey, "travelRemaining") < .25f, "approach to floor eight");
   Assert.That(CampaignSaveTests.Field<float>(elevator, "driveTarget"), Is.EqualTo(1f).Within(.001f));
   yield return Until(() => DisplayedFloor() == 8, "passes floor eight");
   Assert.That(CampaignSaveTests.Field<float>(elevator, "driveTarget"), Is.EqualTo(1f).Within(.001f));
   Assert.That(DoorOpen() || DoorMoving(), Is.False);
   yield return Until(() => DisplayedFloor() >= 10, "continues to floors nine and ten");
   yield return ClickAt(Control("SideRightEmergency"));
   yield return Until(() => !lamp.enabled, "emergency stop blacks out the car");
   float stopped = Time.time;
   Assert.That(CampaignSaveTests.Get(elevator, "IsTravelling"), Is.False);
   Assert.That(CampaignSaveTests.Get(journey, "EmergencyBlackout"), Is.True);
   Assert.That(CampaignSaveTests.Field<Image>(journey, "fade").gameObject.activeSelf, Is.False);
   if (!falseArrival && CaptureVisualsRequested)
   {
    yield return Aim(Control("Emergency") + Vector3.up * .10f);
    CaptureVisual("06-runaway-stop.png");
   }
   yield return Until(() => lamp.enabled, "cabin lights come back");
   Assert.That(Time.time - stopped, Is.InRange(1.90f, 2.12f));
   Assert.That(lamp.intensity, Is.EqualTo(baseline).Within(.001f));
   Assert.That(CampaignSaveTests.Get(elevator, "IsTravelling"), Is.True);
   Assert.That(number.text, Does.Match("[^0-9]"));
   Assert.That(leaves.All(leaf => !leaf.gameObject.activeSelf), Is.True);
   yield return Until(() => number.text == "8", "the last approach restores a stable eight");
   Assert.That(leaves.All(leaf => !leaf.gameObject.activeSelf), Is.True, "The normal numeral precedes landing visibility");
   Assert.That(DoorOpen() || DoorMoving(), Is.False);
   yield return Until(() => Find("HijackAnomaly") == null, "the recovery arrival completes");
   Assert.That(number.enabled, Is.True, "The arrival does not restart the recovery flicker");
   if (falseArrival)
    yield return Until(() => EncounterState() == "Diagnosis" && Find("LureAnomaly") != null, "the campaign presents the planned false arrival");
   else yield return WaitState("Arrived");
   Assert.That(DoorOpen(), Is.True);
   Assert.That(number.text, Is.EqualTo("8"));
  }

  private void ConfigureFirstHijack(string variant, bool falseArrival = false)
  {
   using (var settings = new UnityEditor.SerializedObject(Find("HomecomingCampaign")))
   {
    var night = settings.FindProperty("nights").GetArrayElementAtIndex(1);
    night.FindPropertyRelative("homeRideRange").vector2IntValue = Vector2Int.one * (falseArrival ? 3 : 2);
    var order = night.FindPropertyRelative("longOrder");
    order.arraySize = falseArrival ? 2 : 1;
    order.GetArrayElementAtIndex(0).intValue = Convert.ToInt32(GameAccess.Enum("AnomalyCategory", "Hijack"));
    if (falseArrival) order.GetArrayElementAtIndex(1).intValue = Convert.ToInt32(GameAccess.Enum("AnomalyCategory", "Lure"));
    var bank = settings.FindProperty("firstNight");
    bank.arraySize = 2;
    bank.GetArrayElementAtIndex(0).objectReferenceValue = UnityEditor.AssetDatabase.LoadMainAssetAtPath($"Assets/Data/{variant}.asset");
    bank.GetArrayElementAtIndex(1).objectReferenceValue = UnityEditor.AssetDatabase.LoadMainAssetAtPath("Assets/Data/lure.asset");
    settings.FindProperty("secondNight").arraySize = 0;
    settings.ApplyModifiedPropertiesWithoutUndo();
   }
  }

  private void ShortenHijackTestTrip()
  {
   var tuning = Find("ElevatorTuning");
   GameAccess.Set(tuning, "speedMetresPerMinute", 390f);
   GameAccess.Set(tuning, "rampSeconds", .3f);
   GameAccess.Set(tuning, "doorSlideSeconds", .18f);
   GameAccess.Set(tuning, "チャイムから開扉まで", .08f);
  }

  private IEnumerator StopHijackAndMeasure(Component spatial, Light lamp)
  {
   var anomaly = Find("HijackAnomaly");
   var reflected = lamp.transform.Find("Reflected fluorescent light")?.GetComponent<Light>();
   Press(mouse.leftButton, queueEventOnly:true);
   Release(mouse.leftButton, queueEventOnly:true);
   yield return Until(() => EncounterState() == "Resolve", "physical emergency press resolves the encounter");
   if (spatial != null)
   {
    yield return Until(() => spatial == null, "ceiling reaches its original height");
    Assert.That(lamp.enabled, Is.True);
    Assert.That(reflected == null || reflected.enabled, Is.True);
    yield break;
   }
   yield return Until(() => !lamp.enabled, "emergency stop cuts the cabin lights");
   Assert.That(reflected == null || !reflected.enabled, Is.True);
   Assert.That((bool)CampaignSaveTests.Get(anomaly, "IsMotorPlaying"), Is.False);
   float offAt = Time.time;
   yield return Until(() => lamp.enabled, "cabin lighting returns");
   Assert.That(Time.time - offAt, Is.InRange(1.91f, 2.10f));
   Assert.That(reflected == null || reflected.enabled, Is.True);
   Assert.That(CampaignSaveTests.Get(Find("ElevatorController"), "IsTravelling"), Is.True);
   yield return Until(() => anomaly == null, "recovery reaches the eighth floor");
  }

  private IEnumerator ClickEmergencyInTravel(Component story, bool zeroNight)
  {
   var feedback=Find("CabinPowerPresentation");
   var lamp=CampaignSaveTests.Field<Light>(feedback,"cabinLight");
   var sound=CampaignSaveTests.Field<AudioSource>(feedback,"penaltyAudio");
   float baseline=lamp.intensity;
   int planned=StoryInt(story,"HomeRide");
   yield return ClickAt(Control("SideRightEmergency"));
   Assert.That(State,Is.EqualTo("EmergencyStopped"));
   Assert.That(StoryInt(story,"HomeRide"),Is.EqualTo(planned+(zeroNight?0:1)));
   Assert.That(lamp.enabled,Is.False);
   Assert.That(sound.isPlaying,Is.False);
   Assert.That(CampaignSaveTests.Field<AudioClip>(Find("ElevatorController"),"rejectedPress"),Is.Not.Null);
   if(!zeroNight)
   {
    yield return ClickAt(Control("SideRightEmergency"));
    Assert.That(StoryInt(story,"HomeRide"),Is.EqualTo(planned+1),"Stopped travel accepts only one stop");
   }
   yield return Escape();
   Assert.That(Flag("IsPaused"),Is.True);
   float remaining=CampaignSaveTests.Field<float>(journey,"stopRemaining");
   Assert.That(remaining,Is.GreaterThan(0));
   yield return WaitUnscaled(CampaignSaveTests.Field<float>(Find("ElevatorTuning"),"emergencyStopSeconds")+.1f);
   Assert.That(State,Is.EqualTo("EmergencyStopped"));
   Assert.That(CampaignSaveTests.Field<float>(journey,"stopRemaining"),Is.EqualTo(remaining).Within(.0001f));
   yield return Ui("再開");
   if(!zeroNight)
   {
    yield return Until(()=>lamp.enabled && lamp.intensity<baseline,"the +1 cue follows the blackout");
    Assert.That(sound.isPlaying,Is.True);
   }
   yield return WaitState("Travelling");
   if(zeroNight)
   {
    Assert.That(sound.isPlaying,Is.False);
    Assert.That(CampaignSaveTests.Field<AudioClip>(feedback,"penaltyTone"),Is.Null);
   }
   yield return Until(()=>Mathf.Abs(lamp.intensity-baseline)<.001f,"the cabin returns to its baseline light");
  }

  private IEnumerator VerifyClosePenalty(Component story)
  {
   // Cover the rendered mechanical variant regardless of the per-attempt draw.
   using(var campaignSettings=new UnityEditor.SerializedObject(story))
   {
    var mechanical=campaignSettings.FindProperty("firstNight").GetArrayElementAtIndex(2).objectReferenceValue;
    campaignSettings.FindProperty("secondNight").GetArrayElementAtIndex(2).objectReferenceValue=mechanical;
    campaignSettings.ApplyModifiedPropertiesWithoutUndo();
   }
   yield return BoardFromHall();
   int originalHome=StoryInt(story,"HomeRide");
   var feedback=Find("CabinPowerPresentation");
   for(int ride=1;ride<originalHome;ride++) yield return FinishEncounter();
   yield return WaitState("Arrived");
   int arrive=StoryInt(story,"CurrentRide");
   Assert.That(arrive,Is.EqualTo(originalHome));

   var lamp=CampaignSaveTests.Field<Light>(feedback,"cabinLight");
   var penalty=CampaignSaveTests.Field<AudioSource>(feedback,"penaltyAudio");
   var floor=Find("FloorIndicator");
   float baseline=lamp.intensity;
   yield return ClickAt(Control("SideRightClose"));
   yield return WaitState("Travelling");
   Assert.That(StoryInt(story,"HomeRide"),Is.EqualTo(arrive+2));
   Assert.That(StoryInt(story,"CurrentRide"),Is.EqualTo(arrive+1));
   Assert.That(StoryInt(story,"CurrentNight"),Is.EqualTo(1));
   yield return Until(()=>lamp.intensity<baseline,"two-ride light dip");
   Assert.That(penalty.isPlaying,Is.True);
   Assert.That(StoryInt(floor,"CurrentDisplayedFloor"),Is.EqualTo(8));
   yield return Until(()=>Mathf.Abs(lamp.intensity-baseline)<.001f,"two-ride cue restores cabin lighting");
   yield return FinishEncounter();
   yield return WaitState("Arrived");
   Assert.That(StoryInt(story,"CurrentRide"),Is.EqualTo(arrive+2));
   yield return WalkTo(new Vector3(0,.95f,-10.7f));
   yield return ClickAt(Control("HomeDoor"));
   yield return Until(()=>StoryInt(story,"CurrentNight")==2 && !Flag("IsTransitioning"),"extended first night clears",20);
  }

  private IEnumerator VerifyFiveNights(Component story, int startNight, bool retryFinal)
  {
   for(int night=startNight;night<=4;night++)
   {
    Assert.That(StoryInt(story,"CurrentNight"),Is.EqualTo(night));
    yield return BoardFromHall(waitForTravel:night!=3);
    if (night == 3) yield return Until(OverloadCue, "third-night plan starts at the first overload");
    if(night==4 && retryFinal)
    {
     yield return ClickEmergencyInTravel(story,false);
     yield return Until(EntrapmentCue,"final night's first entrapment");
     yield return ClickAt(Control("SideRightEmergency"));
     yield return Until(()=>EncounterState()=="Grace","first wrong input");
     yield return ClickAt(Control("SideRightEmergency"));
     yield return Until(()=>State=="WaitingForCall" && !CampaignSaveTests.Field<bool>(Find("RunManager"),"deathRestartInProgress"),"final night restarts in hall");
     Assert.That(StoryInt(story,"CurrentNight"),Is.EqualTo(4));
     Assert.That(StoryInt(story,"HomeRide"),Is.Zero,"Penalty is reset at death");
     Assert.That(CampaignSaveTests.Field<int>(Progress,"deaths"),Is.EqualTo(1));
     // The unaccelerated pass always exercises the wire/hijack pair after retry.
     if (gameSpeed == 1f) SelectWireCreakPair(story, allowOtherHome: true);
     yield return BoardFromHall();
     Assert.That(StoryInt(story,"Attempt"),Is.EqualTo(2));
    }
    int planned=StoryInt(story,"HomeRide");
    Assert.That(planned,Is.InRange(night+2,night+3));
    if (night == 3) yield return CompleteOverloadHold("SideRightOpen");
    yield return VerifyPhysicalArrivals(story, planned, recoverHijack:night>=3);
    yield return WalkTo(new Vector3(0,.95f,-10.7f));
    yield return ClickAt(Control("HomeDoor"));
    if(night<4)
    {
     int nextNight=night+1;
     yield return Until(()=>StoryInt(story,"CurrentNight")==nextNight && !Flag("IsTransitioning"),"next night",20);
     Assert.That(Flag("IsPaused"),Is.False);
     Assert.That(State,Is.EqualTo("WaitingForCall"));
     Assert.That(CampaignSaveTests.Field<int>(Progress,"night"),Is.EqualTo(nextNight));
    }
    else
    {
     yield return Until(()=>Flag("IsComplete"),"final result");
     Assert.That(CampaignSaveTests.Field<bool>(Progress,"completed"),Is.True);
     Assert.That(CampaignSaveTests.Field<int>(Progress,"night"),Is.EqualTo(4));
     Assert.That(CampaignSaveTests.Field<int>(Progress,"deaths"),Is.EqualTo(1));
     double finished=Elapsed;
     yield return WaitUnscaled(.2f);
     Assert.That(Elapsed,Is.EqualTo(finished));
     var profile=CampaignSaveTests.Get(Save,"Profile");
     Assert.That(CampaignSaveTests.Field<double>(profile,"bestSeconds"),Is.EqualTo(finished));
     Assert.That(CampaignSaveTests.Field<int>(profile,"bestDeaths"),Is.EqualTo(1));
     var oldText=CampaignSaveTests.Field<TMPro.TMP_Text>(Find("RunManager"),"nightClearText");
     Assert.That(oldText.gameObject.activeSelf,Is.False,"Legacy completion text stays behind the result");
    }
   }
  }

  private IEnumerator VerifyPhysicalArrivals(Component story, int planned, bool recoverHijack)
  {
   int arrivals=0;
   for (;;)
   {
    yield return Until(()=>State=="Arrived" || (EncounterState()=="Diagnosis" &&
      (Find("AnomalyBehaviour")!=null || OtherHomeShowing() || EntrapmentCue())),
     "the next ride reaches an arrival or an in-transit encounter",45);
    arrivals++;
    Assert.That(StoryInt(story,"CurrentRide"),Is.EqualTo(arrivals),"Each travelled arrival counts once");
    if (State=="Arrived") break;
    Assert.That(arrivals,Is.LessThan(planned),"The planned arrival must be genuine");
    yield return FinishEncounter(recoverHijack);
   }
   Assert.That(arrivals,Is.EqualTo(planned));
   TestContext.WriteLine($"Night {StoryInt(story,"CurrentNight")}: genuine eighth floor on travelled ride {arrivals} (planned {planned}).");
  }

  private IEnumerator VerifyOutsideVoices(string evidence)
  {
   string BeatState()=>Find("BeatStateMachine").GetType().GetField("currentState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(Find("BeatStateMachine")).ToString();
   var elevator=Find("ElevatorController");
   for(int scenario=0;scenario<3;scenario++)
   {
    var voice=Find("VoiceProvocationAnomaly");
    var audioSource=voice.GetComponentInChildren<AudioSource>();
    yield return Until(()=>audioSource.isPlaying,"outside plea audible");
    Assert.That(voice.GetComponentsInChildren<Renderer>(true),Is.Empty,"No floating panel or character mesh");
    Assert.That(audioSource.transform.position.z,Is.LessThan(2),"Voice originates outside the closed door");
    Assert.That((bool)elevator.GetType().GetProperty("IsDoorOpen").GetValue(elevator),Is.False);
    Assert.That((int)Find("FloorIndicator").GetType().GetProperty("CurrentDisplayedFloor").GetValue(Find("FloorIndicator")),Is.LessThanOrEqualTo(8),"Provocation must not imitate Hijack floor drift");
    Assert.That(CampaignSaveTests.Field<TMPro.TMP_Text>(Find("BeatStateMachine"), "announcementSubtitle").text, Is.Empty);
    yield return new WaitForSeconds(.2f);
    Assert.That(audioSource.timeSamples,Is.GreaterThan(0));
    if(scenario==0)
    {
     Press(keyboard.escapeKey,queueEventOnly:true); yield return null; Release(keyboard.escapeKey,queueEventOnly:true); yield return null;
     Assert.That(Flag("IsPaused"),Is.True);
     int sample=audioSource.timeSamples;
     yield return WaitUnscaled(.25f);
     Assert.That(audioSource.timeSamples,Is.EqualTo(sample).Within(1024),"Pause preserves the voice sentence");
     yield return Ui("再開");
     yield return Aim(new Vector3(0,1.6f,1.8f));
     ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"10-outside-voice-closed-door.png"));
    }
    else
    {
     yield return ClickAt(Control("SideRightEmergency"));
     yield return Until(()=>(bool)voice.GetType().GetProperty("HasRevealed").GetValue(voice),"wrong press intensifies plea");
     var expected=new UnityEditor.SerializedObject(voice).FindProperty("revealedClip").objectReferenceValue;
     Assert.That(audioSource.clip,Is.EqualTo(expected));
     yield return Until(()=>BeatState()=="Grace","voice recovery window");
     if(scenario==2) yield return ClickAt(Control("Intercom"));
    }
    yield return Until(()=>voice==null,"old voice stops and is destroyed",15);
    Assert.That(audioSource==null,Is.True,"No old AudioSource remains after resolution/death");
    if(scenario<2) yield return Until(()=>Find("VoiceProvocationAnomaly")!=null,"passive survival proceeds to next voice",15);
    else
    {
     yield return Until(()=>State=="WaitingForCall","second wrong response returns to hall",10);
     Assert.That(Find("VoiceProvocationAnomaly"),Is.Null);
     Assert.That(Find("HijackAnomaly"),Is.Null,"Death must not advance to next encounter");
     Assert.That(player.position.z,Is.LessThan(2));
    }
   }
  }
 }
}
#endif
