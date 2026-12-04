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
        [Min(0f), Tooltip("抽選の相対的な重み。0なら候補から外す。全組0なら先頭の組を使う。")]
        public float weight = 1f;
        public BeatDefinition[] requiredVariants;
    }

    public const int LastNight = 4;
    [SerializeField] private bool playFullStory = true;
    // The two existing author banks are also the variant pool for every night.
    [SerializeField] private BeatDefinition[] firstNight;
    [SerializeField] private BeatDefinition[] secondNight;
    [SerializeField] private BeatDefinition[] otherHomes = Array.Empty<BeatDefinition>();
    [SerializeField] private BeatDefinition[] showcases = Array.Empty<BeatDefinition>();
    [SerializeField] private HomecomingExhibition exhibition;
    [SerializeField, Range(0, 1), Tooltip("2〜4夜で置き換え可能な偽8階がある挑戦に、見せ場を1回置く確率。")]
    private float showcaseChance = .5f;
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
            shortOrder = new[] { AnomalyCategory.Provocation, AnomalyCategory.Provocation, AnomalyCategory.Hijack },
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
    private int baseEncounterCount;
    private bool returnOffered;
    private bool usedLureFollowUp;
    private int intercomAnswers;
    private BeatDefinition[][] exhibitionPlan;

    public bool FullStory => enabled && playFullStory;
    internal HomecomingExhibition Exhibition =>
#if UNITY_EDITOR
        debugAnomaly == null &&
#endif
        HomecomingExhibition.Enabled ? exhibition : null;
    internal IReadOnlyList<BeatDefinition> ExhibitionEncounters => exhibitionPlan?[CurrentNight] ?? Array.Empty<BeatDefinition>();
    internal event Action ExhibitionAttemptStarted;
    public int CurrentNight { get; private set; }
    public bool HasFollowingNight =>
#if UNITY_EDITOR
        debugAnomaly == null &&
#endif
        CurrentNight < (Exhibition != null ? Exhibition.NightCount - 1 : LastNight);
    public int Attempt { get; private set; }
    public int CurrentRide { get; private set; }
    public int HomeRide { get; private set; }
    public int RemainingRides => Mathf.Max(0, HomeRide - CurrentRide);
    internal BeatDefinition NextEncounter => upcoming.Count == 0 ? null : upcoming.Peek();
    internal float NextEncounterTravelSeconds => upcoming.Count == 0 ? 0f : upcoming.Peek().TravelSeconds;
    // Entrapment interrupts the journey between floors. Its displayFloor is not a landing.
    internal int NextEncounterFloor => upcoming.Count == 0 || NextEncounterStopsDuringTravel ? 8 : upcoming.Peek().DisplayFloor;
    internal bool NextEncounterStopsDuringTravel => upcoming.Count != 0 && upcoming.Peek().Category == AnomalyCategory.Entrapment;
    internal WireCreakAnomaly NextWireCreak => upcoming.Count == 0 ? null : upcoming.Peek().WireCreak;
    internal bool IntroducesEntrapment => Attempt == 1 && CurrentRide == 1 &&
        nights[CurrentNight].firstEntrapment != null
#if UNITY_EDITOR
        && (debugAnomaly == null || debugAnomaly == nights[CurrentNight].firstEntrapment)
#endif
        ;
    private BeatDefinition DepartureDefinition =>
#if UNITY_EDITOR
        debugAnomaly != null ? (debugAnomaly.Category == AnomalyCategory.Overload ? debugAnomaly : null) :
#endif
        Exhibition == null ? nights[CurrentNight].firstDeparture : null;
    internal bool HasFirstDeparture => DepartureDefinition != null;
    internal int FirstRideFloor =>
#if UNITY_EDITOR
        debugAnomaly != null ? NextEncounterFloor :
#endif
        Exhibition != null ? NextEncounterFloor : 8;
