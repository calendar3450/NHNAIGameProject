using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Game.GameFlow.ProceduralLevel
{
    public sealed class EnemySpawnPlacementRequest
    {
        public EnemySpawnPlacementRequest(
            IEnumerable<DungeonCell> walkableCells,
            IEnumerable<DungeonCell> wallAndPitCells,
            IEnumerable<DungeonCell> doorCells,
            IEnumerable<DungeonCell> interactionCells,
            DungeonCell? playerOccupiedCell,
            IEnumerable<DungeonCell> occupiedEnemyCells,
            int waveSize,
            long dungeonSeed,
            string stableRoomId,
            int waveIndex,
            Game.GameFlow.NormalEnemyEncounterTuning tuning)
        {
            if (walkableCells == null) throw new ArgumentNullException(nameof(walkableCells));
            if (wallAndPitCells == null) throw new ArgumentNullException(nameof(wallAndPitCells));
            if (doorCells == null) throw new ArgumentNullException(nameof(doorCells));
            if (interactionCells == null) throw new ArgumentNullException(nameof(interactionCells));
            if (occupiedEnemyCells == null) throw new ArgumentNullException(nameof(occupiedEnemyCells));
            if (waveSize < 0) throw new ArgumentOutOfRangeException(nameof(waveSize));
            if (string.IsNullOrWhiteSpace(stableRoomId))
                throw new ArgumentException("A stable room ID is required.", nameof(stableRoomId));
            if (waveIndex < 0) throw new ArgumentOutOfRangeException(nameof(waveIndex));

            WalkableCells = Snapshot(walkableCells);
            WallAndPitCells = Snapshot(wallAndPitCells);
            DoorCells = Snapshot(doorCells);
            InteractionCells = Snapshot(interactionCells);
            PlayerOccupiedCell = playerOccupiedCell;
            OccupiedEnemyCells = Snapshot(occupiedEnemyCells);
            WaveSize = waveSize;
            DungeonSeed = dungeonSeed;
            StableRoomId = stableRoomId;
            WaveIndex = waveIndex;
            Tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        }

        public IReadOnlyList<DungeonCell> WalkableCells { get; }
        public IReadOnlyList<DungeonCell> WallAndPitCells { get; }
        public IReadOnlyList<DungeonCell> DoorCells { get; }
        public IReadOnlyList<DungeonCell> InteractionCells { get; }
        public DungeonCell? PlayerOccupiedCell { get; }
        public IReadOnlyList<DungeonCell> OccupiedEnemyCells { get; }
        public int WaveSize { get; }
        public long DungeonSeed { get; }
        public string StableRoomId { get; }
        public int WaveIndex { get; }
        public Game.GameFlow.NormalEnemyEncounterTuning Tuning { get; }

        private static IReadOnlyList<DungeonCell> Snapshot(IEnumerable<DungeonCell> cells) =>
            new ReadOnlyCollection<DungeonCell>(cells
                .Distinct()
                .OrderBy(cell => cell.Y)
                .ThenBy(cell => cell.X)
                .ToArray());
    }

    public readonly struct EnemySpawnPlacementFailure
    {
        public EnemySpawnPlacementFailure(
            int requestedCount,
            int validCandidateCount,
            int compatiblePlacementCount,
            string stage)
        {
            RequestedCount = requestedCount;
            ValidCandidateCount = validCandidateCount;
            CompatiblePlacementCount = compatiblePlacementCount;
            Stage = stage;
        }

        public int RequestedCount { get; }
        public int ValidCandidateCount { get; }
        public int CompatiblePlacementCount { get; }
        public string Stage { get; }
    }

    /// <summary>
    /// Selects a complete wave from a point-in-time occupancy snapshot. Candidate
    /// ranks are derived from stable cell identities, so enumeration and shared RNG
    /// history cannot affect the result.
    /// </summary>
    public static class EnemySpawnPlacementPolicy
    {
        public static bool TryPlaceWave(
            IEnumerable<DungeonCell> walkableCells,
            IEnumerable<DungeonCell> wallAndPitCells,
            IEnumerable<DungeonCell> doorCells,
            IEnumerable<DungeonCell> interactionCells,
            DungeonCell? playerOccupiedCell,
            IEnumerable<DungeonCell> occupiedEnemyCells,
            int waveSize,
            long dungeonSeed,
            string stableRoomId,
            int waveIndex,
            Game.GameFlow.NormalEnemyEncounterTuning tuning,
            out IReadOnlyList<DungeonCell> placements,
            out EnemySpawnPlacementFailure failure) =>
            TryPlaceWave(
                new EnemySpawnPlacementRequest(
                    walkableCells,
                    wallAndPitCells,
                    doorCells,
                    interactionCells,
                    playerOccupiedCell,
                    occupiedEnemyCells,
                    waveSize,
                    dungeonSeed,
                    stableRoomId,
                    waveIndex,
                    tuning),
                out placements,
                out failure);

        public static bool TryPlaceWave(
            EnemySpawnPlacementRequest request,
            out IReadOnlyList<DungeonCell> placements,
            out EnemySpawnPlacementFailure failure)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            if (request.WaveSize == 0)
            {
                placements = Array.Empty<DungeonCell>();
                failure = default;
                return true;
            }

            Game.GameFlow.NormalEnemyEncounterTuning tuning = request.Tuning;
            DungeonCell[] validCandidates = request.WalkableCells
                .Where(candidate => IsClearOf(
                    candidate,
                    request.WallAndPitCells,
                    tuning.WallAndPitClearanceCells + tuning.MaximumEnemyRadius,
                    inclusive: true))
                .Where(candidate => IsClearOf(
                    candidate,
                    request.DoorCells,
                    tuning.DoorApproachClearanceCells + tuning.MaximumEnemyRadius,
                    inclusive: true))
                .Where(candidate => IsClearOf(
                    candidate,
                    request.InteractionCells,
                    tuning.InteractionClearanceCells + tuning.MaximumEnemyRadius,
                    inclusive: true))
                .Where(candidate => !request.PlayerOccupiedCell.HasValue || IsClearOf(
                    candidate,
                    request.PlayerOccupiedCell.Value,
                    tuning.PlayerClearanceCells + tuning.MaximumEnemyRadius,
                    inclusive: true))
                .Where(candidate => IsClearOf(
                    candidate,
                    request.OccupiedEnemyCells,
                    Math.Max(tuning.EnemyCenterSpacingCells, tuning.MaximumEnemyRadius * 2f),
                    inclusive: false))
                .ToArray();

            var selected = new List<DungeonCell>(request.WaveSize);
            for (int spawnIndex = 0; spawnIndex < request.WaveSize; spawnIndex++)
            {
                ulong spawnSeed = DeterministicSeedDeriver.DerivePlacementSeed(
                    request.DungeonSeed,
                    request.StableRoomId,
                    request.WaveIndex,
                    spawnIndex);
                bool found = false;
                DungeonCell chosen = default;
                ulong chosenRank = 0UL;
                for (int candidateIndex = 0; candidateIndex < validCandidates.Length; candidateIndex++)
                {
                    DungeonCell candidate = validCandidates[candidateIndex];
                    if (selected.Contains(candidate)
                        || !IsClearOf(
                            candidate,
                            selected,
                            Math.Max(tuning.EnemyCenterSpacingCells, tuning.MaximumEnemyRadius * 2f),
                            inclusive: false))
                    {
                        continue;
                    }

                    ulong rank = DeterministicSeedDeriver.DeriveCandidateRank(
                        spawnSeed,
                        StableCellId(candidate),
                        0);
                    if (!found || rank < chosenRank)
                    {
                        found = true;
                        chosen = candidate;
                        chosenRank = rank;
                    }
                }

                if (!found)
                {
                    placements = Array.Empty<DungeonCell>();
                    failure = new EnemySpawnPlacementFailure(
                        request.WaveSize,
                        validCandidates.Length,
                        selected.Count,
                        "compatible-spacing");
                    return false;
                }
                selected.Add(chosen);
            }

            placements = new ReadOnlyCollection<DungeonCell>(selected);
            failure = default;
            return true;
        }

        private static bool IsClearOf(
            DungeonCell candidate,
            IEnumerable<DungeonCell> exclusions,
            float minimumDistance,
            bool inclusive)
        {
            float squaredMinimum = minimumDistance * minimumDistance;
            foreach (DungeonCell exclusion in exclusions)
            {
                long x = (long)candidate.X - exclusion.X;
                long y = (long)candidate.Y - exclusion.Y;
                double squaredDistance = (double)x * x + (double)y * y;
                if (inclusive ? squaredDistance <= squaredMinimum : squaredDistance < squaredMinimum)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsClearOf(
            DungeonCell candidate,
            DungeonCell exclusion,
            float minimumDistance,
            bool inclusive)
        {
            long x = (long)candidate.X - exclusion.X;
            long y = (long)candidate.Y - exclusion.Y;
            double squaredDistance = (double)x * x + (double)y * y;
            float squaredMinimum = minimumDistance * minimumDistance;
            return inclusive ? squaredDistance > squaredMinimum : squaredDistance >= squaredMinimum;
        }

        private static string StableCellId(DungeonCell cell) => $"{cell.X},{cell.Y}";
    }
}
