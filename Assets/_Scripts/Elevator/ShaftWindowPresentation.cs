using System;
using UnityEngine;

// The car is stationary. Move three reusable storeys past its windows in LateUpdate,
// after the normal ride or the indicator's coroutine has published this frame's sample.
public sealed class ShaftWindowPresentation : MonoBehaviour
{
    private const float Pitch = ElevatorTuning.FloorPitchMetres;
    private const float WindowHeight = 1.46f;
    internal const float SillOffsetFloors = WindowHeight / Pitch;
    private const float BetweenFloors = (2.55f - WindowHeight) / Pitch;
    // The paired panes are .74 m tall. Keep a margin for oblique views through the glass.
    private const float LandingWindowClearance = 1.08f;

    [SerializeField] private ElevatorController elevator;
    [SerializeField] private NormalJourneyController journey;
    [SerializeField] private FloorIndicator indicator;
    [SerializeField] private Transform[] storeys;
    [SerializeField] private GameObject[] doorBacks;
    [SerializeField] private Transform[] landingLeaves;
    [SerializeField] private MeshFilter[] walls;
    [SerializeField] private Mesh landingWall, blindWall;
    [SerializeField] private GameObject eighthHall;
    [SerializeField] private GameObject[] arrivalViews;

    private Vector3[] landingOrigins;
    private double carFloor = 1;
    private int landingFloor = 1;
    private int previousDirection;
    private int driftOrigin;
    private double driftStart;
    private bool wasDrifting, stoppedInShaft, held;
    private double? releasedCarFloor;
    private bool coasting;
    private double coastOrigin;
    private float coastSeconds;
    private bool braking;
    private float brakeDistance, brakeTime;
    private GameObject insert;
    private float? overloadReturnRise;
    private Action landingCleanup;
    internal bool LandingInView { get; private set; } = true;
    internal bool HideEighthLanding { get; set; }
    internal bool HideRecoveryLandings { get; set; }
    internal float? ReleasedFloor => (float?)releasedCarFloor;
    internal float DepartureWindowClearanceSeconds
    {
        get
        {
            const float floors = LandingWindowClearance / Pitch;
            return elevator.Tuning?.Travel(floors, false).Seconds ?? new ElevatorTuning.TravelProfile(
                floors, ElevatorTuning.DefaultSpeedMetresPerMinute, ElevatorTuning.DefaultRampSeconds, false).Seconds;
        }
    }

    private void Awake()
    {
        landingOrigins = new Vector3[landingLeaves.Length];
        for (int i = 0; i < landingLeaves.Length; i++)
            landingOrigins[i] = landingLeaves[i].localPosition;
    }

    // Park at the opaque concrete between two landing openings until released.
    public void HoldBetweenFloors(bool hold)
    {
        if (held && !hold) releasedCarFloor = carFloor;
        held = hold;
    }
    internal void SetOverloadReturnTravel(float? rise) => overloadReturnRise = rise;

    internal void DeferLandingCleanup(Action cleanup)
    {
        if (LandingInView) landingCleanup += cleanup;
        else cleanup();
    }

    internal void FlushLandingCleanup()
    {
        var cleanup = landingCleanup;
        landingCleanup = null;
        cleanup?.Invoke();
    }

    // A caller-owned, positioned view (for example a hand behind the car glass).
    // Its parent controls placement. Passing null restores the usual view.
    public void SetWindowView(GameObject visual)
    {
        if (insert && insert != visual) insert.SetActive(false);
        insert = visual;
        if (insert) insert.SetActive(true);
    }

