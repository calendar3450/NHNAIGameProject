using System;
using System.Collections.Generic;
using System.Reflection;
using Game.GameFlow;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class NormalEnemyEncounterPolicyTests
    {
        private static readonly NormalEnemyEncounterTuning Tuning =
            NormalEnemyEncounterTuning.CreateDefault();

        [TestCase(775, NormalEnemyRoomSize.VerySmall)]
        [TestCase(776, NormalEnemyRoomSize.Small)]
        [TestCase(819, NormalEnemyRoomSize.Small)]
        [TestCase(820, NormalEnemyRoomSize.Medium)]
        [TestCase(847, NormalEnemyRoomSize.Medium)]
        [TestCase(848, NormalEnemyRoomSize.Large)]
        [TestCase(881, NormalEnemyRoomSize.Large)]
        [TestCase(882, NormalEnemyRoomSize.VeryLarge)]
        public void ClassifyRoomSize_UsesFixedWalkableCellBoundaries(
            int walkableCells,
            NormalEnemyRoomSize expected)
        {
            Assert.That(
                NormalEnemyEncounterPolicy.ClassifyRoomSize(walkableCells, Tuning),
                Is.EqualTo(expected));
        }

        [Test]
        public void CreatePlan_UsesAllFifteenBudgetCombinations()
        {
            int[,] expected =
            {
                { 8, 11, 14 },
                { 9, 12, 16 },
                { 11, 14, 18 },
                { 12, 16, 21 },
                { 14, 18, 24 }
            };
            int[] representativeCells = { 775, 776, 820, 848, 882 };
            NormalEnemyEncounterBand[] bands =
            {
                NormalEnemyEncounterBand.Early,
                NormalEnemyEncounterBand.Mid,
                NormalEnemyEncounterBand.Late
            };

            for (int sizeIndex = 0; sizeIndex < representativeCells.Length; sizeIndex++)
            {
                for (int bandIndex = 0; bandIndex < bands.Length; bandIndex++)
                {
                    RoomEncounterPlan plan = NormalEnemyEncounterPolicy.CreatePlan(
                        representativeCells[sizeIndex],
                        bands[bandIndex],
                        Tuning);

                    Assert.That(
                        plan.TotalEnemyCount,
                        Is.EqualTo(expected[sizeIndex, bandIndex]),
                        $"size={sizeIndex}, band={bands[bandIndex]}");
                    Assert.That(
                        Sum(plan.WaveEnemyCounts),
                        Is.EqualTo(plan.TotalEnemyCount));
                }
            }
        }

        [TestCase(900, NormalEnemyEncounterBand.Early, 9, 5)]
        [TestCase(776, NormalEnemyEncounterBand.Mid, 8, 4)]
        [TestCase(776, NormalEnemyEncounterBand.Late, 10, 6)]
        public void OneReinforcement_AssignsIntegerRemainderToInitialWave(
            int cells,
            NormalEnemyEncounterBand band,
            int initial,
            int reinforcement)
        {
            RoomEncounterPlan plan = NormalEnemyEncounterPolicy.CreatePlan(cells, band, Tuning);

            Assert.That(plan.WaveEnemyCounts, Is.EqualTo(new[] { initial, reinforcement }));
            Assert.That(plan.ReinforcementWaveCount, Is.EqualTo(1));
            Assert.That(plan.ReinforcementTriggerAliveCount, Is.EqualTo(initial / 2));
        }

        [TestCase(820, NormalEnemyEncounterBand.Mid, 8, 3, 3)]
        [TestCase(820, NormalEnemyEncounterBand.Late, 10, 4, 4)]
        [TestCase(848, NormalEnemyEncounterBand.Mid, 8, 4, 4)]
        public void TwoReinforcements_PreserveTotalAndPrioritizeInitialRemainder(
            int cells,
            NormalEnemyEncounterBand band,
            int initial,
            int first,
            int second)
        {
            RoomEncounterPlan plan = NormalEnemyEncounterPolicy.CreatePlan(cells, band, Tuning);

            Assert.That(plan.WaveEnemyCounts, Is.EqualTo(new[] { initial, first, second }));
            Assert.That(plan.ReinforcementWaveCount, Is.EqualTo(2));
            Assert.That(Sum(plan.WaveEnemyCounts), Is.EqualTo(plan.TotalEnemyCount));
        }

        [Test]
        public void EligibleBands_PreserveExistingProgressionContract()
        {
            Assert.That(
                NormalEnemyEncounterPolicy.GetEligibleBands(NormalEnemyEncounterBand.Early),
                Is.EqualTo(NormalEnemyEncounterBand.Early));
            Assert.That(
                NormalEnemyEncounterPolicy.GetEligibleBands(NormalEnemyEncounterBand.Mid),
                Is.EqualTo(NormalEnemyEncounterBand.Early | NormalEnemyEncounterBand.Mid));
            Assert.That(
                NormalEnemyEncounterPolicy.GetEligibleBands(NormalEnemyEncounterBand.Late),
                Is.EqualTo(
                    NormalEnemyEncounterBand.Early
                    | NormalEnemyEncounterBand.Mid
                    | NormalEnemyEncounterBand.Late));
        }

        [Test]
        public void MaximumBudget_PreservesTwelveConcurrentEnemiesAndThirtyIndicators()
        {
            RoomEncounterPlan plan = NormalEnemyEncounterPolicy.CreatePlan(
                882,
                NormalEnemyEncounterBand.Late,
                Tuning);

            Assert.That(plan.TotalEnemyCount, Is.EqualTo(24));
            Assert.That(plan.WaveEnemyCounts, Is.EqualTo(new[] { 12, 6, 6 }));
            Assert.That(Tuning.IndicatorPoolCapacity, Is.EqualTo(30));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void CreatePlan_RejectsNonPositiveWalkableArea(int walkableCells)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => NormalEnemyEncounterPolicy.CreatePlan(
                    walkableCells,
                    NormalEnemyEncounterBand.Early,
                    Tuning));
        }

        [TestCase(NormalEnemyEncounterBand.None)]
        [TestCase(NormalEnemyEncounterBand.Early | NormalEnemyEncounterBand.Mid)]
        public void CreatePlan_RejectsNonTierBand(NormalEnemyEncounterBand band)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => NormalEnemyEncounterPolicy.CreatePlan(820, band, Tuning));
        }

        [Test]
        public void LegacyCreatePlan_RemainsAvailableUntilCoordinatorMigration()
        {
            RoomEncounterPlan plan = NormalEnemyEncounterPolicy.CreatePlan(
                4,
                NormalEnemyEncounterBand.Mid);

            Assert.That(plan.GraphDistance, Is.EqualTo(4));
            Assert.That(plan.TotalWeakEnemyCount, Is.EqualTo(3));
            Assert.That(plan.EliteBand, Is.EqualTo(NormalEnemyEncounterBand.Mid));
            Assert.That(plan.WaveEnemyCounts, Is.Empty);
        }

        [Test]
        public void Tuning_GetEnemyBudgetRejectsCombinedBand()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => Tuning.GetEnemyBudget(
                    NormalEnemyRoomSize.Medium,
                    NormalEnemyEncounterBand.Early | NormalEnemyEncounterBand.Mid));
        }

        [Test]
        public void Settings_ToTuningReturnsValidatedSnapshotAndRejectsInvalidAuthoringData()
        {
            NormalEnemyEncounterSettings settings =
                ScriptableObject.CreateInstance<NormalEnemyEncounterSettings>();
            try
            {
                Assert.That(
                    settings.ToTuning().GetEnemyBudget(
                        NormalEnemyRoomSize.VeryLarge,
                        NormalEnemyEncounterBand.Late),
                    Is.EqualTo(24));

                FieldInfo boundaries = typeof(NormalEnemyEncounterSettings).GetField(
                    "walkableCellUpperBoundaries",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(boundaries, Is.Not.Null);
                boundaries.SetValue(settings, new[] { 776, 776, 848, 882 });

                Assert.Throws<InvalidOperationException>(() => settings.ToTuning());
                Assert.That(settings.TryToTuning(out _, out string error), Is.False);
                Assert.That(error, Does.Contain("invalid"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Settings_TryToTuningRejectsBudgetThatWouldCreateAnEmptyWave()
        {
            NormalEnemyEncounterSettings settings =
                ScriptableObject.CreateInstance<NormalEnemyEncounterSettings>();
            try
            {
                FieldInfo budgets = typeof(NormalEnemyEncounterSettings).GetField(
                    "enemyBudgets",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(budgets, Is.Not.Null);
                budgets.SetValue(
                    settings,
                    new[]
                    {
                        1, 11, 14,
                        9, 12, 16,
                        11, 14, 18,
                        12, 16, 21,
                        14, 18, 24
                    });

                Assert.That(settings.TryToTuning(out _, out string error), Is.False);
                Assert.That(error, Does.Contain("empty wave"));
                Assert.Throws<InvalidOperationException>(() => settings.ToTuning());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void AuthoredSettingsAsset_MatchesDefaultBudgetsWaveSplitsAndIndicatorCapacity()
        {
            const string assetPath =
                "Assets/ScriptableObjects/Combat/NormalEnemyEncounterSettings.asset";
            NormalEnemyEncounterSettings settings =
                AssetDatabase.LoadAssetAtPath<NormalEnemyEncounterSettings>(assetPath);

            Assert.That(settings, Is.Not.Null, $"Missing encounter settings asset at {assetPath}.");
            Assert.That(
                settings.TryToTuning(out NormalEnemyEncounterTuning actual, out string error),
                Is.True,
                error);

            NormalEnemyEncounterTuning expected = NormalEnemyEncounterTuning.CreateDefault();
            int[] representativeCells = { 775, 776, 820, 848, 882 };
            NormalEnemyEncounterBand[] bands =
            {
                NormalEnemyEncounterBand.Early,
                NormalEnemyEncounterBand.Mid,
                NormalEnemyEncounterBand.Late
            };

            for (int sizeIndex = 0; sizeIndex < representativeCells.Length; sizeIndex++)
            {
                NormalEnemyRoomSize size = (NormalEnemyRoomSize)sizeIndex;
                for (int bandIndex = 0; bandIndex < bands.Length; bandIndex++)
                {
                    NormalEnemyEncounterBand band = bands[bandIndex];
                    string caseLabel = $"size={size}, band={band}";

                    Assert.That(
                        actual.GetEnemyBudget(size, band),
                        Is.EqualTo(expected.GetEnemyBudget(size, band)),
                        caseLabel);

                    RoomEncounterPlan actualPlan = NormalEnemyEncounterPolicy.CreatePlan(
                        representativeCells[sizeIndex],
                        band,
                        actual);
                    RoomEncounterPlan expectedPlan = NormalEnemyEncounterPolicy.CreatePlan(
                        representativeCells[sizeIndex],
                        band,
                        expected);
                    Assert.That(
                        actualPlan.WaveEnemyCounts,
                        Is.EqualTo(expectedPlan.WaveEnemyCounts),
                        caseLabel);
                }
            }

            Assert.That(actual.IndicatorPoolCapacity, Is.EqualTo(30));
        }

        private static int Sum(IReadOnlyList<int> values)
        {
            int sum = 0;
            for (int index = 0; index < values.Count; index++)
            {
                sum += values[index];
            }

            return sum;
        }
    }
}
