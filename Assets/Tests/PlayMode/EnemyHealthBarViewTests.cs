using Game.Core.Runtime;
using Game.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.PlayMode
{
    public sealed class EnemyHealthBarViewTests
    {
        private GameObject _root;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("EnemyHealthBarViewTests");
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                Object.DestroyImmediate(_root);
            }
        }

        [Test]
        public void Bind_FullHealth_FillFractionIsOne()
        {
            EnemyHealthBarView view = CreateView();
            var state = new EnemyState("enemy#0", 30);

            view.Bind(state);

            Assert.That(view.CurrentFillFraction, Is.EqualTo(1f));
        }

        [Test]
        public void HealthChanged_UpdatesFillFraction()
        {
            EnemyHealthBarView view = CreateView();
            var state = new EnemyState("enemy#0", 30);
            view.Bind(state);

            state.ApplyDamage(15);

            Assert.That(view.CurrentFillFraction, Is.EqualTo(0.5f).Within(1e-4f));
        }

        [Test]
        public void HealthChanged_ToZero_FillFractionIsZero()
        {
            EnemyHealthBarView view = CreateView();
            var state = new EnemyState("enemy#0", 30);
            view.Bind(state);

            state.ApplyDamage(30);

            Assert.That(view.CurrentFillFraction, Is.EqualTo(0f));
        }

        [Test]
        public void Attach_CalledTwice_ReusesSingleBar()
        {
            EnemyController enemy = _root.AddComponent<EnemyController>();

            EnemyHealthBarView first = EnemyHealthBarView.Attach(enemy);
            EnemyHealthBarView second = EnemyHealthBarView.Attach(enemy);

            Assert.That(second, Is.SameAs(first));
            Assert.That(
                _root.GetComponentsInChildren<EnemyHealthBarView>(true),
                Has.Length.EqualTo(1));
        }

        [Test]
        public void Bind_NoBlock_BlockAmountIsZero()
        {
            EnemyHealthBarView view = CreateView();
            var state = new EnemyState("enemy#0", 30);

            view.Bind(state);

            Assert.That(view.CurrentBlockAmount, Is.EqualTo(0));
        }

        [Test]
        public void BlockGained_UpdatesBlockAmount()
        {
            EnemyHealthBarView view = CreateView();
            var state = new EnemyState("enemy#0", 30);
            view.Bind(state);

            state.GainBlock(7);

            Assert.That(view.CurrentBlockAmount, Is.EqualTo(7));
        }

        [Test]
        public void BlockAbsorbedByDamage_UpdatesBlockAmount()
        {
            EnemyHealthBarView view = CreateView();
            var state = new EnemyState("enemy#0", 30);
            view.Bind(state);
            state.GainBlock(5);

            state.ApplyDamage(3);   // 방어도가 3 흡수하고 2 남는다

            Assert.That(view.CurrentBlockAmount, Is.EqualTo(2));
            Assert.That(view.CurrentFillFraction, Is.EqualTo(1f));
        }

        [Test]
        public void Bind_ReplacingState_UnsubscribesOldBlock()
        {
            EnemyHealthBarView view = CreateView();
            var oldState = new EnemyState("enemy#0", 30);
            var newState = new EnemyState("enemy#1", 40);
            view.Bind(oldState);
            view.Bind(newState);

            oldState.GainBlock(9);   // 옛 상태 변경은 더 이상 반영되지 않아야 한다

            Assert.That(view.CurrentBlockAmount, Is.EqualTo(0));
        }

        [Test]
        public void Bind_ReplacingState_UnsubscribesOldState()
        {
            EnemyHealthBarView view = CreateView();
            var oldState = new EnemyState("enemy#0", 30);
            var newState = new EnemyState("enemy#1", 40);
            view.Bind(oldState);
            view.Bind(newState);

            oldState.ApplyDamage(30);   // 옛 상태 변경은 더 이상 반영되지 않아야 한다

            Assert.That(view.CurrentFillFraction, Is.EqualTo(1f));
        }

        private EnemyHealthBarView CreateView()
        {
            var barObject = new GameObject("HealthBar");
            barObject.transform.SetParent(_root.transform, false);
            return barObject.AddComponent<EnemyHealthBarView>();
        }
    }
}
