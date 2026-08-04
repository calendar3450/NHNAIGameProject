using System;

namespace Game.GameFlow.ProceduralLevel
{
    public sealed class DungeonGenerationSettings
    {
        public DungeonGenerationSettings(int primaryAttemptBudget = DungeonPlanGenerator.MaxCandidateAttempts)
        {
            if (primaryAttemptBudget < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(primaryAttemptBudget));
            }

            PrimaryAttemptBudget = primaryAttemptBudget;
        }

        public int PrimaryAttemptBudget { get; }
    }
}
