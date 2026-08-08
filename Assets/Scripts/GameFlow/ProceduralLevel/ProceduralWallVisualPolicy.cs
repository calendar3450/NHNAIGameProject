using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Game.GameFlow.ProceduralLevel
{
    public enum ProceduralWallVisualRole
    {
        Basic = 0,
        Crack = 1,
        Moss = 2,
        Collapsed = 3,
        Pillar = 4,
        LargeHole = 5
    }

    public sealed class ProceduralWallVisualTuning
    {
        public ProceduralWallVisualTuning(
            float agedCoverage = 0.24f,
            int minimumClusterSize = 4,
            int maximumClusterSize = 8,
            int clusterCrackWeight = 5,
            int clusterMossWeight = 3,
            int clusterCollapsedWeight = 1,
            int outsideBasicWeight = 90,
            int outsideCrackWeight = 6,
            int outsideMossWeight = 4,
            float largeHoleCoverage = 0.0005f,
            InteriorObstacleVisualTuning interiorObstacle = null)
        {
            if (agedCoverage < 0f || agedCoverage > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(agedCoverage));
            }

            if (minimumClusterSize <= 0 || maximumClusterSize < minimumClusterSize)
            {
                throw new ArgumentOutOfRangeException(nameof(minimumClusterSize));
            }

            ValidateWeights(
                clusterCrackWeight,
                clusterMossWeight,
                clusterCollapsedWeight,
                nameof(clusterCrackWeight));
            ValidateWeights(
                outsideBasicWeight,
                outsideCrackWeight,
                outsideMossWeight,
                nameof(outsideBasicWeight));
            if (largeHoleCoverage < 0f || largeHoleCoverage > 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(largeHoleCoverage));
            }

            AgedCoverage = agedCoverage;
            MinimumClusterSize = minimumClusterSize;
            MaximumClusterSize = maximumClusterSize;
            ClusterWeights = Array.AsReadOnly(
                new[] { clusterCrackWeight, clusterMossWeight, clusterCollapsedWeight });
            OutsideWeights = Array.AsReadOnly(
                new[] { outsideBasicWeight, outsideCrackWeight, outsideMossWeight });
            LargeHoleCoverage = largeHoleCoverage;
            InteriorObstacle = interiorObstacle ?? new InteriorObstacleVisualTuning();
        }

        public float AgedCoverage { get; }
        public int MinimumClusterSize { get; }
        public int MaximumClusterSize { get; }
        public IReadOnlyList<int> ClusterWeights { get; }
        public IReadOnlyList<int> OutsideWeights { get; }
        public float LargeHoleCoverage { get; }
        public InteriorObstacleVisualTuning InteriorObstacle { get; }

        public sealed class InteriorObstacleVisualTuning
        {
            public InteriorObstacleVisualTuning(
                int basicConceptWeight = 40,
                int crackConceptWeight = 30,
                int mossConceptWeight = 30,
                int basicConceptBasicWeight = 80,
                int basicConceptCrackWeight = 12,
                int basicConceptMossWeight = 8,
                int crackConceptBasicWeight = 30,
                int crackConceptCrackWeight = 60,
                int crackConceptMossWeight = 10,
                int mossConceptBasicWeight = 30,
                int mossConceptCrackWeight = 10,
                int mossConceptMossWeight = 60)
            {
                ValidateWeights(
                    basicConceptWeight,
                    crackConceptWeight,
                    mossConceptWeight,
                    nameof(basicConceptWeight));
                ValidateWeights(
                    basicConceptBasicWeight,
                    basicConceptCrackWeight,
                    basicConceptMossWeight,
                    nameof(basicConceptBasicWeight));
                ValidateWeights(
                    crackConceptBasicWeight,
                    crackConceptCrackWeight,
                    crackConceptMossWeight,
                    nameof(crackConceptBasicWeight));
                ValidateWeights(
                    mossConceptBasicWeight,
                    mossConceptCrackWeight,
                    mossConceptMossWeight,
                    nameof(mossConceptBasicWeight));

                ConceptWeights = Array.AsReadOnly(
                    new[] { basicConceptWeight, crackConceptWeight, mossConceptWeight });
                BasicRoleWeights = Array.AsReadOnly(
                    new[] { basicConceptBasicWeight, basicConceptCrackWeight, basicConceptMossWeight });
                CrackRoleWeights = Array.AsReadOnly(
                    new[] { crackConceptBasicWeight, crackConceptCrackWeight, crackConceptMossWeight });
                MossRoleWeights = Array.AsReadOnly(
                    new[] { mossConceptBasicWeight, mossConceptCrackWeight, mossConceptMossWeight });
            }

            public IReadOnlyList<int> ConceptWeights { get; }
            public IReadOnlyList<int> BasicRoleWeights { get; }
            public IReadOnlyList<int> CrackRoleWeights { get; }
            public IReadOnlyList<int> MossRoleWeights { get; }
        }

        private static void ValidateWeights(int first, int second, int third, string parameterName)
        {
            if (first < 0 || second < 0 || third < 0 || first + second + third <= 0)
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }
    }

    public readonly struct ProceduralWallVisualDecision
    {
        public ProceduralWallVisualDecision(
            DungeonCell cell,
            ProceduralWallVisualRole role,
            CardinalDirection? inwardDirection,
            int quarterTurnsCounterClockwise,
            bool isAgedCluster)
        {
            if (quarterTurnsCounterClockwise < 0 || quarterTurnsCounterClockwise > 3)
            {
                throw new ArgumentOutOfRangeException(nameof(quarterTurnsCounterClockwise));
            }

            Cell = cell;
            Role = role;
            InwardDirection = inwardDirection;
            QuarterTurnsCounterClockwise = quarterTurnsCounterClockwise;
            IsAgedCluster = isAgedCluster;
        }

        public DungeonCell Cell { get; }
        public ProceduralWallVisualRole Role { get; }
        public CardinalDirection? InwardDirection { get; }
        public int QuarterTurnsCounterClockwise { get; }
        public bool IsAgedCluster { get; }
        public bool HasFloorUnderlay => Role == ProceduralWallVisualRole.Collapsed;
    }

    public sealed class ProceduralWallVisualPlan
    {
        private readonly IReadOnlyDictionary<DungeonCell, ProceduralWallVisualDecision> _decisions;

        internal ProceduralWallVisualPlan(
            IDictionary<DungeonCell, ProceduralWallVisualDecision> decisions)
        {
            if (decisions == null)
            {
                throw new ArgumentNullException(nameof(decisions));
            }

            _decisions = new ReadOnlyDictionary<DungeonCell, ProceduralWallVisualDecision>(
                new SortedDictionary<DungeonCell, ProceduralWallVisualDecision>(decisions));
        }

        public IReadOnlyDictionary<DungeonCell, ProceduralWallVisualDecision> Decisions => _decisions;

        public ProceduralWallVisualDecision DecisionFor(DungeonCell cell)
        {
            if (!_decisions.TryGetValue(cell, out ProceduralWallVisualDecision decision))
            {
                throw new ArgumentException("The cell does not belong to this wall visual plan.", nameof(cell));
            }

            return decision;
        }

        public string ToSnapshot()
        {
            var builder = new StringBuilder();
            foreach (ProceduralWallVisualDecision decision in _decisions.Values)
            {
                builder.Append(decision.Cell)
                    .Append('|').Append((int)decision.Role)
                    .Append('|').Append(decision.InwardDirection.HasValue
                        ? ((int)decision.InwardDirection.Value).ToString()
                        : "-")
                    .Append('|').Append(decision.QuarterTurnsCounterClockwise)
                    .Append('|').Append(decision.IsAgedCluster ? '1' : '0')
                    .AppendLine();
            }

            return builder.ToString();
        }
    }

    public sealed class ProceduralWallVisualPolicy
    {
        private const string SeedScope = "procedural-wall-visual";

        private static readonly DungeonCell[] NeighbourOffsets =
        {
            new DungeonCell(1, 0),
            new DungeonCell(-1, 0),
            new DungeonCell(0, 1),
            new DungeonCell(0, -1)
        };

        private readonly ProceduralWallVisualTuning _tuning;

        public ProceduralWallVisualPolicy()
            : this(new ProceduralWallVisualTuning())
        {
        }

        public ProceduralWallVisualPolicy(ProceduralWallVisualTuning tuning)
        {
            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        }

        public ProceduralWallVisualPlan Create(DungeonFloorPlan plan, int seed)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            var wallCells = new HashSet<DungeonCell>(plan.Geometry.WallCells);
            var interiorWallCells = new HashSet<DungeonCell>(
                plan.Geometry.Rooms.SelectMany(room => room.InteriorWalls).SelectMany(rect => rect.Cells));
            var exteriorWallCells = new HashSet<DungeonCell>(wallCells);
            exteriorWallCells.ExceptWith(interiorWallCells);
            var walkableCells = new HashSet<DungeonCell>(plan.Geometry.WalkableCells);
            HashSet<DungeonCell> doorExclusions = BuildDoorExclusions(plan.Geometry.Rooms);
            Dictionary<DungeonCell, CardinalDirection?> inwardDirections = exteriorWallCells.ToDictionary(
                cell => cell,
                cell => ResolveInwardDirection(cell, walkableCells, doorExclusions));

            ulong visualSeed = DeterministicSeedDeriver.DeriveCompositionSeed(seed, SeedScope, 0);
            HashSet<DungeonCell> agedClusterCells = SelectAgedClusters(exteriorWallCells, visualSeed);
            var roles = wallCells.ToDictionary(cell => cell, _ => ProceduralWallVisualRole.Basic);
            AssignClusterRoles(roles, agedClusterCells, inwardDirections, seed);
            AssignNonClusterWear(roles, exteriorWallCells, agedClusterCells, seed);
            AssignLargeHoles(roles, exteriorWallCells, inwardDirections, visualSeed);
            SuppressLargeWearComponents(
                roles,
                exteriorWallCells,
                agedClusterCells,
                inwardDirections,
                ProceduralWallVisualRole.Crack,
                seed,
                3);
            SuppressLargeWearComponents(
                roles,
                exteriorWallCells,
                agedClusterCells,
                inwardDirections,
                ProceduralWallVisualRole.Moss,
                seed,
                3);
            AssignInteriorObstacleConcepts(roles, plan.Geometry.Rooms, visualSeed);

            var decisions = new Dictionary<DungeonCell, ProceduralWallVisualDecision>();
            foreach (DungeonCell cell in wallCells)
            {
                decisions.Add(
                    cell,
                    new ProceduralWallVisualDecision(
                        cell,
                        roles[cell],
                        interiorWallCells.Contains(cell) ? null : inwardDirections[cell],
                        0,
                        agedClusterCells.Contains(cell)));
            }

            return new ProceduralWallVisualPlan(decisions);
        }

        private HashSet<DungeonCell> SelectAgedClusters(
            HashSet<DungeonCell> exteriorWallCells,
            ulong visualSeed)
        {
            int target = (int)Math.Round(
                exteriorWallCells.Count * _tuning.AgedCoverage,
                MidpointRounding.AwayFromZero);
            var selected = new HashSet<DungeonCell>();
            var available = new HashSet<DungeonCell>(exteriorWallCells);
            int cycle = 0;
            while (selected.Count < target)
            {
                DungeonCell? viableSeed = available
                    .OrderBy(cell => Rank(visualSeed, cell, cycle, "cluster-seed"))
                    .ThenBy(cell => cell)
                    .Cast<DungeonCell?>()
                    .FirstOrDefault(cell => CountConnected(
                        cell.Value,
                        available,
                        _tuning.MinimumClusterSize) >= _tuning.MinimumClusterSize);
                if (!viableSeed.HasValue)
                {
                    break;
                }

                DungeonCell clusterSeed = viableSeed.Value;
                int range = _tuning.MaximumClusterSize - _tuning.MinimumClusterSize + 1;
                int desiredSize = _tuning.MinimumClusterSize
                    + (int)(Rank(visualSeed, clusterSeed, cycle, "cluster-size") % (ulong)range);
                HashSet<DungeonCell> cluster = GrowCluster(
                    clusterSeed,
                    available,
                    desiredSize,
                    visualSeed,
                    cycle);
                if (cluster.Count < _tuning.MinimumClusterSize)
                {
                    available.Remove(clusterSeed);
                    cycle++;
                    continue;
                }

                selected.UnionWith(cluster);
                foreach (DungeonCell cell in cluster)
                {
                    available.Remove(cell);
                    foreach (DungeonCell neighbour in Neighbours(cell))
                    {
                        available.Remove(neighbour);
                    }
                }

                cycle++;
            }

            return selected;
        }

        private static HashSet<DungeonCell> GrowCluster(
            DungeonCell seed,
            ISet<DungeonCell> available,
            int desiredSize,
            ulong visualSeed,
            int cycle)
        {
            var cluster = new HashSet<DungeonCell> { seed };
            var frontier = new HashSet<DungeonCell>(Neighbours(seed).Where(available.Contains));
            while (cluster.Count < desiredSize && frontier.Count > 0)
            {
                DungeonCell next = frontier
                    .OrderBy(cell => Rank(visualSeed, cell, cycle, "cluster-grow"))
                    .ThenBy(cell => cell)
                    .First();
                frontier.Remove(next);
                if (!cluster.Add(next))
                {
                    continue;
                }

                foreach (DungeonCell neighbour in Neighbours(next))
                {
                    if (available.Contains(neighbour) && !cluster.Contains(neighbour))
                    {
                        frontier.Add(neighbour);
                    }
                }
            }

            return cluster;
        }

        private void AssignClusterRoles(
            IDictionary<DungeonCell, ProceduralWallVisualRole> roles,
            IEnumerable<DungeonCell> clusterCells,
            IReadOnlyDictionary<DungeonCell, CardinalDirection?> inwardDirections,
            int seed)
        {
            foreach (DungeonCell cell in clusterCells.OrderBy(value => value))
            {
                int index = DeterministicWeightedSelector.SelectIndex(
                    seed,
                    cell.X,
                    cell.Y,
                    61,
                    _tuning.ClusterWeights);
                ProceduralWallVisualRole role = index == 0
                    ? ProceduralWallVisualRole.Crack
                    : index == 1
                        ? ProceduralWallVisualRole.Moss
                        : ProceduralWallVisualRole.Collapsed;
                if (role == ProceduralWallVisualRole.Collapsed
                    && inwardDirections[cell] != CardinalDirection.North)
                {
                    // Alternating opaque roles keep ineligible aged cells visually varied.
                    role = ((cell.X ^ cell.Y ^ seed) & 1) == 0
                        ? ProceduralWallVisualRole.Crack
                        : ProceduralWallVisualRole.Moss;
                }

                roles[cell] = role;
            }
        }

        private void AssignNonClusterWear(
            IDictionary<DungeonCell, ProceduralWallVisualRole> roles,
            IEnumerable<DungeonCell> exteriorWallCells,
            ISet<DungeonCell> clusterCells,
            int seed)
        {
            DungeonCell[] nonClusterCells = exteriorWallCells
                .Where(cell => !clusterCells.Contains(cell))
                .OrderBy(cell => cell)
                .ToArray();
            foreach (DungeonCell cell in nonClusterCells)
            {
                int index = DeterministicWeightedSelector.SelectIndex(
                    seed,
                    cell.X,
                    cell.Y,
                    73,
                    _tuning.OutsideWeights);
                roles[cell] = index == 1
                    ? ProceduralWallVisualRole.Crack
                    : index == 2
                        ? ProceduralWallVisualRole.Moss
                        : ProceduralWallVisualRole.Basic;
            }

            int maximumLightWear = (int)Math.Floor(nonClusterCells.Length * 0.10f);
            DungeonCell[] lightWear = nonClusterCells
                .Where(cell => roles[cell] == ProceduralWallVisualRole.Crack
                    || roles[cell] == ProceduralWallVisualRole.Moss)
                .OrderBy(cell => MixedCellRank(seed, cell, 0UL))
                .ThenBy(cell => cell)
                .ToArray();
            foreach (DungeonCell cell in lightWear.Skip(maximumLightWear))
            {
                roles[cell] = ProceduralWallVisualRole.Basic;
            }

            SuppressLargeWearComponents(
                roles,
                nonClusterCells,
                ProceduralWallVisualRole.Crack,
                seed,
                2);
            SuppressLargeWearComponents(
                roles,
                nonClusterCells,
                ProceduralWallVisualRole.Moss,
                seed,
                2);
        }

        private static void SuppressLargeWearComponents(
            IDictionary<DungeonCell, ProceduralWallVisualRole> roles,
            IEnumerable<DungeonCell> candidateCells,
            ProceduralWallVisualRole role,
            int seed,
            int maximumComponentSize)
        {
            DungeonCell[] orderedCandidates = candidateCells.OrderBy(cell => cell).ToArray();
            var remaining = new HashSet<DungeonCell>(
                orderedCandidates.Where(cell => roles[cell] == role));
            foreach (DungeonCell start in orderedCandidates)
            {
                if (!remaining.Contains(start))
                {
                    continue;
                }

                HashSet<DungeonCell> component = CollectComponent(start, remaining);
                DungeonCell[] keep = component
                    .OrderBy(cell => MixedCellRank(seed, cell, (ulong)role))
                    .ThenBy(cell => cell)
                    .Take(maximumComponentSize)
                    .ToArray();
                foreach (DungeonCell cell in component)
                {
                    if (!keep.Contains(cell))
                    {
                        roles[cell] = ProceduralWallVisualRole.Basic;
                    }
                }
            }
        }

        private static void SuppressLargeWearComponents(
            IDictionary<DungeonCell, ProceduralWallVisualRole> roles,
            IEnumerable<DungeonCell> candidateCells,
            ISet<DungeonCell> clusterCells,
            IReadOnlyDictionary<DungeonCell, CardinalDirection?> inwardDirections,
            ProceduralWallVisualRole role,
            int seed,
            int maximumComponentSize)
        {
            DungeonCell[] orderedCandidates = candidateCells.OrderBy(cell => cell).ToArray();
            var eligibleCells = new HashSet<DungeonCell>(orderedCandidates);
            var remaining = new HashSet<DungeonCell>(
                orderedCandidates.Where(cell => roles[cell] == role));
            foreach (DungeonCell start in orderedCandidates)
            {
                if (!remaining.Contains(start))
                {
                    continue;
                }

                HashSet<DungeonCell> component = CollectComponent(start, remaining);
                var keep = new HashSet<DungeonCell>();
                foreach (DungeonCell candidate in component
                             .OrderBy(cell => MixedCellRank(seed, cell, (ulong)role))
                             .ThenBy(cell => cell))
                {
                    keep.Add(candidate);
                    if (CountConnected(candidate, keep, maximumComponentSize + 1)
                        > maximumComponentSize)
                    {
                        keep.Remove(candidate);
                    }
                }

                foreach (DungeonCell cell in component)
                {
                    if (!keep.Contains(cell))
                    {
                        roles[cell] = ResolveSuppressedWearRole(
                            roles,
                            cell,
                            clusterCells,
                            inwardDirections,
                            role,
                            eligibleCells,
                            maximumComponentSize);
                    }
                }
            }
        }

        private static ProceduralWallVisualRole ResolveSuppressedWearRole(
            IDictionary<DungeonCell, ProceduralWallVisualRole> roles,
            DungeonCell cell,
            ISet<DungeonCell> clusterCells,
            IReadOnlyDictionary<DungeonCell, CardinalDirection?> inwardDirections,
            ProceduralWallVisualRole suppressedRole,
            ISet<DungeonCell> eligibleCells,
            int maximumComponentSize)
        {
            if (!clusterCells.Contains(cell))
            {
                return ProceduralWallVisualRole.Basic;
            }

            if (inwardDirections[cell] == CardinalDirection.North)
            {
                return ProceduralWallVisualRole.Collapsed;
            }

            ProceduralWallVisualRole alternate = suppressedRole == ProceduralWallVisualRole.Crack
                ? ProceduralWallVisualRole.Moss
                : ProceduralWallVisualRole.Crack;
            roles[cell] = alternate;
            if (CountConnectedRole(cell, roles, eligibleCells, alternate, maximumComponentSize + 1)
                <= maximumComponentSize)
            {
                return alternate;
            }

            roles[cell] = ProceduralWallVisualRole.Basic;
            return ProceduralWallVisualRole.Basic;
        }

        private void AssignLargeHoles(
            IDictionary<DungeonCell, ProceduralWallVisualRole> roles,
            ISet<DungeonCell> exteriorWallCells,
            IReadOnlyDictionary<DungeonCell, CardinalDirection?> inwardDirections,
            ulong visualSeed)
        {
            int safeCandidateCount = exteriorWallCells.Count(cell => inwardDirections[cell].HasValue);
            int target = (int)Math.Floor(safeCandidateCount * _tuning.LargeHoleCoverage);
            var southCandidates = new HashSet<DungeonCell>(exteriorWallCells
                .Where(cell => inwardDirections[cell] == CardinalDirection.South));
            DungeonCell[] candidates = SelectMaximumNonAdjacentCandidates(southCandidates, visualSeed)
                .OrderBy(cell => Rank(visualSeed, cell, 0, "large-hole"))
                .ThenBy(cell => cell)
                .ToArray();

            foreach (DungeonCell candidate in candidates.Take(target))
            {
                roles[candidate] = ProceduralWallVisualRole.LargeHole;
            }
        }

        private static IEnumerable<DungeonCell> SelectMaximumNonAdjacentCandidates(
            ISet<DungeonCell> southCandidates,
            ulong visualSeed)
        {
            var remaining = new HashSet<DungeonCell>(southCandidates);
            foreach (DungeonCell start in southCandidates
                         .OrderBy(cell => cell.Y)
                         .ThenBy(cell => cell.X))
            {
                if (!remaining.Contains(start))
                {
                    continue;
                }

                var run = new List<DungeonCell>();
                DungeonCell cell = start;
                while (remaining.Remove(cell))
                {
                    run.Add(cell);
                    cell = cell.Offset(1, 0);
                }

                int phase = run.Count % 2 == 0
                    ? (int)(Rank(visualSeed, run[0], 0, "large-hole-phase") & 1UL)
                    : 0;
                for (int index = phase; index < run.Count; index += 2)
                {
                    yield return run[index];
                }
            }
        }

        private void AssignInteriorObstacleConcepts(
            IDictionary<DungeonCell, ProceduralWallVisualRole> roles,
            IEnumerable<DungeonRoomGeometryPlan> rooms,
            ulong visualSeed)
        {
            foreach (DungeonRoomGeometryPlan room in rooms.OrderBy(value => value.RoomId, StringComparer.Ordinal))
            {
                foreach (DungeonCellRect obstacle in room.InteriorWalls
                    .OrderBy(rect => rect.XMin)
                    .ThenBy(rect => rect.YMin)
                    .ThenBy(rect => rect.Width)
                    .ThenBy(rect => rect.Height))
                {
                    string obstacleKey = string.Concat(room.RoomId, ":", obstacle.ToString());
                    ulong obstacleSeed = DeterministicSeedDeriver.DeriveCandidateRank(
                        visualSeed,
                        "interior-obstacle:" + obstacleKey,
                        0);
                    int selectorSeed = unchecked((int)(obstacleSeed ^ (obstacleSeed >> 32)));
                    int conceptIndex = DeterministicWeightedSelector.SelectIndex(
                        selectorSeed,
                        obstacle.XMin,
                        obstacle.YMin,
                        89,
                        _tuning.InteriorObstacle.ConceptWeights);
                    ProceduralWallVisualRole primaryRole = RoleForIndex(conceptIndex);
                    IReadOnlyList<int> roleWeights = ConceptRoleWeights(conceptIndex);
                    DungeonCell[] cells = obstacle.Cells
                        .Where(roles.ContainsKey)
                        .OrderBy(cell => cell)
                        .ToArray();
                    foreach (DungeonCell cell in cells)
                    {
                        int roleIndex = DeterministicWeightedSelector.SelectIndex(
                            selectorSeed,
                            cell.X,
                            cell.Y,
                            97,
                            roleWeights);
                        roles[cell] = RoleForIndex(roleIndex);
                    }

                    EnforceStrictPlurality(roles, cells, primaryRole, obstacleSeed, obstacleKey);
                }
            }
        }

        private IReadOnlyList<int> ConceptRoleWeights(int conceptIndex)
        {
            switch (conceptIndex)
            {
                case 0: return _tuning.InteriorObstacle.BasicRoleWeights;
                case 1: return _tuning.InteriorObstacle.CrackRoleWeights;
                case 2: return _tuning.InteriorObstacle.MossRoleWeights;
                default: throw new ArgumentOutOfRangeException(nameof(conceptIndex));
            }
        }

        private static ProceduralWallVisualRole RoleForIndex(int index)
        {
            switch (index)
            {
                case 0: return ProceduralWallVisualRole.Basic;
                case 1: return ProceduralWallVisualRole.Crack;
                case 2: return ProceduralWallVisualRole.Moss;
                default: throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        private static void EnforceStrictPlurality(
            IDictionary<DungeonCell, ProceduralWallVisualRole> roles,
            IEnumerable<DungeonCell> obstacleCells,
            ProceduralWallVisualRole primaryRole,
            ulong obstacleSeed,
            string obstacleKey)
        {
            DungeonCell[] cells = obstacleCells.ToArray();
            if (cells.Length == 0)
            {
                return;
            }

            int primaryCount = cells.Count(cell => roles[cell] == primaryRole);
            int largestSecondary = cells
                .Where(cell => roles[cell] != primaryRole)
                .GroupBy(cell => roles[cell])
                .Select(group => group.Count())
                .DefaultIfEmpty(0)
                .Max();
            while (primaryCount <= largestSecondary)
            {
                HashSet<ProceduralWallVisualRole> largestSecondaryRoles = cells
                    .Where(cell => roles[cell] != primaryRole)
                    .GroupBy(cell => roles[cell])
                    .Where(group => group.Count() == largestSecondary)
                    .Select(group => group.Key)
                    .ToHashSet();
                DungeonCell cell = cells
                    .Where(candidate => largestSecondaryRoles.Contains(roles[candidate]))
                    .OrderBy(candidate => Rank(
                        obstacleSeed,
                        candidate,
                        0,
                        "interior-plurality:" + obstacleKey))
                    .ThenBy(candidate => candidate)
                    .First();

                roles[cell] = primaryRole;
                primaryCount++;
                largestSecondary = cells
                    .Where(candidate => roles[candidate] != primaryRole)
                    .GroupBy(candidate => roles[candidate])
                    .Select(group => group.Count())
                    .DefaultIfEmpty(0)
                    .Max();
            }
        }

        private static HashSet<DungeonCell> BuildDoorExclusions(
            IEnumerable<DungeonRoomGeometryPlan> rooms)
        {
            var exclusions = new HashSet<DungeonCell>();
            foreach (DungeonCell entrance in rooms.SelectMany(room => room.DoorEntranceCells))
            {
                exclusions.Add(entrance);
                foreach (DungeonCell neighbour in Neighbours(entrance))
                {
                    exclusions.Add(neighbour);
                }
            }

            return exclusions;
        }

        private static CardinalDirection? ResolveInwardDirection(
            DungeonCell wall,
            ISet<DungeonCell> walkableCells,
            ISet<DungeonCell> doorExclusions)
        {
            if (doorExclusions.Contains(wall))
            {
                return null;
            }

            int count = 0;
            CardinalDirection direction = CardinalDirection.North;
            CountDirection(wall.Offset(0, 1), CardinalDirection.North, walkableCells, ref count, ref direction);
            CountDirection(wall.Offset(1, 0), CardinalDirection.East, walkableCells, ref count, ref direction);
            CountDirection(wall.Offset(0, -1), CardinalDirection.South, walkableCells, ref count, ref direction);
            CountDirection(wall.Offset(-1, 0), CardinalDirection.West, walkableCells, ref count, ref direction);
            return count == 1 ? direction : (CardinalDirection?)null;
        }

        private static void CountDirection(
            DungeonCell cell,
            CardinalDirection direction,
            ISet<DungeonCell> walkableCells,
            ref int count,
            ref CardinalDirection onlyDirection)
        {
            if (walkableCells.Contains(cell))
            {
                count++;
                onlyDirection = direction;
            }
        }

        private static int CountConnected(DungeonCell start, ISet<DungeonCell> cells, int limit)
        {
            var visited = new HashSet<DungeonCell> { start };
            var queue = new Queue<DungeonCell>();
            queue.Enqueue(start);
            while (queue.Count > 0 && visited.Count < limit)
            {
                DungeonCell current = queue.Dequeue();
                foreach (DungeonCell neighbour in Neighbours(current))
                {
                    if (cells.Contains(neighbour) && visited.Add(neighbour))
                    {
                        queue.Enqueue(neighbour);
                    }
                }
            }

            return visited.Count;
        }

        private static HashSet<DungeonCell> CollectComponent(
            DungeonCell start,
            ISet<DungeonCell> remaining)
        {
            var component = new HashSet<DungeonCell>();
            var queue = new Queue<DungeonCell>();
            queue.Enqueue(start);
            remaining.Remove(start);
            while (queue.Count > 0)
            {
                DungeonCell current = queue.Dequeue();
                component.Add(current);
                foreach (DungeonCell neighbour in Neighbours(current))
                {
                    if (remaining.Remove(neighbour))
                    {
                        queue.Enqueue(neighbour);
                    }
                }
            }

            return component;
        }

        private static int CountConnectedRole(
            DungeonCell start,
            IDictionary<DungeonCell, ProceduralWallVisualRole> roles,
            ISet<DungeonCell> eligibleCells,
            ProceduralWallVisualRole role,
            int limit)
        {
            var visited = new HashSet<DungeonCell> { start };
            var queue = new Queue<DungeonCell>();
            queue.Enqueue(start);
            while (queue.Count > 0 && visited.Count < limit)
            {
                DungeonCell current = queue.Dequeue();
                foreach (DungeonCell neighbour in Neighbours(current))
                {
                    if (eligibleCells.Contains(neighbour)
                        && roles.TryGetValue(neighbour, out ProceduralWallVisualRole neighbourRole)
                        && neighbourRole == role
                        && visited.Add(neighbour))
                    {
                        queue.Enqueue(neighbour);
                    }
                }
            }

            return visited.Count;
        }

        private static IEnumerable<DungeonCell> Neighbours(DungeonCell cell)
        {
            foreach (DungeonCell offset in NeighbourOffsets)
            {
                yield return cell.Offset(offset.X, offset.Y);
            }
        }

        private static ulong Rank(
            ulong parentSeed,
            DungeonCell cell,
            int cycle,
            string domain) =>
            DeterministicSeedDeriver.DeriveCandidateRank(
                parentSeed,
                string.Concat(
                    domain,
                    ":",
                    cell.X.ToString(CultureInfo.InvariantCulture),
                    ":",
                    cell.Y.ToString(CultureInfo.InvariantCulture)),
                cycle);

        private static ulong MixedCellRank(int seed, DungeonCell cell, ulong salt) =>
            DeterministicSeedDeriver.Mix64(
                unchecked((ulong)(uint)seed)
                ^ unchecked((ulong)(uint)cell.X << 32)
                ^ unchecked((uint)cell.Y)
                ^ salt);

    }
}
