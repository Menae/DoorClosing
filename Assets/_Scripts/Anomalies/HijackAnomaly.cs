using System.Collections;
using UnityEngine;

public class HijackAnomaly : AnomalyBehaviour
{
    private const float JitterAmplitude = 0.035f;
    private const float JitterInterval = 0.03f;

    [Header("Hijack")]
    [SerializeField] private AudioSource motor;
    [SerializeField, AudioLabel("暴走のモーター"), Tooltip("9階から18階まで普段の走行音と入れ替わる巻上機の定常音。")]
    private AudioClip motorSound;
    private ElevatorTuning tuning;
    private SpatialCabinPresentation spatialPresentation;
    private CabinPowerPresentation mountedPower;
    [SerializeField] private float pitchStart = 1f;
    private ElevatorController elevator;
    private bool mixing;
    private Coroutine jitterRoutine;
    private Vector3 originalLocalPosition;
    private float originalMotorPitch = 1f;
    private float originalMotorVolume = 1f;
    private bool ownsDisplay;
    private AudioClip generatedMotorClip;

    public bool IsMotorPlaying => motor != null && motor.isPlaying;
    internal SpatialCabinPresentation SpatialPresentation => spatialPresentation;

    internal void BindCabinPower(CabinPowerPresentation presentation)
    {
        if (spatialPresentation != null)
        {
            spatialPresentation.BindCabinPower(presentation);
            return;
        }
        if (presentation == null) return;
        mountedPower = presentation;
        // Homecoming uses the real cabin fixtures; the old debugging cube is not equipment.
        foreach (var renderer in GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
        foreach (var collider in GetComponentsInChildren<Collider>(true)) collider.enabled = false;
    }

    protected override void Awake()
    {
        spatialPresentation = GetComponent<SpatialCabinPresentation>();
        if (spatialPresentation == null) base.Awake();
        tuning=FindFirstObjectByType<ElevatorTuning>();
        if (spatialPresentation == null) elevator = FindFirstObjectByType<ElevatorController>();
        originalLocalPosition = transform.localPosition;
        EnsurePrototypeMotor();

        if (motor != null)
        {
            originalMotorPitch = motor.pitch;
            originalMotorVolume = motor.volume;
        }
    }

    public override void OnDiagnosisStart()
    {
        if (spatialPresentation != null)
        {
            spatialPresentation.Begin();
            return;
        }
        if (mountedPower == null) base.OnDiagnosisStart();

        FloorIndicator floorIndicator = FloorIndicator.Instance;
        if (floorIndicator != null)
        {
            ownsDisplay = true;
            floorIndicator.StartContinuousRise(tuning != null ? tuning.怪異の階数上昇間隔 : 1f);
        }
        else
        {
            WarnMissingReferenceOnce(nameof(FloorIndicator.Instance));
        }

        if (motor != null)
        {
            motor.loop = true;
            motor.pitch = pitchStart;
            motor.volume = 0f;
            motor.Play();
        }
        else
        {
            WarnMissingReferenceOnce(nameof(motor));
            LogFallback("Hijack motor loop playback");
        }

        mixing = true;
        Update();
    }

    public override void OnReveal()
    {
        if (spatialPresentation != null)
        {
            spatialPresentation.Reveal();
            return;
        }
        if (mountedPower != null) mountedPower.Reveal(this);
        else base.OnReveal();

        FloorIndicator floorIndicator = FloorIndicator.Instance;
        if (floorIndicator != null)
        {
            floorIndicator.Flicker();
            // Keep the same uninterrupted cadence after reveal.
        }
        else
        {
            WarnMissingReferenceOnce(nameof(FloorIndicator.Instance));
        }

        StopJitterRoutine();
        if (spatialPresentation == null && mountedPower == null) jitterRoutine = StartCoroutine(JitterRoutine());
    }

    public override void OnGraceStart()
    {
        if (spatialPresentation == null && mountedPower == null) base.OnGraceStart();
    }

    public override void OnGraceEnd(bool recovered)
    {
        if (spatialPresentation == null && mountedPower == null) base.OnGraceEnd(recovered);
    }

    internal void BeginCabinPower() => mountedPower?.Begin(this);
    internal void RestoreCabinPower() => mountedPower?.Restore(this);

    internal void HoldForDeathFade()
    {
        if (ownsDisplay) FloorIndicator.Instance?.StopDrift();
        spatialPresentation?.FreezeRise();
        mountedPower?.HoldForDeathFade(this);
    }

    internal void Brake()
    {
        EndMix();
        StopJitterRoutine();
        if (spatialPresentation == null) StopMotor();
        if (ownsDisplay) FloorIndicator.Instance?.StopDrift();
    }

    public override void OnCleanup()
    {
        if (mountedPower != null) mountedPower.Restore(this);
        else if (spatialPresentation == null) base.OnCleanup();
        else spatialPresentation.Restore();
        EndMix();
        StopJitterRoutine();
        if (spatialPresentation == null) StopMotor();

        FloorIndicator floorIndicator = FloorIndicator.Instance;
        if (floorIndicator != null && ownsDisplay) floorIndicator.StopDrift();
        ownsDisplay = false;

        transform.localPosition = originalLocalPosition;

        if (generatedMotorClip != null)
        {
            Destroy(generatedMotorClip);
            generatedMotorClip = null;
        }
    }

    private void Update()
    {
        if (!mixing) return;
        int floor = FloorIndicator.Instance != null ? FloorIndicator.Instance.CurrentDisplayedFloor : 8;
        float mix = Mathf.InverseLerp(8f, 18f, floor);
        if (elevator != null) elevator.RunawayDriveGain = 1f - mix;
        if (motor != null) motor.volume = (tuning != null ? tuning.怪異の走行音 : originalMotorVolume) * mix;
    }

    private IEnumerator JitterRoutine()
    {
        while (true)
        {
            transform.localPosition = originalLocalPosition + Random.insideUnitSphere * JitterAmplitude;
            yield return new WaitForSeconds(JitterInterval);
        }
    }

    private void StopMotor()
    {
        if (motor != null)
        {
            motor.Stop();
            motor.pitch = originalMotorPitch;
            motor.volume = originalMotorVolume;
        }
        else
        {
            WarnMissingReferenceOnce(nameof(motor));
        }
    }

    private void EnsurePrototypeMotor()
    {
        if (motor != null)
        {
            if (motorSound != null) motor.clip = motorSound;
            return;
        }

        motor = gameObject.AddComponent<AudioSource>();
        motor.playOnAwake = false;
        motor.loop = true;
        motor.spatialBlend = 0.2f;
        motor.volume = 0.65f;
        motor.clip = motorSound != null ? motorSound : (generatedMotorClip = GeneratedTone.CreateMechanicalLoop("HijackTrialMotor"));
    }

    private void EndMix()
    {
        if (!mixing) return;
        mixing = false;
        if (elevator != null) elevator.RunawayDriveGain = 1f;
    }

    protected override void OnDestroy()
    {
        EndMix();
        if (mountedPower != null) mountedPower.Restore(this);
        if (generatedMotorClip != null) Destroy(generatedMotorClip);
        base.OnDestroy();
    }

    private void StopJitterRoutine()
    {
        if (jitterRoutine == null)
        {
            return;
        }

        StopCoroutine(jitterRoutine);
        jitterRoutine = null;
        transform.localPosition = originalLocalPosition;
    }
}
