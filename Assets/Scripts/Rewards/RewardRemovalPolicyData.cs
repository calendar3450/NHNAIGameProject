using System;
using UnityEngine;

namespace Game.Rewards
{
    [CreateAssetMenu(
        menuName = "Game/Reward Removal Policy Data",
        fileName = "RewardRemovalPolicy")]
    public sealed class RewardRemovalPolicyData : ScriptableObject
    {
        [Range(0f, 1f)]
        public float NormalCombatProbability = 0.15f;

        [Range(0f, 1f)]
        public float BossCombatProbability = 1f;

        [Range(0f, 1f)]
        public float SafeChestProbability = 0.5f;

        public float GetProbability(RewardSourceKind source)
        {
            switch (source)
            {
                case RewardSourceKind.NormalCombat:
                    return NormalCombatProbability;
                case RewardSourceKind.BossCombat:
                    return BossCombatProbability;
                case RewardSourceKind.SafeChest:
                    return SafeChestProbability;
                default:
                    throw new ArgumentOutOfRangeException(nameof(source), source, null);
            }
        }

        public bool TryValidate(out string error)
        {
            if (!IsProbability(NormalCombatProbability))
            {
                error = $"{nameof(NormalCombatProbability)} must be between 0 and 1.";
                return false;
            }

            if (!IsProbability(BossCombatProbability))
            {
                error = $"{nameof(BossCombatProbability)} must be between 0 and 1.";
                return false;
            }

            if (!IsProbability(SafeChestProbability))
            {
                error = $"{nameof(SafeChestProbability)} must be between 0 and 1.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private static bool IsProbability(float value)
        {
            return !float.IsNaN(value) && value >= 0f && value <= 1f;
        }
    }
}
