namespace Game.Cards.Presentation
{
    /// <summary>
    /// Supplies presentation time. A paused game reports zero delta so presentation
    /// gates remain deterministic and do not depend on wall-clock time.
    /// </summary>
    public interface ICardPresentationClock
    {
        float DeltaTime { get; }
    }
}
