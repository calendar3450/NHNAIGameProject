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
    /// A deterministic room combat budget derived only from shortest graph distance.
    /// </summary>
    public readonly struct RoomEncounterPlan
    {
        public RoomEncounterPlan(
            int graphDistance,
            NormalEnemyEncounterBand eligibleBands,
            int initialWeakEnemyCount,
            int reinforcementWeakEnemyCount,
            NormalEnemyEncounterBand eliteBand)
        {
            GraphDistance = graphDistance;
            EligibleBands = eligibleBands;
            InitialWeakEnemyCount = initialWeakEnemyCount;
            ReinforcementWeakEnemyCount = reinforcementWeakEnemyCount;
            EliteBand = eliteBand;
        }

        public int GraphDistance { get; }
        public NormalEnemyEncounterBand EligibleBands { get; }
        public int InitialWeakEnemyCount { get; }
        public int ReinforcementWeakEnemyCount { get; }
        public NormalEnemyEncounterBand EliteBand { get; }
        public int TotalWeakEnemyCount => InitialWeakEnemyCount + ReinforcementWeakEnemyCount;
        public int InitialEnemyCount => InitialWeakEnemyCount + (EliteBand == NormalEnemyEncounterBand.None ? 0 : 1);
    }

    public static class NormalEnemyEncounterPolicy
    {
        public static NormalEnemyEncounterBand GetEligibleBands(NormalEnemyEncounterBand assignedBand)
        {
            if (assignedBand == NormalEnemyEncounterBand.Early)
            {
                return NormalEnemyEncounterBand.Early;
            }

            if (assignedBand == NormalEnemyEncounterBand.Mid)
            {
                return NormalEnemyEncounterBand.Early | NormalEnemyEncounterBand.Mid;
            }

            if (assignedBand == NormalEnemyEncounterBand.Late)
            {
                return NormalEnemyEncounterBand.Early
                    | NormalEnemyEncounterBand.Mid
                    | NormalEnemyEncounterBand.Late;
            }

            throw new System.ArgumentOutOfRangeException(nameof(assignedBand), assignedBand, null);
        }

        public static RoomEncounterPlan CreatePlan(
            int graphDistance,
            NormalEnemyEncounterBand assignedBand)
        {
            ValidateGraphDistance(graphDistance);
            NormalEnemyEncounterBand eligibleBands = GetEligibleBands(assignedBand);

            if (assignedBand == NormalEnemyEncounterBand.Early)
            {
                return new RoomEncounterPlan(
                    graphDistance,
                    eligibleBands,
                    initialWeakEnemyCount: 2,
                    reinforcementWeakEnemyCount: 0,
                    eliteBand: NormalEnemyEncounterBand.None);
            }

            if (assignedBand == NormalEnemyEncounterBand.Mid)
            {
                return new RoomEncounterPlan(
                    graphDistance,
                    eligibleBands,
                    initialWeakEnemyCount: 2,
                    reinforcementWeakEnemyCount: 1,
                    eliteBand: NormalEnemyEncounterBand.Mid);
            }

            return new RoomEncounterPlan(
                graphDistance,
                eligibleBands,
                initialWeakEnemyCount: 3,
                reinforcementWeakEnemyCount: 1,
                eliteBand: NormalEnemyEncounterBand.Late);
        }

        private static void ValidateGraphDistance(int graphDistance)
        {
            if (graphDistance < 1)
            {
                throw new System.ArgumentOutOfRangeException(
                    nameof(graphDistance),
                    graphDistance,
                    "Normal combat rooms must be at least one graph edge from the start room.");
            }
        }
    }
}
