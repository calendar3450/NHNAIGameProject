using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Game.GameFlow.ProceduralLevel
{
    public readonly struct DungeonDistanceRoom
    {
        public DungeonDistanceRoom(string roomId, int graphDistance)
        {
            RoomId = roomId ?? throw new ArgumentNullException(nameof(roomId));
            if (graphDistance < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(graphDistance));
            }

            GraphDistance = graphDistance;
        }

        public string RoomId { get; }
        public int GraphDistance { get; }
    }

    public sealed class DungeonDistanceBandResult
    {
        internal DungeonDistanceBandResult(
            IDictionary<string, NormalEnemyEncounterBand> bandByRoomId,
            int earlyCount,
            int midCount,
            int lateCount)
        {
            BandByRoomId = new ReadOnlyDictionary<string, NormalEnemyEncounterBand>(
                new Dictionary<string, NormalEnemyEncounterBand>(bandByRoomId, StringComparer.Ordinal));
            EarlyCount = earlyCount;
            MidCount = midCount;
            LateCount = lateCount;
        }

        public IReadOnlyDictionary<string, NormalEnemyEncounterBand> BandByRoomId { get; }
        public int EarlyCount { get; }
        public int MidCount { get; }
        public int LateCount { get; }
    }

    /// <summary>
    /// Assigns whole shortest-distance layers to encounter bands while minimizing
    /// deviation from the floor-relative 3:4:3 target.
    /// </summary>
    public static class DungeonDistanceBandPolicy
    {
        private const double Tolerance = 1.0;

        public static DungeonDistanceBandResult Assign(IEnumerable<DungeonDistanceRoom> rooms)
        {
            DungeonDistanceRoom[] roomArray = rooms?.ToArray()
                ?? throw new ArgumentNullException(nameof(rooms));
            if (roomArray.Length == 0)
            {
                throw new ArgumentException("At least one combat room is required.", nameof(rooms));
            }

            if (roomArray.Select(room => room.RoomId).Distinct(StringComparer.Ordinal).Count()
                != roomArray.Length)
            {
                throw new ArgumentException("Combat room ids must be unique.", nameof(rooms));
            }

            IGrouping<int, DungeonDistanceRoom>[] layers = roomArray
                .GroupBy(room => room.GraphDistance)
                .OrderBy(layer => layer.Key)
                .ToArray();
            if (layers.Length < 3)
            {
                throw DistributionError(roomArray.Length, layers);
            }

            Candidate best = null;
            for (int earlyEnd = 0; earlyEnd < layers.Length - 2; earlyEnd++)
            {
                for (int midEnd = earlyEnd + 1; midEnd < layers.Length - 1; midEnd++)
                {
                    int earlyCount = layers.Take(earlyEnd + 1).Sum(layer => layer.Count());
                    int midCount = layers.Skip(earlyEnd + 1).Take(midEnd - earlyEnd)
                        .Sum(layer => layer.Count());
                    int lateCount = roomArray.Length - earlyCount - midCount;
                    double earlyDeviation = Math.Abs(earlyCount - roomArray.Length * 0.3d);
                    double midDeviation = Math.Abs(midCount - roomArray.Length * 0.4d);
                    double lateDeviation = Math.Abs(lateCount - roomArray.Length * 0.3d);
                    if (earlyDeviation > Tolerance
                        || midDeviation > Tolerance
                        || lateDeviation > Tolerance)
                    {
                        continue;
                    }

                    var candidate = new Candidate(
                        earlyEnd,
                        midEnd,
                        earlyCount,
                        midCount,
                        lateCount,
                        earlyDeviation + midDeviation + lateDeviation,
                        Math.Max(earlyDeviation, Math.Max(midDeviation, lateDeviation)));
                    if (best == null || candidate.CompareTo(best) < 0)
                    {
                        best = candidate;
                    }
                }
            }

            if (best == null)
            {
                throw DistributionError(roomArray.Length, layers);
            }

            var result = new Dictionary<string, NormalEnemyEncounterBand>(StringComparer.Ordinal);
            for (int layerIndex = 0; layerIndex < layers.Length; layerIndex++)
            {
                NormalEnemyEncounterBand band = layerIndex <= best.EarlyEnd
                    ? NormalEnemyEncounterBand.Early
                    : layerIndex <= best.MidEnd
                        ? NormalEnemyEncounterBand.Mid
                        : NormalEnemyEncounterBand.Late;
                foreach (DungeonDistanceRoom room in layers[layerIndex])
                {
                    result.Add(room.RoomId, band);
                }
            }

            return new DungeonDistanceBandResult(
                result,
                best.EarlyCount,
                best.MidCount,
                best.LateCount);
        }

        private static InvalidOperationException DistributionError(
            int roomCount,
            IEnumerable<IGrouping<int, DungeonDistanceRoom>> layers) =>
            new InvalidOperationException(
                $"distance-band-distribution: rooms={roomCount}; layers="
                + string.Join(",", layers.Select(layer => $"{layer.Key}:{layer.Count()}")));

        private sealed class Candidate
        {
            public Candidate(
                int earlyEnd,
                int midEnd,
                int earlyCount,
                int midCount,
                int lateCount,
                double totalDeviation,
                double maximumDeviation)
            {
                EarlyEnd = earlyEnd;
                MidEnd = midEnd;
                EarlyCount = earlyCount;
                MidCount = midCount;
                LateCount = lateCount;
                TotalDeviation = totalDeviation;
                MaximumDeviation = maximumDeviation;
            }

            public int EarlyEnd { get; }
            public int MidEnd { get; }
            public int EarlyCount { get; }
            public int MidCount { get; }
            public int LateCount { get; }
            private double TotalDeviation { get; }
            private double MaximumDeviation { get; }

            public int CompareTo(Candidate other)
            {
                int comparison = TotalDeviation.CompareTo(other.TotalDeviation);
                if (comparison != 0) return comparison;
                comparison = MaximumDeviation.CompareTo(other.MaximumDeviation);
                if (comparison != 0) return comparison;
                comparison = EarlyEnd.CompareTo(other.EarlyEnd);
                return comparison != 0 ? comparison : MidEnd.CompareTo(other.MidEnd);
            }
        }
    }
}
