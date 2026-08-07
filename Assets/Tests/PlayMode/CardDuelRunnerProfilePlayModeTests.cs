using System.Collections;
using Game.Battle;
using Game.Cards;
using Game.GameFlow;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class CardDuelRunnerProfilePlayModeTests
    {
        [UnityTest]
        public IEnumerator Awake_RestoresCarriedDeckProfileContract()
        {
            RunProgress.ResetRun();
            CardData slot = ScriptableObject.CreateInstance<CardData>();
            CardData other = ScriptableObject.CreateInstance<CardData>();
            GameObject gameObject = null;
            try
            {
                slot.Id = BasicAttackCardCatalog.SlotCardId;
                slot.CardType = CardType.Slot;
                var cards = new[] { slot, other };

                RunProgress.AdvanceFloor(
                    cards,
                    deckProfileId: "deck.starter.burn");

                gameObject = new GameObject("CarriedDeckRunner");
                gameObject.SetActive(false);
                CardDuelRunner runner = gameObject.AddComponent<CardDuelRunner>();
                gameObject.SetActive(true);
                yield return null;

                Assert.That(runner.PlayerDeck.Cards, Has.Count.EqualTo(2));
                Assert.That(
                    runner.SelectedDeckProfileId,
                    Is.EqualTo("deck.starter.burn"));
                Assert.That(runner.RequiredBasicAttackSlotCount, Is.EqualTo(1));
                Assert.That(runner.CanStartDuel, Is.True);
                Assert.That(RunProgress.ConsumeCarriedDeckState(), Is.Null);
            }
            finally
            {
                if (gameObject != null)
                {
                    Object.DestroyImmediate(gameObject);
                }
                Object.DestroyImmediate(slot);
                Object.DestroyImmediate(other);
                RunProgress.ResetRun();
            }
        }
    }
}
