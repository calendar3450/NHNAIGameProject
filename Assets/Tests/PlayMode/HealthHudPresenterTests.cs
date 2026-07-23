using System;
using System.Collections;
using Game.Core.Events;
using Game.Core.Runtime;
using Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    [Category("UI")]
    public sealed class HealthHudPresenterTests
    {
        private GameObject root;
        private Slider slider;
        private Text text;
        private HealthHudPresenter presenter;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("HealthHudTest");
            slider = new GameObject(
                "HealthSlider",
                typeof(RectTransform),
                typeof(Slider)).GetComponent<Slider>();
            text = new GameObject(
                "HealthText",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Text)).GetComponent<Text>();
            presenter = root.AddComponent<HealthHudPresenter>();

            slider.transform.SetParent(root.transform, false);
            text.transform.SetParent(root.transform, false);

            Assert.That(presenter.Initialize(slider, text), Is.True);
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null)
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Bind_PlayerState_DisplaysCurrentAndMaximumHealth()
        {
            var player = new PlayerState();

            bool result = presenter.Bind(player);

            Assert.That(result, Is.True);
            Assert.That(slider.minValue, Is.Zero);
            Assert.That(slider.maxValue, Is.EqualTo(100));
            Assert.That(slider.value, Is.EqualTo(100));
            Assert.That(slider.wholeNumbers, Is.True);
            Assert.That(slider.interactable, Is.False);
            Assert.That(text.text, Is.EqualTo("100 / 100"));
        }

        [Test]
        public void Bind_EnemyState_UsesSamePresenter()
        {
            var enemy = new EnemyState("enemy", 75);

            presenter.Bind(enemy);

            Assert.That(slider.maxValue, Is.EqualTo(75));
            Assert.That(slider.value, Is.EqualTo(75));
            Assert.That(text.text, Is.EqualTo("75 / 75"));
        }

        [Test]
        public void HealthChanges_DamageHealAndDeath_UpdateDisplay()
        {
            var player = new PlayerState();
            var resolver = new DamageResolver();
            presenter.Bind(player);

            resolver.Resolve(
                new DamageRequest("enemy", "player", 40),
                player);
            Assert.That(text.text, Is.EqualTo("60 / 100"));

            player.Heal(100);
            Assert.That(text.text, Is.EqualTo("100 / 100"));

            resolver.Resolve(
                new DamageRequest("enemy", "player", 100),
                player);
            Assert.That(slider.value, Is.Zero);
            Assert.That(text.text, Is.EqualTo("0 / 100"));
        }

        [Test]
        public void Bind_NewState_UnsubscribesFromPreviousState()
        {
            var first = new ObservableHealthState(100);
            var second = new ObservableHealthState(50);

            presenter.Bind(first);
            presenter.Bind(second);
            first.SetHealth(25);

            Assert.That(first.SubscriberCount, Is.Zero);
            Assert.That(second.SubscriberCount, Is.EqualTo(1));
            Assert.That(text.text, Is.EqualTo("50 / 50"));

            second.SetHealth(40);
            Assert.That(text.text, Is.EqualTo("40 / 50"));
        }

        [Test]
        public void Bind_SameStateRepeatedly_MaintainsSingleSubscription()
        {
            var state = new ObservableHealthState(100);

            presenter.Bind(state);
            presenter.Bind(state);
            presenter.Bind(state);

            Assert.That(state.SubscriberCount, Is.EqualTo(1));

            state.SetHealth(80);
            Assert.That(text.text, Is.EqualTo("80 / 100"));
        }

        [Test]
        public void Disable_UnsubscribesAndEnableRefreshesLatestHealth()
        {
            var state = new ObservableHealthState(100);
            presenter.Bind(state);

            root.SetActive(false);
            Assert.That(state.SubscriberCount, Is.Zero);

            state.SetHealth(25);
            Assert.That(text.text, Is.EqualTo("100 / 100"));

            root.SetActive(true);
            Assert.That(state.SubscriberCount, Is.EqualTo(1));
            Assert.That(text.text, Is.EqualTo("25 / 100"));
        }

        [Test]
        public void Unbind_UnsubscribesAndResetsDisplay()
        {
            var state = new ObservableHealthState(100);
            presenter.Bind(state);

            presenter.Unbind();

            Assert.That(state.SubscriberCount, Is.Zero);
            Assert.That(slider.maxValue, Is.EqualTo(1));
            Assert.That(slider.value, Is.Zero);
            Assert.That(text.text, Is.EqualTo("0 / 0"));
        }

        [UnityTest]
        public IEnumerator Destroy_UnsubscribesBeforeLaterChanges()
        {
            var state = new ObservableHealthState(100);
            presenter.Bind(state);

            UnityEngine.Object.Destroy(root);
            yield return null;
            root = null;

            Assert.That(state.SubscriberCount, Is.Zero);
            Assert.DoesNotThrow(() => state.SetHealth(50));
        }

        [Test]
        public void Bind_NullState_ReturnsFalseAndPreservesBinding()
        {
            var state = new ObservableHealthState(100);
            presenter.Bind(state);
            LogAssert.Expect(
                LogType.Error,
                "HealthHudPresenter cannot bind a null health state.");

            bool result = presenter.Bind(null);
            state.SetHealth(70);

            Assert.That(result, Is.False);
            Assert.That(text.text, Is.EqualTo("70 / 100"));
        }

        [Test]
        public void Bind_WithoutView_ReturnsFalseAndLogsError()
        {
            var objectWithoutView = new GameObject("MissingHealthView");
            HealthHudPresenter presenterWithoutView =
                objectWithoutView.AddComponent<HealthHudPresenter>();
            LogAssert.Expect(
                LogType.Error,
                "HealthHudPresenter must be initialized with a Slider and Text before binding.");

            bool result = presenterWithoutView.Bind(new PlayerState());

            Assert.That(result, Is.False);
            UnityEngine.Object.DestroyImmediate(objectWithoutView);
        }

        [Test]
        public void Initialize_MissingEitherView_ReturnsFalseAndPreservesBinding()
        {
            var state = new ObservableHealthState(100);
            presenter.Bind(state);

            LogAssert.Expect(
                LogType.Error,
                "HealthHudPresenter requires both a Slider and Text.");
            Assert.That(presenter.Initialize(null, text), Is.False);

            LogAssert.Expect(
                LogType.Error,
                "HealthHudPresenter requires both a Slider and Text.");
            Assert.That(presenter.Initialize(slider, null), Is.False);

            state.SetHealth(65);

            Assert.That(slider.value, Is.EqualTo(65));
            Assert.That(text.text, Is.EqualTo("65 / 100"));
            Assert.That(state.SubscriberCount, Is.EqualTo(1));
        }

        private sealed class ObservableHealthState : IHealthState
        {
            private Action<HealthChangedEventArgs> handlers;

            public ObservableHealthState(int maxHealth)
            {
                MaxHealth = maxHealth;
                CurrentHealth = maxHealth;
            }

            public int MaxHealth { get; }

            public int CurrentHealth { get; private set; }

            public bool IsDead => CurrentHealth == 0;

            public int SubscriberCount { get; private set; }

            public event Action<HealthChangedEventArgs> OnHealthChanged
            {
                add
                {
                    handlers += value;
                    SubscriberCount++;
                }
                remove
                {
                    handlers -= value;
                    SubscriberCount--;
                }
            }

            public void SetHealth(int currentHealth)
            {
                int previous = CurrentHealth;
                CurrentHealth = currentHealth;
                handlers?.Invoke(
                    new HealthChangedEventArgs(
                        previous,
                        CurrentHealth,
                        MaxHealth));
            }
        }
    }
}
