using System;
using System.Collections.Generic;

namespace Game.GameFlow
{
    public readonly struct EncounterColorToken
    {
        public EncounterColorToken(byte red, byte green, byte blue, byte alpha)
        {
            Red = red;
            Green = green;
            Blue = blue;
            Alpha = alpha;
        }

        public byte Red { get; }
        public byte Green { get; }
        public byte Blue { get; }
        public byte Alpha { get; }
    }

    /// <summary>
    /// Validated immutable snapshot consumed by encounter policies. Arrays are cloned at
    /// both boundaries so an Inspector asset cannot mutate an active encounter.
    /// </summary>
    public sealed class NormalEnemyEncounterTuning
    {
        public const int RoomSizeCount = 5;
        public const int ProgressBandCount = 3;

        private readonly int[] _walkableCellUpperBoundaries;
        private readonly int[] _enemyBudgets;

        public NormalEnemyEncounterTuning(
            int[] walkableCellUpperBoundaries,
            int[] enemyBudgets,
            float oneReinforcementInitialRatio,
            float oneReinforcementRatio,
            float twoReinforcementInitialRatio,
            float twoReinforcementFirstRatio,
            float twoReinforcementSecondRatio,
            float reinforcementAliveRatio,
            int stationaryCapDivisor,
            float midUpperPoolRatio,
            int midUpperPoolMinimum,
            float lateUpperPoolRatio,
            int lateUpperPoolMinimum,
            int lateSmallWaveThreshold,
            int smallWaveUpperPoolMinimum,
            int firstDiversityWaveSize,
            int firstDiversityMinimum,
            int secondDiversityWaveSize,
            int secondDiversityMinimum,
            int wallAndPitClearanceCells,
            int doorApproachClearanceCells,
            int interactionClearanceCells,
            int playerClearanceCells,
            int enemyCenterSpacingCells,
            float maximumEnemyRadius,
            float pendingPlacementRetrySeconds,
            int indicatorReferenceWidth,
            int indicatorReferenceHeight,
            float indicatorMarginPixels,
            float indicatorArmLengthPixels,
            float indicatorArmThicknessPixels,
            float indicatorOpeningDegrees,
            EncounterColorToken indicatorColor,
            float indicatorOutlinePixels,
            EncounterColorToken indicatorOutlineColor,
            int indicatorPoolCapacity)
        {
            ValidateBoundaries(walkableCellUpperBoundaries);
            ValidateBudgets(enemyBudgets);
            ValidateRatios(
                oneReinforcementInitialRatio,
                oneReinforcementRatio,
                nameof(oneReinforcementInitialRatio));
            ValidateRatios(
                twoReinforcementInitialRatio,
                twoReinforcementFirstRatio + twoReinforcementSecondRatio,
                nameof(twoReinforcementInitialRatio));
            RequireRatio(twoReinforcementFirstRatio, nameof(twoReinforcementFirstRatio));
            RequireRatio(twoReinforcementSecondRatio, nameof(twoReinforcementSecondRatio));
            ValidateWaveBudgets(
                enemyBudgets,
                oneReinforcementInitialRatio,
                oneReinforcementRatio,
                twoReinforcementInitialRatio,
                twoReinforcementFirstRatio,
                twoReinforcementSecondRatio);
            RequireRatio(reinforcementAliveRatio, nameof(reinforcementAliveRatio));
            RequirePositive(stationaryCapDivisor, nameof(stationaryCapDivisor));
            RequireRatio(midUpperPoolRatio, nameof(midUpperPoolRatio));
            RequirePositive(midUpperPoolMinimum, nameof(midUpperPoolMinimum));
            RequireRatio(lateUpperPoolRatio, nameof(lateUpperPoolRatio));
            RequirePositive(lateUpperPoolMinimum, nameof(lateUpperPoolMinimum));
            RequirePositive(lateSmallWaveThreshold, nameof(lateSmallWaveThreshold));
            RequirePositive(smallWaveUpperPoolMinimum, nameof(smallWaveUpperPoolMinimum));
            ValidateDiversity(
                firstDiversityWaveSize,
                firstDiversityMinimum,
                secondDiversityWaveSize,
                secondDiversityMinimum);
            RequireNonNegative(wallAndPitClearanceCells, nameof(wallAndPitClearanceCells));
            RequireNonNegative(doorApproachClearanceCells, nameof(doorApproachClearanceCells));
            RequireNonNegative(interactionClearanceCells, nameof(interactionClearanceCells));
            RequireNonNegative(playerClearanceCells, nameof(playerClearanceCells));
            RequirePositive(enemyCenterSpacingCells, nameof(enemyCenterSpacingCells));
            RequirePositive(maximumEnemyRadius, nameof(maximumEnemyRadius));
            RequirePositive(pendingPlacementRetrySeconds, nameof(pendingPlacementRetrySeconds));
            RequirePositive(indicatorReferenceWidth, nameof(indicatorReferenceWidth));
            RequirePositive(indicatorReferenceHeight, nameof(indicatorReferenceHeight));
            RequireNonNegative(indicatorMarginPixels, nameof(indicatorMarginPixels));
            RequirePositive(indicatorArmLengthPixels, nameof(indicatorArmLengthPixels));
            RequirePositive(indicatorArmThicknessPixels, nameof(indicatorArmThicknessPixels));
            if (indicatorOpeningDegrees <= 0f || indicatorOpeningDegrees >= 180f)
            {
                throw new ArgumentOutOfRangeException(nameof(indicatorOpeningDegrees));
            }

            RequireNonNegative(indicatorOutlinePixels, nameof(indicatorOutlinePixels));
            RequirePositive(indicatorPoolCapacity, nameof(indicatorPoolCapacity));

            _walkableCellUpperBoundaries = (int[])walkableCellUpperBoundaries.Clone();
            _enemyBudgets = (int[])enemyBudgets.Clone();
            OneReinforcementInitialRatio = oneReinforcementInitialRatio;
            OneReinforcementRatio = oneReinforcementRatio;
            TwoReinforcementInitialRatio = twoReinforcementInitialRatio;
            TwoReinforcementFirstRatio = twoReinforcementFirstRatio;
            TwoReinforcementSecondRatio = twoReinforcementSecondRatio;
            ReinforcementAliveRatio = reinforcementAliveRatio;
            StationaryCapDivisor = stationaryCapDivisor;
            MidUpperPoolRatio = midUpperPoolRatio;
            MidUpperPoolMinimum = midUpperPoolMinimum;
            LateUpperPoolRatio = lateUpperPoolRatio;
            LateUpperPoolMinimum = lateUpperPoolMinimum;
            LateSmallWaveThreshold = lateSmallWaveThreshold;
            SmallWaveUpperPoolMinimum = smallWaveUpperPoolMinimum;
            FirstDiversityWaveSize = firstDiversityWaveSize;
            FirstDiversityMinimum = firstDiversityMinimum;
            SecondDiversityWaveSize = secondDiversityWaveSize;
            SecondDiversityMinimum = secondDiversityMinimum;
            WallAndPitClearanceCells = wallAndPitClearanceCells;
            DoorApproachClearanceCells = doorApproachClearanceCells;
            InteractionClearanceCells = interactionClearanceCells;
            PlayerClearanceCells = playerClearanceCells;
            EnemyCenterSpacingCells = enemyCenterSpacingCells;
            MaximumEnemyRadius = maximumEnemyRadius;
            PendingPlacementRetrySeconds = pendingPlacementRetrySeconds;
            IndicatorReferenceWidth = indicatorReferenceWidth;
            IndicatorReferenceHeight = indicatorReferenceHeight;
            IndicatorMarginPixels = indicatorMarginPixels;
            IndicatorArmLengthPixels = indicatorArmLengthPixels;
            IndicatorArmThicknessPixels = indicatorArmThicknessPixels;
            IndicatorOpeningDegrees = indicatorOpeningDegrees;
            IndicatorColor = indicatorColor;
            IndicatorOutlinePixels = indicatorOutlinePixels;
            IndicatorOutlineColor = indicatorOutlineColor;
            IndicatorPoolCapacity = indicatorPoolCapacity;
        }

