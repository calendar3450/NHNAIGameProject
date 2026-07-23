using System;

namespace Game.Cards
{
    /// <summary>
    /// Describes one committed change to a deck's current energy.
    /// </summary>
    public sealed class EnergyChangedEventArgs : EventArgs
    {
        public int PreviousEnergy { get; }
        public int CurrentEnergy { get; }
        public int MaxEnergy { get; }

        public EnergyChangedEventArgs(
            int previousEnergy,
            int currentEnergy,
            int maxEnergy)
        {
            PreviousEnergy = previousEnergy;
            CurrentEnergy = currentEnergy;
            MaxEnergy = maxEnergy;
        }
    }
}
