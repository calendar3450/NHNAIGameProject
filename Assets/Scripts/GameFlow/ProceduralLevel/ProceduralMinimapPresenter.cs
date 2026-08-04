using System;
using Game.Battle;
using Game.Core.Runtime;
using UnityEngine;

namespace Game.GameFlow.ProceduralLevel
{
    public readonly struct ProceduralMinimapLayout
    {
        public ProceduralMinimapLayout(Rect panel, float cellSize, float padding, float titleHeight)
        {
            Panel = panel;
            CellSize = cellSize;
            Padding = padding;
            TitleHeight = titleHeight;
        }

        public Rect Panel { get; }
        public float CellSize { get; }
        public float Padding { get; }
        public float TitleHeight { get; }
    }

    public sealed class ProceduralMinimapPresenter : MonoBehaviour
    {
        private const float Padding = 18f;
        private const float TitleHeight = 34f;

        private readonly ProceduralMinimapGraphic _graphic = new ProceduralMinimapGraphic();
        private DungeonFloorPlan _plan;
        private RoomExplorationState _exploration;
        private ActionBattleController _battle;
        private ProceduralMinimapSnapshot _snapshot;
        private GUIStyle _panelStyle;
        private GUIStyle _markerStyle;
        private int _appliedRevision = -1;

        public bool IsVisibleForCurrentMode => _plan != null
            && _exploration != null
            && (_battle == null || _battle.Context == null
                || _battle.Context.CurrentBattleMode == BattleMode.ActionMode);
        public int TextureBuildCount => _graphic.BuildCount;
        public ProceduralMinimapSnapshot Snapshot => _snapshot;

        public void Configure(
            DungeonFloorPlan plan,
            RoomExplorationState exploration,
            ActionBattleController battle = null)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _exploration = exploration ?? throw new ArgumentNullException(nameof(exploration));
            _battle = battle;
            _appliedRevision = -1;
            Refresh();
        }

        public bool Refresh()
        {
            if (_plan == null || _exploration == null)
            {
                _snapshot = null;
                return false;
            }

            if (_appliedRevision == _exploration.Revision)
            {
                return false;
            }

            _snapshot = ProceduralMinimapPolicy.BuildSnapshot(_plan, _exploration);
            _graphic.Rebuild(_snapshot, _plan.Geometry.WorldBounds);
            _appliedRevision = _exploration.Revision;
            return true;
        }

        public void Clear()
        {
            _plan = null;
            _exploration = null;
            _battle = null;
            _snapshot = null;
            _appliedRevision = -1;
            _graphic.Dispose();
        }

        private void OnDestroy() => _graphic.Dispose();

        private void OnGUI()
        {
            if (!IsVisibleForCurrentMode || _snapshot == null || _graphic.Texture == null)
            {
                return;
            }

            EnsureStyles();
            ProceduralMinimapLayout layout = CalculateLayout(_plan, Screen.width, Screen.height);
            GUI.color = Color.white;
            GUI.Box(layout.Panel, "MINIMAP", _panelStyle);
            float contentWidth = _plan.Geometry.WorldBounds.Width * layout.CellSize;
            float contentHeight = _plan.Geometry.WorldBounds.Height * layout.CellSize;
            Rect content = new Rect(
                layout.Panel.x + (layout.Panel.width - contentWidth) * 0.5f,
                layout.Panel.y + layout.TitleHeight
                    + (layout.Panel.height - layout.TitleHeight - contentHeight) * 0.5f,
                contentWidth,
                contentHeight);
            GUI.DrawTexture(content, _graphic.Texture, ScaleMode.StretchToFill, true);

            foreach (DungeonMinimapRoom room in _snapshot.Rooms)
            {
                if (!room.IsUnknown)
                {
                    continue;
                }

                Vector2 center = ScreenPoint(room.Anchor, content, layout.CellSize);
                float size = Mathf.Clamp(layout.CellSize * 5f, 14f, 26f);
                GUI.color = room.IsBoss
                    ? new Color(1f, 0.25f, 0.15f)
                    : new Color(0.38f, 0.68f, 1f);
                GUI.Box(
                    new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size),
                    room.IsBoss ? "B" : "?",
                    _markerStyle);
            }

            DungeonCell playerCell = PlayerCell();
            Vector2 player = ScreenPoint(playerCell, content, layout.CellSize);
            GUI.color = new Color(0.2f, 1f, 0.95f);
            GUI.Label(new Rect(player.x - 11f, player.y - 14f, 22f, 28f), "●", _markerStyle);
            GUI.color = Color.white;
        }

        private DungeonCell PlayerCell()
        {
            if (_battle != null && _battle.Player != null)
            {
                Vector3 position = _battle.Player.transform.position;
                return new DungeonCell(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y));
            }

            return _plan.Geometry.RoomById(_exploration.CurrentRoomId).CenterAnchor;
        }

        private Vector2 ScreenPoint(DungeonCell cell, Rect content, float scale)
        {
            DungeonCellRect bounds = _plan.Geometry.WorldBounds;
            return new Vector2(
                content.x + (cell.X - bounds.XMin + 0.5f) * scale,
                content.yMax - (cell.Y - bounds.YMin + 0.5f) * scale);
        }

        private void EnsureStyles()
        {
            if (_panelStyle != null && _markerStyle != null)
            {
                return;
            }

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperCenter
            };
            _markerStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
        }

        public static ProceduralMinimapLayout CalculateLayout(
            DungeonFloorPlan plan,
            float screenWidth,
            float screenHeight)
        {
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            float panelWidth = Mathf.Clamp(screenWidth * 0.34f, 384f, 650f);
            float panelHeight = Mathf.Clamp(screenHeight * 0.42f, 260f, 470f);
            float availableWidth = panelWidth - Padding * 2f;
            float availableHeight = panelHeight - Padding * 2f - TitleHeight;
            DungeonCellRect bounds = plan.Geometry.WorldBounds;
            float scale = Mathf.Min(availableWidth / bounds.Width, availableHeight / bounds.Height);
            return new ProceduralMinimapLayout(
                new Rect(screenWidth - panelWidth - 20f, 20f, panelWidth, panelHeight),
                scale,
                Padding,
                TitleHeight);
        }
    }
}
