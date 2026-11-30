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
    }

    public const int LastNight = 4;
    [SerializeField] private bool playFullStory = true;
    // The two existing author banks are also the variant pool for every night.
    [SerializeField] private BeatDefinition[] firstNight;
    [SerializeField] private BeatDefinition[] secondNight;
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
    // Keep the draw independent of visual jitter and Editor tooling.
    private readonly System.Random random = new System.Random();
    private BeatDefinition lastPlanned;
    private bool returnOffered;
    private bool usedLureFollowUp;

    public bool FullStory => enabled && playFullStory;
    public int CurrentNight { get; private set; }
    public bool HasFollowingNight => CurrentNight < LastNight;
    public int Attempt { get; private set; }
    public int CurrentRide { get; private set; }
    public int HomeRide { get; private set; }
    public int RemainingRides => Mathf.Max(0, HomeRide - CurrentRide);
    internal float NextEncounterTravelSeconds => upcoming.Count == 0 ? 0f : upcoming.Peek().TravelSeconds;
    internal bool HasFirstDeparture => nights[CurrentNight].firstDeparture != null;

    internal void ResetStory() => RestoreNight(0);
    internal void RestoreNight(int night)
    {
        if (night < 0 || night > LastNight) throw new ArgumentOutOfRangeException(nameof(night));
        ResetAttempt();
        CurrentNight = night;
        Attempt = 0;
        usedLureFollowUp = false;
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
        while (upcoming.Count < desired) Enqueue(nights[CurrentNight], null);
    }

    internal void OfferReturn() => returnOffered = true;
    internal void LeaveReturn() => returnOffered = false;

    internal void ResetAttempt()
    {
        foreach (var copy in copies.Values) if (copy != null) Destroy(copy);
        copies.Clear();
        upcoming.Clear();
        mixedThisRound.Clear();
        lastPlanned = null;
        returnOffered = false;
        CurrentRide = HomeRide = 0;
    }

    private void Enqueue(Night night, AnomalyCategory? category, bool preferOpeningCue = false,
        bool avoidOpeningCue = false, bool avoidLure = false)
    {
        var candidates = new List<BeatDefinition>();
        foreach (var bank in new[] { firstNight, secondNight })
        foreach (var definition in bank)
        {
            if (definition == null || definition == lastPlanned || candidates.Contains(definition)) continue;
            if (category.HasValue ? definition.Category == category :
                Array.IndexOf(night.extensionPool, definition.Category) >= 0)
                candidates.Add(definition);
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
            if (lastPlanned != null && candidates.Exists(b => b.Category != lastPlanned.Category))
                candidates.RemoveAll(b => b.Category == lastPlanned.Category);
        }
        if (candidates.Count == 0) throw new InvalidOperationException("No encounter variants match the night plan.");
        lastPlanned = candidates[random.Next(candidates.Count)];
        if (!category.HasValue) mixedThisRound.Add(lastPlanned.Category);
        upcoming.Enqueue(lastPlanned);
    }

    private void OnDestroy() => ResetAttempt();
}