    private void LateUpdate()
    {
        int floor = indicator.CurrentDisplayedFloor;
        bool travelling = elevator.IsTravelling;
        int direction = indicator.DriftDirection;
        if (insert)
        {
            Pose(false, floor, true);
            return;
        }
        if (overloadReturnRise.HasValue)
        {
            carFloor = (landingFloor == 8 ? 8 : 1) + overloadReturnRise.Value;
            Pose(true, landingFloor);
            return;
        }
        if (held)
        {
            coasting = false;
            braking = false;
            carFloor = floor + BetweenFloors;
            Pose(true, int.MinValue);
            return;
        }

        if (!travelling)
        {
            if (journey.State != NormalJourneyController.JourneyState.EmergencyStopped) releasedCarFloor = null;
            if (wasDrifting) stoppedInShaft = true;
            bool parked = elevator.IsDoorMoving || elevator.IsDoorOpen ||
                journey.State == NormalJourneyController.JourneyState.WaitingForCall;
            if (parked)
            {
                stoppedInShaft = false;
                braking = false;
            }
            if (stoppedInShaft || journey.State == NormalJourneyController.JourneyState.EmergencyStopped)
            {
                Pose(true, landingFloor);
            }
            else
            {
                if (coasting && !parked && elevator.ArrivalDoorDelay > 0)
                {
                    braking = true;
                    brakeTime = 0;
                    brakeDistance = (float)(Math.Ceiling(carFloor) - carFloor);
                }
                coasting = false;
                if (braking)
                {
                    brakeTime += Time.deltaTime;
                    float remaining = 1 - Mathf.Clamp01(brakeTime / elevator.ArrivalDoorDelay);
                    carFloor = floor - brakeDistance * remaining * remaining;
                    landingFloor = floor;
                    Pose(true, floor);
                    braking = remaining > 0;
                    wasDrifting = false;
                    return;
                }
                carFloor = floor;
                landingFloor = floor;
                Pose(false, floor);
            }
            wasDrifting = false;
            return;
        }

        stoppedInShaft = false;
        braking = false;
        if (direction != 0)
        {
            releasedCarFloor = null;
            if (!wasDrifting || direction != previousDirection)
            {
                driftOrigin = indicator.DriftOrigin;
                driftStart = carFloor;
                if (coasting)
                {
                    // Re-index the moving belt to the indicated storey, keeping its physical phase.
                    driftStart = driftOrigin + (carFloor - Math.Floor(carFloor));
                    coasting = false;
                }
            }
            // At each new numeral the corresponding sill crosses eye level.
            double firstSill = (double)driftOrigin + direction - WindowHeight / Pitch;
            carFloor = floor == driftOrigin
                ? driftStart + (firstSill - driftStart) * indicator.StepFraction
                : (double)floor - WindowHeight / Pitch + direction * indicator.StepFraction;
            previousDirection = direction;
        }
        else if (elevator.TravelSampleFrame == Time.frameCount)
        {
            coasting = false;
            int start = elevator.TravelOrigin, end = elevator.TravelDestination;
            // A resumed ride starts with the car physically between the displayed storey and the next.
            double origin = elevator.TravelStartPosition;
            carFloor = origin + (end - origin) * elevator.TravelPosition;
            landingFloor = elevator.TravelPosition < .5f ? start : end;
            if (elevator.TravelSample >= 1f) releasedCarFloor = null;
        }
        else
        {
            // No intermediate numerals on this ride. Follow the last landing with
            // uninterrupted concrete and pipes until the indicator resumes.
            releasedCarFloor = null;
            if (!coasting)
            {
                coasting = true;
                coastOrigin = Math.Floor(carFloor + .5);
                landingFloor = (int)Math.Clamp(coastOrigin, int.MinValue, int.MaxValue);
                coastSeconds = 0;
            }
            coastSeconds += Time.deltaTime;
            var tuning = elevator.Tuning;
            float ramp = tuning?.RampSeconds ?? ElevatorTuning.DefaultRampSeconds;
            float speed = (tuning?.CruiseFloorsPerSecond ?? ElevatorTuning.DefaultSpeedMetresPerMinute / (60f * Pitch)) *
                (ramp > 0f ? Mathf.Clamp01(coastSeconds / ramp) : 1f);
            carFloor += speed * elevator.EntrapmentBrakeScale * Time.deltaTime;
        }
        wasDrifting = direction != 0;
        Pose(true, landingFloor);
    }

    private void Pose(bool showShaft, int clearLanding, bool hideLanding = false)
    {
        bool beyondWindows = Math.Abs(clearLanding - carFloor) * Pitch >= LandingWindowClearance;
        bool retainingDeparture = landingCleanup != null && !beyondWindows;
        if (HideRecoveryLandings || (HideEighthLanding && clearLanding == 8 && !retainingDeparture))
        {
            clearLanding = int.MinValue;
            showShaft = true;
            hideLanding = true;
        }
        double nearest = Math.Floor(carFloor + .5);
        for (int i = 0; i < storeys.Length; i++)
        {
            Transform tile = storeys[i];
            if (tile == null) continue;
            if (tile.gameObject.activeSelf != showShaft) tile.gameObject.SetActive(showShaft);
            if (!showShaft) continue;
            double level = nearest + i - 1;
            tile.localPosition = Vector3.up * (float)((level - carFloor) * Pitch);
            bool blind = (coasting && level > coastOrigin) || (braking && level < clearLanding);
            Mesh mesh = blind ? blindWall : landingWall;
            if (walls[i].sharedMesh != mesh)
            {
                walls[i].sharedMesh = mesh;
                walls[i].transform.localPosition = blind ? Vector3.down * .18f : Vector3.zero;
            }
            bool opaque = !blind && level != clearLanding;
            if (doorBacks[i].activeSelf != opaque) doorBacks[i].SetActive(opaque);
        }
        bool visible = !hideLanding && (!showShaft || Math.Abs(clearLanding - nearest) <= 1);
        for (int i = 0; i < landingLeaves.Length; i++)
        {
            Transform leaf = landingLeaves[i];
            if (leaf == null) continue;
            if (leaf.gameObject.activeSelf != visible) leaf.gameObject.SetActive(visible);
            if (!visible) continue;
            // Homecoming switches the playable hall just before the doors open.
            // The view through the still-closed eighth-floor door arrives earlier.
            bool preview = clearLanding == 8 && eighthHall != null && !eighthHall.activeSelf;
            if (arrivalViews[i] != null && arrivalViews[i].activeSelf != preview) arrivalViews[i].SetActive(preview);
            Vector3 offset = showShaft ? Vector3.up * (float)((clearLanding - carFloor) * Pitch) : Vector3.zero;
            leaf.localPosition = landingOrigins[i] + leaf.parent.InverseTransformVector(offset);
        }
        LandingInView = visible && (!showShaft || !beyondWindows);
        if (!LandingInView) FlushLandingCleanup();
    }

    private void OnDisable()
    {
        FlushLandingCleanup();
        // Scene unload can destroy the hall and its fittings before disabling this component.
        if (landingOrigins != null && indicator != null) Pose(false, indicator.CurrentDisplayedFloor);
        if (insert) insert.SetActive(false);
    }
}
