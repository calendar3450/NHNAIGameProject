using System;

namespace Game.Cards
{
    /// <summary>
    /// Represents one card instance owned by a combat deck.
    /// Multiple instances may reference the same immutable card definition.
    /// </summary>
    public sealed class CardRuntime
    {
        /// <summary>
        /// Gets the static definition used to create this runtime instance.
        /// </summary>
        public CardData Data { get; }

        public CardRuntime(CardData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (!data.TryValidate(out string validationError))
            {
                throw new ArgumentException(
                    $"CardData is invalid: {validationError}",
                    nameof(data));
            }

            if (!data.IsPlayable)
            {
                throw new ArgumentException(
                    "Slot CardData must be resolved before creating a runtime card.",
                    nameof(data));
            }

            Data = data;
        }
    }
}