#if UNITY_EDITOR
    private BeatDefinition debugAnomaly;

    internal BeatDefinition PreviewSelection { get; set; }
    private BeatDefinition previewAssigned, previewPrevious;
    private bool previewRideLocked;
    internal bool PreviewEncounterOnRide => previewAssigned != null || previewPrevious != null;

    // A recovery landing is prepared while the previous hijack still owns the car.
    // Lock its destination at the same point as its scenery, including a normal arrival.
    internal void PreparePreviewRide(bool recovered)
    {
        if (Exhibition == null || previewRideLocked) return;
        previewRideLocked = true;
        if (PreviewSelection == null) return;
        var plan = upcoming.ToArray();
        if (PreviewConflict(recovered, plan.Length > 1 ? plan[1] : null) != null) return;
        if (plan.Length == 0) HomeRide = CurrentRide + 2;
        upcoming.Clear();
        previewAssigned = PreviewSelection;
        PreviewSelection = null;
        upcoming.Enqueue(previewAssigned);
        for (int i = 1; i < plan.Length; i++) upcoming.Enqueue(plan[i]);
    }

    private string PreviewConflict(bool recovered, BeatDefinition following)
    {
        if (recovered && !PreviewSelection.CanOpenAtRecoveredLanding)
            return "暴走の復帰先には出せないため、次に出せる乗車まで保留";
        if (!BeatDefinition.CanFollow(PreviewSelection, following))
            return "後続の怪異が8階から始められないため、次に出せる乗車まで保留";
        return null;
    }

    internal List<BeatDefinition> PreviewSchedule(out string note)
    {
        var plan = new List<BeatDefinition>(upcoming);
        note = previewRideLocked ? "準備中の行き先は確定済み" : null;
        if (PreviewSelection == null) return plan;
        bool alreadyReturning = previewRideLocked && plan.Count == 0;
        int index = previewRideLocked && plan.Count > 0 ? 1 : 0;
        bool recovered = previewRideLocked ? plan.Count > 0 && plan[0].RecoversAtEight :
            previewPrevious != null && previewPrevious.RecoversAtEight;
        for (; index <= plan.Count; index++)
        {
            string conflict = PreviewConflict(recovered, index + 1 < plan.Count ? plan[index + 1] : null);
            if (conflict == null)
            {
                if (index == plan.Count) plan.Add(PreviewSelection);
                else plan[index] = PreviewSelection;
                break;
            }
            note = conflict;
            if (index < plan.Count) recovered = plan[index].RecoversAtEight;
        }
        if (alreadyReturning) plan.Insert(0, null);
        return plan;
    }

    internal void ConfigureAnomalyDebug(BeatDefinition definition, int night)
    {
        debugAnomaly = definition;
        RestoreNight(night);
    }
#endif
#if VIS_BENCHMARK || UNITY_EDITOR
    internal BeatDefinition BenchmarkOtherHome => Array.Find(otherHomes, IsOtherHomeCandidate);
    internal BeatDefinition BenchmarkShowcase(ShowcaseWorld world) =>
        Array.Find(showcases, b => IsShowcaseCandidate(b) && b.Showcase == world);
#endif

    internal void ResetStory()
    {
        exhibitionPlan = null;
        RestoreNight(0);
    }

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
#if UNITY_EDITOR
        if (debugAnomaly != null)
        {
            if (!HasFirstDeparture) upcoming.Enqueue(debugAnomaly);
            HomeRide = upcoming.Count + 1;
            return;
        }
