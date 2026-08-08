using System;
using System.Collections.Generic;
using System.Linq;
using Game.Battle;
using UnityEngine;
using UnityEngine.UI;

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
        private const float PanelWidth = 434f;
        private const float PanelHeight = 314f;
        private const float ContentMaxWidth = 407f;
        private const float ContentMaxHeight = 257f;
        private const float ScreenMargin = 20f;
        private const string BossRoomIconName = "BossRoomIcon";
        private const string SafeChestRoomIconName = "SafeChestRoomIcon";

        public static Vector2 DefaultPanelSize => new Vector2(PanelWidth, PanelHeight);
        public static Vector2 DefaultContentSize => new Vector2(ContentMaxWidth, ContentMaxHeight);
        public static float DefaultScreenMargin => ScreenMargin;

        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private RawImage _mapImage;
        [SerializeField] private RectTransform _content;
        [SerializeField] private RectTransform _markerRoot;
        [SerializeField] private Text _markerTemplate;
        [SerializeField] private Text _playerMarker;

        private readonly ProceduralMinimapGraphic _graphic = new ProceduralMinimapGraphic();
        private readonly List<Text> _roomMarkers = new List<Text>();
        private DungeonFloorPlan _plan;
        private RoomExplorationState _exploration;
        private ActionBattleController _battle;
        private ProceduralMinimapSnapshot _snapshot;
        private DungeonCellRect _renderBounds;
        private int _appliedRevision = -1;

        public bool IsVisibleForCurrentMode => _plan != null
            && _exploration != null
            && (_battle == null || _battle.ActiveRoom == null);
        public int TextureBuildCount => _graphic.BuildCount;
        public ProceduralMinimapSnapshot Snapshot => _snapshot;

        public void ConfigureUi(
            CanvasGroup canvasGroup,
            RawImage mapImage,
            RectTransform content,
            RectTransform markerRoot,
            Text markerTemplate,
            Text playerMarker)
        {
            _canvasGroup = canvasGroup;
            _mapImage = mapImage;
            _content = content;
            _markerRoot = markerRoot;
            _markerTemplate = markerTemplate;
            _playerMarker = playerMarker;
            ApplyVisibility();
        }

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
            _renderBounds = CalculateRenderBounds(_snapshot, _plan.Geometry.WorldBounds);
            _graphic.Rebuild(_snapshot, _renderBounds);
            _appliedRevision = _exploration.Revision;
            ApplyGraphic();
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
            if (_mapImage != null)
            {
                _mapImage.texture = null;
            }

            SetRoomMarkerCount(0);
            ApplyVisibility();
        }

        private void OnDestroy() => _graphic.Dispose();

        private void Update()
        {
            ApplyVisibility();
            if (IsVisibleForCurrentMode && _snapshot != null && _playerMarker != null)
            {
                SetMarkerPosition(_playerMarker.rectTransform, PlayerCell());
            }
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

        private void ApplyGraphic()
        {
            if (_mapImage == null || _content == null || _markerRoot == null
                || _markerTemplate == null || _playerMarker == null)
            {
                return;
            }

            DungeonCellRect bounds = _renderBounds;
            float scale = Mathf.Min(ContentMaxWidth / bounds.Width, ContentMaxHeight / bounds.Height);
            _content.sizeDelta = new Vector2(bounds.Width * scale, bounds.Height * scale);
            _mapImage.texture = _graphic.Texture;
            _mapImage.uvRect = new Rect(0f, 0f, 1f, 1f);

            DungeonMinimapRoom[] unknownRooms = _snapshot.Rooms.Where(room => room.IsUnknown).ToArray();
            SetRoomMarkerCount(unknownRooms.Length);
            for (int index = 0; index < unknownRooms.Length; index++)
            {
                DungeonMinimapRoom room = unknownRooms[index];
                Text marker = _roomMarkers[index];
                ApplyUnknownRoomMarker(marker, room.Kind);
                SetMarkerPosition(marker.rectTransform, room.Anchor);
            }

            SetMarkerPosition(_playerMarker.rectTransform, PlayerCell());
            ApplyVisibility();
        }

        private void SetRoomMarkerCount(int count)
        {
            if (_markerTemplate == null || _markerRoot == null)
            {
                return;
            }

            while (_roomMarkers.Count < count)
            {
                Text marker = Instantiate(_markerTemplate, _markerRoot);
                marker.name = $"UnknownRoomMarker_{_roomMarkers.Count}";
                _roomMarkers.Add(marker);
            }

            for (int index = 0; index < _roomMarkers.Count; index++)
            {
                _roomMarkers[index].gameObject.SetActive(index < count);
            }
        }

        private static void ApplyUnknownRoomMarker(Text marker, DungeonRoomKind kind)
        {
            Image bossIcon = MarkerImage(marker, BossRoomIconName);
            Image safeChestIcon = MarkerImage(marker, SafeChestRoomIconName);
            bool showBoss = kind == DungeonRoomKind.Boss && bossIcon != null;
            bool showSafeChest = kind == DungeonRoomKind.SafeChest && safeChestIcon != null;
            if (bossIcon != null)
            {
                bossIcon.gameObject.SetActive(showBoss);
            }

            if (safeChestIcon != null)
            {
                safeChestIcon.gameObject.SetActive(showSafeChest);
            }

            marker.text = showBoss || showSafeChest ? string.Empty : "?";
            marker.color = new Color(0.38f, 0.68f, 1f);
        }

        private static Image MarkerImage(Text marker, string childName)
        {
            Transform child = marker == null ? null : marker.transform.Find(childName);
            return child == null ? null : child.GetComponent<Image>();
        }

        private void SetMarkerPosition(RectTransform marker, DungeonCell cell)
        {
            if (marker == null || _content == null || _plan == null)
            {
                return;
            }

            DungeonCellRect bounds = _renderBounds;
            float scale = Mathf.Min(_content.rect.width / bounds.Width, _content.rect.height / bounds.Height);
            marker.anchoredPosition = new Vector2(
                -_content.rect.width * 0.5f + (cell.X - bounds.XMin + 0.5f) * scale,
                -_content.rect.height * 0.5f + (cell.Y - bounds.YMin + 0.5f) * scale);
            if (marker.localRotation != Quaternion.identity)
            {
                marker.localRotation = Quaternion.identity;
            }
        }

        private void ApplyVisibility()
        {
            if (_canvasGroup == null)
            {
                return;
            }

            _canvasGroup.alpha = IsVisibleForCurrentMode ? 1f : 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;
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

            float availableWidth = PanelWidth - Padding * 2f;
            float availableHeight = PanelHeight - Padding * 2f - TitleHeight;
            DungeonCellRect bounds = plan.Geometry.WorldBounds;
            float scale = Mathf.Min(availableWidth / bounds.Width, availableHeight / bounds.Height);
            return new ProceduralMinimapLayout(
                new Rect(
                    screenWidth - PanelWidth - ScreenMargin,
                    screenHeight - PanelHeight - ScreenMargin,
                    PanelWidth,
                    PanelHeight),
                scale,
                Padding,
                TitleHeight);
        }

        public static DungeonCellRect CalculateRenderBounds(
            ProceduralMinimapSnapshot snapshot,
            DungeonCellRect worldBounds)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            var cells = new List<DungeonCell>();
            foreach (DungeonMinimapRoom room in snapshot.Rooms)
            {
                if (room.IsUnknown)
                {
                    cells.Add(room.Anchor);
                }
                else
                {
                    cells.AddRange(room.FootprintCells);
                }
            }

            foreach (DungeonMinimapCorridor corridor in snapshot.Corridors)
            {
                cells.AddRange(corridor.FloorCells);
            }

            if (cells.Count == 0)
            {
                return worldBounds;
            }

            const int padding = 4;
            DungeonCellRect visible = DungeonCellRect.Encapsulate(cells);
            int xMin = Mathf.Max(worldBounds.XMin, visible.XMin - padding);
            int yMin = Mathf.Max(worldBounds.YMin, visible.YMin - padding);
            int xMax = Mathf.Min(worldBounds.XMax, visible.XMax + padding);
            int yMax = Mathf.Min(worldBounds.YMax, visible.YMax + padding);
            return new DungeonCellRect(xMin, yMin, xMax - xMin, yMax - yMin);
        }
    }
}
