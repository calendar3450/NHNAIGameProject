using UnityEngine;

namespace Game.Cards.Presentation
{
    /// <summary>
    /// Presentation clock that continues while card mode freezes world time.
    /// </summary>
    public sealed class UnityCardPresentationClock : ICardPresentationClock
    {
        public float DeltaTime => Time.unscaledDeltaTime;
    }
}