        public float OneReinforcementInitialRatio { get; }
        public float OneReinforcementRatio { get; }
        public float TwoReinforcementInitialRatio { get; }
        public float TwoReinforcementFirstRatio { get; }
        public float TwoReinforcementSecondRatio { get; }
        public float ReinforcementAliveRatio { get; }
        public int StationaryCapDivisor { get; }
        public float MidUpperPoolRatio { get; }
        public int MidUpperPoolMinimum { get; }
        public float LateUpperPoolRatio { get; }
        public int LateUpperPoolMinimum { get; }
        public int LateSmallWaveThreshold { get; }
        public int SmallWaveUpperPoolMinimum { get; }
        public int FirstDiversityWaveSize { get; }
        public int FirstDiversityMinimum { get; }
        public int SecondDiversityWaveSize { get; }
        public int SecondDiversityMinimum { get; }
        public int WallAndPitClearanceCells { get; }
        public int DoorApproachClearanceCells { get; }
        public int InteractionClearanceCells { get; }
        public int PlayerClearanceCells { get; }
        public int EnemyCenterSpacingCells { get; }
        public float MaximumEnemyRadius { get; }
        public float PendingPlacementRetrySeconds { get; }
        public int IndicatorReferenceWidth { get; }
        public int IndicatorReferenceHeight { get; }
        public float IndicatorMarginPixels { get; }
        public float IndicatorArmLengthPixels { get; }
        public float IndicatorArmThicknessPixels { get; }
        public float IndicatorOpeningDegrees { get; }
        public EncounterColorToken IndicatorColor { get; }
        public float IndicatorOutlinePixels { get; }
        public EncounterColorToken IndicatorOutlineColor { get; }
        public int IndicatorPoolCapacity { get; }

