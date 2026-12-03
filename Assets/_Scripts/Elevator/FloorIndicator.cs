using System.Collections;
using TMPro;
using UnityEngine;

public class FloorIndicator : MonoBehaviour
{
    public static FloorIndicator Instance;

    [Header("References")]
    [SerializeField] private TMP_Text floorText;
    [SerializeField] private TMP_Text[] additionalDisplays = new TMP_Text[0];

    [Header("Display")]
    [SerializeField] private string displayFormat = "{0}";
    [SerializeField] private int initialDisplayedFloor = 1;

    [Header("Flicker")]
    [SerializeField, Min(1)] private int flickerCount = 4;
    [SerializeField, Min(0.01f)] private float flickerIntervalSeconds = 0.06f;

    private static readonly string[] RecoveryGlyphs = { "8?", "##", "E8", "88", "-8" };

    private Coroutine driftRoutine;
    private Coroutine flickerRoutine;
    private int displayedFloor;
    private int driftDirection;
    private float stepStarted, stepDuration;

    internal int DriftDirection => driftDirection;
    internal int DriftOrigin { get; private set; }
    internal float StepFraction => stepDuration > 0f
        ? Mathf.Clamp01((Time.time - stepStarted) / stepDuration) : 0f;

    public int CurrentDisplayedFloor => displayedFloor;
    internal bool IsShowingFloor => floorText == null || floorText.enabled;

    private void Awake()
    {
        Instance = this;

        if (floorText == null)
        {
            floorText = GetComponent<TMP_Text>();
        }

        SetFloor(initialDisplayedFloor);
    }

    public void SetFloor(int floor)
    {
        StopDrift();

        displayedFloor = floor;
        RefreshText();
    }

    internal void RestoreFloor(int floor)
    {
        SetFloor(floor);
        SetEntrapmentDisplay(true);
    }

    internal void SetEntrapmentDisplay(bool visible)
    {
        if (flickerRoutine != null)
        {
            StopCoroutine(flickerRoutine);
            flickerRoutine = null;
        }
        SetDisplaysEnabled(visible);
    }

    public void StartDrift(int targetFloor, float interval)
    {
        StopDrift();
        DriftOrigin = displayedFloor;

        driftRoutine = StartCoroutine(DriftToFloor(targetFloor, interval));
    }

    public void StartContinuousRise(float interval)
    {
        StopDrift();
        DriftOrigin = displayedFloor;
        driftDirection = 1;
        stepStarted = Time.time;
        stepDuration = Mathf.Max(.05f, interval);
        driftRoutine = StartCoroutine(RiseContinuously(stepDuration));
    }
    private IEnumerator RiseContinuously(float interval)
    {
        while (true)
        {
            yield return new WaitForSeconds(interval);
            if(displayedFloor < int.MaxValue) displayedFloor++;
            stepStarted = Time.time;
            RefreshText();
        }
    }

    public void StopDrift()
    {
        driftDirection = 0;
        if (driftRoutine == null)
        {
            return;
        }

        StopCoroutine(driftRoutine);
        driftRoutine = null;
    }

    public void Flicker()
        => StartFlicker(untilStopped: false);

    internal void StartEntrapmentFlicker()
        => StartFlicker(untilStopped: true);

    internal void StartRecoveryGlitch()
    {
        SetEntrapmentDisplay(true);
        flickerRoutine = StartCoroutine(RecoveryGlitch());
    }

    private IEnumerator RecoveryGlitch()
    {
        int frame = 0;
        while (true)
        {
            SetDisplayText(RecoveryGlyphs[frame % RecoveryGlyphs.Length]);
            SetDisplaysEnabled(frame % 4 != 3);
            frame = (frame + 1) % 20;
            yield return new WaitForSeconds(flickerIntervalSeconds);
        }
    }

    private void StartFlicker(bool untilStopped)
    {
        if (flickerRoutine != null)
        {
            StopCoroutine(flickerRoutine);
        }

        flickerRoutine = StartCoroutine(FlickerRoutine(untilStopped));
    }

    private IEnumerator DriftToFloor(int targetFloor, float interval)
    {
        if (interval <= 0f)
        {
            displayedFloor = targetFloor;
            RefreshText();
            driftRoutine = null;
            yield break;
        }

        while (displayedFloor != targetFloor)
        {
            int direction = displayedFloor < targetFloor ? 1 : -1;
            displayedFloor += direction;
            driftDirection = direction;
            stepDuration = displayedFloor == targetFloor ? 0f : interval;
            stepStarted = Time.time;
            RefreshText();
            yield return new WaitForSeconds(interval);
        }

        driftDirection = 0;
        driftRoutine = null;
    }

    private IEnumerator FlickerRoutine(bool untilStopped)
    {
        if (floorText == null)
        {
            yield break;
        }

        for (int i = 0; untilStopped || i < flickerCount; i++)
        {
            SetDisplaysEnabled(false);
            yield return new WaitForSeconds(flickerIntervalSeconds);
            SetDisplaysEnabled(true);
            yield return new WaitForSeconds(flickerIntervalSeconds);
        }

        SetDisplaysEnabled(true);
        flickerRoutine = null;
    }

    private string FormatFloor()
    {
        try { return string.Format(GameTextCollection.Get(this, "floor.format", displayFormat), displayedFloor); }
        catch (System.FormatException) { return displayedFloor.ToString(); }
    }

    private void RefreshText() => SetDisplayText(FormatFloor());

    private void SetDisplayText(string text)
    {
        if (floorText != null)
        {
            floorText.text = text;
        }
        foreach (var display in additionalDisplays)
            if (display != null) display.text = text;
    }

    private void SetDisplaysEnabled(bool visible)
    {
        if (floorText != null) floorText.enabled = visible;
        foreach (var display in additionalDisplays)
            if (display != null) display.enabled = visible;
    }
}
