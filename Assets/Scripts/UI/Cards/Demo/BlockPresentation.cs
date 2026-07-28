using System;
using Game.Core.Events;
using Game.Core.Runtime;
using TMPro;
using UnityEngine;

namespace Game.UI.Cards.Demo
{
    public enum BlockPresentationSignalType
    {
        None,
        Created,
        Reinforced,
        Absorbed
    }

    /// <summary>Immutable UI instruction derived from a shared Block change.</summary>
    public readonly struct BlockPresentationSignal
    {
        public BlockPresentationSignal(
            BlockPresentationSignalType type,
            int previous,
            int current,
            int popupAmount)
        {
            Type = type;
            Previous = previous;
            Current = current;
            PopupAmount = popupAmount;
        }

        public BlockPresentationSignalType Type { get; }
        public int Previous { get; }
        public int Current { get; }
        public int PopupAmount { get; }
        public bool IsVisible => Current > 0;

        /// <summary>
        /// Keeps the value before the change readable while the delta is being
        /// presented. For example, absorbing three damage from five Block is
        /// displayed as "5 - 3" before settling on "2".
        /// </summary>
        public string TransitionText
        {
            get
            {
                if (Type == BlockPresentationSignalType.None)
                {
                    return Current.ToString();
                }

                if (Type == BlockPresentationSignalType.Created)
                {
                    return $"+{PopupAmount}";
                }

                int magnitude = Math.Abs(PopupAmount);
                string operation = PopupAmount > 0 ? "+" : "-";
                return $"{Previous} {operation} {magnitude}";
            }
        }
    }

    /// <summary>Converts shared Block event data into deterministic visual signals.</summary>
    public static class BlockPresentationMapper
    {
        public static BlockPresentationSignal Map(BlockChangedEventArgs args)
        {
            if (args.Reason == BlockChangeReason.Gain
                && args.Current > args.Previous)
            {
                return new BlockPresentationSignal(
                    args.Previous == 0
                        ? BlockPresentationSignalType.Created
                        : BlockPresentationSignalType.Reinforced,
                    args.Previous,
                    args.Current,
                    args.Current - args.Previous);
            }

            // A decrease only represents an animated hit when damage actually
            // consumed Block. Natural expiry must settle silently.
            if (args.Reason == BlockChangeReason.DamageAbsorbed
                && args.Current < args.Previous)
            {
                return new BlockPresentationSignal(
                    BlockPresentationSignalType.Absorbed,
                    args.Previous,
                    args.Current,
                    args.Current - args.Previous);
            }

            return new BlockPresentationSignal(
                BlockPresentationSignalType.None,
                args.Previous,
                args.Current,
                0);
        }
    }

}
