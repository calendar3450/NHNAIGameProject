#if UNITY_EDITOR
using System.Collections;
using Game.Core.Runtime;
using Game.GameFlow.ProceduralLevel;
using UnityEngine;

namespace Game.GameFlow
{
    [DefaultExecutionOrder(-1100)]
    public sealed class EndlessScoreFloor3BossValidationController : MonoBehaviour
    {
        private const int NormalKillsPerFloor = 36;
        private const int EliteKillsPerFloor = 26;
        private const int StartingHealth = 45;
        private const double Floor1ActiveSeconds = 10d * 60d;
        private const double Floor2ActiveSeconds = 13.5d * 60d;
        private const double Floor3ActiveSeconds = 17d * 60d;

        [SerializeField] private EndlessRunBalanceSettings _balanceSettings;
        [SerializeField] private ProceduralLevelCoordinator _proceduralLevelCoordinator;

        private void Awake()
        {
            string error = _balanceSettings == null
                ? "Balance settings reference is missing."
                : string.Empty;
            if (_balanceSettings == null
                || !_balanceSettings.TryCreateBalance(out EndlessRunBalance balance, out error))
            {
                enabled = false;
                Debug.LogError($"[EndlessScoreFloor3BossValidation] Invalid balance settings: {error}", this);
                return;
            }

            RunProgress.ResetRun();
            RunProgress.InstallEndlessBalance(balance);

            if (!TryCommitFloor(1)
                || !TryPopulateFloor(1, Floor1ActiveSeconds, includeBoss: true)
                || !TryCompleteFloor(1, carriedHealth: null)
                || !TryCommitFloor(2)
                || !TryPopulateFloor(2, Floor2ActiveSeconds, includeBoss: true)
                || !TryCompleteFloor(2, StartingHealth))
            {
                enabled = false;
                Debug.LogError("[EndlessScoreFloor3BossValidation] Could not prepare completed floors 1 and 2.", this);
            }
        }

        private IEnumerator Start()
        {
            if (!enabled || _proceduralLevelCoordinator == null)
            {
                yield break;
            }

            while (_proceduralLevelCoordinator.GenerationVersion == 0)
            {
                yield return null;
            }

            if (!TryPopulateFloor(3, Floor3ActiveSeconds, includeBoss: false)
                || !_proceduralLevelCoordinator.TryPrepareBossRoomForEditorValidation())
            {
                Debug.LogError("[EndlessScoreFloor3BossValidation] Could not enter the floor 3 boss room.", this);
                yield break;
            }

            Debug.Log(
                "[EndlessScoreFloor3BossValidation] Ready: floor 3 boss room, HP 45, "
                + "floors 1-2 complete, floor 3 normal/elite averages recorded.",
                this);
        }

        private static bool TryCommitFloor(int floor)
        {
            return RunProgress.CurrentFloor == floor
                && RunProgress.TryCommitPlayableFloor(RunProgress.CurrentRunGeneration, floor);
        }

        private static bool TryPopulateFloor(int floor, double activeSeconds, bool includeBoss)
        {
            if (RunProgress.CurrentFloor != floor)
            {
                return false;
            }

            RunProgress.TickActiveRun(activeSeconds, isPaused: false);
            return TryRecordKills(floor, RunEnemyScoreClass.Normal, NormalKillsPerFloor)
                && TryRecordKills(floor, RunEnemyScoreClass.Elite, EliteKillsPerFloor)
                && (!includeBoss || TryRecordKills(floor, RunEnemyScoreClass.Boss, 1));
        }

        private static bool TryRecordKills(int floor, RunEnemyScoreClass scoreClass, int count)
        {
            for (int index = 0; index < count; index++)
            {
                var enemy = new EnemyState($"validation-{floor}-{scoreClass}-{index}", 1);
                if (!RunProgress.TryRecordEnemyKill(
                        RunProgress.CurrentRunGeneration,
                        floor,
                        enemy,
                        scoreClass))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool TryCompleteFloor(int floor, int? carriedHealth)
        {
            return RunProgress.TryCompleteCurrentFloor(
                RunProgress.CurrentRunGeneration,
                floor,
                deckCards: null,
                playerHealth: carriedHealth);
        }
    }
}
#endif
