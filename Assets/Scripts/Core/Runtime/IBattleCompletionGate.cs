namespace Game.Core.Runtime
{
    /// <summary>
    /// Provides the encounter-level completion condition without making the
    /// shared core runtime depend on a battle implementation.
    /// </summary>
    public interface IBattleCompletionGate
    {
        bool IsComplete { get; }
    }
}
