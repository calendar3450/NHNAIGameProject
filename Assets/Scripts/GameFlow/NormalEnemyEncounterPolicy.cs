using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Game.GameFlow
{
    [Flags]
    public enum NormalEnemyEncounterBand
    {
        None = 0,
        Early = 1 << 0,
        Mid = 1 << 1,
        Late = 1 << 2
    }

    public enum NormalEnemyRoomSize
    {
        VerySmall = 0,
        Small = 1,
        Medium = 2,
        Large = 3,
        VeryLarge = 4
    }

    public readonly struct RoomEncounterPlan
    {
        private static readonly IReadOnlyList<int> EmptyWaves = Array.Empty<int>();

        public RoomEncounterPlan(
            int graphDistance,
            NormalEnemyEncounterBand eligibleBands,
            int initialWeakEnemyCount,
            int reinforcementWeakEnemyCount,
            NormalEnemyEncounterBand eliteBand)
        {
            GraphDistance = graphDistance;
            EligibleBands = eligibleBands;
            InitialWeakEnemyCount = initialWeakEnemyCount;
            ReinforcementWeakEnemyCount = reinforcementWeakEnemyCount;
            EliteBand = eliteBand;
            AssignedBand = eliteBand == NormalEnemyEncounterBand.None
                ? NormalEnemyEncounterBand.Early
                : eliteBand;
            WalkableCellCount = 0;
            RoomSize = default;
            TotalEnemyCount = 0;
            WaveEnemyCounts = EmptyWaves;
            ReinforcementTriggerAliveCount = 0;
        }

        public RoomEncounterPlan(
            int walkableCellCount,
            NormalEnemyRoomSize roomSize,
            NormalEnemyEncounterBand assignedBand,
            IReadOnlyList<int> waveEnemyCounts,
            int reinforcementTriggerAliveCount)
        {
            if (waveEnemyCounts == null || waveEnemyCounts.Count < 2 || waveEnemyCounts.Count > 3)
            {
                throw new ArgumentException("An encounter requires an initial wave and one or two reinforcements.", nameof(waveEnemyCounts));
            }

            int[] copy = new int[waveEnemyCounts.Count];
            int total = 0;
            for (int index = 0; index < copy.Length; index++)
            {
                if (waveEnemyCounts[index] <= 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(waveEnemyCounts));
                }

                copy[index] = waveEnemyCounts[index];
                total += copy[index];
            }

            GraphDistance = 0;
            EligibleBands = NormalEnemyEncounterPolicy.GetEligibleBands(assignedBand);
            InitialWeakEnemyCount = 0;
            ReinforcementWeakEnemyCount = 0;
            EliteBand = NormalEnemyEncounterBand.None;
            AssignedBand = assignedBand;
            WalkableCellCount = walkableCellCount;
            RoomSize = roomSize;
            TotalEnemyCount = total;
            WaveEnemyCounts = new ReadOnlyCollection<int>(copy);
            ReinforcementTriggerAliveCount = reinforcementTriggerAliveCount;
        }

        public int GraphDistance { get; }
        public NormalEnemyEncounterBand EligibleBands { get; }
        public int InitialWeakEnemyCount { get; }
        public int ReinforcementWeakEnemyCount { get; }
        public NormalEnemyEncounterBand EliteBand { get; }
        public NormalEnemyEncounterBand AssignedBand { get; }
        public int TotalWeakEnemyCount => InitialWeakEnemyCount + ReinforcementWeakEnemyCount;
        public int InitialEnemyCount => WaveEnemyCounts != null && WaveEnemyCounts.Count > 0
            ? WaveEnemyCounts[0]
            : InitialWeakEnemyCount + (EliteBand == NormalEnemyEncounterBand.None ? 0 : 1);
        public int WalkableCellCount { get; }
        public NormalEnemyRoomSize RoomSize { get; }
        public int TotalEnemyCount { get; }
        public IReadOnlyList<int> WaveEnemyCounts { get; }
        public int ReinforcementWaveCount => WaveEnemyCounts == null || WaveEnemyCounts.Count == 0
            ? 0
            : WaveEnemyCounts.Count - 1;
        public int ReinforcementTriggerAliveCount { get; }
    }

    public static class NormalEnemyEncounterPolicy
    {
        public static NormalEnemyEncounterBand GetEligibleBands(NormalEnemyEncounterBand assignedBand)
        {
            if (assignedBand == NormalEnemyEncounterBand.Early)
            {
                return NormalEnemyEncounterBand.Early;
            }

            if (assignedBand == NormalEnemyEncounterBand.Mid)
            {
                return NormalEnemyEncounterBand.Early | NormalEnemyEncounterBand.Mid;
            }

            if (assignedBand == NormalEnemyEncounterBand.Late)
            {
                return NormalEnemyEncounterBand.Early
                    | NormalEnemyEncounterBand.Mid
                    | NormalEnemyEncounterBand.Late;
            }

            throw new ArgumentOutOfRangeException(nameof(assignedBand), assignedBand, null);
        }

        public static NormalEnemyRoomSize ClassifyRoomSize(
            int walkableCellCount,
            NormalEnemyEncounterTuning tuning)
        {
            if (walkableCellCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(walkableCellCount));
            }

            if (tuning == null)
            {
                throw new ArgumentNullException(nameof(tuning));
            }

            for (int index = 0; index < NormalEnemyEncounterTuning.RoomSizeCount - 1; index++)
            {
                if (walkableCellCount < tuning.GetWalkableCellUpperBoundary(index))
                {
                    return (NormalEnemyRoomSize)index;
                }
            }

            return NormalEnemyRoomSize.VeryLarge;
        }

        public static RoomEncounterPlan CreatePlan(
            int walkableCellCount,
            NormalEnemyEncounterBand assignedBand,
            NormalEnemyEncounterTuning tuning)
        {
            GetEligibleBands(assignedBand);
            NormalEnemyRoomSize roomSize = ClassifyRoomSize(walkableCellCount, tuning);
            int total = tuning.GetEnemyBudget(roomSize, assignedBand);
            bool hasTwoReinforcements = assignedBand != NormalEnemyEncounterBand.Early
                && roomSize >= NormalEnemyRoomSize.Medium;
            int[] waves = hasTwoReinforcements
                ? SplitBudget(
                    total,
                    tuning.TwoReinforcementInitialRatio,
                    tuning.TwoReinforcementFirstRatio,
                    tuning.TwoReinforcementSecondRatio)
                : SplitBudget(
                    total,
                    tuning.OneReinforcementInitialRatio,
                    tuning.OneReinforcementRatio);
            int trigger = (int)Math.Floor(waves[0] * tuning.ReinforcementAliveRatio);

            return new RoomEncounterPlan(
                walkableCellCount,
                roomSize,
                assignedBand,
                waves,
                trigger);
        }

        /// <summary>
        /// Compatibility path for the pre-U4 coordinator. New encounter code must use
        /// the walkable-area overload and a validated tuning snapshot.
        /// </summary>
        public static RoomEncounterPlan CreatePlan(
            int graphDistance,
            NormalEnemyEncounterBand assignedBand)
        {
            if (graphDistance < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(graphDistance));
            }

            NormalEnemyEncounterBand eligibleBands = GetEligibleBands(assignedBand);
            if (assignedBand == NormalEnemyEncounterBand.Early)
            {
                return new RoomEncounterPlan(graphDistance, eligibleBands, 2, 0, NormalEnemyEncounterBand.None);
            }

            if (assignedBand == NormalEnemyEncounterBand.Mid)
            {
                return new RoomEncounterPlan(graphDistance, eligibleBands, 2, 1, NormalEnemyEncounterBand.Mid);
            }

            return new RoomEncounterPlan(graphDistance, eligibleBands, 3, 1, NormalEnemyEncounterBand.Late);
        }

        internal static int[] SplitBudget(
            int total,
            float initialRatio,
            float reinforcementRatio)
        {
            int initial = (int)Math.Floor(total * initialRatio);
            int reinforcement = (int)Math.Floor(total * reinforcementRatio);
            initial += total - initial - reinforcement;
            return new[] { initial, reinforcement };
        }

        internal static int[] SplitBudget(
            int total,
            float initialRatio,
            float firstReinforcementRatio,
            float secondReinforcementRatio)
        {
            int initial = (int)Math.Floor(total * initialRatio);
            int first = (int)Math.Floor(total * firstReinforcementRatio);
            int second = (int)Math.Floor(total * secondReinforcementRatio);
            initial += total - initial - first - second;
            return new[] { initial, first, second };
        }
    }
}
