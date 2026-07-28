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
    }

    /// <summary>Converts shared Block event data into deterministic visual signals.</summary>
    public static class BlockPresentationMapper
    {
        public static BlockPresentationSignal Map(BlockChangedEventArgs args)
        {
            if (args.Current > args.Previous)
            {
                return new BlockPresentationSignal(
                    args.Previous == 0
                        ? BlockPresentationSignalType.Created
                        : BlockPresentationSignalType.Reinforced,
                    args.Previous,
                    args.Current,
                    args.Current - args.Previous);
            }

            if (args.Current < args.Previous)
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
