using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.GameFlow.ProceduralLevel;
using Game.Infrastructure.Randomness;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Game.Tests.EditMode
{
    public sealed class ProceduralWallVisualPolicyTests
    {
        private static readonly DungeonCell[] NeighbourOffsets =
        {
            new DungeonCell(1, 0),
            new DungeonCell(-1, 0),
            new DungeonCell(0, 1),
            new DungeonCell(0, -1)
        };

        [Test]
        public void Create_SamePlanAndSeed_ReturnsStableCompleteSnapshot()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();
            var policy = new ProceduralWallVisualPolicy();

            ProceduralWallVisualPlan first = policy.Create(plan, 42);
            ProceduralWallVisualPlan second = policy.Create(plan, 42);
            ProceduralWallVisualPlan differentSeed = policy.Create(plan, 314159);

            Assert.That(first.Decisions.Keys, Is.EquivalentTo(plan.Geometry.WallCells));
            Assert.That(second.ToSnapshot(), Is.EqualTo(first.ToSnapshot()));
            Assert.That(differentSeed.ToSnapshot(), Is.Not.EqualTo(first.ToSnapshot()));
        }

        [Test]
        public void DefaultTuning_MatchesApprovedWallVisualValues()
        {
            var tuning = new ProceduralWallVisualTuning();

            Assert.That(tuning.AgedCoverage, Is.EqualTo(0.24f));
            Assert.That(tuning.MinimumClusterSize, Is.EqualTo(4));
            Assert.That(tuning.MaximumClusterSize, Is.EqualTo(8));
            Assert.That(tuning.ClusterWeights, Is.EqualTo(new[] { 5, 3, 1 }));
            Assert.That(tuning.OutsideWeights, Is.EqualTo(new[] { 90, 6, 4 }));
            Assert.That(tuning.LargeHoleCoverage, Is.EqualTo(0.0005f));
            Assert.That(tuning.InteriorObstacle.ConceptWeights, Is.EqualTo(new[] { 40, 30, 30 }));
            Assert.That(tuning.InteriorObstacle.BasicRoleWeights, Is.EqualTo(new[] { 80, 12, 8 }));
            Assert.That(tuning.InteriorObstacle.CrackRoleWeights, Is.EqualTo(new[] { 30, 60, 10 }));
            Assert.That(tuning.InteriorObstacle.MossRoleWeights, Is.EqualTo(new[] { 30, 10, 60 }));
        }

        [TestCase(7)]
        [TestCase(42)]
        [TestCase(314159)]
        public void Create_DefaultTuning_RespectsClusterAndLightWearLimits(int seed)
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(seed), seed).Generate();
            ProceduralWallVisualPlan result = new ProceduralWallVisualPolicy().Create(plan, seed);
            var interiorWallCells = new HashSet<DungeonCell>(
                plan.Geometry.Rooms.SelectMany(room => room.InteriorWalls).SelectMany(rect => rect.Cells));
            var clustered = result.Decisions.Values
                .Where(decision => decision.IsAgedCluster)
                .Select(decision => decision.Cell)
                .ToHashSet();

            List<HashSet<DungeonCell>> clusters = Components(clustered);
            Assert.That(clusters, Is.Not.Empty);
            Assert.That(clusters.All(cluster => cluster.Count >= 4 && cluster.Count <= 8), Is.True);
            for (int first = 0; first < clusters.Count; first++)
            {
                for (int second = first + 1; second < clusters.Count; second++)
                {
                    Assert.That(clusters[first].Any(cell => HasNeighbour(cell, clusters[second])), Is.False,
                        "Aged clusters must not merge through adjacent boundary cells.");
                }
            }

            ProceduralWallVisualDecision[] outside = result.Decisions.Values
                .Where(decision => !decision.IsAgedCluster
                    && !interiorWallCells.Contains(decision.Cell))
                .ToArray();
            int lightWear = outside.Count(decision =>
                decision.Role == ProceduralWallVisualRole.Crack
                || decision.Role == ProceduralWallVisualRole.Moss);
            Assert.That(lightWear, Is.LessThanOrEqualTo((int)Math.Floor(outside.Length * 0.10f)));
            foreach (ProceduralWallVisualRole role in new[]
                     {
                         ProceduralWallVisualRole.Crack,
                         ProceduralWallVisualRole.Moss
                     })
            {
                HashSet<DungeonCell> cells = outside
                    .Where(decision => decision.Role == role)
                    .Select(decision => decision.Cell)
                    .ToHashSet();
                Assert.That(Components(cells).All(component => component.Count <= 2), Is.True,
                    $"Outside-cluster {role} runs must contain at most two connected cells.");

                HashSet<DungeonCell> allRoleCells = result.Decisions.Values
                    .Where(decision => decision.Role == role
                        && !interiorWallCells.Contains(decision.Cell))
                    .Select(decision => decision.Cell)
                    .ToHashSet();
                Assert.That(Components(allRoleCells).All(component => component.Count <= 3), Is.True,
                    $"Global {role} components must contain at most three connected cells.");
            }
        }

        [TestCase(ProceduralWallVisualRole.Crack, 1, 0, 0, 0, 1, 0)]
        [TestCase(ProceduralWallVisualRole.Moss, 0, 1, 0, 0, 0, 1)]
        public void Create_ForcedClusterAndOutsideWear_CapsGlobalComponents(
            ProceduralWallVisualRole role,
            int clusterCrackWeight,
            int clusterMossWeight,
            int clusterCollapsedWeight,
            int outsideBasicWeight,
            int outsideCrackWeight,
            int outsideMossWeight)
        {
            DungeonFloorPlan plan = CreateSingleRoomPlan(
                new DungeonCellRect(0, 0, 12, 8).Cells,
                Array.Empty<DungeonCellRect>(),
                Array.Empty<DungeonDoorGeometryPlan>());
            var tuning = new ProceduralWallVisualTuning(
                agedCoverage: 0.5f,
                minimumClusterSize: 4,
                maximumClusterSize: 4,
                clusterCrackWeight: clusterCrackWeight,
                clusterMossWeight: clusterMossWeight,
                clusterCollapsedWeight: clusterCollapsedWeight,
                outsideBasicWeight: outsideBasicWeight,
                outsideCrackWeight: outsideCrackWeight,
                outsideMossWeight: outsideMossWeight,
                largeHoleCoverage: 0f);

            ProceduralWallVisualPlan result = new ProceduralWallVisualPolicy(tuning).Create(plan, 31);
            ProceduralWallVisualDecision[] clusteredDecisions = result.Decisions.Values
                .Where(decision => decision.IsAgedCluster)
                .ToArray();
            HashSet<DungeonCell> clustered = clusteredDecisions
                .Select(decision => decision.Cell)
                .ToHashSet();
            HashSet<DungeonCell> outside = result.Decisions.Values
                .Where(decision => !decision.IsAgedCluster)
                .Select(decision => decision.Cell)
                .ToHashSet();
            HashSet<DungeonCell> roleCells = result.Decisions.Values
                .Where(decision => decision.Role == role)
                .Select(decision => decision.Cell)
                .ToHashSet();

            Assert.That(clustered.Any(cell => HasNeighbour(cell, outside)), Is.True,
                "The fixture must join cluster and outside assignments across a wall boundary.");
            Assert.That(clusteredDecisions.All(decision =>
                    decision.Role == ProceduralWallVisualRole.Crack
                    || decision.Role == ProceduralWallVisualRole.Moss
                    || decision.Role == ProceduralWallVisualRole.Collapsed),
                Is.True,
                "Aged-cluster cells must retain an aged visual role after global component capping.");
            Assert.That(result.Decisions.Values
                    .Where(decision => decision.Role == ProceduralWallVisualRole.Collapsed)
                    .All(decision => decision.InwardDirection == CardinalDirection.North),
                Is.True,
                "Collapsed walls may appear only on the approved bottom course.");
            Assert.That(roleCells, Is.Not.Empty);
            Assert.That(Components(roleCells).All(component => component.Count <= 3), Is.True);
        }

        [TestCase(1, 0)]
        [TestCase(0, 1)]
        public void Create_DirectionlessForcedClusterWear_ReassignsOpaqueRolesWithinGlobalCaps(
            int clusterCrackWeight,
            int clusterMossWeight)
        {
            var directionlessBoundary = new DungeonDoorGeometryPlan(
                "directionless-boundary",
                "directionless-boundary",
                CardinalDirection.North,
                new DungeonCellRect(-1, -1, 14, 10));
            DungeonFloorPlan plan = CreateSingleRoomPlan(
                new DungeonCellRect(0, 0, 12, 8).Cells,
                Array.Empty<DungeonCellRect>(),
                new[] { directionlessBoundary });
            var tuning = new ProceduralWallVisualTuning(
                agedCoverage: 0.5f,
                minimumClusterSize: 4,
                maximumClusterSize: 4,
                clusterCrackWeight: clusterCrackWeight,
                clusterMossWeight: clusterMossWeight,
                clusterCollapsedWeight: 0,
                outsideBasicWeight: 1,
                outsideCrackWeight: 0,
                outsideMossWeight: 0,
                largeHoleCoverage: 0f);
            var policy = new ProceduralWallVisualPolicy(tuning);

            ProceduralWallVisualPlan result = policy.Create(plan, 31);
            ProceduralWallVisualPlan repeated = policy.Create(plan, 31);
            ProceduralWallVisualDecision[] clustered = result.Decisions.Values
                .Where(decision => decision.IsAgedCluster)
                .ToArray();

            Assert.That(repeated.ToSnapshot(), Is.EqualTo(result.ToSnapshot()));
            Assert.That(Components(clustered.Select(decision => decision.Cell).ToHashSet())
                    .Any(component => component.Count == 4),
                Is.True,
                "The fixture must exercise a forced four-cell aged cluster.");
            Assert.That(clustered.All(decision => !decision.InwardDirection.HasValue), Is.True);
            Assert.That(clustered.All(decision =>
                    decision.Role == ProceduralWallVisualRole.Crack
                    || decision.Role == ProceduralWallVisualRole.Moss),
                Is.True,
                "Directionless aged cells must retain a safe opaque aged role.");
            Assert.That(clustered.Select(decision => decision.Role),
                Does.Contain(ProceduralWallVisualRole.Crack));
            Assert.That(clustered.Select(decision => decision.Role),
                Does.Contain(ProceduralWallVisualRole.Moss));
            foreach (ProceduralWallVisualRole role in new[]
                     {
                         ProceduralWallVisualRole.Crack,
                         ProceduralWallVisualRole.Moss
                     })
            {
                HashSet<DungeonCell> cells = result.Decisions.Values
                    .Where(decision => decision.Role == role)
                    .Select(decision => decision.Cell)
                    .ToHashSet();
                Assert.That(Components(cells).All(component => component.Count <= 3), Is.True,
                    $"Global {role} components must contain at most three connected cells.");
            }

            Assert.That(result.Decisions.Values
                    .Where(decision => decision.Role == ProceduralWallVisualRole.Collapsed)
                    .All(decision => decision.InwardDirection == CardinalDirection.North),
                Is.True);
        }

        [Test]
        public void Create_InwardDirection_RequiresOneWalkableNeighbourAndAvoidsDoors()
        {
            var door = new DungeonDoorGeometryPlan(
                "door-a",
                "connection-a",
                CardinalDirection.North,
                new DungeonCellRect(0, 2, 1, 1));
            DungeonFloorPlan plan = CreateSingleRoomPlan(
                new DungeonCellRect(-2, -2, 5, 5).Cells,
                new[] { new DungeonCellRect(0, 0, 1, 1) },
                new[] { door });

            ProceduralWallVisualPlan result = new ProceduralWallVisualPolicy().Create(plan, 11);

            Assert.That(result.DecisionFor(new DungeonCell(0, -3)).InwardDirection,
                Is.EqualTo(CardinalDirection.North));
            Assert.That(result.DecisionFor(new DungeonCell(3, 0)).InwardDirection,
                Is.EqualTo(CardinalDirection.West));
            Assert.That(result.DecisionFor(new DungeonCell(0, 3)).InwardDirection, Is.Null,
                "Door sockets and their four-neighbour boundary must reject directional openings.");
            Assert.That(result.DecisionFor(new DungeonCell(0, 0)).InwardDirection, Is.Null,
                "Interior obstacle cells do not expose exterior direction metadata.");
        }

        [Test]
        public void Create_LargeHoleSelection_ReachesLegacyTargetOnSouthIdentityCourse()
        {
            DungeonFloorPlan plan = CreateSingleRoomPlan(
                new DungeonCellRect(0, 0, 12, 8).Cells,
                Array.Empty<DungeonCellRect>(),
                Array.Empty<DungeonDoorGeometryPlan>());
            var tuning = new ProceduralWallVisualTuning(
                agedCoverage: 0f,
                largeHoleCoverage: 0.1f);

            ProceduralWallVisualPlan result = new ProceduralWallVisualPolicy(tuning).Create(plan, 19);
            ProceduralWallVisualDecision[] holes = result.Decisions.Values
                    .Where(decision => decision.Role == ProceduralWallVisualRole.LargeHole)
                    .ToArray();
            HashSet<DungeonCell> holeCells = holes.Select(decision => decision.Cell).ToHashSet();
            int expectedTarget = (int)Math.Floor(result.Decisions.Values.Count(decision =>
                decision.InwardDirection.HasValue) * 0.1f);

            Assert.That(holes, Has.Length.EqualTo(expectedTarget));
            Assert.That(holes.All(decision => decision.InwardDirection == CardinalDirection.South),
                Is.True);
            Assert.That(holes.All(decision => decision.QuarterTurnsCounterClockwise == 0), Is.True);
            Assert.That(holeCells.All(cell => !HasNeighbour(cell, holeCells)), Is.True);
        }

        [Test]
        public void Create_ForcedLargeHoleSelection_IsNonEmptyAndNonAdjacent()
        {
            DungeonFloorPlan plan = CreateSingleRoomPlan(
                new DungeonCellRect(0, 0, 12, 8).Cells,
                Array.Empty<DungeonCellRect>(),
                Array.Empty<DungeonDoorGeometryPlan>());
            var tuning = new ProceduralWallVisualTuning(
                agedCoverage: 0f,
                largeHoleCoverage: 1f);

            ProceduralWallVisualPlan result = new ProceduralWallVisualPolicy(tuning).Create(plan, 19);
            HashSet<DungeonCell> holes = result.Decisions.Values
                .Where(decision => decision.Role == ProceduralWallVisualRole.LargeHole)
                .Select(decision => decision.Cell)
                .ToHashSet();

            Assert.That(holes, Is.Not.Empty, "The forced fixture must execute the selection path.");
            Assert.That(holes.All(cell => !HasNeighbour(cell, holes)), Is.True);
            Assert.That(holes.All(cell =>
                result.DecisionFor(cell).InwardDirection == CardinalDirection.South), Is.True);
            int safeCandidateCount = result.Decisions.Values.Count(decision =>
                decision.InwardDirection.HasValue);
            HashSet<DungeonCell> southCandidates = result.Decisions.Values
                .Where(decision => decision.InwardDirection == CardinalDirection.South)
                .Select(decision => decision.Cell)
                .ToHashSet();
            Assert.That(holes, Has.Count.EqualTo(MaximumHorizontalNonAdjacentCount(southCandidates)));
            Assert.That(holes.Count, Is.LessThan(safeCandidateCount),
                "Placement must clamp the legacy target to the South nonadjacent capacity.");
        }

        [Test]
        public void Create_Seed42DefaultTuning_SelectsOneNonAdjacentLargeHole()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();

            ProceduralWallVisualPlan result = new ProceduralWallVisualPolicy().Create(plan, 42);
            HashSet<DungeonCell> holes = result.Decisions.Values
                .Where(decision => decision.Role == ProceduralWallVisualRole.LargeHole)
                .Select(decision => decision.Cell)
                .ToHashSet();

            Assert.That(holes, Has.Count.EqualTo(1));
            Assert.That(holes.All(cell => !HasNeighbour(cell, holes)), Is.True);
            Assert.That(holes.All(cell =>
                result.DecisionFor(cell).InwardDirection == CardinalDirection.South), Is.True);
        }

        [Test]
        public void Create_ForcedInteriorConcepts_UseAllowedRolesAndStrictPlurality()
        {
            var sizes = new[] { (2, 2), (2, 3), (3, 2), (3, 3) };
            ProceduralWallVisualRole[] concepts =
            {
                ProceduralWallVisualRole.Basic,
                ProceduralWallVisualRole.Crack,
                ProceduralWallVisualRole.Moss
            };
            foreach (ProceduralWallVisualRole concept in concepts)
            {
                foreach ((int width, int height) in sizes)
                {
                    var obstacle = new DungeonCellRect(3, 3, width, height);
                    DungeonFloorPlan plan = CreateSingleRoomPlan(
                        new DungeonCellRect(0, 0, 12, 10).Cells,
                        new[] { obstacle },
                        Array.Empty<DungeonDoorGeometryPlan>());
                    ProceduralWallVisualTuning tuning = CreateForcedConceptTuning(concept);

                    foreach (int seed in new[] { 7, 42, 314159 })
                    {
                        ProceduralWallVisualPlan result =
                            new ProceduralWallVisualPolicy(tuning).Create(plan, seed);
                        ProceduralWallVisualDecision[] decisions = obstacle.Cells
                            .Select(result.DecisionFor)
                            .ToArray();
                        int primaryCount = decisions.Count(decision => decision.Role == concept);
                        int largestSecondary = decisions
                            .Where(decision => decision.Role != concept)
                            .GroupBy(decision => decision.Role)
                            .Select(group => group.Count())
                            .DefaultIfEmpty(0)
                            .Max();

                        Assert.That(primaryCount, Is.GreaterThan(largestSecondary),
                            $"{concept} must be a strict plurality for {width}x{height}, seed {seed}.");
                        Assert.That(decisions.All(decision =>
                                decision.Role == ProceduralWallVisualRole.Basic
                                || decision.Role == ProceduralWallVisualRole.Crack
                                || decision.Role == ProceduralWallVisualRole.Moss),
                            Is.True);
                        Assert.That(decisions.All(decision => !decision.InwardDirection.HasValue), Is.True);
                        Assert.That(decisions.All(decision =>
                            decision.QuarterTurnsCounterClockwise == 0), Is.True);
                    }
                }
            }
        }

        [Test]
        public void Create_AllWallDecisions_UseIdentityMetadataAndSpecialRoleEligibility()
        {
            DungeonFloorPlan plan = new DungeonPlanGenerator(new SessionRandomProvider(42), 42).Generate();

            ProceduralWallVisualPlan result = new ProceduralWallVisualPolicy().Create(plan, 42);

            Assert.That(result.Decisions.Values.All(decision =>
                decision.QuarterTurnsCounterClockwise == 0), Is.True);
            Assert.That(result.Decisions.Values
                    .Where(decision => decision.Role == ProceduralWallVisualRole.Collapsed)
                    .All(decision => decision.InwardDirection == CardinalDirection.North),
                Is.True);
            Assert.That(result.Decisions.Values
                    .Where(decision => decision.Role == ProceduralWallVisualRole.LargeHole)
                    .All(decision => decision.InwardDirection == CardinalDirection.South),
                Is.True);
        }

        [Test]
        public void Create_ForcedCollapsedSampling_RejectsEveryNonNorthDirection()
        {
            DungeonFloorPlan plan = CreateSingleRoomPlan(
                new DungeonCellRect(0, 0, 12, 8).Cells,
                Array.Empty<DungeonCellRect>(),
                Array.Empty<DungeonDoorGeometryPlan>());
            var tuning = new ProceduralWallVisualTuning(
                agedCoverage: 1f,
                minimumClusterSize: 1,
                maximumClusterSize: 1,
                clusterCrackWeight: 0,
                clusterMossWeight: 0,
                clusterCollapsedWeight: 1,
                outsideBasicWeight: 1,
                outsideCrackWeight: 0,
                outsideMossWeight: 0,
                largeHoleCoverage: 0f);

            var directionalClusterCells = new List<ProceduralWallVisualDecision>();
            foreach (int seed in new[] { 7, 31, 42, 314159 })
            {
                ProceduralWallVisualPlan result =
                    new ProceduralWallVisualPolicy(tuning).Create(plan, seed);
                directionalClusterCells.AddRange(result.Decisions.Values
                    .Where(decision => decision.IsAgedCluster && decision.InwardDirection.HasValue));
            }

            CollectionAssert.AreEquivalent(
                new[]
                {
                    CardinalDirection.North,
                    CardinalDirection.East,
                    CardinalDirection.South,
                    CardinalDirection.West
                },
                directionalClusterCells.Select(decision => decision.InwardDirection.Value).Distinct());
            Assert.That(directionalClusterCells
                    .Where(decision => decision.InwardDirection != CardinalDirection.North)
                    .All(decision => decision.Role != ProceduralWallVisualRole.Collapsed),
                Is.True);
            Assert.That(directionalClusterCells
                    .Where(decision => decision.Role == ProceduralWallVisualRole.Collapsed)
                    .All(decision => decision.InwardDirection == CardinalDirection.North),
                Is.True);
        }

        [Test]
        public void Create_InteriorObstacleConcept_IsIndependentOfSiblingObstacles()
        {
            var first = new DungeonCellRect(2, 2, 2, 3);
            var second = new DungeonCellRect(7, 4, 3, 2);
            DungeonCell[] floor = new DungeonCellRect(0, 0, 12, 10).Cells.ToArray();
            DungeonFloorPlan single = CreateSingleRoomPlan(
                floor,
                new[] { first },
                Array.Empty<DungeonDoorGeometryPlan>());
            DungeonFloorPlan combined = CreateSingleRoomPlan(
                floor,
                new[] { first, second },
                Array.Empty<DungeonDoorGeometryPlan>());
            var policy = new ProceduralWallVisualPolicy();

            ProceduralWallVisualPlan singleResult = policy.Create(single, 42);
            ProceduralWallVisualPlan combinedResult = policy.Create(combined, 42);

            foreach (DungeonCell cell in first.Cells)
            {
                Assert.That(combinedResult.DecisionFor(cell).Role,
                    Is.EqualTo(singleResult.DecisionFor(cell).Role));
            }
        }

        private static ProceduralWallVisualTuning CreateForcedConceptTuning(
            ProceduralWallVisualRole concept) =>
            new ProceduralWallVisualTuning(
                agedCoverage: 0f,
                largeHoleCoverage: 0f,
                interiorObstacle: new ProceduralWallVisualTuning.InteriorObstacleVisualTuning(
                    basicConceptWeight: concept == ProceduralWallVisualRole.Basic ? 1 : 0,
                    crackConceptWeight: concept == ProceduralWallVisualRole.Crack ? 1 : 0,
                    mossConceptWeight: concept == ProceduralWallVisualRole.Moss ? 1 : 0));

        private static DungeonFloorPlan CreateSingleRoomPlan(
            IEnumerable<DungeonCell> floor,
            IEnumerable<DungeonCellRect> interiorWalls,
            IEnumerable<DungeonDoorGeometryPlan> doors)
        {
            DungeonCell[] floorCells = floor.ToArray();
            DungeonFloorPlan source = new DungeonPlanGenerator(
                new SessionRandomProvider(65),
                65).Generate();
            DungeonRoomPlan room = source.Rooms.First(candidate =>
                candidate.Kind == DungeonRoomKind.DirectCombat);
            var roomGeometry = new DungeonRoomGeometryPlan(
                room.Id,
                DungeonCellRect.Encapsulate(floorCells),
                DungeonRoomShapeKind.Rectangle,
                floorCells,
                doors,
                interiorWalls,
                Array.Empty<DungeonCellRect>(),
                DungeonCellRect.Encapsulate(floorCells).Center,
                Array.Empty<DungeonCell>(),
                Array.Empty<DungeonCell>(),
                null,
                null,
                Array.Empty<DungeonCell>());
            var geometry = new DungeonFloorGeometryPlan(
                new[] { roomGeometry },
                Array.Empty<DungeonCorridorPlan>());
            return (DungeonFloorPlan)Activator.CreateInstance(
                typeof(DungeonFloorPlan),
                BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                new object[]
                {
                    source.Rooms,
                    source.Connections,
                    source.StartRoomId,
                    source.BossRoomId,
                    geometry
                },
                null);
        }

        private static List<HashSet<DungeonCell>> Components(HashSet<DungeonCell> cells)
        {
            var remaining = new HashSet<DungeonCell>(cells);
            var result = new List<HashSet<DungeonCell>>();
            while (remaining.Count > 0)
            {
                DungeonCell start = remaining.OrderBy(cell => cell).First();
                var component = new HashSet<DungeonCell> { start };
                var queue = new Queue<DungeonCell>();
                queue.Enqueue(start);
                remaining.Remove(start);
                while (queue.Count > 0)
                {
                    DungeonCell current = queue.Dequeue();
                    foreach (DungeonCell offset in NeighbourOffsets)
                    {
                        DungeonCell next = current.Offset(offset.X, offset.Y);
                        if (remaining.Remove(next))
                        {
                            component.Add(next);
                            queue.Enqueue(next);
                        }
                    }
                }

                result.Add(component);
            }

            return result;
        }

        private static bool HasNeighbour(DungeonCell cell, ISet<DungeonCell> cells) =>
            NeighbourOffsets.Any(offset => cells.Contains(cell.Offset(offset.X, offset.Y)));

        private static int MaximumHorizontalNonAdjacentCount(ISet<DungeonCell> cells)
        {
            var remaining = new HashSet<DungeonCell>(cells);
            int total = 0;
            foreach (DungeonCell start in cells.OrderBy(cell => cell.Y).ThenBy(cell => cell.X))
            {
                if (!remaining.Remove(start))
                {
                    continue;
                }

                int length = 1;
                DungeonCell next = start.Offset(1, 0);
                while (remaining.Remove(next))
                {
                    length++;
                    next = next.Offset(1, 0);
                }

                total += (length + 1) / 2;
            }

            return total;
        }

    }

    public sealed class ProceduralLevelThemeWallRoleTests
    {
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object created in _created)
            {
                if (created != null)
                {
                    UnityEngine.Object.DestroyImmediate(created);
                }
            }
        }

        [Test]
        public void Validate_RequiresSixNamedWallRolesInOrder()
        {
            ProceduralLevelTheme valid = CreateTheme(CreateWallTiles());
            Assert.DoesNotThrow(valid.Validate);
            Assert.That(valid.WallTileFor(ProceduralWallVisualRole.Collapsed).name,
                Is.EqualTo("temple_wall_3"));

            TileBase[] wrongCount = CreateWallTiles().Take(5).ToArray();
            Assert.Throws<InvalidOperationException>(() => CreateTheme(wrongCount).Validate());

            TileBase[] wrongOrder = CreateWallTiles();
            (wrongOrder[1], wrongOrder[2]) = (wrongOrder[2], wrongOrder[1]);
            Assert.Throws<InvalidOperationException>(() => CreateTheme(wrongOrder).Validate());

            TileBase[] nullRole = CreateWallTiles();
            nullRole[4] = null;
            Assert.Throws<InvalidOperationException>(() => CreateTheme(nullRole).Validate());
        }

        private ProceduralLevelTheme CreateTheme(TileBase[] walls)
        {
            Tile floor = CreateTile("floor");
            Tile pit = CreateTile("pit");
            var theme = new ProceduralLevelTheme();
            theme.Configure(
                new TileBase[] { floor },
                new[] { 1 },
                walls,
                new TileBase[] { pit },
                floor.sprite,
                floor.sprite);
            return theme;
        }

        private TileBase[] CreateWallTiles() => Enumerable.Range(0, 6)
            .Select(index => (TileBase)CreateTile($"temple_wall_{index}"))
            .ToArray();

        private Tile CreateTile(string name)
        {
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0f), 1f);
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.name = name;
            tile.sprite = sprite;
            _created.Add(tile);
            _created.Add(sprite);
            _created.Add(texture);
            return tile;
        }
    }
}
