using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Game.Cards;
using Game.GameFlow;
using Game.Rewards;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class RewardFlowCardRemovalPlayModeTests
    {
        private const BindingFlags PrivateInstance =
            BindingFlags.Instance | BindingFlags.NonPublic;

        private readonly List<UnityEngine.Object> _createdObjects =
            new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            RunProgress.ResetRun();
        }

        [TearDown]
        public void TearDown()
        {
            RunProgress.ResetRun();
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void StaleToken_DoesNotMutateDeck_AndPreservesCandidateSnapshot()
        {
            CardData slot = CreateSlot();
            CardData removable = CreateCard("removable");
            var playerDeck = new PlayerDeck(new[] { slot, removable });
            RewardFlowController controller = CreateController();
            RewardOpportunityCompletionToken stale = RunProgress.BeginRewardOpportunity();
            RunProgress.BeginRewardOpportunity();
            IReadOnlyList<RewardCandidate> candidates = CreateCandidates(removable);
            Configure(controller, playerDeck, stale, candidates);

            Confirm(controller, 1, removable);

            Assert.That(playerDeck.Cards, Is.EqualTo(new[] { slot, removable }));
            AssertCandidateSnapshot(controller, candidates);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);
        }

        [Test]
        public void ExpectedReferenceValidationFailure_PreservesActiveTokenAndCandidates()
        {
            CardData slot = CreateSlot();
            CardData removable = CreateCard("removable");
            CardData staleReference = CreateCard("stale-reference");
            var playerDeck = new PlayerDeck(new[] { slot, removable });
            RewardFlowController controller = CreateController();
            RewardOpportunityCompletionToken token = RunProgress.BeginRewardOpportunity();
            IReadOnlyList<RewardCandidate> candidates = CreateCandidates(removable);
            Configure(controller, playerDeck, token, candidates);

            Confirm(controller, 1, staleReference);

            Assert.That(playerDeck.Cards, Is.EqualTo(new[] { slot, removable }));
            AssertCandidateSnapshot(controller, candidates);
            Assert.That(
                RunProgress.CanCompleteRewardOpportunity(
                    token,
                    RewardOpportunityCompletionKind.RewardSelected),
                Is.True);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);
        }

        [Test]
        public void ExceptionBeforeTokenCommit_RollsBackPlayerExactly()
        {
            CardData slot = CreateSlot();
            CardData duplicate = CreateCard("duplicate");
            var playerDeck = new PlayerDeck(new[] { slot, duplicate, duplicate });
            RewardFlowController controller = CreateController();
            RewardOpportunityCompletionToken token = RunProgress.BeginRewardOpportunity();
            Configure(controller, playerDeck, token, CreateCandidates(duplicate));
            SetPrivateField<Action>(
                controller,
                "_beforeTokenCommitForTests",
                () => throw new InvalidOperationException("injected-before-token"));
            LogAssert.Expect(
                LogType.Exception,
                new Regex("InvalidOperationException: injected-before-token"));

            Confirm(controller, 2, duplicate);

            Assert.That(playerDeck.Cards, Is.EqualTo(new[] { slot, duplicate, duplicate }));
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);
            Assert.That(
                RunProgress.CanCompleteRewardOpportunity(
                    token,
                    RewardOpportunityCompletionKind.RewardSelected),
                Is.True);
        }

        [Test]
        public void SuccessAndDuplicateConfirm_RemoveAndCompleteExactlyOnce()
        {
            CardData slot = CreateSlot();
            CardData removable = CreateCard("removable");
            var playerDeck = new PlayerDeck(new[] { slot, removable });
            RewardFlowController controller = CreateController();
            RewardOpportunityCompletionToken token = RunProgress.BeginRewardOpportunity();
            Configure(controller, playerDeck, token, CreateCandidates(removable));

            Confirm(controller, 1, removable);
            Confirm(controller, 1, removable);

            Assert.That(playerDeck.Cards, Is.EqualTo(new[] { slot }));
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(1));
        }

        [Test]
        public void ConfirmationStarted_TransitionsSelectingToConfirmingBeforeResolving()
        {
            CardData slot = CreateSlot();
            CardData removable = CreateCard("removable");
            var playerDeck = new PlayerDeck(new[] { slot, removable });
            RewardFlowController controller = CreateController();
            Configure(
                controller,
                playerDeck,
                RunProgress.BeginRewardOpportunity(),
                CreateCandidates(removable));

            Assert.That(GetUiStateName(controller), Is.EqualTo("SelectingRemoval"));
            InvokePrivate(controller, "HandleRemovalConfirmationStarted");
            Assert.That(GetUiStateName(controller), Is.EqualTo("ConfirmingRemoval"));

            Confirm(controller, 1, removable);

            Assert.That(playerDeck.Cards, Is.EqualTo(new[] { slot }));
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(1));
            Assert.That(GetUiStateName(controller), Is.Null);
        }

        [Test]
        public void ConfirmationStarted_StaleToken_ReturnsToOfferingWithoutCommit()
        {
            CardData slot = CreateSlot();
            CardData removable = CreateCard("removable");
            var playerDeck = new PlayerDeck(new[] { slot, removable });
            RewardFlowController controller = CreateController();
            RewardOpportunityCompletionToken stale = RunProgress.BeginRewardOpportunity();
            RunProgress.BeginRewardOpportunity();
            IReadOnlyList<RewardCandidate> candidates = CreateCandidates(removable);
            Configure(controller, playerDeck, stale, candidates);

            InvokePrivate(controller, "HandleRemovalConfirmationStarted");

            Assert.That(GetUiStateName(controller), Is.EqualTo("Offering"));
            Assert.That(playerDeck.Cards, Is.EqualTo(new[] { slot, removable }));
            AssertCandidateSnapshot(controller, candidates);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);
        }

        [Test]
        public void ConfirmationStarted_StaleContextAndDuplicateWhileConfirming_AreIgnored()
        {
            CardData slot = CreateSlot();
            CardData removable = CreateCard("removable");
            var playerDeck = new PlayerDeck(new[] { slot, removable });
            RewardFlowController controller = CreateController();
            RewardOpportunityCompletionToken previous =
                RunProgress.BeginRewardOpportunity();
            IReadOnlyList<RewardCandidate> candidates = CreateCandidates(removable);
            Configure(controller, playerDeck, previous, candidates);
            object previousContext = GetActiveRewardContext(controller);

            RewardOpportunityCompletionToken current =
                RunProgress.BeginRewardOpportunity();

            Configure(controller, playerDeck, current, candidates);
            InvokePrivate(
                controller,
                "HandleRemovalConfirmationStartedForContext",
                previousContext);
            Assert.That(GetUiStateName(controller), Is.EqualTo("SelectingRemoval"));

            InvokePrivate(controller, "HandleRemovalConfirmationStarted");
            InvokePrivate(controller, "HandleRemovalConfirmationStarted");

            Assert.That(GetUiStateName(controller), Is.EqualTo("ConfirmingRemoval"));
            Assert.That(playerDeck.Cards, Is.EqualTo(new[] { slot, removable }));
            Assert.That(
                RunProgress.CanCompleteRewardOpportunity(
                    current,
                    RewardOpportunityCompletionKind.RewardSelected),
                Is.True);
        }

        [Test]
        public void ConfirmBeforeConfirmationStarted_IsIgnoredWithoutMutation()
        {
            CardData slot = CreateSlot();
            CardData removable = CreateCard("removable");
            var playerDeck = new PlayerDeck(new[] { slot, removable });
            RewardFlowController controller = CreateController();
            RewardOpportunityCompletionToken token = RunProgress.BeginRewardOpportunity();
            Configure(
                controller,
                playerDeck,
                token,
                CreateCandidates(removable));

            InvokePrivate(controller, "ConfirmRemoval", 1, removable);

            Assert.That(GetUiStateName(controller), Is.EqualTo("SelectingRemoval"));
            Assert.That(playerDeck.Cards, Is.EqualTo(new[] { slot, removable }));
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);
            Assert.That(
                RunProgress.CanCompleteRewardOpportunity(
                    token,
                    RewardOpportunityCompletionKind.RewardSelected),
                Is.True);
        }

        [Test]
        public void ExceptionImmediatelyAfterTokenCommit_TerminatesWithoutRollbackOrOfferingRetry()
        {
            CardData slot = CreateSlot();
            CardData removable = CreateCard("removable");
            var playerDeck = new PlayerDeck(new[] { slot, removable });
            RewardFlowController controller = CreateController();
            RewardOpportunityCompletionToken token = RunProgress.BeginRewardOpportunity();
            Configure(controller, playerDeck, token, CreateCandidates(removable));
            SetPrivateField<Action>(
                controller,
                "_afterTokenCommitForTests",
                () => throw new InvalidOperationException("injected-after-token"));
            string fatalStackTrace = null;
            void CaptureFatalDiagnostic(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Exception
                    && condition.Contains("injected-after-token"))
                {
                    fatalStackTrace = stackTrace;
                }
            }

            Application.logMessageReceived += CaptureFatalDiagnostic;
            try
            {
                LogAssert.Expect(
                    LogType.Exception,
                    new Regex("InvalidOperationException: injected-after-token"));

                Confirm(controller, 1, removable);
                Confirm(controller, 1, removable);

                Assert.That(playerDeck.Cards, Is.EqualTo(new[] { slot }));
                Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(1));
                Assert.That(
                    InvokePrivate(controller, "GetCandidateSnapshotForTests"),
                    Is.Null);
                Assert.That(
                    fatalStackTrace,
                    Does.Contain(
                        "Reward removal crossed the completion-token boundary"));
            }
            finally
            {
                Application.logMessageReceived -= CaptureFatalDiagnostic;
            }
        }

        [Test]
        public void RemovalCancel_ReturnsSameCandidateReferencesInSameOrder()
        {
            CardData slot = CreateSlot();
            CardData rewardCard = CreateCard("reward");
            var playerDeck = new PlayerDeck(new[] { slot, rewardCard });
            RewardFlowController controller = CreateController();
            RewardOpportunityCompletionToken token = RunProgress.BeginRewardOpportunity();
            IReadOnlyList<RewardCandidate> candidates = CreateCandidates(rewardCard);
            Configure(controller, playerDeck, token, candidates);

            InvokePrivate(controller, "CancelRemovalSelection");

            AssertCandidateSnapshot(controller, candidates);
            Assert.That(playerDeck.Cards, Is.EqualTo(new[] { slot, rewardCard }));
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);
        }

        [Test]
        public void DisableDuringSelection_CancelsTokenWithoutChangingDeck()
        {
            CardData slot = CreateSlot();
            CardData removable = CreateCard("removable");
            var playerDeck = new PlayerDeck(new[] { slot, removable });
            RewardFlowController controller = CreateController();
            RewardOpportunityCompletionToken token = RunProgress.BeginRewardOpportunity();
            Configure(controller, playerDeck, token, CreateCandidates(removable));

            controller.enabled = false;

            Assert.That(playerDeck.Cards, Is.EqualTo(new[] { slot, removable }));
            Assert.That(
                RunProgress.CanCompleteRewardOpportunity(
                    token,
                    RewardOpportunityCompletionKind.RewardSelected),
                Is.False);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator SafeChestCallback_ObservesCommittedDeck_AndThrowIsNotReplayed()
        {
            CardData slot = CreateSlot();
            CardData removable = CreateCard("removable");
            var playerDeck = new PlayerDeck(new[] { slot, removable });
            RewardFlowController controller = CreateController(suppressLifecycle: true);
            int callbackCalls = 0;
            int sideEffects = 0;
            Action completed = () =>
            {
                callbackCalls++;
                Assert.That(playerDeck.Cards, Is.EqualTo(new[] { slot }));
                sideEffects++;
                throw new InvalidOperationException("single-delivery");
            };
            Configure(
                controller,
                playerDeck,
                RunProgress.BeginRewardOpportunity(),
                CreateCandidates(removable),
                RewardSourceKind.SafeChest,
                completed);
            LogAssert.Expect(
                LogType.Exception,
                new Regex("InvalidOperationException: single-delivery"));

            Confirm(controller, 1, removable);
            yield return null;
            yield return null;

            Assert.That(callbackCalls, Is.EqualTo(1));
            Assert.That(sideEffects, Is.EqualTo(1));
            Assert.That(playerDeck.Cards, Is.EqualTo(new[] { slot }));
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator BossSubscribers_AreInvokedOnce_WhenOneThrows()
        {
            CardData slot = CreateSlot();
            CardData removable = CreateCard("removable");
            var playerDeck = new PlayerDeck(new[] { slot, removable });
            RewardFlowController controller = CreateController(suppressLifecycle: true);
            int firstCalls = 0;
            int secondCalls = 0;
            controller.OnBossRewardCompleted += () => firstCalls++;
            controller.OnBossRewardCompleted += () =>
            {
                secondCalls++;
                throw new InvalidOperationException("boss-second");
            };
            Configure(
                controller,
                playerDeck,
                RunProgress.BeginRewardOpportunity(),
                CreateCandidates(removable),
                RewardSourceKind.BossCombat);
            LogAssert.Expect(
                LogType.Exception,
                new Regex("InvalidOperationException: boss-second"));

            Confirm(controller, 1, removable);
            yield return null;
            yield return null;

            Assert.That(firstCalls, Is.EqualTo(1));
            Assert.That(secondCalls, Is.EqualTo(1));
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(1));
        }

        [Test]
        public void ActiveRemovalFlow_RejectsCrossSourceSafeChestRequest()
        {
            CardData slot = CreateSlot();
            CardData removable = CreateCard("removable");
            var playerDeck = new PlayerDeck(new[] { slot, removable });
            RewardFlowController controller = CreateController();
            Configure(
                controller,
                playerDeck,
                RunProgress.BeginRewardOpportunity(),
                CreateCandidates(removable));

            bool accepted = controller.RequestSafeChestReward(
                "safe-room",
                Vector3.zero,
                () => { });

            Assert.That(accepted, Is.False);
            Assert.That(playerDeck.Cards, Is.EqualTo(new[] { slot, removable }));
        }

        private RewardFlowController CreateController(bool suppressLifecycle = false)
        {
            var gameObject = new GameObject("RewardFlowControllerTest");
            _createdObjects.Add(gameObject);
            if (suppressLifecycle)
            {
                gameObject.SetActive(false);
            }

            return gameObject.AddComponent<RewardFlowController>();
        }

        private void Configure(
            RewardFlowController controller,
            PlayerDeck playerDeck,
            RewardOpportunityCompletionToken token,
            IReadOnlyList<RewardCandidate> candidates,
            RewardSourceKind source = RewardSourceKind.NormalCombat,
            Action safeChestCompleted = null)
        {
            InvokePrivate(
                controller,
                "ConfigureRemovalFlowForTests",
                playerDeck,
                token,
                source,
                candidates,
                safeChestCompleted);
        }

        private static void Confirm(
            RewardFlowController controller,
            int index,
            CardData expectedCard)
        {
            InvokePrivate(controller, "HandleRemovalConfirmationStarted");
            InvokePrivate(controller, "ConfirmRemoval", index, expectedCard);
        }

        private static void AssertCandidateSnapshot(
            RewardFlowController controller,
            IReadOnlyList<RewardCandidate> expected)
        {
            var actual = (IReadOnlyList<RewardCandidate>)InvokePrivate(
                controller,
                "GetCandidateSnapshotForTests");
            Assert.That(actual, Has.Count.EqualTo(expected.Count));
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.That(actual[i].Kind, Is.EqualTo(expected[i].Kind));
                Assert.That(actual[i].Card, Is.SameAs(expected[i].Card));
                Assert.That(actual[i].Item, Is.SameAs(expected[i].Item));
            }
        }

        private static IReadOnlyList<RewardCandidate> CreateCandidates(CardData card)
        {
            return new[]
            {
                RewardCandidate.ForCard(card),
                RewardCandidate.ForCardRemoval()
            };
        }

        private CardData CreateSlot()
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = BasicAttackCardCatalog.SlotCardId;
            card.DisplayName = "Basic Attack Slot";
            card.Cost = 0;
            card.CardType = CardType.Slot;
            card.TargetType = CardTargetType.Self;
            card.Effects = Array.Empty<CardEffectData>();
            _createdObjects.Add(card);
            return card;
        }

        private CardData CreateCard(string id)
        {
            CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
            effect.EffectType = CardEffectType.GainBlock;
            effect.TargetRule = CardTargetRule.Self;
            effect.BaseValue = 1;
            _createdObjects.Add(effect);

            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = id;
            card.DisplayName = id;
            card.CardType = CardType.Defense;
            card.TargetType = CardTargetType.Self;
            card.Effects = new[] { effect };
            _createdObjects.Add(card);
            return card;
        }

        private static object InvokePrivate(
            object target,
            string methodName,
            params object[] arguments)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, PrivateInstance);
            Assert.That(method, Is.Not.Null, methodName);
            return method.Invoke(target, arguments);
        }

        private static string GetUiStateName(RewardFlowController controller)
        {
            object activeReward = GetActiveRewardContext(controller);
            if (activeReward == null)
            {
                return null;
            }

            PropertyInfo uiStateProperty = activeReward.GetType().GetProperty(
                "UiState",
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(uiStateProperty, Is.Not.Null);
            return uiStateProperty.GetValue(activeReward).ToString();
        }

        private static object GetActiveRewardContext(
            RewardFlowController controller)
        {
            FieldInfo activeRewardField = typeof(RewardFlowController).GetField(
                "_activeReward",
                PrivateInstance);
            Assert.That(activeRewardField, Is.Not.Null);
            return activeRewardField.GetValue(controller);
        }

        private static void SetPrivateField<T>(
            object target,
            string fieldName,
            T value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, PrivateInstance);
            Assert.That(field, Is.Not.Null, fieldName);
            field.SetValue(target, value);
        }

    }
}
