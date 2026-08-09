using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Game.GameFlow
{
    public readonly struct RunKillStatistics : IEquatable<RunKillStatistics>
    {
        public RunKillStatistics(int normalKills, int eliteKills, int bossKills)
        {
            if (normalKills < 0 || eliteKills < 0 || bossKills < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(normalKills), "Kill counts cannot be negative.");
            }

            NormalKills = normalKills;
            EliteKills = eliteKills;
            BossKills = bossKills;
        }

        public int NormalKills { get; }
        public int EliteKills { get; }
        public int BossKills { get; }
        public long TotalKills => (long)NormalKills + EliteKills + BossKills;

        public bool Equals(RunKillStatistics other)
        {
            return NormalKills == other.NormalKills
                && EliteKills == other.EliteKills
                && BossKills == other.BossKills;
        }

        public override bool Equals(object obj)
        {
            return obj is RunKillStatistics other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hashCode = NormalKills;
                hashCode = (hashCode * 397) ^ EliteKills;
                hashCode = (hashCode * 397) ^ BossKills;
                return hashCode;
            }
        }
    }

    public sealed class RunResultSnapshot
    {
        public RunResultSnapshot(
            long runGeneration,
            int reachedFloor,
            double totalActiveSeconds,
            RunKillStatistics killStatistics,
            IEnumerable<FloorRunRecord> completedFloors,
            FloorRunRecord incompleteFloor)
        {
            if (runGeneration <= 0L)
            {
                throw new ArgumentOutOfRangeException(nameof(runGeneration));
            }

            if (reachedFloor <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(reachedFloor));
            }

            if (double.IsNaN(totalActiveSeconds)
                || double.IsInfinity(totalActiveSeconds)
                || totalActiveSeconds < 0d)
            {
                throw new ArgumentOutOfRangeException(nameof(totalActiveSeconds));
            }

            if (completedFloors == null)
            {
                throw new ArgumentNullException(nameof(completedFloors));
            }

            var completedCopies = new List<FloorRunRecord>();
            var resultRows = new List<FloorRunRecord>();
            long completedScore = 0L;
            foreach (FloorRunRecord floor in completedFloors)
            {
                if (floor == null || !floor.IsCompleted)
                {
                    throw new ArgumentException("Completed floor records must be non-null and completed.", nameof(completedFloors));
                }

                completedCopies.Add(floor);
                resultRows.Add(floor);
                completedScore = RunScoreCalculator.SaturatingAdd(completedScore, floor.FinalScore);
            }

            if (incompleteFloor == null
                || incompleteFloor.IsCompleted
                || incompleteFloor.Floor != reachedFloor)
            {
                throw new ArgumentException("The incomplete floor must match the reached floor.", nameof(incompleteFloor));
            }

            resultRows.Add(incompleteFloor);
            RunGeneration = runGeneration;
            ReachedFloor = reachedFloor;
            TotalActiveSeconds = totalActiveSeconds;
            KillStatistics = killStatistics;
            CompletedFloors = new ReadOnlyCollection<FloorRunRecord>(completedCopies);
            IncompleteFloor = incompleteFloor;
            FloorResults = new ReadOnlyCollection<FloorRunRecord>(resultRows);
            Score = new RunScoreBreakdown(completedScore, incompleteFloor.FinalScore);
        }

        public long RunGeneration { get; }
        public int ReachedFloor { get; }
        public int CompletedFloorCount => CompletedFloors.Count;
        public double TotalActiveSeconds { get; }
        public RunKillStatistics KillStatistics { get; }
        public IReadOnlyList<FloorRunRecord> CompletedFloors { get; }
        public FloorRunRecord IncompleteFloor { get; }
        public IReadOnlyList<FloorRunRecord> FloorResults { get; }
        public RunScoreBreakdown Score { get; }
    }
}
