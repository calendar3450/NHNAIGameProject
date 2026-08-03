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

        public string TransitionText
        {
            get
            {
                return Current.ToString();
            }
        }
    }

    /// <summary>Converts shared Block event data into deterministic visual signals.</summary>
    public static class BlockPresentationMapper
    {
        public static bool ShouldShowBrokenShield(
            AttackResolvedEventArgs args,
            CombatantState owner)
        {
            return args != null
                && owner != null
                && ReferenceEquals(args.Target, owner)
                && args.Request.Cause == DamageCause.Attack
                && args.Result.BlockedDamage > 0
                && args.Result.HealthDamage > 0;
        }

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

    /// <summary>
    /// Pure unscaled-time state for the short broken-shield presentation. The
    /// MonoBehaviour supplies Unity's clock; transition boundaries stay
    /// deterministic for EditMode coverage.
    /// </summary>
    public sealed class BlockBrokenShieldPresentationState
    {
        private const float CompletionEpsilon = 0.00001f;
        private float remainingSeconds;

        public bool IsVisible => remainingSeconds > 0f;

        public void Begin(float durationSeconds)
        {
            remainingSeconds = Math.Max(0.01f, durationSeconds);
        }

        public bool Advance(float unscaledDeltaSeconds)
        {
            if (!IsVisible)
            {
                return false;
            }

            remainingSeconds = Math.Max(
                0f,
                remainingSeconds - Math.Max(0f, unscaledDeltaSeconds));
            if (remainingSeconds <= CompletionEpsilon)
            {
                remainingSeconds = 0f;
            }
            return IsVisible;
        }

        public void Cancel()
        {
            remainingSeconds = 0f;
        }
    }

}
