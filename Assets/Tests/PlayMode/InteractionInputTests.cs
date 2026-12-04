using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GraduationProject.Tests
{
    // The game remains in Assembly-CSharp to preserve existing serialized UnityEvent targets.
    // Reflection is confined to this adapter; missing/renamed members fail explicitly.
    internal static class GameAccess
    {
        internal static Type Type(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Single(a => a.GetName().Name == "Assembly-CSharp").GetType(name, true);
        internal static object Enum(string type, string value) => System.Enum.Parse(Type(type), value);
        internal static void Set(object target, string name, object value)
        {
            var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Missing game field: {target.GetType().Name}.{name}");
            field.SetValue(target, value);
        }
        internal static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public).Invoke(target, args);
    }

    public class InteractionInputTests : InputTestFixture
    {
        private GameObject root;
        private Component machine;
        private Component elevator;
        private Component tuning;
        private Component target;
        private ScriptableObject beat;
        private Image gauge;
        private CharacterController passenger;
        private BoxCollider cabin;
        private BoxCollider safety;
        private Mouse mouse;
        private AudioClip motorClip;
        private float savedTimeScale;
        private readonly List<string> states = new List<string>();
        private readonly List<string> commits = new List<string>();
        private readonly List<string> outcomes = new List<string>();
        private readonly List<(EventInfo info, Delegate callback)> subscriptions = new List<(EventInfo, Delegate)>();
        private static readonly Vector3 OccupancyOrigin = new Vector3(520, 500, 500);
        private bool DoorMoving => (bool)elevator.GetType().GetProperty("IsDoorMoving").GetValue(elevator);
        private bool DoorOpen => (bool)elevator.GetType().GetProperty("IsDoorOpen").GetValue(elevator);
        private bool Travelling => (bool)elevator.GetType().GetProperty("IsTravelling").GetValue(elevator);

        public override void Setup()
        {
            base.Setup();
            savedTimeScale = Time.timeScale;
            Time.timeScale = 1;
            states.Clear(); commits.Clear(); outcomes.Clear();
            mouse = InputSystem.AddDevice<Mouse>();
            Subscribe("OnBeatStateChanged", "CaptureState");
            Subscribe("OnPlayerCommitted", "CaptureCommit");
            Subscribe("OnBeatResolved", "CaptureOutcome");

            root = new GameObject("UnityAgent_InputFixture");
            root.SetActive(false);
            root.AddComponent(GameAccess.Type("ResponseEvaluator"));
            elevator = root.AddComponent(GameAccess.Type("ElevatorController"));
            tuning = root.AddComponent(GameAccess.Type("ElevatorTuning"));
            GameAccess.Set(tuning, "doorSlideSeconds", 0.05f);
            GameAccess.Set(tuning, "doorHoldSeconds", 0f);
            GameAccess.Set(tuning, "representedTravelSeconds", 0f);
            GameAccess.Set(tuning, "チャイムから開扉まで", 0f);

            var passengerObject = new GameObject("Passenger");
            passengerObject.transform.SetParent(root.transform);
            passengerObject.transform.position = OccupancyOrigin;
            passenger = passengerObject.AddComponent<CharacterController>();
            passenger.height = 1.8f;
            passenger.radius = 0.25f;
            var cabinObject = new GameObject("Cabin", typeof(BoxCollider));
            cabinObject.transform.SetParent(root.transform);
            cabinObject.transform.position = OccupancyOrigin;
            cabin = cabinObject.GetComponent<BoxCollider>();
            cabin.size = new Vector3(4f, 3f, 4f);
            cabin.isTrigger = true;
            var safetyObject = new GameObject("DoorSafety", typeof(BoxCollider));
            safetyObject.transform.SetParent(root.transform);
            safetyObject.transform.position = OccupancyOrigin + Vector3.forward * 8f;
            safety = safetyObject.GetComponent<BoxCollider>();
            safety.size = new Vector3(2f, 3f, 0.5f);
            safety.isTrigger = true;
            GameAccess.Set(elevator, "doorSafetyZone", safety);
            GameAccess.Set(elevator, "passengerBody", passenger);

            machine = root.AddComponent(GameAccess.Type("BeatStateMachine"));
            GameAccess.Set(machine, "elevatorController", elevator);
            GameAccess.Set(machine, "passenger", passenger);
            GameAccess.Set(machine, "cabin", cabin);
            var boundary = new GameObject("Safe corridor boundary").transform;
            boundary.SetParent(root.transform);
            boundary.position = OccupancyOrigin + Vector3.forward * 5f;
            GameAccess.Set(machine, "lureSafetyBoundary", boundary);

            var cameraObject = new GameObject("FixtureCamera", typeof(Camera));
            cameraObject.transform.SetParent(root.transform);
            cameraObject.transform.position = new Vector3(500, 500, 500);
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false; // Tests exercise rays, not a competing rendered camera.

            var targetObject = new GameObject("FixtureButton", typeof(BoxCollider));
            targetObject.transform.SetParent(root.transform);
            targetObject.transform.position = cameraObject.transform.position + Vector3.forward;
            targetObject.transform.localScale = Vector3.one * 0.3f;
            target = targetObject.AddComponent(GameAccess.Type("Interactable"));
            GameAccess.Set(target, "actionType", GameAccess.Enum("PlayerAction", "PressClose"));

            var gaugeObject = new GameObject("FixtureGauge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gaugeObject.transform.SetParent(root.transform);
            gauge = gaugeObject.GetComponent<Image>();
            var raycaster = root.AddComponent(GameAccess.Type("InteractionRaycaster"));
            GameAccess.Set(raycaster, "playerCamera", camera);
            GameAccess.Set(raycaster, "beatStateMachine", machine);
            GameAccess.Set(raycaster, "holdGaugeImage", gauge);

            GameAccess.Set(raycaster, "interactableLayers", (LayerMask)1);

            beat = ScriptableObject.CreateInstance(GameAccess.Type("BeatDefinition"));
            GameAccess.Set(beat, "category", GameAccess.Enum("AnomalyCategory", "Lure"));
            GameAccess.Set(beat, "correctAction", GameAccess.Enum("PlayerAction", "PressClose"));
            GameAccess.Set(beat, "travelSeconds", 0f);
            GameAccess.Set(beat, "revealSeconds", 0f);
            GameAccess.Set(beat, "graceSeconds", 3f);
            root.SetActive(true);
            Physics.SyncTransforms();
        }

        public override void TearDown()
        {
            try
            {
                foreach (var entry in subscriptions) entry.info.RemoveEventHandler(null, entry.callback);
                subscriptions.Clear();
                if (root != null) Object.DestroyImmediate(root);
                if (beat != null) Object.DestroyImmediate(beat);
                if (motorClip != null) Object.DestroyImmediate(motorClip);
                Time.timeScale = savedTimeScale;
            }
            finally { base.TearDown(); }
        }

        private void Subscribe(string eventName, string methodName)
        {
            var info = GameAccess.Type("GameEvents").GetEvent(eventName);
            var argumentType = info.EventHandlerType.GetGenericArguments()[0];
            var method = GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
                .MakeGenericMethod(argumentType);
            var callback = Delegate.CreateDelegate(info.EventHandlerType, this, method);
            info.AddEventHandler(null, callback);
            subscriptions.Add((info, callback));
        }
        private void CaptureState<T>(T value) => states.Add(value.ToString());
        private void CaptureCommit<T>(T value) => commits.Add(value.ToString());
        private void CaptureOutcome<T>(T value) => outcomes.Add(value.ToString());
        private void Begin() => GameAccess.Call(machine, "BeginBeat", beat);
        private static IEnumerator Until(Func<bool> predicate, string description, float timeout = 5)
        {
            var deadline = Time.realtimeSinceStartup + timeout;
            while (!predicate() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(predicate(), Is.True, "Timed out: " + description);
        }
        private IEnumerator Diagnose()
        {
            Begin();
            yield return Until(() => states.Contains("Diagnosis"), "Diagnosis state");
            yield return null; // Allow the raycaster to acquire the target before the press edge.
        }

        [UnityTest]
        public IEnumerator Click_CommitsOnFirstInputFrame_WithoutGauge()
        {
            yield return Diagnose();
            Press(mouse.leftButton, queueEventOnly: true);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
            // A tap shorter than a rendered frame must still be accepted without hold time.
            yield return Until(() => outcomes.Contains("Correct"), "immediate click resolution", 0.25f);
            Assert.That(commits, Is.EqualTo(new[] { "PressClose" }));
            Assert.That(gauge.gameObject.activeSelf, Is.False);
            Assert.That(gauge.fillAmount, Is.Zero);
            Assert.That(states, Does.Contain("Depart"));
        }

        [UnityTest]
        public IEnumerator ContinuousHold_DoesNotCommitAgainAfterRepresentation()
        {
            GameAccess.Set(beat, "category", GameAccess.Enum("AnomalyCategory", "Normal"));
            yield return Diagnose();
            Press(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => states.Count(s => s == "Diagnosis") == 2, "same beat represented");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(commits, Is.EqualTo(new[] { "PressClose" }));
            Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
            Press(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => commits.Count == 2, "new click commits again");
        }

        [UnityTest]
        public IEnumerator PressOutsideTarget_DoesNotCommitWhenHeldOverTarget()
        {
            yield return Diagnose();
            var position = target.transform.position;
            target.transform.position += Vector3.right * 5;
            Physics.SyncTransforms();
            Press(mouse.leftButton, queueEventOnly: true);
            yield return null;
            target.transform.position = position;
            Physics.SyncTransforms();
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(commits, Is.Empty);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
            Press(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => outcomes.Contains("Correct"), "fresh on-target click");
        }

        [UnityTest]
        public IEnumerator WrongClick_ThenCorrectClick_RecoversDuringGrace()
        {
            GameAccess.Set(target, "actionType", GameAccess.Enum("PlayerAction", "PressEmergencyStop"));
            yield return Diagnose();
            Press(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => states.Contains("Grace"), "grace after wrong action");
            Assert.That(outcomes, Does.Contain("WrongRevealed"));
            Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
            GameAccess.Set(target, "actionType", GameAccess.Enum("PlayerAction", "PressClose"));
            Press(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => outcomes.Contains("GraceRecovered"), "recovery through click path");
            Assert.That(commits, Is.EqualTo(new[] { "PressEmergencyStop", "PressClose" }));
            Assert.That(outcomes, Does.Not.Contain("Death"));
        }

        [UnityTest]
        public IEnumerator RevealClick_IsDiscarded_AndNeedsFreshGraceClick()
        {
            GameAccess.Set(beat, "revealSeconds", 0.35f);
            GameAccess.Set(target, "actionType", GameAccess.Enum("PlayerAction", "PressEmergencyStop"));
            yield return Diagnose();
            Press(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => states.Contains("Reveal"), "reveal");
            Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
            Press(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => states.Contains("Grace"), "grace");
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.That(commits.Count, Is.EqualTo(1));
            Assert.That(outcomes, Does.Not.Contain("Death"));
            Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
            GameAccess.Set(target, "actionType", GameAccess.Enum("PlayerAction", "PressClose"));
            Press(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => outcomes.Contains("GraceRecovered"), "fresh grace click");
        }

        [UnityTest]
        public IEnumerator TravelClick_IsNotCarriedIntoDiagnosis()
        {
            GameAccess.Set(beat, "travelSeconds", 0.25f);
            Begin();
            yield return null;
            Press(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => states.Contains("Diagnosis"), "diagnosis after travel");
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.That(commits, Is.Empty);
            Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
            Press(mouse.leftButton, queueEventOnly: true);
            yield return Until(() => outcomes.Contains("Correct"), "fresh diagnosis click");
        }

        private IEnumerator ClickAction(string action)
        {
            GameAccess.Set(target, "actionType", GameAccess.Enum("PlayerAction", action));
            Press(mouse.leftButton, queueEventOnly: true);
            yield return null;
            Release(mouse.leftButton, queueEventOnly: true);
            yield return null;
        }

        private void MovePassenger(Vector3 position)
        {
            passenger.enabled = false;
            passenger.transform.position = position;
            passenger.enabled = true;
            Physics.SyncTransforms();
        }

        private void ConfigureHijack(float diagnosisDeadline, float graceDeadline)
        {
            GameAccess.Set(beat, "category", GameAccess.Enum("AnomalyCategory", "Hijack"));
            GameAccess.Set(beat, "correctAction", GameAccess.Enum("PlayerAction", "PressEmergencyStop"));
            GameAccess.Set(beat, "doorsStayClosed", true);
            GameAccess.Set(beat, "hijackDeadlineSeconds", diagnosisDeadline);
            GameAccess.Set(beat, "graceSeconds", graceDeadline);
        }

        [UnityTest]
        public IEnumerator InvalidButtons_DoNotCommitOrCountAsSecondError()
        {
            yield return Diagnose();
            yield return ClickAction("PressOpen");
            yield return ClickAction("PressFloor");
            yield return ClickAction("None");
            Assert.That(commits, Is.Empty);
            yield return ClickAction("PressEmergencyStop");
            yield return Until(() => states.Contains("Grace"), "grace");
            yield return null;
            yield return ClickAction("PressOpen");
            yield return ClickAction("PressFloor");
            Assert.That(commits.Count, Is.EqualTo(1));
            Assert.That(outcomes, Does.Not.Contain("Death"));
            yield return ClickAction("PressClose");
            yield return Until(() => outcomes.Contains("GraceRecovered"), "valid rescue");
        }

        [UnityTest]
        public IEnumerator SecondWrongClick_DuringGraceCausesDeath()
        {
            yield return Diagnose();
            yield return ClickAction("PressEmergencyStop");
            yield return Until(() => states.Contains("Grace"), "grace");
            yield return null;
            yield return ClickAction("PressEmergencyStop");
            yield return Until(() => outcomes.Contains("Death"), "second error death");
            Assert.That(commits.Count, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator Provocation_NoInput_CompletesDiagnosisSuccessfully()
        {
            GameAccess.Set(beat, "category", GameAccess.Enum("AnomalyCategory", "Provocation"));
            GameAccess.Set(beat, "correctAction", GameAccess.Enum("PlayerAction", "None"));
            GameAccess.Set(beat, "passiveSuccessSeconds", 0.1f);
            Begin();
            yield return Until(() => outcomes.Contains("Correct"), "provocation passive diagnosis success");
            Assert.That(commits, Is.Empty);
            Assert.That(outcomes, Does.Not.Contain("WrongRevealed"));
            Assert.That(states, Does.Contain("Resolve"));
        }

        [UnityTest]
        public IEnumerator Provocation_FirstWrongThenNoInput_RecoversDuringGrace()
        {
            GameAccess.Set(beat, "category", GameAccess.Enum("AnomalyCategory", "Provocation"));
            GameAccess.Set(beat, "correctAction", GameAccess.Enum("PlayerAction", "None"));
            GameAccess.Set(beat, "passiveSuccessSeconds", 0.2f);
            GameAccess.Set(beat, "graceSeconds", 0.15f);
            GameAccess.Set(target, "actionType", GameAccess.Enum("PlayerAction", "PressEmergencyStop"));
            yield return Diagnose();
            yield return ClickAction("PressEmergencyStop");
            yield return Until(() => states.Contains("Grace"), "provocation grace");
            yield return Until(() => outcomes.Contains("GraceRecovered"), "provocation no-input recovery");
            Assert.That(commits, Is.EqualTo(new[] { "PressEmergencyStop" }));
            Assert.That(outcomes, Does.Not.Contain("Death"));
        }

        [UnityTest]
        public IEnumerator Provocation_SecondWrongDuringGrace_CausesDeath()
        {
            GameAccess.Set(beat, "category", GameAccess.Enum("AnomalyCategory", "Provocation"));
            GameAccess.Set(beat, "correctAction", GameAccess.Enum("PlayerAction", "None"));
            GameAccess.Set(beat, "passiveSuccessSeconds", 0.3f);
            GameAccess.Set(beat, "graceSeconds", 0.3f);
            yield return Diagnose();
            yield return ClickAction("PressCall");
            yield return Until(() => states.Contains("Grace"), "provocation grace");
            yield return null;
            yield return ClickAction("PressClose");
            Assert.That(commits, Is.EqualTo(new[] { "PressCall" }));
            yield return ClickAction("PressEmergencyStop");
            yield return Until(() => outcomes.Contains("Death"), "provocation second error death");
            Assert.That(commits, Is.EqualTo(new[] { "PressCall", "PressEmergencyStop" }));
        }

        [UnityTest]
        public IEnumerator Lure_NoInputInsideCabin_RemainsSafeWithoutDeadline()
        {
            yield return Diagnose();
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(states.Last(), Is.EqualTo("Diagnosis"));
            Assert.That(commits, Is.Empty);
            Assert.That(outcomes, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Lure_CrossingThreshold_RevealsWithoutButtonInput()
        {
            yield return Diagnose();
            MovePassenger(OccupancyOrigin + Vector3.forward * 4f);
            yield return new WaitForSecondsRealtime(.1f);
            Assert.That(outcomes, Is.Empty, "Crossing the cabin exit is safe");
            MovePassenger(OccupancyOrigin + Vector3.forward * 6f);
            yield return Until(() => states.Contains("Grace"), "lure threshold reveal");
            Assert.That(commits, Is.EqualTo(new[] { "ExitCab" }));
            Assert.That(outcomes, Does.Contain("WrongRevealed"));
        }

        [UnityTest]
        public IEnumerator Lure_CloseOutsideCabin_ReopensWithoutWrongResponse()
        {
            MovePassenger(OccupancyOrigin + Vector3.forward * 4f);
            yield return Diagnose();
            yield return ClickAction("PressClose");
            Assert.That(DoorMoving, Is.True);
            yield return Until(() => !DoorMoving && states.Last() == "Diagnosis", "outside close reopens to diagnosis");
            Assert.That(outcomes, Is.Empty);
            Assert.That(DoorOpen, Is.True);
        }

        [UnityTest]
        public IEnumerator Lure_LeavingDuringDiagnosisClose_ReopensAndKeepsDiagnosis()
        {
            GameAccess.Set(tuning, "doorSlideSeconds", 0.15f);
            yield return Diagnose();
            yield return ClickAction("PressClose");
            Assert.That(DoorMoving, Is.True);
            MovePassenger(OccupancyOrigin + Vector3.forward * 4f);
            yield return Until(() => !DoorMoving, "close interrupted by departure");
            yield return Until(() => states.Last() == "Diagnosis", "canceled close returns to diagnosis", 1f);
            Assert.That(DoorOpen, Is.True);
            Assert.That(outcomes, Is.Empty);
            Assert.That(commits, Is.EqualTo(new[] { "PressClose" }));
            MovePassenger(OccupancyOrigin);
            yield return null;
            yield return ClickAction("PressClose");
            yield return Until(() => outcomes.Contains("Correct"), "return and fresh close resolves arrival");
        }

        [UnityTest]
        public IEnumerator Lure_ReturnAndCloseWithinGrace_SurvivesAfterOldDeadlineWhileDoorFinishes()
        {
            const float graceSeconds = 0.18f;
            GameAccess.Set(beat, "graceSeconds", graceSeconds);
            GameAccess.Set(tuning, "doorSlideSeconds", 0.4f);
            yield return Diagnose();
            MovePassenger(OccupancyOrigin + Vector3.forward * 6f);
            yield return Until(() => states.Contains("Grace"), "lure grace");
            float graceStarted = Time.time;
            MovePassenger(OccupancyOrigin);
            yield return null;
            yield return ClickAction("PressClose");
            yield return new WaitForSeconds(graceSeconds + 0.05f);
            Assert.That(Time.time - graceStarted, Is.GreaterThan(graceSeconds));
            Assert.That(DoorMoving, Is.True);
            Assert.That(outcomes, Does.Not.Contain("Death"));
            Assert.That(outcomes, Does.Not.Contain("GraceRecovered"), "Recovery waits for door completion");
            yield return Until(() => outcomes.Contains("GraceRecovered"), "recovery after closed doors");
            Assert.That(DoorOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator Lure_LeavingDuringProtectedClose_ReappliesExpiredDeadline()
        {
            const float graceSeconds = 0.18f;
            GameAccess.Set(beat, "graceSeconds", graceSeconds);
            GameAccess.Set(tuning, "doorSlideSeconds", 0.45f);
            yield return Diagnose();
            MovePassenger(OccupancyOrigin + Vector3.forward * 6f);
            yield return Until(() => states.Contains("Grace"), "lure grace");
            MovePassenger(OccupancyOrigin);
            yield return null;
            yield return ClickAction("PressClose");
            yield return new WaitForSeconds(graceSeconds + 0.05f);
            Assert.That(DoorMoving, Is.True);
            Assert.That(outcomes, Is.EqualTo(new[] { "WrongRevealed" }));

            MovePassenger(OccupancyOrigin + Vector3.forward * 4f);
            yield return Until(() => outcomes.Contains("Death"), "opening restores the expired deadline", .2f);
            Assert.That(outcomes, Is.EqualTo(new[] { "WrongRevealed", "Death" }));
        }

        [UnityTest]
        public IEnumerator Lure_ObstructedRecoveryClose_ReopensAndKeepsOriginalDeadline()
        {
            const float graceSeconds = 0.45f;
            GameAccess.Set(beat, "graceSeconds", graceSeconds);
            GameAccess.Set(tuning, "doorSlideSeconds", 0.08f);
            yield return Diagnose();
            MovePassenger(OccupancyOrigin + Vector3.forward * 6f);
            yield return Until(() => states.Contains("Grace"), "lure grace");
            float graceStarted = Time.time;
            MovePassenger(OccupancyOrigin + Vector3.forward * 4f);
            yield return new WaitForSeconds(0.25f);
            yield return ClickAction("PressClose");
            Assert.That(DoorMoving, Is.True);
            yield return Until(() => !DoorMoving, "obstructed close reopens");
            Assert.That(states.Last(), Is.EqualTo("Grace"));
            Assert.That(DoorOpen, Is.True);
            Assert.That(outcomes, Does.Not.Contain("Death"), "The incomplete close is harmless");
            yield return Until(() => outcomes.Contains("Death"), "original grace deadline", .45f);
            Assert.That(Time.time - graceStarted, Is.InRange(graceSeconds - .06f, graceSeconds + .06f));
            Assert.That(outcomes, Is.EqualTo(new[] { "WrongRevealed", "Death" }));
        }

        [UnityTest]
        public IEnumerator Hijack_EmergencyStopBeforeDeadline_PausesThenResumesTravel()
        {
            ConfigureHijack(0.4f, 0.2f);
            var (indicator, _) = AddHijackPresentation(.1f);
            yield return Diagnose();
            yield return Until(() => ReadDisplayedFloor(indicator) > 8, "decisive runaway cue");
            yield return null;
            Assert.That(Travelling, Is.True);
            yield return ClickAction("PressEmergencyStop");
            yield return Until(() => states.Contains("Resolve"), "hijack emergency stop");
            Assert.That(Travelling, Is.False, "Accepted emergency stop must pause travel");
            float stoppedAt = Time.time;
            yield return Until(() => Travelling, "hijack travel resumes");
            Assert.That(Time.time - stoppedAt, Is.InRange(1.85f, 2.15f));
            yield return Until(() => outcomes.Contains("Correct"), "recovery arrives");
            Assert.That(Travelling, Is.False);
            Assert.That(commits, Is.EqualTo(new[] { "PressEmergencyStop" }));
        }

        private (Component indicator, AudioSource templateMotor) AddHijackPresentation(float driftInterval = .3f)
        {
            if (UnityEngine.Object.FindFirstObjectByType<AudioListener>() == null) root.AddComponent<AudioListener>();
            GameAccess.Set(machine, "anomalyParent", root.transform);
            var indicator = root.AddComponent(GameAccess.Type("FloorIndicator"));
            GameAccess.Set(machine, "floorIndicator", indicator);
            GameAccess.Set(beat, "displayFloor", 8);
            var template = new GameObject("HijackMotorFixture");
            template.transform.SetParent(root.transform);
            template.SetActive(false);
            var surface = GameObject.CreatePrimitive(PrimitiveType.Cube);
            surface.transform.SetParent(template.transform, false);
            surface.GetComponent<Renderer>().enabled = false;
            var motor = template.AddComponent<AudioSource>();
            motor.playOnAwake = false;
            motorClip = AudioClip.Create("SilentMotorFixture", 44100, 1, 44100, false);
            motor.clip = motorClip;
            var anomaly = template.AddComponent(GameAccess.Type("HijackAnomaly"));
            GameAccess.Set(anomaly, "motor", motor);
            GameAccess.Set(tuning, "怪異の階数上昇間隔", driftInterval);
            GameAccess.Set(tuning, "speedMetresPerMinute", 390f);
            GameAccess.Set(tuning, "rampSeconds", .3f);
            template.SetActive(true);
            GameAccess.Set(beat, "anomalyPrefab", template);
            return (indicator, motor);
        }

        private static int ReadDisplayedFloor(Component indicator) =>
            (int)CampaignSaveTests.Get(indicator, "CurrentDisplayedFloor");

        [UnityTest]
        public IEnumerator Hijack_DisplayCrossfadesBothLoops()
        {
            ConfigureHijack(30f, 1f);
            var (indicator, template) = AddHijackPresentation(.16f);
            yield return Diagnose();
            var motor = root.GetComponentsInChildren<AudioSource>().Single(s => s != template);
            float volume = CampaignSaveTests.Field<float>(tuning, "怪異の走行音");
            foreach (int floor in new[] { 9, 13, 18 })
            {
                yield return Until(() => ReadDisplayedFloor(indicator) == floor, "display reaches " + floor);
                yield return null;
                float ratio = (floor - 8) / 10f;
                Assert.That(motor.pitch, Is.EqualTo(1f));
                Assert.That(motor.volume, Is.EqualTo(volume * ratio).Within(.001f));
                Assert.That(CampaignSaveTests.Get(elevator, "RunawayDriveGain"), Is.EqualTo(1f - ratio).Within(.001f));
            }
        }

        [UnityTest]
        public IEnumerator Hijack_EmergencyStop_AfterCueGetsFullDeadlineAndRestoresFloor()
        {
            ConfigureHijack(.2f, 1f);
            var (indicator, motor) = AddHijackPresentation();
            yield return Diagnose();
            var activeMotor = root.GetComponentsInChildren<AudioSource>().Single(source => source != motor);
            Assert.That(activeMotor.isPlaying, Is.True, "Fixture must exercise the actual anomaly audio source");
            yield return ClickAction("PressEmergencyStop");
            Assert.That(commits, Is.Empty, "Stop is ignored while the displayed floor is still 8");
            yield return Until(() => ReadDisplayedFloor(indicator) > 8, "first displayed floor above 8");
            yield return null;
            Assert.That(outcomes, Is.Empty, "Time waiting for the decisive cue is outside the deadline");
            yield return ClickAction("PressEmergencyStop");
            yield return Until(() => states.Contains("Resolve"), "emergency stop resolution");
            Assert.That(activeMotor == null || !activeMotor.isPlaying, Is.True,
                "Anomaly motor must stop with the elevator, not continue through Resolve");
            yield return Until(() => Travelling, "travel resumes after stopped motor");
            Assert.That(outcomes, Does.Not.Contain("Correct"));
            yield return Until(() => outcomes.Contains("Correct"), "recovery arrives");
            Assert.That(ReadDisplayedFloor(indicator), Is.EqualTo(8));
            Assert.That(Travelling, Is.False);
        }

        [UnityTest]
        public IEnumerator Hijack_InitialDeadline_RevealsThenEmergencyStopRecovers()
        {
            ConfigureHijack(0.08f, 0.25f);
            var (indicator, _) = AddHijackPresentation(.1f);
            yield return Diagnose();
            yield return Until(() => states.Contains("Grace"), "hijack deadline reveal");
            Assert.That(commits, Is.EqualTo(new[] { "None" }));
            Assert.That(outcomes, Does.Contain("WrongRevealed"));
            Assert.That((int)CampaignSaveTests.Get(indicator, "CurrentDisplayedFloor"), Is.GreaterThan(8));
            yield return ClickAction("PressEmergencyStop");
            yield return Until(() => outcomes.Contains("GraceRecovered"), "hijack grace recovery");
            Assert.That(Travelling, Is.False);
            Assert.That((int)CampaignSaveTests.Get(indicator, "CurrentDisplayedFloor"), Is.EqualTo(8));
        }

        [UnityTest]
        public IEnumerator Hijack_CallThenEmergencyStopWithinGrace_Recovers()
        {
            ConfigureHijack(0.4f, 0.25f);
            yield return Diagnose();
            yield return ClickAction("PressClose");
            Assert.That(commits, Is.Empty);
            yield return ClickAction("PressCall");
            yield return Until(() => states.Contains("Grace"), "hijack call reveals");
            yield return ClickAction("PressEmergencyStop");
            yield return Until(() => outcomes.Contains("GraceRecovered"), "hijack correction");
            Assert.That(commits, Is.EqualTo(new[] { "PressCall", "PressEmergencyStop" }));
            Assert.That(outcomes, Does.Not.Contain("Death"));
        }

        [UnityTest]
        public IEnumerator Hijack_SecondCallDuringGrace_CausesImmediateDeath()
        {
            ConfigureHijack(0.4f, 0.25f);
            yield return Diagnose();
            yield return ClickAction("PressCall");
            yield return Until(() => states.Contains("Grace"), "hijack grace");
            yield return ClickAction("PressClose");
            Assert.That(commits, Is.EqualTo(new[] { "PressCall" }));
            yield return ClickAction("PressCall");
            yield return Until(() => outcomes.Contains("Death"), "hijack second call death");
            Assert.That(commits, Is.EqualTo(new[] { "PressCall", "PressCall" }));
        }

        [UnityTest]
        public IEnumerator Hijack_GraceDeadlineWithoutEmergencyStop_FreezesAbnormalFloorOnDeath()
        {
            ConfigureHijack(0.06f, 0.08f);
            var (indicator, _) = AddHijackPresentation(.1f);
            yield return Diagnose();
            yield return Until(() => outcomes.Contains("Death"), "hijack grace timeout death");
            Assert.That(commits, Is.EqualTo(new[] { "None" }));
            Assert.That(outcomes, Is.EqualTo(new[] { "WrongRevealed", "Death" }));
            int deathFloor = (int)CampaignSaveTests.Get(indicator, "CurrentDisplayedFloor");
            Assert.That(deathFloor, Is.GreaterThan(8));
            yield return new WaitForSeconds(.2f);
            Assert.That((int)CampaignSaveTests.Get(indicator, "CurrentDisplayedFloor"), Is.EqualTo(deathFloor));
        }

        [UnityTest]
        public IEnumerator ResolveClick_IsIgnored()
        {
            GameAccess.Set(tuning, "doorHoldSeconds", 0.25f);
            yield return Diagnose();
            yield return ClickAction("PressClose");
            yield return Until(() => states.Contains("Resolve"), "resolve");
            yield return ClickAction("PressEmergencyStop");
            yield return Until(() => outcomes.Contains("Correct"), "resolution");
            Assert.That(commits, Is.EqualTo(new[] { "PressClose" }));
            Assert.That(outcomes, Does.Not.Contain("WrongRevealed"));
        }

        [UnityTest]
        public IEnumerator WallBetweenCameraAndButton_BlocksClick()
        {
            yield return Diagnose();
            var wall = new GameObject("OccludingWall", typeof(BoxCollider));
            wall.transform.SetParent(root.transform);
            wall.transform.position = target.transform.position - Vector3.forward * 0.5f;
            wall.transform.localScale = new Vector3(1, 1, 0.1f);
            wall.layer = 1; // Not in the interactable mask; still must occlude the target.
            Physics.SyncTransforms();
            yield return ClickAction("PressClose");
            Assert.That(commits, Is.Empty);
            wall.SetActive(false);
            Physics.SyncTransforms();
            yield return ClickAction("PressClose");
            yield return Until(() => outcomes.Contains("Correct"), "unobstructed fresh click");
        }
    }
}
