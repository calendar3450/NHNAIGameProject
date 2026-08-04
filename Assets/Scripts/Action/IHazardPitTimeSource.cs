namespace Game.ActionMode
{
    public interface IHazardPitTimeSource
    {
        float DeltaTime { get; }
    }

    internal sealed class UnityScaledHazardPitTimeSource : IHazardPitTimeSource
    {
        public static readonly UnityScaledHazardPitTimeSource Instance = new UnityScaledHazardPitTimeSource();

        private UnityScaledHazardPitTimeSource()
        {
        }

        public float DeltaTime => UnityEngine.Time.deltaTime;
    }
}
