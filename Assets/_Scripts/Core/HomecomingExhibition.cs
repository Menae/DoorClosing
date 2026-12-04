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

    internal BeatDefinition FindPreviewCandidate(string assetName) =>
        Array.Find(candidates, entry => entry.encounter != null && entry.encounter.name == assetName)?.encounter;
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
        ValidateNightCounts();
        var plan = new BeatDefinition[NightCount][];
        for (int night = 0; night < plan.Length; night++)
            plan[night] = DrawNight(random, night, plan);
        return plan;
    }

    internal BeatDefinition[] DrawNight(System.Random random, int night, BeatDefinition[][] plan)
    {
        ValidateNightCounts();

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

        int previousFamily = -1;
        // Completed nights still count toward the session's variety and subtle limit.
        // The previous draw for this night is deliberately eligible again.
        for (int previous = 0; previous < night; previous++)
        {
            if (plan[previous] == null) continue;
            foreach (var encounter in plan[previous])
            {
                var used = Array.Find(candidates, entry => entry.encounter == encounter);
                previousFamily = Family(encounter);
                if (used != null) ExcludeDrawn(available, used);
            }
        }

        var encounters = new BeatDefinition[encountersPerNight[night]];
        int familyAtNightStart = previousFamily;
        for (int ride = 0; ride < encounters.Length; ride++)
        {
            if (ride == 1 && encounters[0].RecoversAtEight && familyAtNightStart == 2 &&
                available.Exists(entry => entry.encounter.CanOpenAtRecoveredLanding))
                available.RemoveAll(entry => !entry.encounter.CanOpenAtRecoveredLanding);
            bool separate = available.Exists(entry => Family(entry.encounter) != previousFamily);
            var selected = Pick(random, available, separate ? previousFamily : -1);
            encounters[ride] = selected.encounter;
            previousFamily = Family(selected.encounter);
            ExcludeDrawn(available, selected);
        }
        // The two selected encounters retain their weights. If the second one
        // needs a fresh trip, play it before the recovery instead.
        if (encounters.Length == 2 && !BeatDefinition.CanFollow(encounters[0], encounters[1]))
            (encounters[0], encounters[1]) = (encounters[1], encounters[0]);
        return encounters;
    }

    private void ValidateNightCounts()
    {
        if (NightCount < 1 || NightCount > HomecomingCampaign.LastNight + 1 || encountersPerNight[0] != 0 ||
            Array.Exists(encountersPerNight, count => count < 0))
            throw new InvalidOperationException("Exhibition requires a normal night zero and supported night numbers.");
    }

    private static void ExcludeDrawn(List<Candidate> available, Candidate selected)
    {
        available.RemoveAll(entry => entry == selected || selected.subtle && entry.subtle ||
            selected.encounter.IsRunaway && entry.encounter.IsRunaway &&
            selected.encounter.AnomalyPrefab == entry.encounter.AnomalyPrefab);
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
