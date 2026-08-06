using System;
using UnityEngine;

namespace Game.GameFlow
{
    [CreateAssetMenu(
        menuName = "Game/Combat/Normal Enemy Encounter Settings",
        fileName = "NormalEnemyEncounterSettings")]
    public sealed class NormalEnemyEncounterSettings : ScriptableObject
    {
        [Header("Room size (exclusive upper boundaries)")]
        [SerializeField] private int[] walkableCellUpperBoundaries = { 776, 820, 848, 882 };

        [Header("Budgets (VerySmall to VeryLarge, each Early/Mid/Late)")]
        [SerializeField] private int[] enemyBudgets =
        {
            8, 11, 14,
            9, 12, 16,
            11, 14, 18,
            12, 16, 21,
            14, 18, 24
        };

        [Header("Wave split")]
        [SerializeField] private float oneReinforcementInitialRatio = 0.6f;
        [SerializeField] private float oneReinforcementRatio = 0.4f;
        [SerializeField] private float twoReinforcementInitialRatio = 0.5f;
        [SerializeField] private float twoReinforcementFirstRatio = 0.25f;
        [SerializeField] private float twoReinforcementSecondRatio = 0.25f;
        [SerializeField] private float reinforcementAliveRatio = 0.5f;

        [Header("Composition")]
        [SerializeField] private int stationaryCapDivisor = 3;
        [SerializeField] private float midUpperPoolRatio = 0.25f;
        [SerializeField] private int midUpperPoolMinimum = 1;
        [SerializeField] private float lateUpperPoolRatio = 0.4f;
        [SerializeField] private int lateUpperPoolMinimum = 2;
        [SerializeField] private int lateSmallWaveThreshold = 4;
        [SerializeField] private int smallWaveUpperPoolMinimum = 1;
        [SerializeField] private int firstDiversityWaveSize = 3;
        [SerializeField] private int firstDiversityMinimum = 2;
        [SerializeField] private int secondDiversityWaveSize = 6;
        [SerializeField] private int secondDiversityMinimum = 3;

        [Header("Placement")]
        [SerializeField] private int wallAndPitClearanceCells = 1;
        [SerializeField] private int doorApproachClearanceCells = 4;
        [SerializeField] private int interactionClearanceCells = 2;
        [SerializeField] private int playerClearanceCells = 4;
        [SerializeField] private int enemyCenterSpacingCells = 2;
        [SerializeField] private float maximumEnemyRadius = 0.5f;
        [SerializeField] private float pendingPlacementRetrySeconds = 0.25f;

        [Header("Offscreen indicator")]
        [SerializeField] private Vector2Int indicatorReferenceResolution = new Vector2Int(1920, 1080);
        [SerializeField] private float indicatorMarginPixels = 48f;
        [SerializeField] private float indicatorArmLengthPixels = 22f;
        [SerializeField] private float indicatorArmThicknessPixels = 4f;
        [SerializeField] private float indicatorOpeningDegrees = 64f;
        [SerializeField] private Color indicatorColor = new Color32(255, 90, 79, 242);
        [SerializeField] private float indicatorOutlinePixels = 2f;
        [SerializeField] private Color indicatorOutlineColor = new Color32(21, 26, 36, 179);
        [SerializeField] private int indicatorPoolCapacity = 30;

        public NormalEnemyEncounterTuning ToTuning()
        {
            try
            {
                return new NormalEnemyEncounterTuning(
                    walkableCellUpperBoundaries,
                    enemyBudgets,
                    oneReinforcementInitialRatio,
                    oneReinforcementRatio,
                    twoReinforcementInitialRatio,
                    twoReinforcementFirstRatio,
                    twoReinforcementSecondRatio,
                    reinforcementAliveRatio,
                    stationaryCapDivisor,
                    midUpperPoolRatio,
                    midUpperPoolMinimum,
                    lateUpperPoolRatio,
                    lateUpperPoolMinimum,
                    lateSmallWaveThreshold,
                    smallWaveUpperPoolMinimum,
                    firstDiversityWaveSize,
                    firstDiversityMinimum,
                    secondDiversityWaveSize,
                    secondDiversityMinimum,
                    wallAndPitClearanceCells,
                    doorApproachClearanceCells,
                    interactionClearanceCells,
                    playerClearanceCells,
                    enemyCenterSpacingCells,
                    maximumEnemyRadius,
                    pendingPlacementRetrySeconds,
                    indicatorReferenceResolution.x,
                    indicatorReferenceResolution.y,
                    indicatorMarginPixels,
                    indicatorArmLengthPixels,
                    indicatorArmThicknessPixels,
                    indicatorOpeningDegrees,
                    ToToken(indicatorColor),
                    indicatorOutlinePixels,
                    ToToken(indicatorOutlineColor),
                    indicatorPoolCapacity);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidOperationException(
                    $"Normal enemy encounter settings are invalid: {exception.Message}",
                    exception);
            }
        }

        public bool TryToTuning(out NormalEnemyEncounterTuning tuning, out string error)
        {
            try
            {
                tuning = ToTuning();
                error = string.Empty;
                return true;
            }
            catch (InvalidOperationException exception)
            {
                tuning = null;
                error = exception.Message;
                return false;
            }
        }

        private static EncounterColorToken ToToken(Color color)
        {
            Color32 value = color;
            return new EncounterColorToken(value.r, value.g, value.b, value.a);
        }
    }
}
