using UnityEngine;

[DisallowMultipleComponent]
[AddComponentMenu("Graduation Project/エレベーターの調整")]
public sealed class ElevatorTuning : MonoBehaviour
{
    public const string RootName = "★エレベーターの調整";
    internal const float FloorPitchMetres = 3f;
    internal const float DefaultSpeedMetresPerMinute = 87f;
    internal const float DefaultRampSeconds = 1.5f;

    // 日本語の public 項目を含め、シリアライズ対象を改名するときは FormerlySerializedAs を付ける。
    public static class SerializedFields
    {
        public const string Speed = nameof(speedMetresPerMinute);
        public const string Ramp = nameof(rampSeconds);
        public const string DoorSlide = nameof(doorSlideSeconds);
        public const string DoorHold = nameof(doorHoldSeconds);
        public const string ArrivalDoorDelay = nameof(チャイムから開扉まで);
        public const string RunawayFloorInterval = nameof(怪異の階数上昇間隔);
        public const string SameFloorReturn = nameof(sameFloorReturnSeconds);
        public const string RepresentedTravel = nameof(representedTravelSeconds);
        public const string EmergencyStop = nameof(emergencyStopSeconds);
        public const string DriveVolume = nameof(走行音);
        public const string DoorVolume = nameof(扉の動作音);
        public const string ChimeVolume = nameof(到着チャイム);
        public const string AnomalyDriveVolume = nameof(怪異の走行音);
        public const string FootstepVolume = nameof(足音);
        public const string VentVolume = nameof(換気音);
    }

    [SerializeField, Min(1f), Tooltip("階をまたぐ走行でかごが達する最高速度。短い走行では加速の途中から減速に移ります。")]
    private float speedMetresPerMinute = DefaultSpeedMetresPerMinute;
    [SerializeField, Min(0f), Tooltip("停止状態から最高速度まで、または最高速度から停止までにかかる時間。")]
    private float rampSeconds = DefaultRampSeconds;

    [Header("扉")]
    [SerializeField, Min(0f), Tooltip("扉が全開または全閉になるまでの時間。")]
    private float doorSlideSeconds = 2.4f;
    [SerializeField, Min(0f), Tooltip("怪異に正しく対処した後、出発まで待つ時間。開いている扉はその間開いたままです。")]
    private float doorHoldSeconds = .8f;

    [Header("到着")]
    [Min(0), Tooltip("到着チャイムの後、扉が開き始めるまで待ちます。")]
    public float チャイムから開扉まで = 1.4f;

    [Header("怪異の走行")]
    [Min(.05f), Tooltip("暴走が始まった後、表示と小窓が次の階を通過する間隔。")]
    public float 怪異の階数上昇間隔 = 1f;
    [SerializeField, Min(0f), Tooltip("階数が変わらない帰宅の走行にかける時間。")]
    private float sameFloorReturnSeconds = 4f;
    [SerializeField, Min(0f), Tooltip("同じ階の怪異で扉を閉めた後、到着をやり直すまでの走行時間。")]
    private float representedTravelSeconds = 1.5f;

    [Header("非常停止")]
    [SerializeField, Min(.1f), Tooltip("通常走行中に非常停止を押してから再始動するまで。暴走の急制動は固有の演出時間で動きます。")]
    private float emergencyStopSeconds = 1f;

    [Header("音量")]
    [Range(0, 1), Tooltip("かごのボタンが入力を受け付けたときの音量。")] public float ボタンの受け付け音 = .32f;
    [Range(0, 1), Tooltip("通常のモーター音の最大音量。")] public float 走行音 = .16f;
    [Range(0, 1), Tooltip("扉を動かすモーターの音量。")] public float 扉の動作音 = .12f;
    [Range(0, 1), Tooltip("到着時に鳴るチャイムの音量。")] public float 到着チャイム = .30f;
    [Range(0, 1), Tooltip("暴走中に鳴るモーターの音量。")] public float 怪異の走行音 = .24f;
    [Range(0, 1), Tooltip("プレイヤーが歩くときの足音の音量。")] public float 足音 = .45f;
    [Range(0, 1), Tooltip("かごの換気設備の音量。")] public float 換気音 = .20f;

    internal float DoorSlideSeconds => doorSlideSeconds;
    internal float DoorHoldSeconds => doorHoldSeconds;
    internal float SameFloorReturnSeconds => sameFloorReturnSeconds;
    internal float RepresentedTravelSeconds => representedTravelSeconds;
    internal float EmergencyStopSeconds => emergencyStopSeconds;
    internal float CruiseFloorsPerSecond => Mathf.Max(1f, speedMetresPerMinute) / (60f * FloorPitchMetres);
    internal float RampSeconds => rampSeconds;

    public float TravelSeconds(float floors) => Travel(floors).Seconds;

    internal TravelProfile Travel(float floors, bool stopAtDestination = true) => new TravelProfile(
        floors, speedMetresPerMinute, rampSeconds, stopAtDestination);

    internal readonly struct TravelProfile
    {
        private readonly float distance, speed, ramp, peak;
        private readonly bool stopAtDestination;
        public float Seconds { get; }

        internal TravelProfile(float floors, float metresPerMinute, float rampSeconds, bool stopAtDestination = true)
        {
            this.stopAtDestination = stopAtDestination;
            distance = Mathf.Abs(floors) * FloorPitchMetres;
            speed = Mathf.Max(1f, metresPerMinute) / 60f;
            float cruiseEquivalent = distance / speed;
            // If the trip is too short to reach cruise speed, turn at the halfway point.
            ramp = Mathf.Min(rampSeconds, Mathf.Sqrt(cruiseEquivalent * rampSeconds * (stopAtDestination ? 1f : 2f)));
            peak = rampSeconds > 0f ? ramp / rampSeconds : 1f;
            Seconds = distance > 0f ? cruiseEquivalent / peak + ramp * (stopAtDestination ? 1f : .5f) : 0f;
        }

        internal float Position(float elapsed)
        {
            if (elapsed >= Seconds) return 1f;
            if (elapsed < ramp) return RampDistance(elapsed) / distance;
            float remaining = Seconds - elapsed;
            if (stopAtDestination && remaining < ramp) return 1f - RampDistance(remaining) / distance;
            return speed * peak * (elapsed - ramp * .5f) / distance;
        }

        internal float SpeedFraction(float elapsed) => ramp > 0f
            ? peak * Mathf.Clamp01((stopAtDestination ? Mathf.Min(elapsed, Seconds - elapsed) : elapsed) / ramp)
            : (!stopAtDestination || elapsed < Seconds ? peak : 0f);

        internal float ElapsedAtPosition(float fraction)
        {
            if (fraction <= 0f || distance <= 0f) return 0f;
            if (fraction >= 1f) return Seconds;
            float cruiseSpeed = speed * peak;
            float fromStart = distance * fraction;
            float rampDistance = cruiseSpeed * ramp * .5f;
            if (fromStart < rampDistance) return Mathf.Sqrt(2f * fromStart * ramp / cruiseSpeed);
            float toEnd = distance - fromStart;
            if (stopAtDestination && toEnd < rampDistance)
                return Seconds - Mathf.Sqrt(2f * toEnd * ramp / cruiseSpeed);
            return fromStart / cruiseSpeed + ramp * .5f;
        }

        private float RampDistance(float time) => speed * peak * time * time / (2f * ramp);
    }
}
