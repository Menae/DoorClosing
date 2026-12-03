using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class InteractionRaycaster : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private BeatStateMachine beatStateMachine;
    [SerializeField] private NormalJourneyController normalJourney;
    // Keep the existing scene reference so legacy gauges can be hidden without scene migration.
    [SerializeField, HideInInspector] private Image holdGaugeImage;

    [Header("Raycast")]
    [SerializeField, Min(0f)] private float interactDistance = 2f;
    [SerializeField] private LayerMask interactableLayers;

    private Interactable currentTarget;
    private Interactable pressedOpenTarget;
    private bool openClickPlayed;
    private Interactable litPressTarget;
    internal Interactable CurrentTarget => currentTarget;
    internal float InteractionDistance => interactDistance;
    internal bool EmergencyBlackout => normalJourney != null && normalJourney.EmergencyBlackout;
    private int stateChangedFrame = -1;
    private int processedPressFrame = -1;

    private void Awake()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (beatStateMachine == null) beatStateMachine = FindFirstObjectByType<BeatStateMachine>();
        if (interactableLayers.value == 0) interactableLayers = LayerMask.GetMask("Interactable");
        HideLegacyGauge();
    }

    private void OnEnable()
    {
        GameEvents.OnBeatStateChanged += HandleBeatStateChanged;
        stateChangedFrame = Time.frameCount;
        HideLegacyGauge();
    }

    private void OnDisable()
    {
        GameEvents.OnBeatStateChanged -= HandleBeatStateChanged;
        SetCurrentTarget(null);
        SetPressLampTarget(null);
        EndOpenHold();
        HideLegacyGauge();
    }

    private void Update()
    {
        if (DemoSession.BlocksGameplay) { SetCurrentTarget(null); SetPressLampTarget(null); EndOpenHold(); return; }
        ScanForInteractable();
        var mouse = Mouse.current;
        bool holding = mouse != null && mouse.leftButton.isPressed;
        SetPressLampTarget(holding && currentTarget != null && currentTarget.ActionType == PlayerAction.PressOpen
            ? currentTarget : null);
        if (pressedOpenTarget != null && (mouse == null || !mouse.leftButton.isPressed ||
            mouse.leftButton.wasReleasedThisFrame || currentTarget != pressedOpenTarget))
            EndOpenHold();
        if (mouse != null && mouse.leftButton.wasPressedThisFrame && mouse.leftButton.isPressed &&
            processedPressFrame != Time.frameCount && currentTarget != null && currentTarget.ActionType == PlayerAction.PressOpen)
            pressedOpenTarget = currentTarget;
        if (pressedOpenTarget != null && beatStateMachine != null && !beatStateMachine.OpenHoldActive &&
            beatStateMachine.TryStartOpenHold() && !openClickPlayed)
        {
            pressedOpenTarget.PlayAcceptedClick();
            openClickPlayed = true;
        }
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame || processedPressFrame == Time.frameCount)
            return;

        // The click stays edge-triggered. Only a continuously aimed open press can wait for the cue.
        processedPressFrame = Time.frameCount;
        if (currentTarget != null) currentTarget.FlashPress();
        // Input is processed before Update; a state opened this frame must not inherit that input.
        if (Time.frameCount == stateChangedFrame || currentTarget == null)
            return;

        if (currentTarget.TryGetComponent<EntranceControl>(out var entrance))
            entrance.Use();
        else if (currentTarget.SoundOnly)
            currentTarget.PlayClickFeedback();
        else if (normalJourney != null && normalJourney.isActiveAndEnabled && !normalJourney.EncounterInMotion)
            normalJourney.SubmitInteraction(currentTarget);
        else if (beatStateMachine != null)
            beatStateMachine.SubmitInteraction(currentTarget);
    }

    private void EndOpenHold()
    {
        pressedOpenTarget = null;
        openClickPlayed = false;
        if (beatStateMachine != null) beatStateMachine.EndOpenHold();
    }

    private void SetPressLampTarget(Interactable next)
    {
        if (litPressTarget == next) return;
        if (litPressTarget != null) litPressTarget.SetPressLamp(false);
        litPressTarget = next;
        if (litPressTarget != null) litPressTarget.SetPressLamp(true);
    }

    private void ScanForInteractable()
    {
        if (playerCamera == null)
        {
            SetCurrentTarget(null);
            return;
        }

        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && (interactableLayers.value & (1 << hit.collider.gameObject.layer)) != 0)
        {
            var target = hit.collider.GetComponentInParent<Interactable>();
            if (target != null && target.TryGetComponent<EntranceControl>(out var entrance) && !entrance.Available) target = null;
            SetCurrentTarget(target);
            return;
        }
        SetCurrentTarget(null);
    }

    private void SetCurrentTarget(Interactable nextTarget)
    {
        if (currentTarget == nextTarget) return;
        if (currentTarget != null) currentTarget.SetHovered(false);
        currentTarget = nextTarget;
        if (currentTarget != null && currentTarget.ActionType != PlayerAction.PressCall) currentTarget.SetHovered(true);
    }

    private void HandleBeatStateChanged(BeatState newState)
    {
        stateChangedFrame = Time.frameCount;
    }

    private void HideLegacyGauge()
    {
        if (holdGaugeImage == null) return;
        holdGaugeImage.fillAmount = 0f;
        holdGaugeImage.gameObject.SetActive(false);
    }
}
