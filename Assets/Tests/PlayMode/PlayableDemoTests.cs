#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
namespace GraduationProject.Tests
{
 public partial class PlayableDemoTests : InputTestFixture
 {
  private Scene fixtureScene;
  private Mouse mouse;
  private Keyboard keyboard;
  private Transform player;
  private Camera camera;
  private Component journey, demo;
  private string State => journey.GetType().GetProperty("State").GetValue(journey).ToString();
  private bool Flag(string name) => (bool)demo.GetType().GetProperty(name).GetValue(demo);
  private string saveDirectory;
  private static FieldInfo DemoTestField(string name) =>
   GameAccess.Type("DemoSession").GetField(name, BindingFlags.Static | BindingFlags.NonPublic);

  public override void Setup()
  {
   base.Setup(); mouse=InputSystem.AddDevice<Mouse>(); keyboard=InputSystem.AddDevice<Keyboard>();
   saveDirectory=Path.GetFullPath("artifacts/m4-01/tests/"+Guid.NewGuid().ToString("N"));
   DemoTestField("TestSaveDirectory").SetValue(null, saveDirectory);
   DemoTestField("IgnoreFocusForTests").SetValue(null, true);
  }
  [UnityTearDown] public IEnumerator Cleanup()
  {
   try
   {
    var fallback=SceneManager.CreateScene("DemoTestCleanup"); SceneManager.SetActiveScene(fallback);
    if(fixtureScene.IsValid() && fixtureScene.isLoaded) yield return SceneManager.UnloadSceneAsync(fixtureScene);
   }
   finally
   {
    DemoTestField("IgnoreFocusForTests").SetValue(null, false);
    DemoTestField("TestSaveDirectory").SetValue(null, null);
   }
  }
  private IEnumerator Ui(string label)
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
   float end=Time.realtimeSinceStartup+timeout;
   while(!predicate()&&Time.realtimeSinceStartup<end) yield return null;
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
            var direction = point - camera.transform.position;
            if (horizontal) direction.y = 0;
            var angles = Quaternion.LookRotation(direction).eulerAngles;
            var actual = camera.transform.eulerAngles;
            Cursor.lockState = CursorLockMode.Locked;
            InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(
                Mathf.DeltaAngle(actual.y, angles.y) / 0.12f,
                -Mathf.DeltaAngle(actual.x, angles.x) / 0.12f));
            yield return null;
            yield return null;
        }

        private IEnumerator WalkTo(Vector3 point)
        {
            yield return Aim(point, true);
            Press(keyboard.wKey, queueEventOnly: true);
            float end = Time.realtimeSinceStartup + 10;
            while (Vector2.Distance(new Vector2(player.position.x, player.position.z), new Vector2(point.x, point.z)) > 0.12f
                && Time.realtimeSinceStartup < end) yield return null;
            Release(keyboard.wKey, queueEventOnly: true);
            yield return null;
            Assert.That(Vector2.Distance(new Vector2(player.position.x, player.position.z), new Vector2(point.x, point.z)), Is.LessThan(0.25f), "WASD route obstructed");
        }

        private Vector3 Control(string name) => fixtureScene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Transform>())
            .Single(t => t.name == name).GetComponent<Collider>().bounds.center;

        private IEnumerator WaitForDoors()
        {
            var elevator = journey.GetComponent(GameAccess.Type("ElevatorController"));
            float end = Time.realtimeSinceStartup + 4;
            while ((bool)elevator.GetType().GetProperty("IsDoorMoving").GetValue(elevator)
                && Time.realtimeSinceStartup < end) yield return null;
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


  private void Author(string key, string value)
  {
   foreach (var root in fixtureScene.GetRootGameObjects())
   foreach (var component in root.GetComponentsInChildren(GameAccess.Type("GameTextCollection"), true))
   {
    var so = new UnityEditor.SerializedObject(component); var entries = so.FindProperty("entries");
    for (int i = 0; i < entries.arraySize; i++)
    {
     var entry = entries.GetArrayElementAtIndex(i);
     if (entry.FindPropertyRelative("key").stringValue != key) continue;
     entry.FindPropertyRelative("value").stringValue = value; so.ApplyModifiedPropertiesWithoutUndo(); return;
    }
   }
   Assert.Fail("Missing authored entry: " + key);
  }
  [UnityTest] public IEnumerator AuthoredMenu_BlankLongAndRenamedButtonRemainUsable()
  {
   yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/PlayableDemo.unity",new LoadSceneParameters(LoadSceneMode.Single));
   fixtureScene=SceneManager.GetSceneByPath("Assets/Scenes/PlayableDemo.unity"); SceneManager.SetActiveScene(fixtureScene);
   demo=Find("DemoSession"); journey=Find("NormalJourneyController");
   Author("menu.ShowTitle.1", "執筆したタイトル");
   Author("menu.ShowTitle.2", string.Join("\n", Enumerable.Repeat("長文の執筆内容が最後まで読めることを確認します。", 35)));
   Author("menu.ShowTitle.4", "入館する");
   var redraw=demo.GetType().GetMethod("ShowTitle",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
   redraw.Invoke(demo,null); yield return null; yield return null;
   var scroll=UnityEngine.Object.FindFirstObjectByType<ScrollRect>();
   Assert.That(scroll.content.rect.height,Is.GreaterThan(scroll.viewport.rect.height),"Long copy must scroll instead of losing its controls");
   scroll.verticalNormalizedPosition=0; yield return null;
   var button=UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Single(b=>b.name=="入館する");
   Assert.That(RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport, RectTransformUtility.WorldToScreenPoint(null,button.transform.position)),Is.True);
   Author("menu.ShowTitle.2", ""); redraw.Invoke(demo,null); yield return null; yield return null;
   var captions=UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None);
   Assert.That(captions.Any(t=>t.text=="執筆したタイトル"),Is.True);
   Assert.That(captions.Any(t=>t.text.Contains("あなたの自宅は")),Is.False,"Empty authored text must not restore defaults");
   Author("floor.format", "{broken");
   var floor=Find("FloorIndicator");
   Assert.DoesNotThrow(()=>floor.GetType().GetMethod("SetFloor").Invoke(floor,new object[]{1}));
   yield return Ui("入館する"); Assert.That(Flag("IsPaused"),Is.False); Assert.That(State,Is.EqualTo("WaitingForCall"));
  }

  [UnityTest] public IEnumerator MenuIntroductionThreeEncountersAndReplay_UseInputSystem()
  {
   yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/PlayableDemo.unity",new LoadSceneParameters(LoadSceneMode.Single));
   fixtureScene=SceneManager.GetSceneByPath("Assets/Scenes/PlayableDemo.unity"); SceneManager.SetActiveScene(fixtureScene);
   player=fixtureScene.GetRootGameObjects().Single(g=>g.name=="Player").transform;
   camera=player.GetComponentInChildren<Camera>(); journey=Find("NormalJourneyController"); demo=Find("DemoSession");
   string evidence=Path.GetFullPath("artifacts/demo-02/input-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")); Directory.CreateDirectory(evidence);
   yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"title.png"));
   Assert.That(Flag("IsPaused"),Is.True); Assert.That(Time.timeScale,Is.Zero);
   var before=player.position;
   Press(keyboard.wKey,queueEventOnly:true); yield return new WaitForSecondsRealtime(.2f); Release(keyboard.wKey,queueEventOnly:true); yield return null;
   Assert.That(player.position,Is.EqualTo(before));
   yield return Ui("設定"); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"settings.png"));
   yield return Ui("戻る"); yield return Ui("はじめる"); Assert.That(Flag("IsPaused"),Is.False);
   Press(keyboard.escapeKey,queueEventOnly:true); yield return null; Release(keyboard.escapeKey,queueEventOnly:true); yield return null;
   Assert.That(Flag("IsPaused"),Is.True); Assert.That(Time.timeScale,Is.Zero);
   yield return Ui("再開"); Assert.That(Flag("IsPaused"),Is.False);
   Assert.That(State,Is.EqualTo("WaitingForCall"),"Menu click must not call the elevator");
   yield return WalkTo(new Vector3(2.12f,.95f,1.15f)); yield return Aim(new Vector3(2.12f,1.68f,1.875f));
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"rules.png")); yield return null;
   yield return WalkTo(new Vector3(0,.95f,.5f)); yield return ClickAt(new Vector3(1.25f,1.5f,1.82f));
   yield return WaitState("Boarding"); yield return WaitForDoors(); yield return WalkTo(new Vector3(0,.95f,3.6f));
   yield return ClickAt(Control("Floor8")); yield return WaitState("Arrived");
   yield return Aim(new Vector3(0,1.6f,-10)); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"baseline.png"));
   yield return WalkTo(new Vector3(0,.95f,-10.7f)); yield return ClickAt(new Vector3(0,1.35f,-11.85f));
   yield return Until(()=>!Flag("IsIntroduction")&&Flag("IsPaused"),"Normal home must lead to next night");
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"next-night.png")); yield return Ui("夜を始める");
   Assert.That(State,Is.EqualTo("WaitingForCall"));
   yield return WalkTo(new Vector3(0,.95f,.5f)); yield return ClickAt(new Vector3(1.25f,1.5f,1.82f));
   yield return WaitState("Boarding"); yield return WaitForDoors(); yield return WalkTo(new Vector3(0,.95f,3.6f));
   yield return ClickAt(Control("Floor8"));
   yield return Until(()=>Find("LureAnomaly")!=null,"lure",40);
   yield return Until(()=>Find("BeatStateMachine").GetType().GetField("currentState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(Find("BeatStateMachine")).ToString()=="Diagnosis","lure diagnosis");
   Press(keyboard.escapeKey,queueEventOnly:true); yield return null; Release(keyboard.escapeKey,queueEventOnly:true);yield return null;
   Assert.That(Flag("IsPaused"),Is.True);Assert.That(AudioListener.pause,Is.True);
   yield return new WaitForSecondsRealtime(.3f);
   yield return Ui("再開");Assert.That(AudioListener.pause,Is.False);
   // A deliberate first error and second error must restart the anomaly night, never the introduction.
   yield return ClickAt(Control("SideRightEmergency"));
   yield return Until(()=>Find("BeatStateMachine").GetType().GetField("currentState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(Find("BeatStateMachine")).ToString()=="Grace","lure grace");
   yield return ClickAt(Control("SideRightEmergency"));
   yield return Until(()=>State=="WaitingForCall","death returns to entrance",20);
   Assert.That(Flag("IsIntroduction"),Is.False);Assert.That(Flag("IsPaused"),Is.False);
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"death-retry.png"));
   yield return WalkTo(new Vector3(0,.95f,.5f));yield return ClickAt(new Vector3(1.25f,1.5f,1.82f));
   yield return WaitState("Boarding");yield return WaitForDoors();yield return WalkTo(new Vector3(0,.95f,3.6f));
   yield return ClickAt(Control("Floor8"));yield return Until(()=>Find("LureAnomaly")!=null,"retry lure",40);
   yield return Until(()=>Find("BeatStateMachine").GetType().GetField("currentState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(Find("BeatStateMachine")).ToString()=="Diagnosis","retry diagnosis");
   yield return ClickAt(Control("SideRightClose"));
   yield return Until(()=>Find("ProvocationAnomaly")!=null,"provocation");
   yield return Until(()=>Find("HijackAnomaly")!=null,"hijack",25);
   yield return Until(()=>Find("BeatStateMachine").GetType().GetField("currentState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(Find("BeatStateMachine")).ToString()=="Diagnosis","hijack diagnosis");
   yield return Until(()=>(int)Find("FloorIndicator").GetType().GetProperty("CurrentDisplayedFloor").GetValue(Find("FloorIndicator"))>8,"hijack floor cue");
   yield return ClickAt(Control("SideRightEmergency"));
   yield return WaitState("Arrived"); yield return WalkTo(new Vector3(0,.95f,-10.7f)); yield return ClickAt(new Vector3(0,1.35f,-11.85f));
   yield return Until(()=>Flag("IsComplete"),"demo completion"); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"complete.png"));
   yield return Ui("最初から遊ぶ"); yield return null; yield return null;
   yield return Until(()=>Find("DemoSession")!=null&&Find("DemoSession")!=demo,"replay scene");
   demo=Find("DemoSession"); fixtureScene=SceneManager.GetSceneByPath("Assets/Scenes/PlayableDemo.unity");
   Assert.That(Flag("IsIntroduction"),Is.True); Assert.That(Flag("IsPaused"),Is.True);
   File.WriteAllText(Path.Combine(evidence,"context.txt"),"Input System synthetic mouse/keyboard, real menu raycasts and world raycast clicks. No direct gameplay actions or teleport. "+Screen.width+"x"+Screen.height);
  }

  [UnityTest] public IEnumerator Homecoming_PostboxKeypadGateAndContinuousNight_UseInputSystem()
   => HomecomingRoute(false);

  [UnityTest] public IEnumerator Homecoming_LureDarkeningAndRecovery_UseInputSystem()
   => HomecomingRoute(true);

  [UnityTest] public IEnumerator Homecoming_WetLureSafeObservation_UseInputSystem()
   => HomecomingRoute(false,true);

  [UnityTest] public IEnumerator Homecoming_WetLureRecovery_UseInputSystem()
   => HomecomingRoute(true,true);

  [UnityTest] public IEnumerator Homecoming_OutsideVoicePassiveRecoveryAndDeath_UseInputSystem()
   => HomecomingRoute(false,true,true);

  [UnityTest] public IEnumerator Homecoming_SpatialHijackStopRecoveryDeath_UseInputSystem()
   => HomecomingRoute(false,true,false,true);

  [UnityTest, Timeout(600000)] public IEnumerator Homecoming_FourNightsAndFinalNightRetry_UseInputSystem()
   => HomecomingRoute(false,false,false,false,true);

  [UnityTest, Timeout(360000)] public IEnumerator Homecoming_NormalStopsAddEncountersWithoutConsumingRegularQuota_UseInputSystem()
  {
   var random=UnityEngine.Random.state;
   try { yield return HomecomingRoute(false,false,false,false,true,true); }
   finally { UnityEngine.Random.state=random; }
  }

  [UnityTest] public IEnumerator Homecoming_CloseWithoutFloor_HoldsThenOpensAndDeparts_UseInputSystem()
   => HomecomingRoute(false,false,false,false,false,false,true);

  private IEnumerator HomecomingRoute(bool recoverLure, bool wetLure=false, bool outsideVoices=false, bool spatialHijacks=false, bool fullStory=false, bool extraStops=false, bool closeWithoutFloor=false)
  {
   const string path = "Assets/Scenes/Homecoming.unity";
   yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
   fixtureScene=SceneManager.GetSceneByPath(path); SceneManager.SetActiveScene(fixtureScene);
   player=fixtureScene.GetRootGameObjects().Single(g=>g.name=="Player").transform;
   camera=player.GetComponentInChildren<Camera>(); journey=Find("NormalJourneyController"); demo=Find("DemoSession");
   var entrance=Find("EntranceAccessController");
   bool EntryFlag(string name)=>(bool)entrance.GetType().GetProperty(name).GetValue(entrance);
   var story=Find("HomecomingCampaign");
   if(story!=null) ((Behaviour)story).enabled=fullStory;
   if(fullStory) Assert.That(story,Is.Not.Null);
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
   string evidence=Path.GetFullPath((closeWithoutFloor?"artifacts/door-01/":extraStops?"artifacts/m3-05/":fullStory?"artifacts/m3-04/":spatialHijacks?"artifacts/m3-03/":outsideVoices?"artifacts/m3-02/":wetLure?"artifacts/m3-01/":"artifacts/opening-03/")+(recoverLure?"recovery-":"safe-")+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")); Directory.CreateDirectory(evidence);
   var presentation=Find("LureCorridorPresentation");
   Assert.That(presentation,Is.Not.Null);
   bool Revealing() => (bool)presentation.GetType().GetProperty("IsRevealing").GetValue(presentation);
   var fixtures=fixtureScene.GetRootGameObjects().Single(r=>r.name=="HomeCorridor").transform.Find("InteriorVisuals");
   var lights=Enumerable.Range(0,3).Select(i=>fixtures.Find("FixtureLight"+i).GetComponent<Light>()).ToArray();
   var baseline=lights.Select(l=>l.intensity).ToArray();
   int originalProbeCount=UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None).Length;
   var drone=presentation.GetComponentInChildren<AudioSource>();
   float authoredDroneVolume=new UnityEditor.SerializedObject(presentation).FindProperty("droneVolume").floatValue;
   yield return null;
   Assert.That(UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Any(t=>t.text.Contains("初日は何も")),Is.False);
   yield return Ui("はじめる");
   Press(keyboard.escapeKey,queueEventOnly:true); yield return null; Release(keyboard.escapeKey,queueEventOnly:true); yield return null;
   Assert.That(Flag("IsPaused"),Is.True,"Opening fade must allow pause");
   yield return new WaitForSecondsRealtime(.2f);
   Assert.That(Flag("IsTransitioning"),Is.True,"Paused fade must not advance");
   yield return Ui("再開"); yield return Until(()=>!Flag("IsTransitioning"),"opening fade");
   var boxes=fixtureScene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>()).Where(t=>t.name.EndsWith("_郵便受け")).ToArray();
   Assert.That(boxes.Length,Is.EqualTo(54),"One mailbox for every approved apartment");
   foreach(int floor in Enumerable.Range(2,9)) foreach(int unit in Enumerable.Range(1,6))
    Assert.That(boxes.Count(t=>t.name==(floor*100+unit)+"_郵便受け"),Is.EqualTo(1));
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"01-entrance.png"));
   yield return WalkTo(new Vector3(1.48f,.95f,-6.2f));
   yield return ClickAt(Control("EntranceKey_8")); yield return ClickAt(Control("EntranceKey_0")); yield return ClickAt(Control("EntranceKey_5"));
   Assert.That(EntryFlag("Unlocked"),Is.False,"Number alone cannot bypass examining own mailbox");
   Assert.That(entrance.GetType().GetProperty("EnteredNumber").GetValue(entrance),Is.EqualTo(""));
   yield return WalkTo(new Vector3(0,.95f,-6.3f)); yield return Aim(new Vector3(0,.95f,-3.5f),true);
   Press(keyboard.wKey,queueEventOnly:true); yield return new WaitForSeconds(.8f); Release(keyboard.wKey,queueEventOnly:true); yield return null;
   Assert.That(player.position.z,Is.LessThan(-5.1f),"Closed glass doors physically block entry");
   var mailbox=Control("805_郵便受け");
   yield return WalkTo(new Vector3(-2.05f,.95f,mailbox.z)); yield return Aim(mailbox);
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
   yield return Aim(Control("EntranceKey_5")); yield return new WaitForSeconds(.3f);
   Assert.That(UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Count(t=>t.name.StartsWith("EntranceKey_")&&t.name.EndsWith("_▲")),Is.EqualTo(1),"One grouped cue, not eleven overlapping triangles");
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"03b-keypad-marker.png"));
   foreach(string n in new[]{"9","9","9"}) yield return ClickAt(Control("EntranceKey_"+n));
   Assert.That(EntryFlag("Unlocked"),Is.False,"Wrong room number must not open entrance");
   yield return new WaitForSeconds(.8f);
   yield return ClickAt(Control("EntranceKey_8")); yield return ClickAt(Control("EntranceKey_C"));
   Assert.That(entrance.GetType().GetProperty("EnteredNumber").GetValue(entrance),Is.EqualTo(""),"Cancel clears entry");
   foreach(string n in new[]{"8","0","5"}) yield return ClickAt(Control("EntranceKey_"+n));
   Assert.That(EntryFlag("Unlocked"),Is.True);
   yield return Until(()=>EntryFlag("DoorOpen"),"entrance opens");
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"04-unlocked.png"));
   yield return WalkTo(new Vector3(0,.95f,-6.2f)); yield return WalkTo(new Vector3(0,.95f,-3.5f));
   yield return Aim(new Vector3(-2.55f,1.75f,1.85f)); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"05-hall.png"));
   yield return WalkTo(new Vector3(0,.95f,.5f)); yield return ClickAt(new Vector3(1.25f,1.5f,1.82f));
   yield return WaitState("Boarding"); yield return WaitForDoors(); yield return WalkTo(new Vector3(0,.95f,3.6f));
   if(closeWithoutFloor)
   {
    var lift=Find("ElevatorController");
    bool DoorOpen()=>(bool)lift.GetType().GetProperty("IsDoorOpen").GetValue(lift);
    yield return ClickAt(Control("SideRightClose")); yield return WaitState("Boarding"); yield return WaitForDoors();
    yield return Aim(new Vector3(0,1.4f,1.9f)); yield return new WaitForSeconds(2);
    Assert.That(DoorOpen(),Is.False,"Manual close without a floor holds closed");
    Assert.That((bool)lift.GetType().GetProperty("IsTravelling").GetValue(lift),Is.False);
    Assert.That((bool)lift.GetType().GetProperty("DestinationSelected").GetValue(lift),Is.False);
    ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"closed-without-destination.png"));
    yield return ClickAt(Control("SideRightOpen")); yield return WaitForDoors(); Assert.That(DoorOpen(),Is.True);
    yield return ClickAt(Control("SideRightClose")); yield return WaitState("Boarding"); yield return WaitForDoors();
    Assert.That(DoorOpen(),Is.False);
   }
   yield return ClickAt(Control("Floor8"));
   if(extraStops) { yield return WaitState("Travelling"); yield return CheckNormalStop(story,true); }
   yield return WaitState("Arrived");
   yield return Aim(new Vector3(0,1.6f,-10)); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"06-normal-corridor.png"));
   if(closeWithoutFloor)
   {
    File.WriteAllText(Path.Combine(evidence,"context.txt"),"Homecoming: manual close without destination, hold, open, close, select 8, normal arrival. Synthetic Input System -> Raycast -> click; no gameplay calls or teleport. "+Screen.width+"x"+Screen.height);
    yield return null; yield break;
   }
   yield return WalkTo(new Vector3(0,.95f,-10.7f)); yield return ClickAt(new Vector3(0,1.35f,-11.85f));
   yield return Until(()=>!Flag("IsIntroduction")&&!Flag("IsTransitioning"),"continuous next night",20);
   Assert.That(Flag("IsPaused"),Is.False,"No next-night explanation/menu interrupt");
   Assert.That(player.position.z,Is.GreaterThan(-2),"Following night begins in the hall, no repeated postbox chore");
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"07-following-night.png"));
   if(fullStory)
   {
    if(extraStops) yield return VerifyExtraStops(story,evidence);
    else yield return VerifyFourNights(story,evidence);
    File.WriteAllText(Path.Combine(evidence,"context.txt"),(extraStops?"Homecoming normal emergency stops, extra encounters and regular quota.":"Homecoming full four nights and final-night death/retry.")+" Synthetic Input System -> Raycast -> click; no gameplay calls/teleport. "+Screen.width+"x"+Screen.height);
    yield break;
   }
   yield return WalkTo(new Vector3(0,.95f,.5f)); yield return ClickAt(new Vector3(1.25f,1.5f,1.82f));
   yield return WaitState("Boarding"); yield return WaitForDoors(); yield return WalkTo(new Vector3(0,.95f,3.6f));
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
   }
   yield return new WaitForSeconds(6);
   Assert.That(Revealing(),Is.False,"Observation from inside must not start the danger cue or deadline");
   for(int i=0;i<3;i++) Assert.That(lights[i].intensity,Is.EqualTo(baseline[i]).Within(.001f));
   if(recoverLure)
   {
    yield return WalkTo(new Vector3(0,.95f,1.5f));
    yield return Until(Revealing,"Threshold starts scene presentation");
    yield return new WaitForSeconds(.15f);
    Assert.That(lights[2].intensity/baseline[2],Is.LessThan(lights[1].intensity/baseline[1]),"Darkening travels from far to near");
    Press(keyboard.escapeKey,queueEventOnly:true); yield return null; Release(keyboard.escapeKey,queueEventOnly:true); yield return null;
    Assert.That(Flag("IsPaused"),Is.True);
    float pausedLight=lights[2].intensity; yield return new WaitForSecondsRealtime(.3f);
    Assert.That(lights[2].intensity,Is.EqualTo(pausedLight).Within(.001f),"Presentation freezes with gameplay");
    yield return Ui("再開");
    yield return WalkTo(new Vector3(0,.95f,3.6f));
    yield return Aim(new Vector3(0,1.6f,-6)); yield return new WaitForSeconds(.1f);
    Assert.That(lights[0].intensity,Is.EqualTo(baseline[0]).Within(.001f),"Return path lamp stays unchanged");
    Assert.That(lights[2].intensity,Is.LessThan(baseline[2]*.2f));
    Assert.That(drone.isPlaying,Is.True);
    Assert.That(drone.volume,Is.EqualTo(authoredDroneVolume).Within(.001f),"Completed fade respects the author's Inspector volume");
    ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"09-reveal-from-cabin.png")); yield return null;
    // Reveal deliberately rejects input; recovery is accepted only once Grace starts.
    yield return Until(()=>Find("BeatStateMachine").GetType().GetField("currentState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(Find("BeatStateMachine")).ToString()=="Grace","recovery input becomes available");
   }
   yield return ClickAt(Control("SideRightClose")); yield return Until(()=>Find(outsideVoices||spatialHijacks?"VoiceProvocationAnomaly":"ProvocationAnomaly")!=null,"Lure closes and progresses",20);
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

  private IEnumerator VerifySpatialHijacks(string evidence)
  {
   string BeatState()=>Find("BeatStateMachine").GetType().GetField("currentState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(Find("BeatStateMachine")).ToString();
   var building=fixtureScene.GetRootGameObjects().Single(r=>r.name=="Building");
   var ceiling=building.transform.Find("CabCeiling").GetComponent<Renderer>();
   var light=building.transform.Find("CeilingLight").GetComponent<Light>();
   float intensity=light.intensity;
   var controls=building.GetComponentsInChildren<Collider>().ToDictionary(c=>c,c=>(c.transform.position,c.transform.localScale));
   yield return Aim(new Vector3(0,3,4.4f));
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"11-normal-ceiling.png"));
   for(int scenario=0;scenario<4;scenario++)
   {
    yield return Until(()=>Find("SpatialCabinPresentation")!=null,"next spatial hijack",20);
    var spatial=Find("SpatialCabinPresentation");
    float Height()=>(float)spatial.GetType().GetProperty("CurrentRise").GetValue(spatial);
    yield return Until(()=>Height()>1,"ceiling rises");
    Assert.That(ceiling.enabled,Is.False);
    Assert.That(spatial.GetComponentsInChildren<Collider>(true),Is.Empty,"Visual expansion adds no collision or inaccessible controls");
    Assert.That((bool)Find("HijackAnomaly").GetType().GetProperty("IsMotorPlaying").GetValue(Find("HijackAnomaly")),Is.True);
    Assert.That((int)Find("FloorIndicator").GetType().GetProperty("CurrentDisplayedFloor").GetValue(Find("FloorIndicator")),Is.GreaterThan(8));
    foreach(var pair in controls)
    {
     Assert.That(pair.Key.transform.position,Is.EqualTo(pair.Value.Item1),"Control/collider position remains fixed");
     Assert.That(pair.Key.transform.localScale,Is.EqualTo(pair.Value.Item2));
    }
    Assert.That(light.intensity,Is.EqualTo(intensity),"Readable cabin illumination remains available");
    if(scenario==0)
    {
     Press(keyboard.escapeKey,queueEventOnly:true); yield return null; Release(keyboard.escapeKey,queueEventOnly:true); yield return null;
     Assert.That(Flag("IsPaused"),Is.True); float pausedHeight=Height();
     yield return new WaitForSecondsRealtime(.2f); Assert.That(Height(),Is.EqualTo(pausedHeight).Within(.001f));
     yield return Ui("再開");
     yield return Until(()=>Height()>3.9f,"diagnosis reaches full height");
     yield return Aim(new Vector3(0,6,4.5f)); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"12-spatial-diagnosis.png"));
     yield return null;
     yield return ClickAt(Control("SideRightEmergency"));
    }
    else
    {
     if(scenario>=2) yield return ClickAt(Control("SideRightClose"));
     yield return Until(()=>BeatState()=="Grace","timeout/close enters recovery");
     Assert.That(Height(),Is.GreaterThan(4.1f),"Reveal deepens the spatial distortion");
     yield return Aim(new Vector3(0,7,4.5f)); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"13-spatial-grace-"+scenario+".png"));
     yield return ClickAt(Control(scenario==3?"SideRightClose":"SideRightEmergency"));
    }
    yield return Until(()=>spatial==null,"spatial encounter ends",8);
    Assert.That(ceiling.enabled,Is.True,"Original ceiling restored immediately on stop/death");
    Assert.That(light.intensity,Is.EqualTo(intensity));
    if(scenario<3)
    {
     yield return Aim(new Vector3(0,3,4.4f)); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"14-restored-"+scenario+".png"));
     Assert.That(Find("HijackAnomaly"),Is.Null,"Motor source stops during resolve");
    }
    else yield return Until(()=>State=="WaitingForCall","death returns to hall",12);
   }
  }

  private static void SeedNextStop(Component story,int expectedIndex)
  {
   for(int seed=0;seed<1000;seed++)
   {
    var random=new System.Random(seed);
    bool hit=random.NextDouble()<1.0/3.0;
    int index=hit?random.Next(6):-1;
    if(index==expectedIndex)
    {
     story.GetType().GetField("random",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(story,new System.Random(seed));
     return;
    }
   }
   Assert.Fail("No test seed for expected draw");
  }

  private int StoryInt(Component story,string property)=>(int)story.GetType().GetProperty(property).GetValue(story);

  private IEnumerator CheckNormalStop(Component story,bool introduction,bool fsmTravel=false,int expectedIndex=3)
  {
   var elevator=Find("ElevatorController");
   bool Moving()=>(bool)elevator.GetType().GetProperty("IsTravelling").GetValue(elevator);
   int previous=StoryInt(story,"NormalStopDraws"), queued=StoryInt(story,"PendingExtras");
   yield return Aim(Control("SideRightEmergency")); SeedNextStop(story,expectedIndex);
   Press(mouse.leftButton,queueEventOnly:true); yield return null; yield return null;
   Assert.That(Moving(),Is.False,"Normal stop immediately silences travelling motor");
   int expected=previous+(introduction?0:1);
   Assert.That(StoryInt(story,"NormalStopDraws"),Is.EqualTo(expected));
   Assert.That(StoryInt(story,"PendingExtras"),Is.EqualTo(queued+(!introduction&&expectedIndex>=0?1:0)));
   yield return new WaitForSeconds(.12f); Release(mouse.leftButton,queueEventOnly:true); yield return null;
   yield return ClickAt(Control("SideRightEmergency"));
   Assert.That(StoryInt(story,"NormalStopDraws"),Is.EqualTo(expected),"Held or repeated clicks during stop never redraw");
   Press(keyboard.escapeKey,queueEventOnly:true); yield return null; Release(keyboard.escapeKey,queueEventOnly:true); yield return null;
   Assert.That(Flag("IsPaused"),Is.True); yield return new WaitForSecondsRealtime(.3f);
   Assert.That(Moving(),Is.False,"Pause freezes stopped interval");
   yield return Ui("再開"); yield return Until(Moving,"normal travel resumes",5);
   Assert.That(StoryInt(story,"NormalStopDraws"),Is.EqualTo(expected));
   if(!fsmTravel) Assert.That(State,Is.EqualTo("Travelling"));
  }

  private IEnumerator VerifyExtraStops(Component story,string evidence)
  {
   var machine=Find("BeatStateMachine");
   object Field(string name)=>machine.GetType().GetField(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(machine);
   string BeatState()=>Field("currentState").ToString();
   string Label()=>Field("currentBeat").GetType().GetProperty("DebugLabel").GetValue(Field("currentBeat")).ToString();
   yield return WalkTo(new Vector3(0,.95f,.5f)); yield return ClickAt(new Vector3(1.25f,1.5f,1.82f));
   yield return WaitState("Boarding"); yield return WaitForDoors(); yield return WalkTo(new Vector3(0,.95f,3.6f));
   yield return ClickAt(Control("Floor8")); yield return WaitState("Travelling");
   yield return CheckNormalStop(story,false); // An extra from night two is possible in the first anomaly night.
   yield return CheckNormalStop(story,false,false,-1); // New stop accepted after resume; this draw misses.
   Assert.That(StoryInt(story,"NormalStopDraws"),Is.EqualTo(2));
   yield return Until(()=>Find("AnomalyBehaviour")!=null&&BeatState()=="Diagnosis","queued wet corridor",40);
   Assert.That(Label(),Is.EqualTo("Lure - Wet Corridor"));
   Assert.That(StoryInt(story,"PendingExtras"),Is.Zero);
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"extra-wet.png"));
   var anomaly=Find("AnomalyBehaviour"); yield return ClickAt(Control("SideRightClose"));
   yield return Until(()=>anomaly==null && BeatState()=="Travel" && (bool)Field("normalTravelWindow"),"between-encounter normal travel");
   yield return CheckNormalStop(story,false,true,4); // Insert an outside voice before the still-unconsumed regular Lure.
   var expectedLabels=new[]{"Provocation - Outside Voice","Lure - Prototype A","Provocation - Prototype A","Hijack - Prototype A"};
   foreach(var expectedLabel in expectedLabels)
   {
    yield return Until(()=>Find("AnomalyBehaviour")!=null&&BeatState()=="Diagnosis","extra plus regular sequence",20);
    Assert.That(Label(),Is.EqualTo(expectedLabel));
    Assert.That(UnityEngine.Object.FindObjectsByType(GameAccess.Type("AnomalyBehaviour"),FindObjectsSortMode.None).Length,Is.EqualTo(1));
    anomaly=Find("AnomalyBehaviour");
    if(expectedLabel.StartsWith("Lure")) yield return ClickAt(Control("SideRightClose"));
    else if(expectedLabel.StartsWith("Hijack")) yield return ClickAt(Control("SideRightEmergency"));
    yield return Until(()=>anomaly==null,"resolve extra or regular encounter",15);
    Assert.That(StoryInt(story,"NormalStopDraws"),Is.EqualTo(3),"Correct Hijack stop must not draw an extra");
   }
   yield return WaitState("Arrived");
   ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"home-after-five.png"));
   yield return WalkTo(new Vector3(0,.95f,-10.7f)); yield return ClickAt(new Vector3(0,1.35f,-11.85f));
   yield return Until(()=>StoryInt(story,"CurrentNight")==2&&!Flag("IsTransitioning"),"extra encounters do not prevent night completion",20);
   Assert.That(StoryInt(story,"PendingExtras"),Is.Zero);
   Assert.That(StoryInt(story,"NormalStopDraws"),Is.Zero);
  }

  private IEnumerator VerifyFourNights(Component story,string evidence,int startNight=1,bool retryFinal=true)
  {
   int Night()=>(int)story.GetType().GetProperty("CurrentNight").GetValue(story);
   int Attempt()=>(int)story.GetType().GetProperty("Attempt").GetValue(story);
   var machine=Find("BeatStateMachine");
   string BeatState()=>machine.GetType().GetField("currentState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(machine).ToString();
   string Category()
   {
    var beat=machine.GetType().GetField("currentBeat",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(machine);
    return beat.GetType().GetProperty("Category").GetValue(beat).ToString();
   }
   for(int night=startNight;night<=3;night++)
   {
    Assert.That(Night(),Is.EqualTo(night));
    for(int retry=0;retry<(night==3&&retryFinal?2:1);retry++)
    {
     yield return WalkTo(new Vector3(0,.95f,.5f)); yield return ClickAt(new Vector3(1.25f,1.5f,1.82f));
     yield return WaitState("Boarding"); yield return WaitForDoors(); yield return WalkTo(new Vector3(0,.95f,3.6f));
     yield return ClickAt(Control("Floor8"));
     yield return Until(()=>Find("AnomalyBehaviour")!=null,"campaign encounter starts",40);
     Assert.That(Attempt(),Is.EqualTo(retry+1));
     if(night==3 && retry==0 && retryFinal)
     {
      yield return Until(()=>BeatState()=="Diagnosis","final-night diagnosis");
      var wrong=Category()=="Lure"?"SideRightEmergency":"SideRightClose";
      yield return ClickAt(Control(wrong)); yield return Until(()=>BeatState()=="Grace","first wrong action");
      yield return ClickAt(Control(wrong));
      yield return Until(()=>State=="WaitingForCall","final-night death",12);
      Assert.That(Night(),Is.EqualTo(3),"Completed nights are preserved");
      Assert.That(Flag("IsIntroduction"),Is.False);
      Assert.That(CampaignSaveTests.Field<int>(Progress,"deaths"),Is.EqualTo(1),"Death counted once and persisted");
      continue;
     }
     var categories=new System.Collections.Generic.HashSet<string>();
     for(int encounter=0;encounter<3;encounter++)
     {
      yield return Until(()=>Find("AnomalyBehaviour")!=null && BeatState()=="Diagnosis","campaign diagnosis",25);
      var anomaly=Find("AnomalyBehaviour"); var category=Category();
      var power=Find("CabinPowerPresentation");
      var cabinLamp=power!=null ? new UnityEditor.SerializedObject(power).FindProperty("cabinLight").objectReferenceValue as Light : null;
      bool mechanical=category=="Hijack" && Find("SpatialCabinPresentation")==null;
      Assert.That(categories.Add(category),Is.True,"One encounter from each category per night");
      if(category=="Lure")
      {
       yield return Aim(new Vector3(0,1.6f,-10)); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"night-"+night+"-lure.png")); yield return null;
       if(night==2)
       {
        yield return WalkTo(new Vector3(0,.95f,1.3f));
        yield return WalkTo(new Vector3(0,.95f,3.6f));
        yield return Until(()=>BeatState()=="Grace","later-night walking recovery");
       }
       yield return ClickAt(Control("SideRightClose"));
      }
      else if(category=="Hijack")
      {
       if(night==2) yield return Until(()=>BeatState()=="Grace","later-night timeout rescue");
       else yield return new WaitForSeconds(1.1f);
       if(mechanical && power!=null)
       {
        Assert.That(anomaly.GetComponentsInChildren<Renderer>(true).All(r=>!r.enabled),Is.True,"No debugging cube in the finished cabin");
        Assert.That(cabinLamp.intensity,Is.GreaterThan(0),"Panel remains illuminated");
        Assert.That(cabinLamp.isActiveAndEnabled,Is.True,"Presentation binds a visible cabin lamp");
        yield return Aim(new Vector3(0,2.5f,4.7f));
       }
       else yield return Aim(new Vector3(0,8f,4.7f));
       ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"night-"+night+"-hijack.png")); yield return null;
       yield return ClickAt(Control("SideRightEmergency"));
      }
      else
      {
       yield return new WaitForSeconds(3.5f);
       yield return Aim(new Vector3(-1.2f,2.05f,2.2f));
       ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"night-"+night+"-provocation.png")); yield return null;
      }
      // Provocation is deliberately ignored through the ordinary gameplay path.
      yield return Until(()=>anomaly==null,"campaign encounter resolved",15);
      if(mechanical && power!=null)
       Assert.That(cabinLamp.intensity,Is.EqualTo((float)power.GetType().GetField("originalIntensity",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(power)).Within(.001f),"Motor resolution restores normal cabin lighting");
     }
     Assert.That(categories.Count,Is.EqualTo(3));
     yield return WaitState("Arrived");
     yield return Aim(new Vector3(0,1.6f,-10)); ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"night-"+night+"-home.png"));
     yield return WalkTo(new Vector3(0,.95f,-10.7f)); yield return ClickAt(new Vector3(0,1.35f,-11.85f));
     if(night<3)
     {
      yield return Until(()=>Night()==night+1 && !Flag("IsTransitioning"),"next authored night",20);
      Assert.That(Flag("IsPaused"),Is.False); Assert.That(Flag("IsComplete"),Is.False);
      Assert.That(State,Is.EqualTo("WaitingForCall"));
     }
     else
     {
      yield return Until(()=>Flag("IsComplete"),"four-night completion",15);
      Assert.That(UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Any(t=>t.text.Contains("デモはここまで")),Is.False);
      ScreenCapture.CaptureScreenshot(Path.Combine(evidence,"four-nights-complete.png")); yield return null;
      Assert.That(CampaignSaveTests.Field<bool>(Progress,"completed"),Is.True);
      Assert.That(CampaignSaveTests.Field<int>(Progress,"deaths"),Is.EqualTo(1));
      Assert.That(Elapsed,Is.GreaterThan(100));
      double finished=Elapsed; yield return new WaitForSecondsRealtime(.2f); Assert.That(Elapsed,Is.EqualTo(finished));
      var profile=CampaignSaveTests.Get(Save,"Profile");
      Assert.That(CampaignSaveTests.Field<double>(profile,"bestSeconds"),Is.EqualTo(finished));
      Assert.That(CampaignSaveTests.Field<int>(profile,"bestDeaths"),Is.EqualTo(1));
      var oldText=new UnityEditor.SerializedObject(Find("RunManager")).FindProperty("nightClearText").objectReferenceValue as TMPro.TMP_Text;
      Assert.That(oldText.gameObject.activeSelf,Is.False,"Legacy completion text must not overlap results");
     }
    }
   }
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
    Assert.That((bool)Find("CabinInformationDisplay").GetType().GetProperty("IsShowingAnnouncement").GetValue(Find("CabinInformationDisplay")),Is.False,"Voice does not replace the physical monitor announcement");
    yield return new WaitForSeconds(.2f);
    Assert.That(audioSource.timeSamples,Is.GreaterThan(0));
    if(scenario==0)
    {
     Press(keyboard.escapeKey,queueEventOnly:true); yield return null; Release(keyboard.escapeKey,queueEventOnly:true); yield return null;
     Assert.That(Flag("IsPaused"),Is.True);
     int sample=audioSource.timeSamples;
     yield return new WaitForSecondsRealtime(.25f);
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
     if(scenario==2) yield return ClickAt(Control("SideRightClose"));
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