        public int GetWalkableCellUpperBoundary(int index) =>
            _walkableCellUpperBoundaries[index];

        public int GetEnemyBudget(NormalEnemyRoomSize size, NormalEnemyEncounterBand band)
        {
            int bandIndex;
            switch (band)
            {
                case NormalEnemyEncounterBand.Early:
                    bandIndex = 0;
                    break;
                case NormalEnemyEncounterBand.Mid:
                    bandIndex = 1;
                    break;
                case NormalEnemyEncounterBand.Late:
                    bandIndex = 2;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(band), band, null);
            }
            int sizeIndex = (int)size;
            if (sizeIndex < 0 || sizeIndex >= RoomSizeCount)
            {
                throw new ArgumentOutOfRangeException(nameof(size), size, null);
            }

            return _enemyBudgets[(sizeIndex * ProgressBandCount) + bandIndex];
        }

        public int GetMinimumDistinctTypes(int waveSize)
        {
            if (waveSize >= SecondDiversityWaveSize)
            {
                return SecondDiversityMinimum;
            }

            return waveSize >= FirstDiversityWaveSize ? FirstDiversityMinimum : 1;
        }

        public static NormalEnemyEncounterTuning CreateDefault()
        {
            return new NormalEnemyEncounterTuning(
                new[] { 776, 820, 848, 882 },
                new[] { 8, 11, 14, 9, 12, 16, 11, 14, 18, 12, 16, 21, 14, 18, 24 },
                0.6f,
                0.4f,
                0.5f,
                0.25f,
                0.25f,
                0.5f,
                3,
                0.25f,
                1,
                0.4f,
                2,
                4,
                1,
                3,
                2,
                6,
                3,
                1,
                4,
                2,
                4,
                2,
                0.5f,
                0.25f,
                1920,
                1080,
                48f,
                22f,
                4f,
                64f,
                new EncounterColorToken(255, 90, 79, 242),
                2f,
                new EncounterColorToken(21, 26, 36, 179),
                30);
        }

