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
            CardData card = ScriptableObject.CreateInstance<CardData>();
            GameObject gameObject = null;
            try
            {
                var cards = new CardData[14];
                for (int i = 0; i < cards.Length; i++)
                {
                    cards[i] = card;
                }

                RunProgress.AdvanceFloor(
                    cards,
                    deckProfileId: "deck.starter.burn",
                    requiredBasicAttackSlotCount: 4);

                gameObject = new GameObject("CarriedDeckRunner");
                gameObject.SetActive(false);
                CardDuelRunner runner = gameObject.AddComponent<CardDuelRunner>();
                gameObject.SetActive(true);
                yield return null;

                Assert.That(runner.PlayerDeck.Cards, Has.Count.EqualTo(14));
                Assert.That(
                    runner.SelectedDeckProfileId,
                    Is.EqualTo("deck.starter.burn"));
                Assert.That(runner.RequiredBasicAttackSlotCount, Is.EqualTo(4));
                Assert.That(RunProgress.ConsumeCarriedDeckState(), Is.Null);
            }
            finally
            {
                if (gameObject != null)
                {
                    Object.DestroyImmediate(gameObject);
                }
                Object.DestroyImmediate(card);
                RunProgress.ResetRun();
            }
        }
    }
}
