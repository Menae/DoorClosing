using UnityEngine;

[CreateAssetMenu(fileName = "BeatDefinition", menuName = "Horror Elevator/Beat Definition")]
public class BeatDefinition : ScriptableObject
{
    [Header("Debug")]
    [SerializeField] private string debugLabel = "Beat";

    [Header("Response")]
    [SerializeField] private AnomalyCategory category = AnomalyCategory.Normal;
    [SerializeField] private PlayerAction correctAction = PlayerAction.PressClose;
    [SerializeField] private int correctFloorNumber = -1;

    [Header("Beat Flow")]
    [SerializeField, Min(0f)] private float travelSeconds = 4f;
    [SerializeField, Min(0f)] private float revealSeconds = 2f;
    [SerializeField, Min(0f)] private float graceSeconds = 3f;
    [SerializeField, Tooltip("オフにすると、猶予中の時間切れや激化境界の越え直しでは死亡しません。")]
    private bool fatalGraceTimeout = true;
    [SerializeField, Min(0f)] private float passiveSuccessSeconds;
    [SerializeField] private bool doorsStayClosed;

    [Header("Floor Display")]
    [SerializeField] private int displayFloor = 1;

    [Header("偽8階の見せ場")]
    [SerializeField] private ShowcaseWorld showcase;
    [SerializeField, Min(.05f)] private float escalationSeconds = 1.3f;
    [SerializeField, Min(0f), Tooltip("昼・雪の外光の強さ。暗闇では使わない。")] private float exteriorIntensity = 1f;
    internal ShowcaseWorld Showcase => showcase;
    internal float EscalationSeconds => Mathf.Max(.05f, escalationSeconds);
    internal float ExteriorIntensity => exteriorIntensity;

    [Header("別階の自宅")]
    [SerializeField] private OtherHomeSettings otherHome = new OtherHomeSettings();

    [Header("Anomaly")]
    [SerializeField, Min(0f)] private float hijackDeadlineSeconds;
    [SerializeField] private GameObject anomalyPrefab;
    [SerializeField] private Vector3 presentationLocalPosition;
    [SerializeField] private Vector3 presentationLocalScale = Vector3.one;

    [Header("Overload")]
    [SerializeField] private bool lureCueVisibleOnOpening;
    [SerializeField, Min(.1f)] private float overloadHoldSeconds = 4f;
    [SerializeField, Min(.1f)] private float overloadRetrySeconds = 3.5f;
    [SerializeField, Min(1)] private int overloadUnattendedAttempts = 3;
    [SerializeField, Min(1f)] private float overloadIntroductionMultiplier = 1.45f;
    [SerializeField, Min(.1f)] private float overloadReturnSeconds = 5.5f;
    [SerializeField] private bool overloadWetFootprints;

    [Header("Entrapment")]
    [SerializeField] private EntrapmentSettings entrapment = new EntrapmentSettings();

    public string DebugLabel => debugLabel;
    public AnomalyCategory Category => category;
    public PlayerAction CorrectAction => correctAction;
    public int CorrectFloorNumber => correctFloorNumber;
    public float TravelSeconds => travelSeconds;
    public float RevealSeconds => revealSeconds;
    public float GraceSeconds => graceSeconds;
    internal bool FatalGraceTimeout => fatalGraceTimeout;
    public float PassiveSuccessSeconds
    {
        get
        {
            var wire = WireCreak;
            return wire != null ? wire.Duration : passiveSuccessSeconds;
        }
    }
    public bool DoorsStayClosed => doorsStayClosed;
    public int DisplayFloor => displayFloor;
    internal bool IsOtherHome => category == AnomalyCategory.Lure && displayFloor >= 2 && displayFloor <= 7;
    internal bool IsLockedOtherHome => IsOtherHome && displayFloor == 5;
    internal bool IsFatalOtherHome => IsOtherHome && displayFloor == 3;
    internal OtherHomeSettings OtherHome => otherHome;

