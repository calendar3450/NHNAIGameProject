namespace Game.Infrastructure.Randomness
{
    /// <summary>
    /// Provides injectable random values for deterministic domain tests.
    /// </summary>
    public interface IRandomProvider
    {
        int Range(int minInclusive, int maxExclusive);

        float Value { get; }
    }
}
