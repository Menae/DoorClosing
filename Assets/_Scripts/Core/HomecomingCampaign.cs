using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class HomecomingCampaign : MonoBehaviour
{
    [Serializable]
    private sealed class Night
    {
        public Vector2Int homeRideRange;
        [Range(.5f, 1f)] public float graceScale = 1f;
        public AnomalyCategory[] shortOrder;
        public AnomalyCategory[] longOrder;
        public AnomalyCategory[] extensionPool;
        public BeatDefinition firstDeparture;
        public BeatDefinition lureFollowUp;
        public BeatDefinition firstEntrapment;
        public BeatDefinition laterEntrapment;
        [Tooltip("1回の挑戦で別階の自宅が1度出る確率。2夜は暴走で終わる並びの空き枠が上限。")]
        [Range(0f, 1f)] public float otherHomeChance;
        public ConfusablePair[] confusablePairs = Array.Empty<ConfusablePair>();
    }

    [Serializable]
    private sealed class ConfusablePair
    {
        public BeatDefinition[] requiredVariants;
    }

    public const int LastNight = 4;
    [SerializeField] private bool playFullStory = true;
    // The two existing author banks are also the variant pool for every night.
    [SerializeField] private BeatDefinition[] firstNight;
    [SerializeField] private BeatDefinition[] secondNight;
    [SerializeField] private BeatDefinition[] otherHomes = Array.Empty<BeatDefinition>();
    [SerializeField] private Night[] nights =
    {
        new Night { homeRideRange = new Vector2Int(1, 1) },
        new Night
        {
            homeRideRange = new Vector2Int(3, 4),
            shortOrder = new[] { AnomalyCategory.Lure, AnomalyCategory.Hijack },
            longOrder = new[] { AnomalyCategory.Lure, AnomalyCategory.Lure, AnomalyCategory.Hijack },
            extensionPool = new[] { AnomalyCategory.Lure, AnomalyCategory.Hijack }
        },
        new Night
        {
            homeRideRange = new Vector2Int(4, 5), graceScale = .9f,
            shortOrder = new[] { AnomalyCategory.Provocation, AnomalyCategory.Hijack, AnomalyCategory.Provocation },
            longOrder = new[] { AnomalyCategory.Provocation, AnomalyCategory.Lure, AnomalyCategory.Provocation, AnomalyCategory.Hijack },
            extensionPool = new[] { AnomalyCategory.Provocation, AnomalyCategory.Lure, AnomalyCategory.Hijack }
        },
        new Night
        {
            homeRideRange = new Vector2Int(5, 6), graceScale = .8f,
            extensionPool = new[] { AnomalyCategory.Lure, AnomalyCategory.Provocation, AnomalyCategory.Hijack }
        },
        new Night
        {
            homeRideRange = new Vector2Int(6, 7), graceScale = .7f,
            extensionPool = new[] { AnomalyCategory.Lure, AnomalyCategory.Provocation, AnomalyCategory.Hijack }
        }
    };

    private readonly Queue<BeatDefinition> upcoming = new Queue<BeatDefinition>();
    private readonly Dictionary<BeatDefinition, BeatDefinition> copies = new Dictionary<BeatDefinition, BeatDefinition>();
    private readonly HashSet<AnomalyCategory> mixedThisRound = new HashSet<AnomalyCategory>();
    private readonly HashSet<BeatDefinition> confusableVariants = new HashSet<BeatDefinition>();
    // Keep the draw independent of visual jitter and Editor tooling.
    private readonly System.Random random = new System.Random();
    private BeatDefinition lastPlanned;
    private bool returnOffered;
    private bool usedLureFollowUp;
    private int intercomAnswers;

    public bool FullStory => enabled && playFullStory;
    public int CurrentNight { get; private set; }
    public bool HasFollowingNight => CurrentNight < LastNight;
    public int Attempt { get; private set; }
    public int CurrentRide { get; private set; }
    public int HomeRide { get; private set; }
    public int RemainingRides => Mathf.Max(0, HomeRide - CurrentRide);
    internal float NextEncounterTravelSeconds => upcoming.Count == 0 ? 0f : upcoming.Peek().TravelSeconds;
    // Entrapment interrupts the journey between floors. Its displayFloor is not a landing.
    internal int NextEncounterFloor => upcoming.Count == 0 || NextEncounterStopsDuringTravel ? 8 : upcoming.Peek().DisplayFloor;
    internal bool NextEncounterStopsDuringTravel => upcoming.Count != 0 && upcoming.Peek().Category == AnomalyCategory.Entrapment;
    internal bool IntroducesEntrapment => Attempt == 1 && CurrentRide == 1 && nights[CurrentNight].firstEntrapment != null;
    internal bool HasFirstDeparture => nights[CurrentNight].firstDeparture != null;
#if VIS_BENCHMARK || UNITY_EDITOR
    internal BeatDefinition BenchmarkOtherHome => otherHomes[0];
#endif

    internal void ResetStory() => RestoreNight(0);
    internal void RestoreNight(int night)
    {
        if (night < 0 || night > LastNight) throw new ArgumentOutOfRangeException(nameof(night));
        ResetAttempt();
        CurrentNight = night;
        Attempt = 0;
        usedLureFollowUp = false;
        intercomAnswers = 0;
    }

    internal void AdvanceNight()
    {
        if (!HasFollowingNight) throw new InvalidOperationException("All five nights are complete.");
        RestoreNight(CurrentNight + 1);
    }

    internal void StartAttempt()
    {
        ResetAttempt();
        Attempt++;
        var night = nights[CurrentNight];
        HomeRide = random.Next(night.homeRideRange.x, night.homeRideRange.y + 1);
        var order = HomeRide == night.homeRideRange.y ? night.longOrder : night.shortOrder;
        int encounterCount = HomeRide - 1;
        bool includeOtherHome = CurrentNight >= 2 && otherHomes.Length != 0 && RollOtherHome(night);
        // Keep the physical arrival count. For a selected mixed night, draw a legal
        // arrangement around its introductions, confusable pair and marked false floor.
        // A custom Inspector composition may have no legal slot at all.
        for (int draw = 0; ; draw++)
        {
            PlanEncounters(night, order, encounterCount);
            if (!includeOtherHome || TryPlaceOtherHome(night) || CurrentNight == 2 || draw >= 63) break;
            upcoming.Clear();
            mixedThisRound.Clear();
            confusableVariants.Clear();
            lastPlanned = null;
        }
    }

    private bool RollOtherHome(Night night)
    {
        if (CurrentNight != 2) return random.NextDouble() < night.otherHomeChance;
        // Only some authored ride counts have a replaceable lure before the final hijack.
        // Keep the uniform ride-count draw and distribute the per-attempt chance over those counts.
        int eligible = 0;
        bool thisCountEligible = false;
        for (int ride = night.homeRideRange.x; ride <= night.homeRideRange.y; ride++)
        {
            var order = ride == night.homeRideRange.y ? night.longOrder : night.shortOrder;
            int last = ride - 2;
            if (last < 2 || order == null || last >= order.Length || order[last] != AnomalyCategory.Hijack) continue;
            for (int i = 1; i < last; i++)
            {
                if (order[i] != AnomalyCategory.Lure || order[i - 1] == AnomalyCategory.Lure ||
                    order[i + 1] == AnomalyCategory.Lure) continue;
                eligible++;
                if (ride == HomeRide) thisCountEligible = true;
                break;
            }
        }
        int counts = night.homeRideRange.y - night.homeRideRange.x + 1;
        return thisCountEligible && random.NextDouble() < night.otherHomeChance * counts / eligible;
    }

    private void PlanEncounters(Night night, AnomalyCategory[] order, int encounterCount)
    {
        if (night.firstEntrapment != null)
        {
            PlanEntrapmentNight(night, encounterCount);
            return;
        }
        // The entrance incident and the first arrival belong to the same ride.
        int firstLureSlot = night.firstDeparture != null ? 1 : 0;
        int lureSlot = order is { Length: > 0 } || night.lureFollowUp == null ||
            firstLureSlot >= encounterCount ? -1 : random.Next(firstLureSlot, encounterCount);
        for (int i = 0; i < encounterCount; i++)
        {
            var category = order != null && i < order.Length ? order[i] : (AnomalyCategory?)null;
            Enqueue(night, category, preferOpeningCue: i == lureSlot, avoidOpeningCue: lureSlot > i,
                avoidLure: lureSlot == i + 1);
        }
    }

    private bool TryPlaceOtherHome(Night night)
    {
        // Substitute one optional arrival, preserving introductions, the marked chain and confusable pair.
        var plan = upcoming.ToArray();
        var slots = new List<int>();
        for (int i = 1; i < plan.Length; i++)
        {
            var beat = plan[i];
            if (beat.LureCueVisibleOnOpening && night.lureFollowUp != null ||
                beat.Category == AnomalyCategory.Entrapment || confusableVariants.Contains(beat)) continue;
            if (CurrentNight == 2 && beat.Category != AnomalyCategory.Lure) continue;
            if (plan[i - 1].Category == AnomalyCategory.Lure ||
                i + 1 < plan.Length && plan[i + 1].Category == AnomalyCategory.Lure) continue;
            if (beat.Category != AnomalyCategory.Lure && Array.FindAll(plan, b => b.Category == beat.Category).Length == 1)
                continue;
            slots.Add(i);
        }
        if (slots.Count == 0) return false;
        plan[slots[random.Next(slots.Count)]] = otherHomes[random.Next(otherHomes.Length)];
        upcoming.Clear();
        foreach (var beat in plan) upcoming.Enqueue(beat);
        lastPlanned = plan[plan.Length - 1];
        return true;
    }

    internal void BeginRide() => CurrentRide++;

    internal BeatDefinition TakeEncounter()
    {
        return upcoming.Count == 0 ? null : GetRunCopy(upcoming.Dequeue());
    }

    internal BeatDefinition FirstDeparture() => GetRunCopy(nights[CurrentNight].firstDeparture);

    internal BeatDefinition GetLureFollowUp(BeatDefinition lure)
    {
        var definition = nights[CurrentNight].lureFollowUp;
        return !usedLureFollowUp && definition != null && lure.LureCueVisibleOnOpening ? GetRunCopy(definition) : null;
    }

    internal void UseLureFollowUp() => usedLureFollowUp = true;

    internal int RegisterIntercomAnswer()
    {
        intercomAnswers = Mathf.Min(intercomAnswers + 1, 3);
        return intercomAnswers - 1;
    }

    private void PlanEntrapmentNight(Night night, int encounterCount)
    {
        // The two entrapments have fixed roles. Pair data supplies the companion
        // variants for this attempt. The ordinary draw never inserts those again.
        var fixedBeats = new BeatDefinition[encounterCount];
        fixedBeats[0] = night.firstEntrapment;
        fixedBeats[random.Next((encounterCount + 1) / 2, encounterCount)] = night.laterEntrapment;
        var freeSlots = new List<int>();
        for (int i = 1; i < fixedBeats.Length; i++)
            if (fixedBeats[i] == null) freeSlots.Add(i);

        foreach (var pair in night.confusablePairs)
            foreach (var definition in pair.requiredVariants)
                confusableVariants.Add(definition);
        var required = night.confusablePairs.Length == 0 ? Array.Empty<BeatDefinition>() :
            night.confusablePairs[random.Next(night.confusablePairs.Length)].requiredVariants;
        foreach (var definition in required)
        {
            if (Array.IndexOf(fixedBeats, definition) >= 0) continue;
            int slot = random.Next(freeSlots.Count);
            fixedBeats[freeSlots[slot]] = definition;
            freeSlots.RemoveAt(slot);
        }

        // Place the marked false arrival in the remaining mix so the overload
        // can still follow a qualifying close. Its existing once-per-night rule applies.
        int lureSlot = night.lureFollowUp != null && freeSlots.Count != 0
            ? freeSlots[random.Next(freeSlots.Count)] : -1;
        for (int i = 0; i < encounterCount; i++)
        {
            if (fixedBeats[i] != null)
            {
                lastPlanned = fixedBeats[i];
                mixedThisRound.Add(lastPlanned.Category);
                upcoming.Enqueue(lastPlanned);
            }
            else
            {
                AnomalyCategory? nextFixed = i + 1 == lureSlot ? AnomalyCategory.Lure :
                    i + 1 < fixedBeats.Length ? fixedBeats[i + 1]?.Category : null;
                Enqueue(night, i == lureSlot ? AnomalyCategory.Lure : (AnomalyCategory?)null,
                    preferOpeningCue: i == lureSlot, avoidOpeningCue: i != lureSlot,
                    avoidAdjacentCategories: true, nextFixedCategory: nextFixed);
            }
        }
    }

    private BeatDefinition GetRunCopy(BeatDefinition definition)
    {
        if (!copies.TryGetValue(definition, out var copy))
        {
            copy = definition.CopyForRun(nights[CurrentNight].graceScale);
            copies.Add(definition, copy);
        }
        return copy;
    }

    internal void ExtendReturn(int rides)
    {
        if (CurrentNight == 0) return;
        HomeRide += rides;
        // At an already-open true arrival, that ride has been used. Only the
        // newly inserted rides strictly before the next true arrival get encounters.
        int desired = returnOffered ? HomeRide - CurrentRide - 1 : upcoming.Count + rides;
        var night = nights[CurrentNight];
        while (upcoming.Count < desired)
            Enqueue(night, null, avoidAdjacentCategories: night.firstEntrapment != null || lastPlanned?.IsOtherHome == true);
    }

    internal void OfferReturn() => returnOffered = true;
    internal void LeaveReturn() => returnOffered = false;

    internal void ResetAttempt()
    {
        foreach (var copy in copies.Values) if (copy != null) Destroy(copy);
        copies.Clear();
        upcoming.Clear();
        mixedThisRound.Clear();
        confusableVariants.Clear();
        lastPlanned = null;
        returnOffered = false;
        CurrentRide = HomeRide = 0;
    }

    private void Enqueue(Night night, AnomalyCategory? category, bool preferOpeningCue = false,
        bool avoidOpeningCue = false, bool avoidLure = false, bool avoidAdjacentCategories = false,
        AnomalyCategory? nextFixedCategory = null)
    {
        var candidates = new List<BeatDefinition>();
        foreach (var bank in new[] { firstNight, secondNight })
        foreach (var definition in bank)
        {
            if (definition == null || definition == lastPlanned || candidates.Contains(definition) ||
                confusableVariants.Contains(definition)) continue;
            if (category.HasValue ? definition.Category == category :
                Array.IndexOf(night.extensionPool, definition.Category) >= 0)
                candidates.Add(definition);
        }
        if (avoidAdjacentCategories && !category.HasValue)
        {
            if (lastPlanned != null && candidates.Exists(b => b.Category != lastPlanned.Category))
                candidates.RemoveAll(b => b.Category == lastPlanned.Category);
            if (nextFixedCategory.HasValue && candidates.Exists(b => b.Category != nextFixedCategory.Value))
                candidates.RemoveAll(b => b.Category == nextFixedCategory.Value);
        }
        if (preferOpeningCue && candidates.Exists(b => b.LureCueVisibleOnOpening))
            candidates.RemoveAll(b => !b.LureCueVisibleOnOpening);
        if (avoidOpeningCue && candidates.Exists(b => !b.LureCueVisibleOnOpening))
            candidates.RemoveAll(b => b.LureCueVisibleOnOpening);
        if (avoidLure && candidates.Exists(b => b.Category != AnomalyCategory.Lure))
            candidates.RemoveAll(b => b.Category == AnomalyCategory.Lure);
        if (!category.HasValue)
        {
            if (!candidates.Exists(b => !mixedThisRound.Contains(b.Category))) mixedThisRound.Clear();
            candidates.RemoveAll(b => mixedThisRound.Contains(b.Category));
            if (!avoidAdjacentCategories && lastPlanned != null && candidates.Exists(b => b.Category != lastPlanned.Category))
                candidates.RemoveAll(b => b.Category == lastPlanned.Category);
        }
        if (candidates.Count == 0) throw new InvalidOperationException("No encounter variants match the night plan.");
        lastPlanned = candidates[random.Next(candidates.Count)];
        if (!category.HasValue) mixedThisRound.Add(lastPlanned.Category);
        upcoming.Enqueue(lastPlanned);
    }

    private void OnDestroy() => ResetAttempt();
}
