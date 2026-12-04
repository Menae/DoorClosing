using System.Collections;
using UnityEngine;

public class ElevatorController : MonoBehaviour
{
    [Header("Doors")]
    [SerializeField] private Transform leftDoor;
    [SerializeField] private Transform rightDoor;
    [SerializeField] private Vector3 leftDoorOpenLocalOffset = new Vector3(-0.75f, 0f, 0f);
    [SerializeField] private Vector3 rightDoorOpenLocalOffset = new Vector3(0.75f, 0f, 0f);
    [SerializeField] private AnimationCurve doorCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] private BoxCollider doorSafetyZone;
    [SerializeField] private CharacterController passengerBody;

    public bool IsDoorMoving { get; private set; }
    public bool IsDoorOpen { get; private set; }
    public bool LastCloseObstructed { get; private set; }
    public bool IsTravelling => isTravelling;

    [Header("Travel Feel")]
    [SerializeField] private Transform cameraShakeTarget;
    [SerializeField, Min(0f)] private float cameraShakeAmplitude = 0.015f;
    [SerializeField, Min(0f)] private float cameraShakeFrequency = 18f;
    [SerializeField] private AudioSource travelLoopAudioSource;
    [SerializeField] private AudioSource doorAudioSource;
    [SerializeField] private AudioSource arrivalAudioSource;
    [SerializeField, AudioLabel("閉まる扉"), Tooltip("かごの扉が閉まるときの摺動と戸当たり。")]
    private AudioClip closeSound;
    [SerializeField, AudioLabel("急ブレーキ"), Tooltip("暴走を止めたときの金属音。")]
    private AudioClip brakeSound;
    [SerializeField, AudioLabel("天井の降下音"), Tooltip("非常停止で天井が戻るときのきしみ。")]
    private AudioClip ceilingMoveSound;
    [SerializeField, AudioLabel("天井の着座音"), Tooltip("天井が元の位置に戻ったときの衝撃。")]
    private AudioClip ceilingSeatSound;
    [SerializeField, AudioLabel("拒否ブザー"), Tooltip("受け付けなかった操作の二拍のブザー。")]
    private AudioClip rejectionSound;
    [SerializeField, AudioLabel("4回目の停止音"), Tooltip("2秒の静寂に入る前の0.24秒の打音。")]
    private AudioClip stopImpactSound;
    private AudioClip openSound;
    private float driveVolume;
    private ElevatorTuning tuning;
    internal ElevatorTuning Tuning => tuning;
    public bool DestinationSelected { get; private set; }
    public void SelectDestination(bool selected) => DestinationSelected = selected;
    public float ArrivalDoorDelay => tuning != null ? tuning.チャイムから開扉まで : 0f;
    internal float RunawayDriveGain { get; set; } = 1f;
    private float driveEnvelope;
    private float driveTarget = 1f;
    private bool resumingDrive;
    private float travelShakeScale = 1f;
    // Sample supplied to the motor sound and the view through the car doors.
    internal int TravelSampleFrame { get; private set; } = -1;
    internal float TravelSample { get; private set; }
    internal float TravelPosition { get; private set; }
    internal float TravelStartPosition { get; private set; }
    internal int TravelOrigin { get; private set; } = 1;
    internal int TravelDestination { get; private set; } = 8;

    private Vector3 leftDoorClosedLocalPosition;
    private Vector3 rightDoorClosedLocalPosition;
    private Vector3 cameraShakeBaseLocalPosition;
    private Coroutine doorRoutine;
    private bool isTravelling;
    private float overloadDrop;
    private float brakeShakeStarted;
    private bool brakeShakeActive;
    private AudioClip brakeImpact, ceilingDescent, ceilingImpact;
    private AudioClip unnecessaryStopImpact, rejectedPress;
    private AudioSource stopAudio;
    private Interactable litCloseButton;

    internal void LightCloseButton(Interactable button)
    {
        if (button == litCloseButton) return;
        if (litCloseButton != null) litCloseButton.SetPressLamp(false);
        litCloseButton = button;
        if (litCloseButton != null) litCloseButton.SetPressLamp(true);
    }

    internal void SetOverloadDrop(float offset)
    {
        overloadDrop = offset;
        if (!isTravelling) ResetCameraShake();
    }

    private void Awake()
    {
        tuning = GetComponent<ElevatorTuning>();
        if (tuning == null) tuning = FindFirstObjectByType<ElevatorTuning>();
        if (doorAudioSource != null)
        {
            openSound = doorAudioSource.clip;
            brakeImpact = brakeSound ?? GeneratedTone.CreateEntrapmentImpact("Emergency brake", .24f, .014f, 51f, .064f);
            ceilingDescent = ceilingMoveSound ?? GeneratedTone.CreateCeilingDescent();
            ceilingImpact = ceilingSeatSound ?? GeneratedTone.CreateEntrapmentImpact("Ceiling seat", .25f, .018f, 43f);
        }
        driveVolume = travelLoopAudioSource != null ? travelLoopAudioSource.volume : 0f;
        if (leftDoor != null)
        {
            leftDoorClosedLocalPosition = leftDoor.localPosition;
        }

        if (rightDoor != null)
        {
            rightDoorClosedLocalPosition = rightDoor.localPosition;
        }

        if (cameraShakeTarget != null)
        {
            cameraShakeBaseLocalPosition = cameraShakeTarget.localPosition;
        }
    }

    [SerializeField, AudioLabel("暴走のガコン")] private AudioClip runawayClunk;
    [SerializeField, Range(0, 1)] private float runawayClunkVolume = .36f;

    internal void PlayHijackBrake(bool descendingCeiling)
    {
        brakeShakeStarted = Time.time;
        brakeShakeActive = true;
        if (doorAudioSource == null) return;
        if (!descendingCeiling && runawayClunk != null)
        {
            StopFeedback().PlayOneShot(runawayClunk, runawayClunkVolume);
            return;
        }
        StopFeedback().PlayOneShot(brakeImpact, .9f);
        if (descendingCeiling) StopFeedback().PlayOneShot(ceilingDescent, .65f);
    }

    internal void PlayCeilingImpact()
    {
        brakeShakeStarted = Time.time;
        brakeShakeActive = true;
        if (doorAudioSource != null) StopFeedback().PlayOneShot(ceilingImpact, .72f);
    }

    internal void PlayRejectedPress()
    {
        if (doorAudioSource == null) return;
        rejectedPress ??= rejectionSound ?? GeneratedTone.CreateRejectedPress();
        StopFeedback().PlayOneShot(rejectedPress, .24f);
    }

    internal float PlayUnnecessaryStopImpact()
    {
        const float seconds = .24f;
        brakeShakeStarted = Time.time;
        brakeShakeActive = true;
        if (doorAudioSource != null)
        {
            unnecessaryStopImpact ??= stopImpactSound ?? GeneratedTone.CreateEntrapmentImpact("Abrupt drive stop", seconds, .008f, 59f, .048f);
            StopFeedback().PlayOneShot(unnecessaryStopImpact, .85f);
        }
        return seconds;
    }

    private AudioSource StopFeedback()
    {
        if (stopAudio != null) return stopAudio;
        var sound = new GameObject("通常走行の停止音");
        sound.transform.SetParent(doorAudioSource.transform, false);
        stopAudio = sound.AddComponent<AudioSource>();
        stopAudio.playOnAwake = false;
        stopAudio.spatialBlend = doorAudioSource.spatialBlend;
        stopAudio.volume = .52f;
        return stopAudio;
    }

    private void OnDestroy()
    {
        if (brakeImpact != null && brakeImpact != brakeSound) Destroy(brakeImpact);
        if (ceilingDescent != null && ceilingDescent != ceilingMoveSound) Destroy(ceilingDescent);
        if (ceilingImpact != null && ceilingImpact != ceilingSeatSound) Destroy(ceilingImpact);
        if (unnecessaryStopImpact != null && unnecessaryStopImpact != stopImpactSound) Destroy(unnecessaryStopImpact);
        if (rejectedPress != null && rejectedPress != rejectionSound) Destroy(rejectedPress);
    }

    private void Update()
    {
        UpdateTravelShake();
    }

    private void LateUpdate()
    {
        // Keep the physical speed curve, easing into it after an emergency stop.
        driveEnvelope = isTravelling && TravelSampleFrame == Time.frameCount && (!resumingDrive || driveTarget <= driveEnvelope)
            ? driveTarget
            : Mathf.MoveTowards(driveEnvelope, isTravelling ? driveTarget : 0f, Time.deltaTime / 1.5f);
        if (driveEnvelope == driveTarget) resumingDrive = false;
        if (travelLoopAudioSource != null)
        {
            travelLoopAudioSource.volume = (tuning != null ? tuning.走行音 : driveVolume) * driveEnvelope * RunawayDriveGain;
            travelLoopAudioSource.pitch = Mathf.Lerp(.65f, 1f, driveEnvelope);
            if (!isTravelling && driveEnvelope <= 0f) travelLoopAudioSource.Stop();
        }
    }

    // Recovery uses the whole cabin volume; early exit detection uses the actual door plane.
    public bool HasCrossedEntrance(CharacterController body, Bounds cabinBounds)
    {
        if(body==null) return false;
        if(leftDoor==null || leftDoor.parent==null) return !cabinBounds.Contains(body.bounds.center);
        var planePoint=leftDoor.parent.TransformPoint(leftDoorClosedLocalPosition);
        var normal=leftDoor.parent.forward;
        float insideSign=Mathf.Sign(Vector3.Dot(cabinBounds.center-planePoint,normal));
        return Vector3.Dot(body.bounds.center-planePoint,normal)*insideSign < 0;
    }

    public void OpenDoors()
    {
        StartDoorMove(1f);
    }

    public void CloseDoors()
    {
        LastCloseObstructed = false;
        StartDoorMove(0f);
    }

    internal void CloseDoorsForDeparture(System.Func<bool> passengerInside)
    {
        bool startedInside = passengerInside();
        LastCloseObstructed = false;
        StartDoorMove(0f, () => startedInside && passengerInside());
    }

    internal void CloseDoorsToOverloadCue(System.Func<bool> passengerInside)
    {
        LastCloseObstructed = false;
        StartDoorMove(.48f, passengerInside);
    }

    internal void BeginTravel()
    {
        // A closed-door encounter can leave the motor running between rides.
        driveTarget = 1f;
        SetTravelling(true);
    }

    public void SetTravelling(bool travelling)
    {
        if (travelling) LightCloseButton(null);
        if (isTravelling == travelling)
        {
            return;
        }

        isTravelling = travelling;
        resumingDrive = false;
        driveTarget = 1f;
        travelShakeScale = 1f;

        if (travelLoopAudioSource != null)
        {
            if (isTravelling)
            {
                travelLoopAudioSource.loop = true;
                if (!travelLoopAudioSource.isPlaying) travelLoopAudioSource.Play();
            }
        }

        if (!isTravelling)
        {
            ResetCameraShake();
        }
    }

    internal void ResumeTravelAfterStop()
    {
        SetTravelling(true);
        resumingDrive = true;
    }

    internal void SetEntrapmentBrake(float speed)
    {
        driveTarget = travelShakeScale = Mathf.Clamp01(speed);
    }
    internal float EntrapmentBrakeScale => travelShakeScale;

    internal void StopDriveImmediately()
    {
        SetTravelling(false);
        driveEnvelope = 0f;
        if (travelLoopAudioSource != null) travelLoopAudioSource.Stop();
    }

    internal float EntrapmentDoorGap => leftDoor != null && rightDoor != null
        ? Vector3.Distance(leftDoor.localPosition, leftDoorClosedLocalPosition) +
            Vector3.Distance(rightDoor.localPosition, rightDoorClosedLocalPosition)
        : 0f;

    internal void MoveEntrapmentDoorGap(float metres)
    {
        float fullGap = leftDoorOpenLocalOffset.magnitude + rightDoorOpenLocalOffset.magnitude;
        StartDoorMove(fullGap > 0f ? Mathf.Clamp01(metres / fullGap) : 0f,
            observeSafety: false, slideSeconds: .32f);
    }

    public void ResetDoorsClosed()
    {
        LightCloseButton(null);
        DestinationSelected = false;
        if (doorAudioSource != null) doorAudioSource.Stop();
        if (arrivalAudioSource != null) arrivalAudioSource.Stop();
        if (travelLoopAudioSource != null) travelLoopAudioSource.Stop();
        if (stopAudio != null) stopAudio.Stop();
        driveEnvelope = 0f;
        if (doorRoutine != null)
        {
            StopCoroutine(doorRoutine);
            doorRoutine = null;
        }

        ApplyDoorPositions(leftDoorClosedLocalPosition, rightDoorClosedLocalPosition);
        IsDoorMoving = false;
        IsDoorOpen = false;
        LastCloseObstructed = false;
    }

    private void StartDoorMove(float targetOpenAmount, System.Func<bool> canDepart = null,
        bool observeSafety = true, float? slideSeconds = null)
    {
        if (doorRoutine != null)
        {
            StopCoroutine(doorRoutine);
        }

        IsDoorMoving = true;
        doorRoutine = StartCoroutine(MoveDoors(targetOpenAmount, canDepart, observeSafety, slideSeconds));
    }

    private IEnumerator MoveDoors(float targetOpenAmount, System.Func<bool> canDepart = null,
        bool observeSafety = true, float? slideSeconds = null)
    {
        float duration = slideSeconds ?? tuning?.DoorSlideSeconds ?? 1f;
        bool closing = targetOpenAmount < 1f;
        if (!closing) LightCloseButton(null);
        Vector3 leftStart = leftDoor != null ? leftDoor.localPosition : Vector3.zero;
        Vector3 rightStart = rightDoor != null ? rightDoor.localPosition : Vector3.zero;
        Vector3 leftTarget = Vector3.Lerp(leftDoorClosedLocalPosition, leftDoorClosedLocalPosition + leftDoorOpenLocalOffset, targetOpenAmount);
        Vector3 rightTarget = Vector3.Lerp(rightDoorClosedLocalPosition, rightDoorClosedLocalPosition + rightDoorOpenLocalOffset, targetOpenAmount);
        bool hasDistance = (leftStart-leftTarget).sqrMagnitude + (rightStart-rightTarget).sqrMagnitude > .00001f;
        // A repeated close on an already closed door must not reopen it during travel.
        // Keep obstruction handling for real movement and reference-free test fixtures.
        bool checkBeforeMoving = canDepart == null || duration <= 0f || (!hasDistance && leftDoor != null && rightDoor != null);
        if (observeSafety && closing && checkBeforeMoving &&
            ((canDepart != null && !canDepart()) ||
             ((hasDistance || leftDoor == null || rightDoor == null) && IsDoorwayOccupied())))
        {
            LastCloseObstructed = true;
            yield return MoveDoors(1f);
            yield break;
        }
        if (doorAudioSource != null && hasDistance && duration > 0f)
        {
            bool slidingShut = leftDoor != null
                ? (leftTarget - leftDoorClosedLocalPosition).sqrMagnitude < (leftStart - leftDoorClosedLocalPosition).sqrMagnitude
                : closing;
            doorAudioSource.clip = slidingShut && closeSound != null ? closeSound : openSound;
            if (tuning != null) doorAudioSource.volume = 0;
            doorAudioSource.Play();
        }

        if (duration <= 0f || (!hasDistance && leftDoor != null && rightDoor != null))
        {
            if (doorAudioSource != null) doorAudioSource.Stop();
            ApplyDoorPositions(leftTarget, rightTarget);
            IsDoorOpen = targetOpenAmount == 1f;
            IsDoorMoving = false;
            doorRoutine = null;
            yield break;
        }

        float elapsedSeconds = 0f;
        while (elapsedSeconds < duration)
        {
            // Let a departure attempt begin closing, then check both the door sensor
            // and whether the passenger stayed fully in the cabin.
            if (observeSafety && closing && (canDepart == null || elapsedSeconds > 0f) &&
                (IsDoorwayOccupied() || (canDepart != null && !canDepart())))
            {
                LastCloseObstructed = true;
                yield return MoveDoors(1f);
                yield break;
            }
            elapsedSeconds += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsedSeconds / duration);
            if (doorAudioSource != null && tuning != null)
                doorAudioSource.volume = tuning.扉の動作音 * Mathf.SmoothStep(0,1,Mathf.Min(normalizedTime*6,(1-normalizedTime)*6));
            float eased = doorCurve != null ? doorCurve.Evaluate(normalizedTime) : normalizedTime;
            ApplyDoorPositions(Vector3.Lerp(leftStart, leftTarget, eased), Vector3.Lerp(rightStart, rightTarget, eased));
            yield return null;
        }

        if (canDepart != null && (!canDepart() || IsDoorwayOccupied()))
        {
            LastCloseObstructed = true;
            yield return MoveDoors(1f);
            yield break;
        }
        ApplyDoorPositions(leftTarget, rightTarget);
        if (doorAudioSource != null) doorAudioSource.Stop();
        IsDoorOpen = targetOpenAmount == 1f;
        IsDoorMoving = false;
        doorRoutine = null;
    }

    private bool IsDoorwayOccupied()
    {
        return doorSafetyZone != null && passengerBody != null && passengerBody.enabled
            && doorSafetyZone.bounds.Intersects(passengerBody.bounds);
    }

    public void SetTravelProgress(float progress)
    {
        var journey = tuning?.Travel(7) ?? new ElevatorTuning.TravelProfile(
            7, ElevatorTuning.DefaultSpeedMetresPerMinute, ElevatorTuning.DefaultRampSeconds);
        SampleRide(journey, journey.Seconds * Mathf.Clamp01(progress), 1, 8, null);
    }

    internal void SampleRide(ElevatorTuning.TravelProfile travel, float elapsed, int origin, int destination,
        FloorIndicator indicator, float? startPosition = null)
    {
        TravelOrigin = origin;
        TravelDestination = destination;
        TravelStartPosition = startPosition ?? origin;
        TravelSampleFrame = Time.frameCount;
        TravelSample = Mathf.Clamp01(elapsed / travel.Seconds);
        TravelPosition = Mathf.Clamp01(travel.Position(elapsed));
        driveTarget = Mathf.Lerp(.15f, 1f, travel.SpeedFraction(elapsed));

        int direction = destination < origin ? -1 : 1;
        int span = Mathf.Abs(destination - origin);
        // Change intermediate numerals as their sills pass the window, and
        // change the destination numeral when the car stops at landing height.
        float carFloor = Mathf.Lerp(TravelStartPosition, destination, TravelPosition);
        int steps = TravelSample >= 1f ? span : Mathf.Clamp(Mathf.FloorToInt(
            direction * (carFloor - origin + ShaftWindowPresentation.SillOffsetFloors)), 0, span - 1);
        indicator?.SetFloor(origin + direction * steps);
    }

    public void PlayArrival()
    {
        DestinationSelected = false;
        if (arrivalAudioSource != null) { if(tuning != null) arrivalAudioSource.volume=tuning.到着チャイム; arrivalAudioSource.Play(); }
    }

    private void ApplyDoorPositions(Vector3 leftPosition, Vector3 rightPosition)
    {
        if (leftDoor != null)
        {
            leftDoor.localPosition = leftPosition;
        }

        if (rightDoor != null)
        {
            rightDoor.localPosition = rightPosition;
        }
    }

    private void UpdateTravelShake()
    {
        if (cameraShakeTarget == null) return;
        const float joltSeconds = .20f;
        float brakeAge = Time.time - brakeShakeStarted;
        if (brakeShakeActive && brakeAge >= joltSeconds)
        {
            brakeShakeActive = false;
            if (!isTravelling) ResetCameraShake();
        }
        bool sway = isTravelling && cameraShakeAmplitude > 0f && cameraShakeFrequency > 0f;
        if (!sway && !brakeShakeActive) return;
        float jolt = 0f;
        if (brakeShakeActive)
        {
            float t = brakeAge / joltSeconds;
            jolt = -.032f * Mathf.Sin(t * 9f) * (1 - t) * (1 - t);
        }
        float verticalOffset = sway ? Mathf.Sin(Time.time * cameraShakeFrequency) * cameraShakeAmplitude : 0f;
        float horizontalOffset = sway ? Mathf.Cos(Time.time * cameraShakeFrequency * 0.73f) * cameraShakeAmplitude * 0.5f : 0f;
        cameraShakeTarget.localPosition = cameraShakeBaseLocalPosition +
            new Vector3(horizontalOffset * travelShakeScale, verticalOffset * travelShakeScale + overloadDrop + jolt, 0f);
    }

    private void ResetCameraShake()
    {
        if (cameraShakeTarget != null)
        {
            cameraShakeTarget.localPosition = cameraShakeBaseLocalPosition + Vector3.up * overloadDrop;
        }
    }
}
