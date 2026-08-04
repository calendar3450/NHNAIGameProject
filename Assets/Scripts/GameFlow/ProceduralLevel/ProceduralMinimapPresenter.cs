using System;
using System.Collections.Generic;
using System.Linq;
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
        private DungeonFloorPlan _plan;
        private RoomExplorationState _exploration;
        private HashSet<string> _visible = new HashSet<string>(StringComparer.Ordinal);
        private IReadOnlyList<DungeonMinimapEdge> _edges = Array.Empty<DungeonMinimapEdge>();
        private GUIStyle _panelStyle;
        private GUIStyle _roomStyle;

        public void Configure(DungeonFloorPlan plan, RoomExplorationState exploration)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _exploration = exploration ?? throw new ArgumentNullException(nameof(exploration));
            Refresh();
        }

        public void Refresh()
        {
            if (_plan == null || _exploration == null)
            {
                _visible.Clear();
                _edges = Array.Empty<DungeonMinimapEdge>();
                return;
            }

            _visible = ProceduralMinimapPolicy.VisibleRoomIds(_exploration);
            _edges = ProceduralMinimapPolicy.VisibleEdges(_plan, _visible);
        }

        public void Clear()
        {
            _plan = null;
            _exploration = null;
            _visible.Clear();
            _edges = Array.Empty<DungeonMinimapEdge>();
        }

        private void OnGUI()
        {
            if (_plan == null || _exploration == null)
            {
                return;
            }

            int minX = _plan.Rooms.Min(room => room.Position.X);
            int maxX = _plan.Rooms.Max(room => room.Position.X);
            int minY = _plan.Rooms.Min(room => room.Position.Y);
            int maxY = _plan.Rooms.Max(room => room.Position.Y);
            ProceduralMinimapLayout layout = CalculateLayout(_plan, Screen.width, Screen.height);
            float cell = layout.CellSize;
            float padding = layout.Padding;
            float titleHeight = layout.TitleHeight;
            float width = layout.Panel.width;
            float height = layout.Panel.height;
            float panelX = layout.Panel.x;
            float panelY = layout.Panel.y;
            EnsureStyles();
            GUI.Box(new Rect(panelX, panelY, width, height), "MINIMAP", _panelStyle);

            GUI.color = new Color(0.75f, 0.78f, 0.84f, 0.9f);
            foreach (DungeonMinimapEdge edge in _edges)
            {
                Vector2 first = Center(_plan.RoomById(edge.FirstRoomId));
                Vector2 second = Center(_plan.RoomById(edge.SecondRoomId));
                if (Mathf.Approximately(first.x, second.x))
                {
                    GUI.Box(new Rect(first.x - 4f, Mathf.Min(first.y, second.y), 8f, Mathf.Abs(second.y - first.y)), GUIContent.none);
                }
                else
                {
                    GUI.Box(new Rect(Mathf.Min(first.x, second.x), first.y - 4f, Mathf.Abs(second.x - first.x), 8f), GUIContent.none);
                }
            }

            foreach (DungeonRoomPlan room in _plan.Rooms.Where(room => _visible.Contains(room.Id)))
            {
                bool current = room.Id == _exploration.CurrentRoomId;
                bool cleared = _exploration.ClearedRoomIds.Contains(room.Id);
                GUI.color = current ? Color.white
                    : room.Kind == DungeonRoomKind.Boss ? new Color(1f, 0.25f, 0.15f)
                    : cleared ? new Color(0.35f, 0.9f, 0.55f)
                    : new Color(0.38f, 0.68f, 1f);
                string label = current ? "@" : room.Kind == DungeonRoomKind.Boss ? "B"
                    : room.Kind == DungeonRoomKind.Start ? "S"
                    : room.Kind == DungeonRoomKind.SafeChest ? "C" : string.Empty;
                Vector2 center = Center(room);
                float size = cell - 8f;
                GUI.Box(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), label, _roomStyle);
            }

            GUI.color = Color.white;

            Vector2 Center(DungeonRoomPlan room) => new Vector2(
                panelX + padding + (room.Position.X - minX) * cell + cell * 0.5f,
                panelY + titleHeight + padding + (maxY - room.Position.Y) * cell + cell * 0.5f);
        }

        private void EnsureStyles()
        {
            if (_panelStyle != null && _roomStyle != null)
            {
                return;
            }

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperCenter
            };
            _roomStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 28,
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

            int minX = plan.Rooms.Min(room => room.Position.X);
            int maxX = plan.Rooms.Max(room => room.Position.X);
            int minY = plan.Rooms.Min(room => room.Position.Y);
            int maxY = plan.Rooms.Max(room => room.Position.Y);
            float cell = Mathf.Clamp(Mathf.Min(screenWidth, screenHeight) * 0.15f, 110f, 150f);
            const float padding = 22f;
            const float titleHeight = 38f;
            float width = (maxX - minX + 1) * cell + padding * 2f;
            float height = (maxY - minY + 1) * cell + padding * 2f + titleHeight;
            return new ProceduralMinimapLayout(
                new Rect(screenWidth - width - 20f, 20f, width, height),
                cell,
                padding,
                titleHeight);
        }
    }
}
