using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.GameFlow.ProceduralLevel;

namespace Game.GameFlow
{
    public readonly struct EnemyCompositionProfile
    {
        public EnemyCompositionProfile(
            string id,
            NormalEnemyEncounterBand band,
            bool isStationary,
            bool canFireProjectile)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("A stable enemy ID is required.", nameof(id));
            }

            if (band != NormalEnemyEncounterBand.Early
                && band != NormalEnemyEncounterBand.Mid
                && band != NormalEnemyEncounterBand.Late)
            {
                throw new ArgumentOutOfRangeException(nameof(band), band, null);
            }

            Id = id;
            Band = band;
            IsStationary = isStationary;
            CanFireProjectile = canFireProjectile;
        }

        public string Id { get; }
        public NormalEnemyEncounterBand Band { get; }
        public bool IsStationary { get; }
        public bool CanFireProjectile { get; }
    }

    public sealed class EnemyWaveComposition
    {
        public EnemyWaveComposition(IReadOnlyList<EnemyCompositionProfile> enemies)
        {
            if (enemies == null)
            {
                throw new ArgumentNullException(nameof(enemies));
            }

            var copy = new EnemyCompositionProfile[enemies.Count];
            for (int index = 0; index < copy.Length; index++)
            {
                copy[index] = enemies[index];
            }

            Enemies = new ReadOnlyCollection<EnemyCompositionProfile>(copy);
        }

        public IReadOnlyList<EnemyCompositionProfile> Enemies { get; }
    }

    public static class EnemyWaveCompositionPolicy
    {
        private const int MaximumSearchNodes = 25000;

        public static IReadOnlyList<EnemyWaveComposition> ComposeEncounter(
            IReadOnlyList<EnemyCompositionProfile> profiles,
            NormalEnemyEncounterBand encounterBand,
            IReadOnlyList<int> waveEnemyCounts,
            IReadOnlyList<ulong> waveSeeds,
            NormalEnemyEncounterTuning tuning)
        {
            if (profiles == null)
            {
                throw new ArgumentNullException(nameof(profiles));
            }

            NormalEnemyEncounterPolicy.GetEligibleBands(encounterBand);
            if (waveEnemyCounts == null || waveEnemyCounts.Count == 0)
            {
                throw new ArgumentException("At least one wave is required.", nameof(waveEnemyCounts));
            }

            if (waveSeeds == null || waveSeeds.Count != waveEnemyCounts.Count)
            {
                throw new ArgumentException("Each wave requires one composition seed.", nameof(waveSeeds));
            }

            if (tuning == null)
            {
                throw new ArgumentNullException(nameof(tuning));
            }

            Dictionary<NormalEnemyEncounterBand, List<EnemyCompositionProfile>> pools =
                NormalizePools(profiles, encounterBand);
            var fairness = new Dictionary<NormalEnemyEncounterBand, PoolFairnessState>();
            foreach (NormalEnemyEncounterBand band in pools.Keys)
            {
                fairness.Add(band, new PoolFairnessState());
            }

            var result = new List<EnemyWaveComposition>(waveEnemyCounts.Count);
            IReadOnlyList<EnemyCompositionProfile> previousWave = null;
            for (int waveIndex = 0; waveIndex < waveEnemyCounts.Count; waveIndex++)
            {
                int waveSize = waveEnemyCounts[waveIndex];
                if (waveSize <= 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(waveEnemyCounts));
                }

                NormalEnemyEncounterBand[] bands = CreateSlotBands(
                    encounterBand,
                    waveSize,
                    waveSeeds[waveIndex],
                    tuning);
                ValidateWaveFeasibility(pools, bands, waveSize, tuning, waveIndex);
                var selected = new List<EnemyCompositionProfile>(waveSize);
                var searchBudget = new SearchBudget(MaximumSearchNodes);
                bool composed = TrySelectWave(
                    pools,
                    bands,
                    waveSeeds[waveIndex],
                    tuning,
                    slotIndex: 0,
                    fairness,
                    selected,
                    previousWave,
                    searchBudget);
                if (!composed)
                {
                    string reason = searchBudget.IsExhausted
                        ? $"bounded deterministic search exhausted {MaximumSearchNodes} nodes"
                        : "the candidate pools cannot satisfy projectile, diversity, stationary, and upper-pool constraints";
                    throw new InvalidOperationException(
                        $"enemy-wave-composition-impossible: band={encounterBand}; wave={waveIndex}; {reason}.");
                }

                result.Add(new EnemyWaveComposition(selected));
                previousWave = selected;
            }

            return new ReadOnlyCollection<EnemyWaveComposition>(result);
        }

        private static bool TrySelectWave(
            IReadOnlyDictionary<NormalEnemyEncounterBand, List<EnemyCompositionProfile>> pools,
            IReadOnlyList<NormalEnemyEncounterBand> slotBands,
            ulong waveSeed,
            NormalEnemyEncounterTuning tuning,
            int slotIndex,
            Dictionary<NormalEnemyEncounterBand, PoolFairnessState> fairness,
            List<EnemyCompositionProfile> selected,
            IReadOnlyList<EnemyCompositionProfile> previousWave,
            SearchBudget searchBudget)
        {
            if (!searchBudget.TryConsume())
            {
                return false;
            }

            if (slotIndex >= slotBands.Count)
            {
                return SatisfiesWave(selected, tuning);
            }

            NormalEnemyEncounterBand band = slotBands[slotIndex];
            List<EnemyCompositionProfile> pool = pools[band];
            PoolFairnessState currentFairness = fairness[band];
            Dictionary<NormalEnemyEncounterBand, PoolFairnessSnapshot> entrySnapshot =
                CaptureFairness(fairness);
            Dictionary<NormalEnemyEncounterBand, PoolFairnessSnapshot> branchSnapshot =
                CaptureFairness(fairness);

            List<EnemyCompositionProfile> candidates = GetOrderedCandidates(
                pool,
                currentFairness,
                waveSeed,
                slotIndex,
                selected,
                previousWave);
            int stationaryCap = slotBands.Count / tuning.StationaryCapDivisor;
            int currentStationary = CountStationary(selected);

            for (int candidateIndex = 0; candidateIndex < candidates.Count; candidateIndex++)
            {
                RestoreFairness(fairness, branchSnapshot);
                currentFairness = fairness[band];
                EnemyCompositionProfile candidate = candidates[candidateIndex];
                if (candidate.IsStationary && currentStationary >= stationaryCap)
                {
                    continue;
                }

                currentFairness.RecordUse(candidate.Id);
                selected.Add(candidate);

                if (CanStillSatisfyWave(
                        selected,
                        slotBands.Count,
                        tuning)
                    && TrySelectWave(
                        pools,
                        slotBands,
                        waveSeed,
                        tuning,
                        slotIndex + 1,
                        fairness,
                        selected,
                        previousWave,
                        searchBudget))
                {
                    return true;
                }

                selected.RemoveAt(selected.Count - 1);
                if (searchBudget.IsExhausted)
                {
                    break;
                }
            }

            RestoreFairness(fairness, entrySnapshot);

            return false;
        }

        private static Dictionary<NormalEnemyEncounterBand, PoolFairnessSnapshot> CaptureFairness(
            IReadOnlyDictionary<NormalEnemyEncounterBand, PoolFairnessState> fairness)
        {
            var snapshot = new Dictionary<NormalEnemyEncounterBand, PoolFairnessSnapshot>();
            foreach (KeyValuePair<NormalEnemyEncounterBand, PoolFairnessState> pair in fairness)
            {
                snapshot.Add(pair.Key, pair.Value.Capture());
            }

            return snapshot;
        }

        private static void RestoreFairness(
            IReadOnlyDictionary<NormalEnemyEncounterBand, PoolFairnessState> fairness,
            IReadOnlyDictionary<NormalEnemyEncounterBand, PoolFairnessSnapshot> snapshot)
        {
            foreach (KeyValuePair<NormalEnemyEncounterBand, PoolFairnessState> pair in fairness)
            {
                pair.Value.Restore(snapshot[pair.Key]);
            }
        }

        private static Dictionary<NormalEnemyEncounterBand, List<EnemyCompositionProfile>> NormalizePools(
            IReadOnlyList<EnemyCompositionProfile> profiles,
            NormalEnemyEncounterBand encounterBand)
        {
            var result = new Dictionary<NormalEnemyEncounterBand, List<EnemyCompositionProfile>>
            {
                { NormalEnemyEncounterBand.Early, new List<EnemyCompositionProfile>() },
                { NormalEnemyEncounterBand.Mid, new List<EnemyCompositionProfile>() },
                { NormalEnemyEncounterBand.Late, new List<EnemyCompositionProfile>() }
            };
            var ids = new HashSet<string>(StringComparer.Ordinal);
            NormalEnemyEncounterBand eligible =
                NormalEnemyEncounterPolicy.GetEligibleBands(encounterBand);
            for (int index = 0; index < profiles.Count; index++)
            {
                EnemyCompositionProfile profile = profiles[index];
                if (string.IsNullOrWhiteSpace(profile.Id)
                    || (profile.Band != NormalEnemyEncounterBand.Early
                        && profile.Band != NormalEnemyEncounterBand.Mid
                        && profile.Band != NormalEnemyEncounterBand.Late))
                {
                    throw new ArgumentException($"profiles[{index}] is invalid.", nameof(profiles));
                }

                if (!ids.Add(profile.Id))
                {
                    throw new ArgumentException($"Duplicate stable enemy ID '{profile.Id}'.", nameof(profiles));
                }

                if ((eligible & profile.Band) != 0)
                {
                    result[profile.Band].Add(profile);
                }
            }

            foreach (List<EnemyCompositionProfile> pool in result.Values)
            {
                pool.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));
            }

            return result;
        }

        private static NormalEnemyEncounterBand[] CreateSlotBands(
            NormalEnemyEncounterBand encounterBand,
            int waveSize,
            ulong seed,
            NormalEnemyEncounterTuning tuning)
        {
            int midCount = 0;
            int lateCount = 0;
            if (encounterBand == NormalEnemyEncounterBand.Mid)
            {
                midCount = Math.Max(
                    tuning.MidUpperPoolMinimum,
                    (int)Math.Floor(waveSize * tuning.MidUpperPoolRatio));
            }
            else if (encounterBand == NormalEnemyEncounterBand.Late)
            {
                int upperCount = waveSize <= tuning.LateSmallWaveThreshold
                    ? tuning.SmallWaveUpperPoolMinimum
                    : Math.Max(
                        tuning.LateUpperPoolMinimum,
                        (int)Math.Floor(waveSize * tuning.LateUpperPoolRatio));
                lateCount = (upperCount + 1) / 2;
                midCount = upperCount / 2;
            }

            if (midCount + lateCount > waveSize)
            {
                throw new InvalidOperationException(
                    $"enemy-wave-composition-impossible: upper pool quota exceeds wave size {waveSize}.");
            }

            var bands = new NormalEnemyEncounterBand[waveSize];
            int cursor = 0;
            for (; cursor < lateCount; cursor++)
            {
                bands[cursor] = NormalEnemyEncounterBand.Late;
            }

            for (int end = cursor + midCount; cursor < end; cursor++)
            {
                bands[cursor] = NormalEnemyEncounterBand.Mid;
            }

            for (; cursor < bands.Length; cursor++)
            {
                bands[cursor] = NormalEnemyEncounterBand.Early;
            }

            Array.Sort(
                bands,
                (left, right) => DeterministicSeedDeriver.Mix64(seed ^ (ulong)left)
                    .CompareTo(DeterministicSeedDeriver.Mix64(seed ^ (ulong)right)));
            return bands;
        }

        private static void ValidateWaveFeasibility(
            IReadOnlyDictionary<NormalEnemyEncounterBand, List<EnemyCompositionProfile>> pools,
            IReadOnlyList<NormalEnemyEncounterBand> bands,
            int waveSize,
            NormalEnemyEncounterTuning tuning,
            int waveIndex)
        {
            var neededBands = new HashSet<NormalEnemyEncounterBand>();
            bool hasProjectile = false;
            int minimumStationary = 0;
            int maximumDistinct = 0;
            foreach (NormalEnemyEncounterBand band in bands)
            {
                neededBands.Add(band);
            }

            foreach (NormalEnemyEncounterBand band in neededBands)
            {
                List<EnemyCompositionProfile> pool = pools[band];
                if (pool.Count == 0)
                {
                    throw Impossible(waveIndex, $"required {band} pool is empty");
                }

                int requiredCount = CountBand(bands, band);
                bool hasMobile = false;
                maximumDistinct += Math.Min(requiredCount, pool.Count);
                for (int index = 0; index < pool.Count; index++)
                {
                    hasProjectile |= pool[index].CanFireProjectile;
                    hasMobile |= !pool[index].IsStationary;
                }

                if (!hasMobile)
                {
                    minimumStationary += requiredCount;
                }
            }

            if (!hasProjectile)
            {
                throw Impossible(waveIndex, "no requested pool contains a projectile-capable enemy");
            }

            if (maximumDistinct < tuning.GetMinimumDistinctTypes(waveSize))
            {
                throw Impossible(waveIndex, "the requested pools cannot satisfy diversity");
            }

            if (minimumStationary > waveSize / tuning.StationaryCapDivisor)
            {
                throw Impossible(waveIndex, "the stationary minimum exceeds the wave cap");
            }
        }

        private static List<EnemyCompositionProfile> GetOrderedCandidates(
            IReadOnlyList<EnemyCompositionProfile> pool,
            PoolFairnessState fairness,
            ulong waveSeed,
            int slotIndex,
            IReadOnlyList<EnemyCompositionProfile> selected,
            IReadOnlyList<EnemyCompositionProfile> previousWave)
        {
            var result = new List<EnemyCompositionProfile>(pool);

            var selectedIds = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < selected.Count; index++)
            {
                selectedIds.Add(selected[index].Id);
            }
            var previousIds = new HashSet<string>(StringComparer.Ordinal);
            if (previousWave != null)
            {
                for (int index = 0; index < previousWave.Count; index++)
                {
                    previousIds.Add(previousWave[index].Id);
                }
            }

            result.Sort((left, right) =>
            {
                int usageOrder = fairness.UsageCount(left.Id).CompareTo(fairness.UsageCount(right.Id));
                if (usageOrder != 0)
                {
                    return usageOrder;
                }

                int previousWaveOrder = previousIds.Contains(left.Id)
                    .CompareTo(previousIds.Contains(right.Id));
                if (previousWaveOrder != 0)
                {
                    return previousWaveOrder;
                }

                int diversityOrder = (!selectedIds.Contains(right.Id) ? 1 : 0)
                    .CompareTo(!selectedIds.Contains(left.Id) ? 1 : 0);
                if (diversityOrder != 0)
                {
                    return diversityOrder;
                }

                ulong leftRank = DeterministicSeedDeriver.DeriveCandidateRank(
                    waveSeed ^ unchecked((ulong)(uint)slotIndex),
                    left.Id,
                    fairness.UsageCount(left.Id));
                ulong rightRank = DeterministicSeedDeriver.DeriveCandidateRank(
                    waveSeed ^ unchecked((ulong)(uint)slotIndex),
                    right.Id,
                    fairness.UsageCount(right.Id));
                int rankOrder = leftRank.CompareTo(rightRank);
                return rankOrder != 0 ? rankOrder : string.CompareOrdinal(left.Id, right.Id);
            });
            return result;
        }

        private static bool CanStillSatisfyWave(
            IReadOnlyList<EnemyCompositionProfile> selected,
            int waveSize,
            NormalEnemyEncounterTuning tuning)
        {
            int remaining = waveSize - selected.Count;
            int distinct = CountDistinct(selected);
            if (distinct + remaining < tuning.GetMinimumDistinctTypes(waveSize))
            {
                return false;
            }

            return ContainsProjectile(selected) || remaining > 0;
        }

        private static bool SatisfiesWave(
            IReadOnlyList<EnemyCompositionProfile> selected,
            NormalEnemyEncounterTuning tuning)
        {
            return ContainsProjectile(selected)
                && CountDistinct(selected) >= tuning.GetMinimumDistinctTypes(selected.Count)
                && CountStationary(selected) <= selected.Count / tuning.StationaryCapDivisor;
        }

        private static int CountDistinct(IReadOnlyList<EnemyCompositionProfile> profiles)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < profiles.Count; index++)
            {
                ids.Add(profiles[index].Id);
            }

            return ids.Count;
        }

        private static int CountStationary(IReadOnlyList<EnemyCompositionProfile> profiles)
        {
            int count = 0;
            for (int index = 0; index < profiles.Count; index++)
            {
                count += profiles[index].IsStationary ? 1 : 0;
            }

            return count;
        }

        private static bool ContainsProjectile(IReadOnlyList<EnemyCompositionProfile> profiles)
        {
            for (int index = 0; index < profiles.Count; index++)
            {
                if (profiles[index].CanFireProjectile)
                {
                    return true;
                }
            }

            return false;
        }

        private static int CountBand(
            IReadOnlyList<NormalEnemyEncounterBand> bands,
            NormalEnemyEncounterBand expected)
        {
            int count = 0;
            for (int index = 0; index < bands.Count; index++)
            {
                count += bands[index] == expected ? 1 : 0;
            }

            return count;
        }

        private static InvalidOperationException Impossible(int waveIndex, string reason)
        {
            return new InvalidOperationException(
                $"enemy-wave-composition-impossible: wave={waveIndex}; reason={reason}.");
        }

        private sealed class PoolFairnessState
        {
            private readonly Dictionary<string, int> _usageCounts =
                new Dictionary<string, int>(StringComparer.Ordinal);

            public int UsageCount(string id)
            {
                return _usageCounts.TryGetValue(id, out int count) ? count : 0;
            }

            public void RecordUse(string id)
            {
                _usageCounts[id] = UsageCount(id) + 1;
            }

            public PoolFairnessSnapshot Capture()
            {
                var ids = new string[_usageCounts.Count];
                var counts = new int[_usageCounts.Count];
                int index = 0;
                foreach (KeyValuePair<string, int> pair in _usageCounts)
                {
                    ids[index] = pair.Key;
                    counts[index] = pair.Value;
                    index++;
                }
                return new PoolFairnessSnapshot(ids, counts);
            }

            public void Restore(PoolFairnessSnapshot snapshot)
            {
                _usageCounts.Clear();
                for (int index = 0; index < snapshot.Ids.Length; index++)
                {
                    _usageCounts.Add(snapshot.Ids[index], snapshot.Counts[index]);
                }
            }
        }

        private readonly struct PoolFairnessSnapshot
        {
            public PoolFairnessSnapshot(string[] ids, int[] counts)
            {
                Ids = ids;
                Counts = counts;
            }

            public string[] Ids { get; }
            public int[] Counts { get; }
        }

        private sealed class SearchBudget
        {
            private readonly int _maximumNodes;
            private int _visitedNodes;

            public SearchBudget(int maximumNodes)
            {
                _maximumNodes = maximumNodes;
            }

            public bool IsExhausted => _visitedNodes >= _maximumNodes;

            public bool TryConsume()
            {
                if (IsExhausted)
                {
                    return false;
                }

                _visitedNodes++;
                return true;
            }
        }
    }
}