        private static void ValidateBoundaries(int[] values)
        {
            if (values == null || values.Length != RoomSizeCount - 1)
            {
                throw new ArgumentException("Exactly four room boundaries are required.", nameof(values));
            }

            int previous = 0;
            for (int index = 0; index < values.Length; index++)
            {
                if (values[index] <= previous)
                {
                    throw new ArgumentException("Room boundaries must be positive and strictly increasing.", nameof(values));
                }

                previous = values[index];
            }
        }

        private static void ValidateBudgets(int[] values)
        {
            if (values == null || values.Length != RoomSizeCount * ProgressBandCount)
            {
                throw new ArgumentException("Exactly fifteen encounter budgets are required.", nameof(values));
            }

            for (int index = 0; index < values.Length; index++)
            {
                RequirePositive(values[index], $"enemyBudgets[{index}]");
            }
        }

        private static void ValidateWaveBudgets(
            IReadOnlyList<int> budgets,
            float oneInitialRatio,
            float oneReinforcementRatio,
            float twoInitialRatio,
            float twoFirstRatio,
            float twoSecondRatio)
        {
            for (int sizeIndex = 0; sizeIndex < RoomSizeCount; sizeIndex++)
            {
                for (int bandIndex = 0; bandIndex < ProgressBandCount; bandIndex++)
                {
                    int budgetIndex = (sizeIndex * ProgressBandCount) + bandIndex;
                    int budget = budgets[budgetIndex];
                    bool usesTwoReinforcements = bandIndex > 0
                        && sizeIndex >= (int)NormalEnemyRoomSize.Medium;
                    int[] waves = usesTwoReinforcements
                        ? NormalEnemyEncounterPolicy.SplitBudget(
                            budget,
                            twoInitialRatio,
                            twoFirstRatio,
                            twoSecondRatio)
                        : NormalEnemyEncounterPolicy.SplitBudget(
                            budget,
                            oneInitialRatio,
                            oneReinforcementRatio);
                    for (int waveIndex = 0; waveIndex < waves.Length; waveIndex++)
                    {
                        if (waves[waveIndex] < 1)
                        {
                            throw new ArgumentException(
                                $"enemyBudgets[{budgetIndex}] produces an empty wave at index {waveIndex}.",
                                nameof(budgets));
                        }
                    }
                }
            }
        }

        private static void ValidateRatios(float first, float second, string parameterName)
        {
            RequireRatio(first, parameterName);
            RequireRatio(second, parameterName);
            if (Math.Abs((first + second) - 1f) > 0.0001f)
            {
                throw new ArgumentException("Wave ratios must sum to one.", parameterName);
            }
        }

        private static void ValidateDiversity(
            int firstSize,
            int firstMinimum,
            int secondSize,
            int secondMinimum)
        {
            RequirePositive(firstSize, nameof(firstSize));
            RequirePositive(firstMinimum, nameof(firstMinimum));
            RequirePositive(secondSize, nameof(secondSize));
            RequirePositive(secondMinimum, nameof(secondMinimum));
            if (firstSize >= secondSize
                || firstMinimum > firstSize
                || secondMinimum < firstMinimum
                || secondMinimum > secondSize)
            {
                throw new ArgumentException("Diversity thresholds must increase and remain attainable.");
            }
        }

        private static void RequireRatio(float value, string parameterName)
        {
            if (value <= 0f || value > 1f || float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }

        private static void RequirePositive(int value, string parameterName)
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }

        private static void RequirePositive(float value, string parameterName)
        {
            if (value <= 0f || float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }

        private static void RequireNonNegative(int value, string parameterName)
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }

        private static void RequireNonNegative(float value, string parameterName)
        {
            if (value < 0f || float.IsNaN(value) || float.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }
    }
}
