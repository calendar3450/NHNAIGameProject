using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Rewards
{
    internal static class RewardCompletionNotifier
    {
        public static List<Action> Capture(
            RewardSourceKind source,
            Action bossCompleted,
            Action safeChestCompleted)
        {
            var callbacks = new List<Action>();
            if (source == RewardSourceKind.BossCombat)
            {
                Delegate[] subscribers = bossCompleted?.GetInvocationList();
                for (int i = 0; subscribers != null && i < subscribers.Length; i++)
                {
                    callbacks.Add((Action)subscribers[i]);
                }
            }
            else if (source == RewardSourceKind.SafeChest
                && safeChestCompleted != null)
            {
                callbacks.Add(safeChestCompleted);
            }

            return callbacks;
        }

        public static void NotifyOnce(
            IReadOnlyList<Action> callbacks,
            UnityEngine.Object context)
        {
            for (int i = 0; callbacks != null && i < callbacks.Count; i++)
            {
                try
                {
                    callbacks[i].Invoke();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, context);
                }
            }
        }
    }
}
