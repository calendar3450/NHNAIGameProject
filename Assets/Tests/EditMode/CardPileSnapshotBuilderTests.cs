using System;
using Game.Cards;
using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    [Category("UI")]
    public sealed class CardPileSnapshotBuilderTests
    {
        [Test]
        public void Build_GroupsByCardIdWithoutChangingSourceOrder()
        {
            CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
            effect.EffectType = CardEffectType.Damage;
            effect.BaseValue = 1;
            effect.StackCount = 1;
            effect.TargetRule = CardTargetRule.SelectedTarget;
            CardData first = CreateCard("card.a", "가", effect);
            CardData second = CreateCard("card.b", "나", effect);
            var deck = new DeckRuntime(new[] { first, second, first });

            CardPileSnapshot snapshot = CardPileSnapshotBuilder.Build(
                CardPileKind.Draw,
                deck.DrawPile);

            Assert.That(snapshot.TotalCount, Is.EqualTo(3));
            Assert.That(snapshot.Entries.Count, Is.EqualTo(2));
            Assert.That(snapshot.Entries[0].Card, Is.SameAs(first));
            Assert.That(snapshot.Entries[0].Count, Is.EqualTo(2));
            Assert.That(snapshot.Entries[1].Card, Is.SameAs(second));
            Assert.That(snapshot.Entries[1].Count, Is.EqualTo(1));
            Assert.That(deck.DrawPile[0].Data, Is.SameAs(first));
            Assert.That(deck.DrawPile[1].Data, Is.SameAs(second));
            Assert.That(deck.DrawPile[2].Data, Is.SameAs(first));

            UnityEngine.Object.DestroyImmediate(first);
            UnityEngine.Object.DestroyImmediate(second);
            UnityEngine.Object.DestroyImmediate(effect);
        }

        private static CardData CreateCard(
            string id,
            string displayName,
            CardEffectData effect)
        {
            CardData data = ScriptableObject.CreateInstance<CardData>();
            data.Id = id;
            data.DisplayName = displayName;
            data.Description = string.Empty;
            data.Cost = 1;
            data.CardType = CardType.Attack;
            data.TargetType = CardTargetType.SingleEnemy;
            data.Effects = new[] { effect };
            data.Rarity = CardRarity.Common;
            data.Tags = Array.Empty<string>();
            return data;
        }
    }
}
