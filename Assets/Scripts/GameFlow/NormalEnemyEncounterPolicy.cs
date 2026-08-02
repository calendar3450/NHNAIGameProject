namespace Game.GameFlow
{
    [System.Flags]
    public enum NormalEnemyEncounterBand
    {
        None = 0,
        Early = 1 << 0,
        Mid = 1 << 1,
        Late = 1 << 2
    }

    /// <summary>
    /// Determines which normal-enemy progression bands may appear from completed reward opportunities.
    /// Enemy composition and placement counts are intentionally owned by procedural generation.
    /// </summary>
    public static class NormalEnemyEncounterPolicy
    {
        private const int MidUnlockCount = 4;
        private const int LateUnlockCount = 8;

        public static NormalEnemyEncounterBand GetEligibleBands(int completedRewardOpportunityCount)
        {
            if (completedRewardOpportunityCount < 0)
            {
                throw new System.ArgumentOutOfRangeException(
                    nameof(completedRewardOpportunityCount),
                    completedRewardOpportunityCount,
                    "Completed reward opportunity count cannot be negative.");
            }

            if (completedRewardOpportunityCount >= LateUnlockCount)
            {
                return NormalEnemyEncounterBand.Early
                    | NormalEnemyEncounterBand.Mid
                    | NormalEnemyEncounterBand.Late;
            }

            if (completedRewardOpportunityCount >= MidUnlockCount)
            {
                return NormalEnemyEncounterBand.Early | NormalEnemyEncounterBand.Mid;
            }

            return NormalEnemyEncounterBand.Early;
        }

        public static bool IsEligible(
            NormalEnemyEncounterBand band,
            int completedRewardOpportunityCount)
        {
            int bandValue = (int)band;
            if (band == NormalEnemyEncounterBand.None
                || (bandValue & (bandValue - 1)) != 0)
            {
                return false;
            }

            return (GetEligibleBands(completedRewardOpportunityCount) & band) == band;
        }
    }
}
