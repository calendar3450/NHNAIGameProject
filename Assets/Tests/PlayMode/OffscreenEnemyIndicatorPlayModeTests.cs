using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.ActionMode;
using Game.Battle;
using Game.Core.Runtime;
using Game.Enemies;
using Game.GameFlow;
using Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed class OffscreenEnemyIndicatorPlayModeTests
    {
        private readonly List<Object> _cleanup = new List<Object>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            for (int index = _cleanup.Count - 1; index >= 0; index--)
                if (_cleanup[index] != null) Object.Destroy(_cleanup[index]);
            _cleanup.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator ActionCardDeathAndReuse_UseFixedThirtySlotPool()
        {
            Fixture fixture = CreateFixture(1);
            yield return null;

            fixture.Presenter.RefreshNow();
            RectTransform firstSlot = ActiveSlots(fixture.Presenter).Single();
            Assert.That(fixture.Presenter.PoolSize, Is.EqualTo(30));
            Assert.That(fixture.Presenter.VisibleCount, Is.EqualTo(1));
            Image arm = firstSlot.transform.Find("ArmUpper").GetComponent<Image>();
            Image outline = firstSlot.transform.Find("OutlineUpper").GetComponent<Image>();
            Assert.That(arm.rectTransform.sizeDelta, Is.EqualTo(new Vector2(22f, 4f)));
            Assert.That(outline.rectTransform.sizeDelta, Is.EqualTo(new Vector2(26f, 8f)));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(arm.rectTransform.localEulerAngles.z, 32f)), Is.LessThan(0.01f));
            Assert.That(arm.color, Is.EqualTo((Color)new Color32(255, 90, 79, 242)));
            Assert.That(outline.color, Is.EqualTo((Color)new Color32(21, 26, 36, 179)));

            fixture.Context.CurrentBattleMode = BattleMode.CardMode;
            fixture.Presenter.RefreshNow();
            Assert.That(fixture.Presenter.VisibleCount, Is.Zero);

            fixture.Context.CurrentBattleMode = BattleMode.ActionMode;
            fixture.Presenter.RefreshNow();
            Assert.That(ActiveSlots(fixture.Presenter).Single(), Is.SameAs(firstSlot));

            fixture.States[0].ApplyDamage(fixture.States[0].MaxHealth);
            fixture.Presenter.RefreshNow();
            Assert.That(fixture.Presenter.VisibleCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator SameDirectionEnemies_DoNotMoveApartAndPoolCapsAtThirty()
        {
            Fixture fixture = CreateFixture(31);
            yield return null;

            fixture.Presenter.RefreshNow();

            RectTransform[] active = ActiveSlots(fixture.Presenter).ToArray();
            Assert.That(active, Has.Length.EqualTo(30));
            Vector2 expected = active[0].anchoredPosition;
            Assert.That(active.All(slot => Vector2.Distance(slot.anchoredPosition, expected) < 0.01f), Is.True);
        }

        [UnityTest]
        public IEnumerator MissingReferences_DisablesPresenterWithoutCreatingPool()
        {
            var go = new GameObject("MissingIndicatorPresenter");
            go.SetActive(false);
            OffscreenEnemyIndicatorPresenter presenter = go.AddComponent<OffscreenEnemyIndicatorPresenter>();
            _cleanup.Add(go);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Missing or invalid configuration"));

            go.SetActive(true);
            yield return null;

            Assert.That(presenter.enabled, Is.False);
            Assert.That(presenter.PoolSize, Is.Zero);
        }

        private Fixture CreateFixture(int enemyCount)
        {
            var cameraObject = new GameObject("IndicatorCamera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            _cleanup.Add(cameraObject);

            var battleObject = new GameObject("IndicatorBattle");
            battleObject.SetActive(false);
            ActionBattleController battle = battleObject.AddComponent<ActionBattleController>();
            var playerObject = new GameObject("IndicatorPlayer");
            playerObject.SetActive(false);
            PlayerActionController player = playerObject.AddComponent<PlayerActionController>();
            player.transform.position = Vector3.zero;
            _cleanup.Add(player.gameObject);
            SetField(battle, "_player", player);
            _cleanup.Add(battleObject);

            var roomObject = new GameObject("IndicatorRoom");
            Room room = roomObject.AddComponent<Room>();
            _cleanup.Add(roomObject);
            var enemies = new List<EnemyController>();
            var states = new List<EnemyState>();
            for (int index = 0; index < enemyCount; index++)
            {
                var enemyObject = new GameObject($"IndicatorEnemy_{index:D2}");
                enemyObject.transform.position = new Vector3(100f + index, 0f, 0f);
                EnemyController enemy = enemyObject.AddComponent<EnemyController>();
                enemyObject.AddComponent<CircleCollider2D>().radius = 0.4f;
                var state = new EnemyState($"enemy-{index:D2}", 10);
                SetProperty(enemy, "State", state);
                enemies.Add(enemy);
                states.Add(state);
                _cleanup.Add(enemyObject);
            }
            SetField(room, "_activeEnemies", enemies);

            var context = new BattleContext(new PlayerState(), states);
            context.CurrentBattleMode = BattleMode.ActionMode;
            SetProperty(battle, "Context", context);
            SetField(battle, "_activeRoom", room);

            var canvasObject = new GameObject("IndicatorCanvas", typeof(Canvas));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _cleanup.Add(canvasObject);
            var rootObject = new GameObject("OffscreenEnemyIndicators", typeof(RectTransform));
            rootObject.transform.SetParent(canvasObject.transform, false);
            RectTransform root = rootObject.GetComponent<RectTransform>();
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            var template = new GameObject("OffscreenEnemyIndicatorTemplate", typeof(RectTransform));
            template.transform.SetParent(root, false);
            CreateArm(template.transform, "OutlineUpper");
            CreateArm(template.transform, "OutlineLower");
            CreateArm(template.transform, "ArmUpper");
            CreateArm(template.transform, "ArmLower");
            template.SetActive(false);

            NormalEnemyEncounterSettings settings = ScriptableObject.CreateInstance<NormalEnemyEncounterSettings>();
            _cleanup.Add(settings);
            rootObject.SetActive(false);
            OffscreenEnemyIndicatorPresenter presenter = rootObject.AddComponent<OffscreenEnemyIndicatorPresenter>();
            SetField(presenter, "_battle", battle);
            SetField(presenter, "_camera", camera);
            SetField(presenter, "_root", root);
            SetField(presenter, "_template", template);
            SetField(presenter, "_settings", settings);
            rootObject.SetActive(true);

            return new Fixture(presenter, context, states);
        }

        private static IEnumerable<RectTransform> ActiveSlots(OffscreenEnemyIndicatorPresenter presenter) =>
            presenter.GetComponentsInChildren<RectTransform>(true)
                .Where(rect => rect.gameObject.activeSelf
                    && rect.gameObject.name.StartsWith("OffscreenEnemyIndicator_", StringComparison.Ordinal));

        private static void CreateArm(Transform parent, string name)
        {
            var arm = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            arm.transform.SetParent(parent, false);
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            field.SetValue(target, value);
        }

        private static void SetProperty(object target, string name, object value)
        {
            MethodInfo setter = target.GetType().GetProperty(name)?.GetSetMethod(nonPublic: true);
            Assert.That(setter, Is.Not.Null, name);
            setter.Invoke(target, new[] { value });
        }

        private readonly struct Fixture
        {
            public Fixture(OffscreenEnemyIndicatorPresenter presenter, BattleContext context, List<EnemyState> states)
            {
                Presenter = presenter;
                Context = context;
                States = states;
            }
            public OffscreenEnemyIndicatorPresenter Presenter { get; }
            public BattleContext Context { get; }
            public List<EnemyState> States { get; }
        }
    }
}
