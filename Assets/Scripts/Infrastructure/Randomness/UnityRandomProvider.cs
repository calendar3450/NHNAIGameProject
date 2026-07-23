using UnityEngine;

namespace Game.Infrastructure.Randomness
{
    /// <summary>
    /// Adapts Unity's global random source to the domain-facing random contract.
    /// </summary>
    public sealed class UnityRandomProvider : IRandomProvider
    {
        public int Range(int minInclusive, int maxExclusive)
        {
            return Random.Range(minInclusive, maxExclusive);
        }

        public float Value => Random.value;
    }
}
