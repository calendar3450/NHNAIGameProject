using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.UI.Rewards
{
    internal sealed class CardRemovalCancelRelay : MonoBehaviour, ICancelHandler
    {
        private Action _onCancel;

        public void Bind(Action onCancel)
        {
            _onCancel = onCancel;
        }

        public void OnCancel(BaseEventData eventData)
        {
            eventData?.Use();
            _onCancel?.Invoke();
        }
    }
}
