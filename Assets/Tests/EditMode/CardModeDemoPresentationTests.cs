using System.Collections.Generic;
using Game.Core.Events;
using Game.Enemies;
using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CardModeDemoPresentationTests
    {
        [Test]
        public void IntentMapper_AttackAndDefense_ReturnPlayerFacingValues()
        {
            Sprite icon = CreateSprite();
            IntentPresentationCatalog catalog =
                ScriptableObject.CreateInstance<IntentPresentationCatalog>();
            catalog.Configure(
                fallback: null,
                new List<IntentPresentationCatalog.Entry>
                {
                    new IntentPresentationCatalog.Entry(
                        IntentType.Attack,
                        IntentPresentationCategory.Attack,
                        icon),
                    new IntentPresentationCatalog.Entry(
                        IntentType.Defend,
                        IntentPresentationCategory.Defense,
                        icon)
                });

            EnemyActionData attack = ScriptableObject.CreateInstance<EnemyActionData>();
            attack.IntentType = IntentType.Attack;
            attack.DamagePerHit = 4;
            attack.HitCount = 3;
            EnemyActionData defense = ScriptableObject.CreateInstance<EnemyActionData>();
            defense.IntentType = IntentType.Defend;
            defense.BlockAmount = 7;

            IntentPresentationItem attackItem =
                IntentPresentationMapper.Map(attack, catalog);
            IntentPresentationItem defenseItem =
                IntentPresentationMapper.Map(defense, catalog);

            Assert.That(attackItem.Value, Is.EqualTo("4 × 3"));
            Assert.That(
                attackItem.Tooltip,
                Is.EqualTo("적이 공격을 가하려 하고 있습니다."));
            Assert.That(attackItem.IsContentComplete, Is.True);
            Assert.That(defenseItem.Value, Is.EqualTo("+7"));
            Assert.That(
                defenseItem.Tooltip,
                Is.EqualTo("적이 방어 태세를 취하려 하고 있습니다."));

            Object.DestroyImmediate(attack);
            Object.DestroyImmediate(defense);
            Object.DestroyImmediate(catalog);
            Object.DestroyImmediate(icon.texture);
        }

        [Test]
        public void IntentMapper_MissingCatalogEntry_UsesFallbackAndFailsContentGate()
        {
            Sprite fallback = CreateSprite();
            IntentPresentationCatalog catalog =
                ScriptableObject.CreateInstance<IntentPresentationCatalog>();
            catalog.Configure(fallback, new List<IntentPresentationCatalog.Entry>());
            EnemyActionData action = ScriptableObject.CreateInstance<EnemyActionData>();
            action.IntentType = IntentType.ApplyStatus;

            IntentPresentationItem item =
                IntentPresentationMapper.Map(action, catalog);

            Assert.That(item.Icon, Is.SameAs(fallback));
            Assert.That(item.Category, Is.EqualTo(IntentPresentationCategory.Unknown));
            Assert.That(item.IsContentComplete, Is.False);
            Assert.That(item.Value, Is.Empty);

            Object.DestroyImmediate(action);
            Object.DestroyImmediate(catalog);
            Object.DestroyImmediate(fallback.texture);
        }

        [TestCase(0, 5, BlockPresentationSignalType.Created, 5)]
        [TestCase(5, 8, BlockPresentationSignalType.Reinforced, 3)]
        [TestCase(8, 3, BlockPresentationSignalType.Absorbed, -5)]
        [TestCase(3, 0, BlockPresentationSignalType.Absorbed, -3)]
        public void BlockMapper_ReturnsDeterministicSignals(
            int previous,
            int current,
            BlockPresentationSignalType expectedType,
            int expectedPopup)
        {
            BlockPresentationSignal signal = BlockPresentationMapper.Map(
                new BlockChangedEventArgs(previous, current));

            Assert.That(signal.Type, Is.EqualTo(expectedType));
            Assert.That(signal.PopupAmount, Is.EqualTo(expectedPopup));
            Assert.That(signal.IsVisible, Is.EqualTo(current > 0));
        }

        [Test]
        public void EnemyCatalog_UnknownIdReturnsFallbackWithoutPassingGate()
        {
            Sprite fallback = CreateSprite();
            EnemyCardViewCatalog catalog =
                ScriptableObject.CreateInstance<EnemyCardViewCatalog>();
            catalog.Configure(fallback, new List<EnemyCardViewCatalog.Entry>());

            bool resolved = catalog.TryResolve("enemy-missing", out Sprite portrait);

            Assert.That(resolved, Is.False);
            Assert.That(portrait, Is.SameAs(fallback));

            Object.DestroyImmediate(catalog);
            Object.DestroyImmediate(fallback.texture);
        }

        private static Sprite CreateSprite()
        {
            Texture2D texture = new Texture2D(2, 2);
            return Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
        }
    }
}
