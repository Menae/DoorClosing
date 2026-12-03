using System.Collections;
using UnityEngine;

public class HijackAnomaly : AnomalyBehaviour
{
    private const float RevealPitch = 2f;
    private const float RevealVolume = 1f;
    private const float JitterAmplitude = 0.035f;
    private const float JitterInterval = 0.03f;

    [Header("Hijack")]
    [SerializeField] private AudioSource motor;
    [SerializeField, AudioLabel("暴走のモーター"), Tooltip("暴走中のピッチ変化を掛ける巻上機の定常音。")]
    private AudioClip motorSound;
    private ElevatorTuning tuning;
    private SpatialCabinPresentation spatialPresentation;
    private CabinPowerPresentation mountedPower;
    [SerializeField, Min(0f)] private float rampSeconds = 20f;
    [SerializeField] private float pitchStart = 1f;
    [SerializeField] private float pitchEnd = 1.6f;

    private Coroutine rampRoutine;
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
            if(tuning!=null) motor.volume=tuning.怪異の走行音;
            motor.Play();
        }
        else
        {
            WarnMissingReferenceOnce(nameof(motor));
            LogFallback("Hijack motor loop playback");
        }

        StopRampRoutine();
        rampRoutine = StartCoroutine(RampMotor());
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
        StopRampRoutine();

        if (motor != null)
        {
            motor.loop = true;
            motor.pitch = RevealPitch;
            motor.volume = tuning!=null ? tuning.怪異の走行音 : originalMotorVolume;
            if (!motor.isPlaying)
            {
                motor.Play();
            }
        }
        else
        {
            WarnMissingReferenceOnce(nameof(motor));
            LogFallback("Hijack reveal motor surge");
        }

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
        StopRampRoutine();
        StopJitterRoutine();
        if (spatialPresentation == null) StopMotor();
        if (ownsDisplay) FloorIndicator.Instance?.StopDrift();
    }

    public override void OnCleanup()
    {
        if (mountedPower != null) mountedPower.Restore(this);
        else if (spatialPresentation == null) base.OnCleanup();
        else spatialPresentation.Restore();
        StopRampRoutine();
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

    private IEnumerator RampMotor()
    {
        int nextMilestone = 25;

        if (rampSeconds <= 0f)
        {
            ApplyMotorPitch(pitchEnd);
            LogUrgency(100);
            rampRoutine = null;
            yield break;
        }

        float elapsedSeconds = 0f;
        while (elapsedSeconds < rampSeconds)
        {
            elapsedSeconds += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsedSeconds / rampSeconds);
            ApplyMotorPitch(Mathf.Lerp(pitchStart, pitchEnd, normalizedTime));

            int percent = Mathf.FloorToInt(normalizedTime * 100f);
            while (nextMilestone <= 100 && percent >= nextMilestone)
            {
                LogUrgency(nextMilestone);
                nextMilestone += 25;
            }

            yield return null;
        }

        ApplyMotorPitch(pitchEnd);
        rampRoutine = null;
    }

    private IEnumerator JitterRoutine()
    {
        while (true)
        {
            transform.localPosition = originalLocalPosition + Random.insideUnitSphere * JitterAmplitude;
            yield return new WaitForSeconds(JitterInterval);
        }
    }

    private void ApplyMotorPitch(float pitch)
    {
        if (motor != null)
        {
            motor.pitch = pitch;
            if (motorSound != null)
            {
                float level = tuning != null ? tuning.怪異の走行音 : originalMotorVolume;
                motor.volume = level * Mathf.Lerp(.58f, 1f, Mathf.InverseLerp(pitchStart, pitchEnd, pitch));
            }
        }
    }

    private void LogUrgency(int percent)
    {
        Debug.Log($"[Hijack] 切迫 {percent}%", this);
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

    private void StopRampRoutine()
    {
        if (rampRoutine == null)
        {
            return;
        }

        StopCoroutine(rampRoutine);
        rampRoutine = null;
    }

    protected override void OnDestroy()
    {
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