    [System.Serializable]
    internal sealed class OtherHomeSettings
    {
        [Min(0)] public float firstInvitationSeconds = 3f;
        [Min(0)] public float finalInvitationSeconds = 9f;
        [Range(1, 30)] public float ajarDegrees = 12f;
        [Range(1, 85)] public float finalDegrees = 43f;
        [Range(0, 99)] public int roomSuffix = 5;
        public bool umbrella;
        public AudioClip domesticLoop;
    }
    public float HijackDeadlineSeconds => hijackDeadlineSeconds;
    public GameObject AnomalyPrefab => anomalyPrefab;
    public Vector3 PresentationLocalPosition => presentationLocalPosition;
    public Vector3 PresentationLocalScale => presentationLocalScale == Vector3.zero ? Vector3.one : presentationLocalScale;
    public bool HasHijackDeadline => category == AnomalyCategory.Hijack && hijackDeadlineSeconds > 0f;
    internal bool RecoversAtEight => category == AnomalyCategory.Hijack;
    internal bool CanOpenAtRecoveredLanding => category == AnomalyCategory.Lure &&
        displayFloor == 8 && !doorsStayClosed;
    internal static bool CanFollow(BeatDefinition previous, BeatDefinition next) =>
        previous == null || !previous.RecoversAtEight || next == null || next.CanOpenAtRecoveredLanding;
    internal bool IsRunaway => category == AnomalyCategory.Hijack &&
        anomalyPrefab != null && anomalyPrefab.GetComponentInChildren<SpatialCabinPresentation>(true) == null;
    internal bool IsCeiling => RecoversAtEight && anomalyPrefab != null && !IsRunaway;
    public bool HasPassiveSuccess => category == AnomalyCategory.Provocation && PassiveSuccessSeconds > 0f;
    [System.NonSerialized] private GameObject cachedWirePrefab;
    [System.NonSerialized] private WireCreakAnomaly cachedWire;
    internal WireCreakAnomaly WireCreak
    {
        get
        {
            if (category != AnomalyCategory.Provocation || anomalyPrefab == null) return null;
            if (cachedWirePrefab != anomalyPrefab)
            {
                cachedWirePrefab = anomalyPrefab;
                anomalyPrefab.TryGetComponent(out cachedWire);
            }
            return cachedWire;
        }
    }

    internal bool LureCueVisibleOnOpening => category == AnomalyCategory.Lure && !IsOtherHome && lureCueVisibleOnOpening;
    internal float OverloadHoldSeconds => overloadHoldSeconds;
    internal float OverloadRetrySeconds => overloadRetrySeconds;
    internal int OverloadUnattendedAttempts => overloadUnattendedAttempts;
    internal float OverloadIntroductionMultiplier => overloadIntroductionMultiplier;
    internal float OverloadReturnSeconds => overloadReturnSeconds;
    internal bool OverloadWetFootprints => overloadWetFootprints;
    internal EntrapmentSettings Entrapment => entrapment;

    internal enum EntrapmentStopStyle { Abrupt, Gradual }
    internal enum EntrapmentRingbackEvent { HatchKnocks, DoorGap }

    [System.Serializable]
    internal sealed class EntrapmentSettings
    {
        public EntrapmentStopStyle stopStyle;
        public EntrapmentRingbackEvent ringbackEvent;
        [Min(0f)] public float brakingSeconds;
        [Min(1f)] public float callDeadlineSeconds = 13f;
        [Min(1f)] public float introductionMultiplier = 1.45f;
        [Range(0f, 1f)] public float[] emergencyLightLevels = { .9f, .58f, .32f };
        [Range(0f, 1f)] public float graceLightLevel = .15f;
        [Min(.1f)] public float ringSeconds = 3.6f;
        [Min(0f)] public float answerDelaySeconds = .5f;
        [Min(.1f)] public float restartAfterAnswerSeconds = 7.9f;
        [Range(.5f, 1f)] public float graceCallScale = .65f;
    }

    internal BeatDefinition CopyForRun(float graceScale)
    {
        var copy = Instantiate(this);
        copy.hideFlags = HideFlags.DontSave;
        copy.graceSeconds = graceSeconds * Mathf.Clamp(graceScale, .5f, 1f);
        return copy;
    }
}
