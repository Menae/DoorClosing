using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Graduation Project/展示設定")]
public sealed class HomecomingExhibition : ScriptableObject
{
    public const int MacWidth = 1920, MacHeight = 1200;

    [Serializable]
    private sealed class Candidate
    {
        public BeatDefinition encounter;
        [Min(0)] public float weight = 1;
        public bool subtle;
    }

    [Tooltip("零夜を含む。配列の長さが夜数、各要素がその夜の怪異数。")]
    [SerializeField] private int[] encountersPerNight = { 0, 1, 2 };
    [SerializeField] private Candidate[] candidates = Array.Empty<Candidate>();
    [SerializeField, Min(1)] private float idleSeconds = 120f;
    [SerializeField, Min(0)] private float idleWarningSeconds = 10f;
    [SerializeField, Min(0)] private float clearSeconds = 15f;
    [SerializeField, Min(0)] private float clearInputDelay = 3f;
    [SerializeField, Range(3, 4)] private float nightTitleSeconds = 3.5f;
    [SerializeField, Min(0)] private float introductionHintSeconds = 20f;
    [SerializeField, Min(1)] private float titleIdleSeconds = 60f;

    public int NightCount => encountersPerNight.Length;
    internal float IdleSeconds => idleSeconds;
    internal float IdleWarningSeconds => Mathf.Min(idleWarningSeconds, idleSeconds);
    internal float ClearSeconds => clearSeconds;
    internal float ClearInputDelay => Mathf.Min(clearInputDelay, clearSeconds);
    internal float NightTitleSeconds => nightTitleSeconds;
    internal float IntroductionHintSeconds => introductionHintSeconds;
    internal float TitleIdleSeconds => titleIdleSeconds;

#if UNITY_EDITOR
    // Kept across a scene reload in preview, omitted from both shipping Players.
    internal const string PreviewKey = "GraduationProject.Exhibition.Preview";
#endif

    internal static bool Enabled
    {
        get
        {
#if HOMECOMING_EXHIBITION
            return true;
#elif UNITY_EDITOR
            return UnityEditor.SessionState.GetBool(PreviewKey, false);
#else
            return false;
#endif
        }
    }

    public BeatDefinition[][] Draw(System.Random random)
    {
        if (NightCount < 1 || NightCount > HomecomingCampaign.LastNight + 1 || encountersPerNight[0] != 0 ||
            Array.Exists(encountersPerNight, count => count < 0))
            throw new InvalidOperationException("Exhibition requires a normal night zero and supported night numbers.");

        var available = new List<Candidate>();
        var unique = new HashSet<BeatDefinition>();
        foreach (var entry in candidates)
        {
            if (entry.encounter == null || !(entry.weight > 0f) || float.IsInfinity(entry.weight)) continue;
            if (!unique.Add(entry.encounter) ||
                (entry.encounter.Category != AnomalyCategory.Lure && entry.encounter.Category != AnomalyCategory.Hijack))
                throw new InvalidOperationException("Invalid exhibition encounter: " + entry.encounter.name);
            available.Add(entry);
        }

        var plan = new BeatDefinition[NightCount][];
        int previousFamily = -1;
        for (int night = 0; night < plan.Length; night++)
        {
            plan[night] = new BeatDefinition[encountersPerNight[night]];
            for (int ride = 0; ride < plan[night].Length; ride++)
            {
                bool separate = available.Exists(entry => Family(entry.encounter) != previousFamily);
                var selected = Pick(random, available, separate ? previousFamily : -1);
                plan[night][ride] = selected.encounter;
                previousFamily = Family(selected.encounter);
                available.Remove(selected);
                if (selected.subtle) available.RemoveAll(entry => entry.subtle);
            }
        }
        return plan;
    }

    private static int Family(BeatDefinition encounter) =>
        encounter.IsOtherHome ? 2 : encounter.Category == AnomalyCategory.Hijack ? 1 : 0;

    private static Candidate Pick(System.Random random, List<Candidate> candidates, int excludedFamily)
    {
        double weight = 0;
        foreach (var entry in candidates)
            if (Family(entry.encounter) != excludedFamily) weight += entry.weight;

        double ticket = random.NextDouble() * weight;
        foreach (var entry in candidates)
        {
            if (Family(entry.encounter) == excludedFamily) continue;
            ticket -= entry.weight;
            if (ticket < 0) return entry;
        }
        throw new InvalidOperationException("Not enough eligible exhibition encounters.");
    }
}