#endif
        var exhibitionSettings = Exhibition;
        if (exhibitionSettings != null)
        {
            exhibitionPlan ??= new BeatDefinition[exhibitionSettings.NightCount][];
            exhibitionPlan[CurrentNight] = exhibitionSettings.DrawNight(random, CurrentNight, exhibitionPlan);
            foreach (var entry in ExhibitionEncounters) upcoming.Enqueue(entry);
            HomeRide = upcoming.Count + 1;
            ExhibitionAttemptStarted?.Invoke();
            return;
        }
        var night = nights[CurrentNight];
        HomeRide = random.Next(night.homeRideRange.x, night.homeRideRange.y + 1);
        var order = HomeRide == night.homeRideRange.y ? night.longOrder : night.shortOrder;
        int encounterCount = HomeRide - 1;
        baseEncounterCount = encounterCount;
        var required = night.firstEntrapment == null ? Array.Empty<BeatDefinition>() : DrawConfusablePair(night);
        confusableVariants.UnionWith(required);
        var otherHomeCandidates = CurrentNight >= 2 ? Array.FindAll(otherHomes, IsOtherHomeCandidate) : Array.Empty<BeatDefinition>();
        bool includeOtherHome = otherHomeCandidates.Length != 0 && RollOtherHome(night, required);
        // Keep the physical arrival count. For a selected mixed night, draw a legal
        // arrangement around its introductions, confusable pair and marked false floor.
        // A custom Inspector composition may have no legal slot at all.
        for (int draw = 0; ; draw++)
        {
            PlanEncounters(night, order, encounterCount, required);
            if (night.firstEntrapment == null || HasSeparatedFamilies())
            {
                if (!includeOtherHome || TryPlaceOtherHome(night, otherHomeCandidates) || CurrentNight == 2 || draw >= 63) break;
            }
            else if (draw >= 63)
            {
                // A custom Inspector configuration may make separation impossible.
                break;
            }
            upcoming.Clear();
            mixedThisRound.Clear();
            lastPlanned = null;
        }
        HomeRide = upcoming.Count + 1;
        baseEncounterCount = upcoming.Count;
        PlaceShowcase();
        OrderRecoveryLandings(night);
    }

    private void OrderRecoveryLandings(Night night, bool keepNext = false, int newEncounters = 0)
    {
        var drawn = upcoming.ToArray();
        if (Array.FindIndex(drawn, beat => beat.RecoversAtEight) < 0) return;
        bool valid = true;
        for (int i = 1; i < drawn.Length; i++)
            valid &= BeatDefinition.CanFollow(drawn[i - 1], drawn[i]);
        if (valid) return;

        var ordered = new BeatDefinition[drawn.Length];
        var used = new bool[drawn.Length];
        int firstRide = CurrentRide == 0 ? 1 : CurrentRide + (returnOffered ? 1 : 0);
        int baseSlots = Mathf.Clamp(baseEncounterCount - firstRide + 1, 0, drawn.Length);
        bool keepMarkedArrival = night.lureFollowUp != null &&
            Array.FindIndex(drawn, 0, baseSlots, beat => beat.LureCueVisibleOnOpening) >= 0;
        if (keepNext)
        {
            ordered[0] = drawn[0];
            used[0] = true;
        }
        int start = keepNext ? 1 : 0;
        bool retargetingRecovery = false;
        bool preserveBase = true;
        bool arranged = TryKeepOrRetarget();
        if (!arranged && (keepMarkedArrival || confusableVariants.Count > 0))
        {
            // The penalty can move an existing encounter past the original
            // return. Keep that encounter in the draw when its old slot is lost.
            preserveBase = false;
            arranged = TryKeepOrRetarget();
        }
        if (!arranged)
        {
            // If there are more recoveries than landing slots even after
            // reordering, the contradicting extra ride needs a false landing.
            for (int i = drawn.Length - 1; i >= Mathf.Max(start, drawn.Length - newEncounters); i--)
            {
                if (drawn[i].CanOpenAtRecoveredLanding) continue;
                var substitute = Array.Find(firstNight, b => b != null && b.CanOpenAtRecoveredLanding && b != lastPlanned)
                    ?? Array.Find(secondNight, b => b != null && b.CanOpenAtRecoveredLanding && b != lastPlanned)
                    ?? Array.Find(firstNight, b => b != null && b.CanOpenAtRecoveredLanding);
                if (substitute == null) break;
                drawn[i] = substitute;
                if (TryOrder())
                {
                    SaveOrder();
                    return;
                }
            }
            Debug.LogWarning("The night plan cannot open at every recovered landing. Keeping the drawn order.", this);
            return;
        }
        SaveOrder();

        bool TryKeepOrRetarget()
        {
            if (TryOrder()) return true;
            if (!keepNext || !drawn[0].RecoversAtEight) return false;
            // A penalty can put a different eighth-floor encounter before
            // an impending recovery. The journey still approaches floor 8.
            start = 0;
            used[0] = false;
            retargetingRecovery = true;
            if (TryOrder()) return true;
            start = 1;
            ordered[0] = drawn[0];
            used[0] = true;
            retargetingRecovery = false;
            return false;
        }

        bool TryOrder() => Place(start, separateFamilies: true, separateVariants: true) ||
            Place(start, separateFamilies: false, separateVariants: true) ||
            Place(start, separateFamilies: false, separateVariants: false);

        void SaveOrder()
        {
            upcoming.Clear();
            foreach (var beat in ordered) upcoming.Enqueue(beat);
            lastPlanned = ordered[ordered.Length - 1];
        }

        bool Place(int index, bool separateFamilies, bool separateVariants)
        {
            if (preserveBase && index == baseSlots && keepMarkedArrival &&
                Array.FindIndex(ordered, 0, baseSlots, beat => beat.LureCueVisibleOnOpening) < 0)
                return false;
            if (index == drawn.Length) return true;
            var previous = index == 0 ? null : ordered[index - 1];
            int recoveries = previous?.RecoversAtEight == true ? 1 : 0;
            int falseLandings = 0;
            for (int i = start; i < drawn.Length; i++)
            {
                if (used[i]) continue;
                if (drawn[i].RecoversAtEight) recoveries++;
                if (drawn[i].CanOpenAtRecoveredLanding) falseLandings++;
            }
            if (recoveries > falseLandings + 1) return false;

            int ride = firstRide + index;
            var tried = new HashSet<BeatDefinition>();
            for (int i = start; i < drawn.Length; i++)
            {
                var beat = drawn[i];
                if (used[i] || !tried.Add(beat) || !BeatDefinition.CanFollow(previous, beat)) continue;
                if (separateVariants && beat == previous) continue;
                if (index == 0 && retargetingRecovery &&
                    (beat.DisplayFloor != 8 || beat.Category == AnomalyCategory.Entrapment || beat.WireCreak != null))
                    continue;
                if (beat == night.firstEntrapment && ride != 1 ||
                    beat == night.laterEntrapment && (ride <= (baseEncounterCount + 1) / 2 || ride > baseEncounterCount) ||
                    preserveBase && ride > baseEncounterCount && confusableVariants.Contains(beat) &&
                        !(retargetingRecovery && beat == drawn[0]) ||
                    beat.WireCreak != null && ride != 2 ||
                    ride == 1 && night.firstDeparture != null && beat.LureCueVisibleOnOpening ||
                    beat.IsOtherHome && (ride <= 1 || ride > baseEncounterCount)) continue;
                if (separateFamilies && previous != null && previous.Category == beat.Category &&
                    (night.firstEntrapment != null || previous.IsOtherHome || beat.IsOtherHome)) continue;

                used[i] = true;
                ordered[index] = beat;
                if (Place(index + 1, separateFamilies, separateVariants)) return true;
                used[i] = false;
            }
            return false;
        }
    }

    private void PlaceShowcase()
    {
        if (CurrentNight < 2) return;
        var candidates = Array.FindAll(showcases, IsShowcaseCandidate);
        if (candidates.Length == 0 || random.NextDouble() >= showcaseChance) return;
        var plan = upcoming.ToArray();
        var slots = new List<int>();
        for (int i = 0; i < plan.Length; i++)
        {
            var beat = plan[i];
            if (beat.Category == AnomalyCategory.Lure && !beat.IsOtherHome && !confusableVariants.Contains(beat) &&
                (nights[CurrentNight].firstDeparture == null || i > 0))
                slots.Add(i);
        }
        if (slots.Count == 0) return;
        plan[slots[random.Next(slots.Count)]] = candidates[random.Next(candidates.Length)];
        upcoming.Clear();
        foreach (var beat in plan) upcoming.Enqueue(beat);
        lastPlanned = plan[plan.Length - 1];
    }

    private static bool IsShowcaseCandidate(BeatDefinition beat) => beat != null && beat.Showcase != ShowcaseWorld.None;

    private static bool IsOtherHomeCandidate(BeatDefinition beat) => beat != null && beat.IsOtherHome;

    private bool HasSeparatedFamilies()
    {
        AnomalyCategory? previous = null;
        foreach (var beat in upcoming)
        {
            if (beat.Category == previous) return false;
            previous = beat.Category;
        }
        return true;
    }

    private BeatDefinition[] DrawConfusablePair(Night night)
    {
        if (night.confusablePairs.Length == 0) return Array.Empty<BeatDefinition>();
        double total = 0;
        foreach (var pair in night.confusablePairs) total += Mathf.Max(0f, pair.weight);
        double ticket = random.NextDouble() * total;
        foreach (var pair in night.confusablePairs)
        {
            ticket -= Mathf.Max(0f, pair.weight);
            if (ticket < 0) return pair.requiredVariants;
        }
        return night.confusablePairs[0].requiredVariants;
    }

    private bool RollOtherHome(Night night, BeatDefinition[] required)
    {
        if (CurrentNight != 2)
        {
            if (night.firstEntrapment == null) return random.NextDouble() < night.otherHomeChance;
            // Distribute the chance over ride counts with room for both the marked
            // false floor and the other home, without redrawing the chosen pair.
            var mandatory = new HashSet<BeatDefinition>(required) { night.firstEntrapment, night.laterEntrapment };
            int minimum = mandatory.Count + (night.lureFollowUp == null ? 0 : 1) + 2;
            int eligibleCounts = night.homeRideRange.y - Mathf.Max(minimum, night.homeRideRange.x) + 1;
            int totalCounts = night.homeRideRange.y - night.homeRideRange.x + 1;
            return HomeRide >= minimum && random.NextDouble() < night.otherHomeChance * totalCounts / eligibleCounts;
        }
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

    private void PlanEncounters(Night night, AnomalyCategory[] order, int encounterCount, BeatDefinition[] required)
    {
        if (night.firstEntrapment != null)
        {
            PlanEntrapmentNight(night, encounterCount, required);
            return;
        }
        // The entrance incident and the first arrival belong to the same ride.
        int firstLureSlot = night.firstDeparture != null ? 1 : 0;
        int lureSlot = order is { Length: > 0 } || night.lureFollowUp == null ||
            firstLureSlot >= encounterCount ? -1 : random.Next(firstLureSlot, encounterCount);
        for (int i = 0; i < encounterCount; i++)
        {
            var category = order != null && i < order.Length ? order[i] : (AnomalyCategory?)null;
            Enqueue(night, category, preferOpeningCue: i == lureSlot, avoidOpeningCue: lureSlot > i || CurrentNight == 1 && i == 0,
                avoidLure: lureSlot == i + 1);
        }
    }

    private bool TryPlaceOtherHome(Night night, BeatDefinition[] candidates)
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
        plan[slots[random.Next(slots.Count)]] = candidates[random.Next(candidates.Length)];
        upcoming.Clear();
        foreach (var beat in plan) upcoming.Enqueue(beat);
        lastPlanned = plan[plan.Length - 1];
        return true;
    }

    internal void BeginRide() => CurrentRide++;

    internal BeatDefinition TakeEncounter()
    {
#if UNITY_EDITOR
        if (Exhibition != null)
        {
            previewPrevious = NextEncounter;
            previewRideLocked = false;
            previewAssigned = null;
        }
#endif
        return upcoming.Count == 0 ? null : GetRunCopy(upcoming.Dequeue());
    }

    internal BeatDefinition FirstDeparture() => GetRunCopy(DepartureDefinition);

    internal BeatDefinition GetLureFollowUp(BeatDefinition lure)
    {
#if UNITY_EDITOR
        if (debugAnomaly != null) return null;
#endif
        if (Exhibition != null) return null;
        var definition = nights[CurrentNight].lureFollowUp;
        return !usedLureFollowUp && definition != null && lure.LureCueVisibleOnOpening ? GetRunCopy(definition) : null;
    }

    internal void UseLureFollowUp() => usedLureFollowUp = true;

    internal int RegisterIntercomAnswer()
    {
        intercomAnswers = Mathf.Min(intercomAnswers + 1, 3);
        return intercomAnswers - 1;
    }

    private void PlanEntrapmentNight(Night night, int encounterCount, BeatDefinition[] required)
    {
        // The two entrapments have fixed roles. Pair data supplies the companion
        // variants for this attempt. The ordinary draw never inserts those again.
        var fixedBeats = new BeatDefinition[encounterCount];
        fixedBeats[0] = night.firstEntrapment;
        fixedBeats[random.Next((encounterCount + 1) / 2, encounterCount)] = night.laterEntrapment;
        // Only this ride is guaranteed to start below 8, resuming the first stop.
        var wire = Array.Find(required, definition => definition.WireCreak != null);
        if (wire != null) fixedBeats[1] = wire;
        var freeSlots = new List<int>();
        for (int i = 1; i < fixedBeats.Length; i++)
            if (fixedBeats[i] == null) freeSlots.Add(i);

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
#if UNITY_EDITOR
        if (debugAnomaly != null) return;
#endif
        if (CurrentNight == 0 || Exhibition != null) return;
        HomeRide += rides;
        // At an already-open true arrival, that ride has been used. Only the
        // newly inserted rides strictly before the next true arrival get encounters.
        int desired = returnOffered ? HomeRide - CurrentRide - 1 : upcoming.Count + rides;
        var night = nights[CurrentNight];
        int previousCount = upcoming.Count;
        bool keepNext = CurrentRide > 0 && !returnOffered && upcoming.Count > 0;
        while (upcoming.Count < desired)
        {
            if (!Enqueue(night, null, avoidAdjacentCategories: night.firstEntrapment != null || lastPlanned?.IsOtherHome == true))
            {
                HomeRide -= desired - upcoming.Count;
                break;
            }
        }
        OrderRecoveryLandings(night, keepNext, upcoming.Count - previousCount);
    }

    internal void OfferReturn() => returnOffered = true;
    internal void LeaveReturn() => returnOffered = false;

    internal void ResetAttempt()
    {
#if UNITY_EDITOR
        // Death before the prepared encounter appears should keep the reservation.
        PreviewSelection ??= previewAssigned;
        previewAssigned = previewPrevious = null;
        previewRideLocked = false;
#endif
        foreach (var copy in copies.Values) if (copy != null) Destroy(copy);
        copies.Clear();
        upcoming.Clear();
        mixedThisRound.Clear();
        confusableVariants.Clear();
        lastPlanned = null;
        baseEncounterCount = 0;
        returnOffered = false;
        CurrentRide = HomeRide = 0;
    }

    private bool Enqueue(Night night, AnomalyCategory? category, bool preferOpeningCue = false,
        bool avoidOpeningCue = false, bool avoidLure = false, bool avoidAdjacentCategories = false,
        AnomalyCategory? nextFixedCategory = null)
    {
        var candidates = new List<BeatDefinition>();
        var banks = new[] { firstNight, secondNight };
        AddCandidates(category, allowRepeat: false);
        if (candidates.Count == 0) AddCandidates(category, allowRepeat: true);
        if (candidates.Count == 0)
        {
            Debug.LogWarning($"Night {CurrentNight}: no available variants for {category?.ToString() ?? "the extension pool"}. Checking the night banks.", this);
            AddCandidates(category, allowRepeat: true, allowConfusable: true);
            if (candidates.Count == 0 && category.HasValue)
                AddCandidates(null, allowRepeat: true, allowConfusable: true);
            if (candidates.Count == 0) return false;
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
        lastPlanned = candidates[random.Next(candidates.Count)];
        if (!category.HasValue) mixedThisRound.Add(lastPlanned.Category);
        upcoming.Enqueue(lastPlanned);
        return true;

        void AddCandidates(AnomalyCategory? family, bool allowRepeat, bool allowConfusable = false)
        {
            foreach (var bank in banks)
            {
                if (bank == null) continue;
                foreach (var definition in bank)
                {
                    if (definition == null || !allowRepeat && definition == lastPlanned || candidates.Contains(definition) ||
                        !allowConfusable && confusableVariants.Contains(definition)) continue;
                    if (family.HasValue ? definition.Category == family :
                        night.extensionPool != null && Array.IndexOf(night.extensionPool, definition.Category) >= 0)
                        candidates.Add(definition);
                }
            }
        }
    }

    private void OnDestroy() => ResetAttempt();
}
