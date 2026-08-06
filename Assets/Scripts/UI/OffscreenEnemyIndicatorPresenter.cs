using System;
using System.Collections.Generic;
using Game.Battle;
using Game.Core.Runtime;
using Game.Enemies;
using Game.GameFlow;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed class OffscreenEnemyIndicatorPresenter : MonoBehaviour
    {
        [SerializeField] private ActionBattleController _battle;
        [SerializeField] private Camera _camera;
        [SerializeField] private RectTransform _root;
        [SerializeField] private GameObject _template;
        [SerializeField] private NormalEnemyEncounterSettings _settings;

        private readonly List<EnemyEntry> _enemies = new List<EnemyEntry>();
        private readonly List<IndicatorSlot> _slots = new List<IndicatorSlot>();
        private Room _cachedRoom;
        private NormalEnemyEncounterTuning _tuning;
        private Camera _canvasCamera;
        private int _cachedEnemyCount = -1;

        public int PoolSize => _slots.Count;
        public int VisibleCount { get; private set; }

        private void Awake()
        {
            if (_battle == null || _camera == null || _root == null || _template == null || _settings == null)
            {
                Debug.LogError("[OffscreenEnemyIndicatorPresenter] Missing or invalid configuration: required reference is null.", this);
                enabled = false;
                return;
            }

            if (!_settings.TryToTuning(out _tuning, out string error))
            {
                Debug.LogError($"[OffscreenEnemyIndicatorPresenter] Missing or invalid configuration: {error}", this);
                enabled = false;
                return;
            }

            Canvas canvas = _root.GetComponentInParent<Canvas>();
            _canvasCamera = canvas != null ? canvas.worldCamera : null;
            BuildPool();
        }

        private void OnDisable()
        {
            HideAll();
        }

        private void Update()
        {
            RefreshNow();
        }

        public void RefreshNow()
        {
            if (_tuning == null || _battle == null || _camera == null)
            {
                HideAll();
                return;
            }

            BattleContext context = _battle.Context;
            Room room = _battle.ActiveRoom;
            if (room == null || context == null || context.CurrentBattleMode != BattleMode.ActionMode)
            {
                HideAll();
                return;
            }

            RefreshEnemyCache(room);
            Vector3 playerWorld = _battle.Player.transform.position;
            Vector3 playerProjected = _camera.WorldToScreenPoint(playerWorld);
            Vector2 reference = new Vector2(_tuning.IndicatorReferenceWidth, _tuning.IndicatorReferenceHeight);
            int visible = 0;
            for (int index = 0; index < _enemies.Count && visible < _slots.Count; index++)
            {
                EnemyEntry entry = _enemies[index];
                if (entry.Enemy == null || !entry.Enemy.gameObject.activeInHierarchy
                    || entry.Enemy.State == null || entry.Enemy.State.IsDead)
                    continue;

                Vector3 enemyProjected = _camera.WorldToScreenPoint(entry.Enemy.transform.position);
                Rect bounds = ProjectBounds(entry);
                if (!OffscreenEnemyIndicatorMath.TryCalculate(
                        playerProjected,
                        enemyProjected,
                        bounds,
                        enemyProjected.z < 0f,
                        _camera.pixelRect,
                        reference,
                        _tuning.IndicatorMarginPixels,
                        out OffscreenEnemyIndicatorResult result))
                    continue;

                IndicatorSlot slot = _slots[visible++];
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _root,
                    result.ScreenPosition,
                    _canvasCamera,
                    out Vector2 localPoint);
                slot.Root.anchoredPosition = localPoint;
                slot.Root.localRotation = Quaternion.Euler(0f, 0f, result.RotationDegrees);
                slot.Root.localScale = Vector3.one * result.Scale;
                slot.Root.gameObject.SetActive(true);
            }

            for (int index = visible; index < _slots.Count; index++)
                _slots[index].Root.gameObject.SetActive(false);
            VisibleCount = visible;
        }

        private void RefreshEnemyCache(Room room)
        {
            IReadOnlyList<EnemyController> roomEnemies = room.Enemies;
            if (ReferenceEquals(room, _cachedRoom) && roomEnemies.Count == _cachedEnemyCount)
                return;

            _cachedRoom = room;
            _cachedEnemyCount = roomEnemies.Count;
            _enemies.Clear();
            for (int index = 0; index < roomEnemies.Count; index++)
            {
                EnemyController enemy = roomEnemies[index];
                if (enemy == null || enemy.State == null) continue;
                _enemies.Add(new EnemyEntry(enemy, enemy.GetComponentsInChildren<Collider2D>(true)));
            }
            _enemies.Sort((left, right) => string.CompareOrdinal(left.Enemy.State.EnemyId, right.Enemy.State.EnemyId));
        }

        private Rect ProjectBounds(EnemyEntry entry)
        {
            if (entry.Colliders.Length == 0)
            {
                Vector3 point = _camera.WorldToScreenPoint(entry.Enemy.transform.position);
                return new Rect(point.x, point.y, 0f, 0f);
            }

            float minX = float.PositiveInfinity;
            float minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity;
            float maxY = float.NegativeInfinity;
            for (int index = 0; index < entry.Colliders.Length; index++)
            {
                Bounds bounds = entry.Colliders[index].bounds;
                ProjectCorner(bounds.min.x, bounds.min.y, entry.Enemy.transform.position.z, ref minX, ref minY, ref maxX, ref maxY);
                ProjectCorner(bounds.min.x, bounds.max.y, entry.Enemy.transform.position.z, ref minX, ref minY, ref maxX, ref maxY);
                ProjectCorner(bounds.max.x, bounds.min.y, entry.Enemy.transform.position.z, ref minX, ref minY, ref maxX, ref maxY);
                ProjectCorner(bounds.max.x, bounds.max.y, entry.Enemy.transform.position.z, ref minX, ref minY, ref maxX, ref maxY);
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private void ProjectCorner(float x, float y, float z, ref float minX, ref float minY, ref float maxX, ref float maxY)
        {
            Vector3 point = _camera.WorldToScreenPoint(new Vector3(x, y, z));
            minX = Mathf.Min(minX, point.x);
            minY = Mathf.Min(minY, point.y);
            maxX = Mathf.Max(maxX, point.x);
            maxY = Mathf.Max(maxY, point.y);
        }

        private void BuildPool()
        {
            _template.SetActive(false);
            for (int index = 0; index < _tuning.IndicatorPoolCapacity; index++)
            {
                GameObject instance = Instantiate(_template, _root);
                instance.name = $"OffscreenEnemyIndicator_{index:D2}";
                RectTransform rect = instance.GetComponent<RectTransform>();
                ConfigureImages(instance);
                instance.SetActive(false);
                _slots.Add(new IndicatorSlot(rect));
            }
        }

        private void ConfigureImages(GameObject instance)
        {
            Image[] images = instance.GetComponentsInChildren<Image>(true);
            Color arm = ToColor(_tuning.IndicatorColor);
            Color outline = ToColor(_tuning.IndicatorOutlineColor);
            float halfAngle = _tuning.IndicatorOpeningDegrees * 0.5f;
            for (int index = 0; index < images.Length; index++)
            {
                bool isOutline = images[index].name.StartsWith("Outline", StringComparison.Ordinal);
                bool isUpper = images[index].name.EndsWith("Upper", StringComparison.Ordinal);
                RectTransform rect = images[index].rectTransform;
                rect.sizeDelta = new Vector2(
                    _tuning.IndicatorArmLengthPixels + (isOutline ? _tuning.IndicatorOutlinePixels * 2f : 0f),
                    _tuning.IndicatorArmThicknessPixels + (isOutline ? _tuning.IndicatorOutlinePixels * 2f : 0f));
                rect.pivot = new Vector2(1f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.localRotation = Quaternion.Euler(0f, 0f, isUpper ? halfAngle : -halfAngle);
                images[index].color = isOutline ? outline : arm;
                images[index].raycastTarget = false;
            }
        }

        private void HideAll()
        {
            for (int index = 0; index < _slots.Count; index++)
                _slots[index].Root.gameObject.SetActive(false);
            VisibleCount = 0;
        }

        private static Color ToColor(EncounterColorToken token) =>
            new Color32(token.Red, token.Green, token.Blue, token.Alpha);

        private readonly struct EnemyEntry
        {
            public EnemyEntry(EnemyController enemy, Collider2D[] colliders)
            {
                Enemy = enemy;
                Colliders = colliders;
            }
            public EnemyController Enemy { get; }
            public Collider2D[] Colliders { get; }
        }

        private readonly struct IndicatorSlot
        {
            public IndicatorSlot(RectTransform root) => Root = root;
            public RectTransform Root { get; }
        }
    }
}
