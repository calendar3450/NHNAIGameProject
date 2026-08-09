using System;
using UnityEngine;

namespace Game.GameFlow.ProceduralLevel
{
    public sealed class ProceduralLevelLoadingPresenter : MonoBehaviour
    {
        private GUIStyle _style;
        private GUIStyle _detailStyle;
        private Action _retry;

        public bool IsVisible { get; private set; }
        public bool IsErrorVisible { get; private set; }
        public string ErrorMessage { get; private set; }
        public bool ShouldRender => IsVisible
            && (IsErrorVisible
                || FloorTransitionPresenter.Instance?.IsTravelTransitionActive != true);

        public void Show()
        {
            IsVisible = true;
            IsErrorVisible = false;
            ErrorMessage = null;
            _retry = null;
        }

        public void ShowError(string message, Action retry)
        {
            IsVisible = true;
            IsErrorVisible = true;
            ErrorMessage = message ?? "Unknown generation failure.";
            _retry = retry;
        }

        public void Hide()
        {
            IsVisible = false;
            IsErrorVisible = false;
            ErrorMessage = null;
            _retry = null;
        }

        private void OnGUI()
        {
            if (!ShouldRender)
            {
                return;
            }

            _style ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 30,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
            _detailStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 18,
                wordWrap = true,
                normal = { textColor = new Color(0.9f, 0.82f, 0.82f) }
            };
            Color previous = GUI.color;
            GUI.color = new Color(0.02f, 0.025f, 0.04f, 0.96f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            string title = IsErrorVisible ? "DUNGEON GENERATION FAILED" : "GENERATING DUNGEON";
            GUI.Label(new Rect(0f, 0f, Screen.width, Screen.height * 0.7f), title, _style);
            if (IsErrorVisible)
            {
                GUI.Label(
                    new Rect(Screen.width * 0.2f, Screen.height * 0.5f, Screen.width * 0.6f, 80f),
                    ErrorMessage,
                    _detailStyle);
                if (GUI.Button(
                    new Rect(Screen.width * 0.5f - 90f, Screen.height * 0.72f, 180f, 48f),
                    "RETRY WITH NEW SEED"))
                {
                    _retry?.Invoke();
                }
            }
            GUI.color = previous;
        }
    }
}
