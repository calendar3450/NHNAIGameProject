using System;
using Game.Infrastructure.Randomness;

namespace Game.Rewards
{
    /// <summary>Determines whether one reward opportunity includes card removal.</summary>
    public sealed class CardRemovalOfferPolicy
    {
        private readonly IRandomProvider _random;
        private readonly RewardRemovalPolicyData _data;

        public CardRemovalOfferPolicy(
            IRandomProvider random,
            RewardRemovalPolicyData data)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _data = data ?? throw new ArgumentNullException(nameof(data));

            if (!_data.TryValidate(out string error))
            {
                throw new ArgumentException(error, nameof(data));
            }
        }

        public bool ShouldInclude(RewardSourceKind source, bool hasEligibleCard)
        {
            if (!hasEligibleCard)
            {
                return false;
            }

            float probability = _data.GetProbability(source);
            if (probability >= 1f)
            {
                return true;
            }

            if (probability <= 0f)
            {
                return false;
            }

            return _random.Value < probability;
        }
    }
}
