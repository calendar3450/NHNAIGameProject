using UnityEngine;

namespace Game.GameFlow.ProceduralLevel
{
    public sealed class ProceduralLevelLoadingPresenter : MonoBehaviour
    {
        private GUIStyle _style;

        public bool IsVisible { get; private set; }

        public void Show() => IsVisible = true;

        public void Hide() => IsVisible = false;

        private void OnGUI()
        {
            if (!IsVisible)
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
            Color previous = GUI.color;
            GUI.color = new Color(0.02f, 0.025f, 0.04f, 0.96f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(0f, 0f, Screen.width, Screen.height), "GENERATING DUNGEON", _style);
            GUI.color = previous;
        }
    }
}
