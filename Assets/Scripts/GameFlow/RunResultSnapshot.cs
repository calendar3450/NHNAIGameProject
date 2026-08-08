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
            RunScoreBreakdown score)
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

            var floorCopies = new List<FloorRunRecord>();
            foreach (FloorRunRecord floor in completedFloors)
            {
                if (floor == null)
                {
                    throw new ArgumentException("Completed floor records cannot contain null.", nameof(completedFloors));
                }

                floorCopies.Add(floor);
            }

            if (floorCopies.Count >= reachedFloor)
            {
                throw new ArgumentException("Reached floor must be higher than the completed floor count.", nameof(reachedFloor));
            }

            RunGeneration = runGeneration;
            ReachedFloor = reachedFloor;
            TotalActiveSeconds = totalActiveSeconds;
            KillStatistics = killStatistics;
            CompletedFloors = new ReadOnlyCollection<FloorRunRecord>(floorCopies);
            Score = score;
        }

        public long RunGeneration { get; }
        public int ReachedFloor { get; }
        public int CompletedFloorCount => CompletedFloors.Count;
        public double TotalActiveSeconds { get; }
        public RunKillStatistics KillStatistics { get; }
        public IReadOnlyList<FloorRunRecord> CompletedFloors { get; }
        public RunScoreBreakdown Score { get; }
    }
}
