using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.Infrastructure.Randomness;
using Game.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class CardModeSessionTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _assets.Count; i++)
            {
                UnityEngine.Object.DestroyImmediate(_assets[i]);
            }

            _assets.Clear();
        }

        [Test]
        public void Create_StartsFreshRuntimeWithFiveCardHandAndThreeEnergy()
        {
            Fixture fixture = CreateFixture();

            using (CardModeSession session = fixture.Initializer.Create(
                       fixture.Context,
                       fixture.StarterDeck,
                       fixture.Inventory,
                       fixture.Target,
                       fixture.EnemyAction,
                       new FixedRandom()))
            {
                Assert.That(session.DeckRuntime, Is.Not.Null);
                Assert.That(session.CardBattleController, Is.Not.Null);
                Assert.That(session.CardTurnController, Is.Not.Null);
                Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
                Assert.That(session.DeckRuntime.CurrentEnergy, Is.EqualTo(3));
                Assert.That(session.DeckRuntime.Hand, Has.Count.EqualTo(5));
                Assert.That(session.DeckRuntime.DrawPile, Is.Empty);
                Assert.That(session.CardTurnController.Phase,
                    Is.EqualTo(CardTurnPhase.PlayerCardPhase));
                Assert.That(fixture.Target.CurrentCardActionId,
                    Is.EqualTo(fixture.EnemyAction.Id));
                Assert.That(fixture.Target.CurrentActionId, Is.Null);
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(4)]
        [TestCase(5)]
        public void Create_SmallCurrentDeck_DrawsAvailableCardsAndRecyclesNextTurn(
            int deckSize)
        {
            Fixture fixture = CreateFixture();
            IReadOnlyList<CardData> currentDeck = CreateDeckWithOneSlot(
                fixture.Catalog,
                deckSize);

            using (CardModeSession session = fixture.Initializer.Create(
                       fixture.Context,
                       currentDeck,
                       fixture.Inventory,
                       fixture.Target,
                       fixture.EnemyAction,
                       new FixedRandom()))
            {
                CardRuntime firstRuntime = session.DeckRuntime.Hand[0];
                Assert.That(session.DeckRuntime.Hand, Has.Count.EqualTo(deckSize));
                Assert.That(session.DeckRuntime.DrawPile, Is.Empty);
                var sourceIndices = new HashSet<int>();
                for (int index = 0; index < session.DeckRuntime.Hand.Count; index++)
                {
                    Assert.That(
                        session.DeckRuntime.TryGetPermanentSourceIndex(
                            session.DeckRuntime.Hand[index],
                            out int sourceIndex),
                        Is.True);
                    sourceIndices.Add(sourceIndex);
                }
                Assert.That(sourceIndices, Has.Count.EqualTo(deckSize));

                Assert.That(session.CardTurnController.RequestEndTurn().Succeeded, Is.True);
                Assert.That(session.CardTurnController.CompleteEnemyTurn().Succeeded, Is.True);

                Assert.That(session.DeckRuntime.Hand, Has.Count.EqualTo(deckSize));
                Assert.That(session.DeckRuntime.Hand, Does.Contain(firstRuntime));
                Assert.That(session.DeckRuntime.DiscardPile, Is.Empty);
            }
        }

        [TestCase(DeckRuntime.PermanentCardZone.DrawPile)]
        [TestCase(DeckRuntime.PermanentCardZone.Hand)]
        [TestCase(DeckRuntime.PermanentCardZone.DiscardPile)]
        [TestCase(DeckRuntime.PermanentCardZone.ExhaustPile)]
        public void PermanentRemovalTransaction_AllZones_RestoresExactRuntimeAndOrder(
            DeckRuntime.PermanentCardZone requestedZone)
        {
            CardData duplicate = CreateDefenseCard();
            var deck = new DeckRuntime(
                new[] { duplicate, duplicate, duplicate },
                new FixedRandom());
            CardRuntime target = MoveSourceIndexOneToZone(deck, requestedZone);
            IReadOnlyList<CardRuntime> zone = GetZone(deck, requestedZone);
            CardRuntime[] before = Copy(zone);

            Assert.That(
                deck.TryPreparePermanentRemoval(
                    1,
                    out DeckRuntime.PermanentRemovalTransaction transaction),
                Is.True);
            Assert.That(transaction.SourceIndex, Is.EqualTo(1));
            Assert.That(transaction.Card, Is.SameAs(target));
            Assert.That(transaction.Zone, Is.EqualTo(requestedZone));
            Assert.That(deck.TryApplyPermanentRemoval(transaction), Is.True);
            Assert.That(
                IndexOfReference(GetZone(deck, requestedZone), target),
                Is.EqualTo(-1));

            Assert.That(deck.TryRollbackPermanentRemoval(transaction), Is.True);
            Assert.That(GetZone(deck, requestedZone), Is.EqualTo(before));
            Assert.That(
                deck.TryGetPermanentSourceIndex(target, out int sourceIndex),
                Is.True);
            Assert.That(sourceIndex, Is.EqualTo(1));
        }

        [Test]
        public void PermanentRemovalTransaction_CommitRemovesOnlyDesignatedDuplicate()
        {
            CardData duplicate = CreateDefenseCard();
            var deck = new DeckRuntime(
                new[] { duplicate, duplicate, duplicate },
                new FixedRandom());
            CardRuntime designated = deck.DrawPile[1];
            int changedEvents = 0;
            deck.OnCardsChanged += () => changedEvents++;

            Assert.That(
                deck.TryPreparePermanentRemoval(
                    1,
                    out DeckRuntime.PermanentRemovalTransaction transaction),
                Is.True);
            Assert.That(deck.TryApplyPermanentRemoval(transaction), Is.True);
            Assert.That(changedEvents, Is.Zero);
            Assert.That(deck.TryCommitPermanentRemoval(transaction), Is.True);

            Assert.That(deck.DrawPile, Has.Count.EqualTo(2));
            Assert.That(
                IndexOfReference(deck.DrawPile, designated),
                Is.EqualTo(-1));
            Assert.That(changedEvents, Is.Zero);
            deck.PublishPermanentRemovalCommitted(transaction);
            Assert.That(changedEvents, Is.EqualTo(1));
        }

        [Test]
        public void PermanentRemovalCommit_ThrowingObserverCannotTurnCommitIntoFailure()
        {
            CardData card = CreateDefenseCard();
            var deck = new DeckRuntime(new[] { card }, new FixedRandom());
            deck.OnCardsChanged += () =>
                throw new InvalidOperationException("observer failure");
            Assert.That(
                deck.TryPreparePermanentRemoval(
                    0,
                    out DeckRuntime.PermanentRemovalTransaction transaction),
                Is.True);
            Assert.That(deck.TryApplyPermanentRemoval(transaction), Is.True);

            Assert.DoesNotThrow(() =>
                Assert.That(deck.TryCommitPermanentRemoval(transaction), Is.True));
            Assert.That(deck.DrawPile, Is.Empty);
            Assert.Throws<InvalidOperationException>(() =>
                deck.PublishPermanentRemovalCommitted(transaction));
            Assert.That(
                deck.TryPreparePermanentRemoval(0, out _),
                Is.False,
                "The committed source entry must already be gone even if publishing fails.");
        }

        [Test]
        public void PermanentRemovalCommit_ShiftsSourceIndicesForSequentialRemoval()
        {
            CardData duplicate = CreateDefenseCard();
            var deck = new DeckRuntime(
                new[] { duplicate, duplicate, duplicate },
                new FixedRandom());
            CardRuntime first = deck.DrawPile[0];
            CardRuntime shifted = deck.DrawPile[2];

            Assert.That(
                deck.TryPreparePermanentRemoval(
                    0,
                    out DeckRuntime.PermanentRemovalTransaction firstRemoval),
                Is.True);
            Assert.That(deck.TryApplyPermanentRemoval(firstRemoval), Is.True);
            Assert.That(deck.TryCommitPermanentRemoval(firstRemoval), Is.True);
            Assert.That(deck.TryGetPermanentSourceIndex(first, out _), Is.False);
            Assert.That(
                deck.TryGetPermanentSourceIndex(shifted, out int shiftedIndex),
                Is.True);
            Assert.That(shiftedIndex, Is.EqualTo(1));

            Assert.That(
                deck.TryPreparePermanentRemoval(
                    1,
                    out DeckRuntime.PermanentRemovalTransaction secondRemoval),
                Is.True);
            Assert.That(secondRemoval.Card, Is.SameAs(shifted));
            Assert.That(deck.TryApplyPermanentRemoval(secondRemoval), Is.True);
            Assert.That(deck.TryCommitPermanentRemoval(secondRemoval), Is.True);
            Assert.That(deck.TryGetPermanentSourceIndex(shifted, out _), Is.False);
            Assert.That(deck.DrawPile, Has.Count.EqualTo(1));
        }

        [Test]
        public void Create_DuringCardTransition_AllowsAtomicSessionPreparation()
        {
            Fixture fixture = CreateFixture();
            fixture.Context.CurrentBattleMode = BattleMode.ModeTransitionToCard;

            using (CardModeSession session = fixture.Initializer.Create(
                       fixture.Context,
                       fixture.StarterDeck,
                       fixture.Inventory,
                       fixture.Target,
                       fixture.EnemyAction,
                       new FixedRandom()))
            {
                Assert.That(session, Is.Not.Null);
                Assert.That(
                    fixture.Context.CurrentBattleMode,
                    Is.EqualTo(BattleMode.ModeTransitionToCard),
                    "The owning mode controller commits CardMode only after UI setup succeeds.");
            }
        }

        [Test]
        public void Dispose_ClearsTurnIntentAndBlockSubscriptionWithoutChangingModeOrTarget()
        {
            Fixture fixture = CreateFixture();
            CardModeSession session = fixture.Initializer.Create(
                fixture.Context,
                fixture.StarterDeck,
                fixture.Inventory,
                fixture.Target,
                fixture.EnemyAction,
                new FixedRandom());
            BlockRuntime blockRuntime = session.CardTurnController.PlayerBlockRuntime;

            session.Dispose();
            session.Dispose();
            fixture.Context.PlayerState.GainBlock(5);

            Assert.That(session.IsDisposed, Is.True);
            Assert.That(fixture.Target.CurrentCardActionId, Is.Null);
            Assert.That(fixture.Target.CurrentActionId, Is.Null);
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Context.CurrentBattleMode, Is.EqualTo(BattleMode.CardMode));
            Assert.That(fixture.Context.SelectedCardTarget, Is.SameAs(fixture.Target));
            Assert.That(fixture.Context.IsCardDuelActive, Is.True);
            Assert.That(blockRuntime.RemainingUnits, Is.Zero);
            Assert.Throws<ObjectDisposedException>(() =>
                session.CardTurnController.StartTurn());
        }

        [Test]
        public void ConsecutiveEntries_DoNotRetainDeckTurnOrEnemyIntentState()
        {
            Fixture fixture = CreateFixture();
            CardModeSession first = fixture.Initializer.Create(
                fixture.Context,
                fixture.StarterDeck,
                fixture.Inventory,
                fixture.Target,
                fixture.EnemyAction,
                new FixedRandom());
            CardRuntime firstCard = first.DeckRuntime.Hand[0];

            first.CardBattleController.TryPlayAttackCard(firstCard, fixture.Target);
            first.CardTurnController.RequestEndTurn();
            first.CardTurnController.CompleteEnemyTurn();
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(1));
            Assert.That(first.DeckRuntime.CurrentEnergy, Is.EqualTo(3));
            first.Dispose();

            CardModeSession second = fixture.Initializer.Create(
                fixture.Context,
                fixture.StarterDeck,
                fixture.Inventory,
                fixture.Target,
                fixture.EnemyAction,
                new FixedRandom());
            try
            {
                Assert.That(second.DeckRuntime, Is.Not.SameAs(first.DeckRuntime));
                Assert.That(second.CardBattleController,
                    Is.Not.SameAs(first.CardBattleController));
                Assert.That(second.CardTurnController,
                    Is.Not.SameAs(first.CardTurnController));
                Assert.That(fixture.Context.CardModeCompletedTurns, Is.Zero);
                Assert.That(second.DeckRuntime.CurrentEnergy, Is.EqualTo(3));
                Assert.That(second.DeckRuntime.Hand, Has.Count.EqualTo(5));
                Assert.That(second.DeckRuntime.DiscardPile, Is.Empty);
                Assert.That(second.CardTurnController.CurrentIntent,
                    Is.SameAs(fixture.EnemyAction));
                Assert.That(fixture.Target.CurrentCardActionId,
                    Is.EqualTo(fixture.EnemyAction.Id));
                Assert.That(fixture.Target.CurrentActionId, Is.Null);
            }
            finally
            {
                second.Dispose();
            }
        }

        [Test]
        public void Create_WhenFirstTurnCannotStart_RestoresPriorTurnBookkeeping()
        {
            Fixture fixture = CreateFixture();
            fixture.Context.CardModeCompletedTurns = 2;
            fixture.EnemyAction.DamagePerHit = 0;

            Assert.Throws<InvalidOperationException>(() => fixture.Initializer.Create(
                fixture.Context,
                fixture.StarterDeck,
                fixture.Inventory,
                fixture.Target,
                fixture.EnemyAction,
                new FixedRandom()));

            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(2));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Target.CurrentCardActionId, Is.Null);
            Assert.That(fixture.Target.CurrentActionId, Is.Null);
        }

        [Test]
        public void Create_InvalidWholePattern_FailsBeforeSessionOrBattleMutation()
        {
            Fixture fixture = CreateFixture();
            fixture.Context.CardModeCompletedTurns = 2;
            fixture.Target.CurrentActionId = "action.keep";
            EnemyCardPatternData pattern = CreateEnemyCardPattern();
            pattern.Steps[1].Id = pattern.Steps[0].Id;

            Assert.Throws<InvalidOperationException>(() => fixture.Initializer.Create(
                fixture.Context,
                fixture.StarterDeck,
                fixture.Inventory,
                fixture.Target,
                fixture.EnemyAction,
                pattern,
                new FixedRandom()));

            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(2));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Target.CurrentActionId, Is.EqualTo("action.keep"));
            Assert.That(fixture.Target.CardPatternCursor, Is.Zero);
            Assert.That(fixture.Target.CurrentCardActionId, Is.Null);
        }

        [Test]
        public void Create_ValidPattern_PreservesStoredCardCursorAndActionId()
        {
            Fixture fixture = CreateFixture();
            EnemyCardPatternData pattern = CreateEnemyCardPattern();
            var runtime = new EnemyCardPatternRuntime(pattern, fixture.Target);
            runtime.CommitAndAdvance();
            fixture.Target.CurrentActionId = "action.keep";

            using (CardModeSession session = fixture.Initializer.Create(
                       fixture.Context,
                       fixture.StarterDeck,
                       fixture.Inventory,
                       fixture.Target,
                       fixture.EnemyAction,
                       pattern,
                       new FixedRandom()))
            {
                Assert.That(session, Is.Not.Null);
                Assert.That(fixture.Target.CardPatternCursor, Is.EqualTo(1));
                Assert.That(
                    fixture.Target.CurrentCardActionId,
                    Is.EqualTo(pattern.Steps[1].Id));
                Assert.That(fixture.Target.CurrentActionId, Is.EqualTo("action.keep"));
            }
        }

        [Test]
        public void Create_WithEmptyEquippedId_DelaysSniperRecoveryUntilEntryCommit()
        {
            Fixture fixture = CreateFixture();
            SetEquippedWeaponId(fixture.Inventory, null);

            using (CardModeSession session = fixture.Initializer.Create(
                       fixture.Context,
                       fixture.StarterDeck,
                       fixture.Inventory,
                       fixture.Target,
                       fixture.EnemyAction,
                       new FixedRandom()))
            {
                Assert.That(session.RequiresSniperRecovery, Is.True);
                Assert.That(
                    session.EffectiveWeaponId,
                    Is.EqualTo(StandardWeaponIds.Sniper));
                Assert.That(fixture.Inventory.EquippedWeaponId, Is.Null);
                Assert.That(session.TryCommitWeaponRecovery(out string error), Is.True, error);
                Assert.That(
                    fixture.Inventory.EquippedWeaponId,
                    Is.EqualTo(StandardWeaponIds.Sniper));
            }
        }

        [Test]
        public void Create_ShufflesResolvedDeckBeforeDrawingOpeningHand()
        {
            Fixture fixture = CreateFixture();

            using (CardModeSession session = fixture.Initializer.Create(
                       fixture.Context,
                       fixture.StarterDeck,
                       fixture.Inventory,
                       fixture.Target,
                       fixture.EnemyAction,
                       new FixedRandom()))
            {
                Assert.That(
                    session.DeckRuntime.Hand[0].Data.Id,
                    Is.EqualTo(BasicAttackCardCatalog.SniperCardId));
                Assert.That(
                    session.DeckRuntime.Hand[1].Data.Id,
                    Is.EqualTo("card.test.defense"));
            }
        }

        [Test]
        public void Create_WhenSlotCountInvalid_LeavesInventoryAndTurnStateUntouched()
        {
            Fixture fixture = CreateFixture();
            SetEquippedWeaponId(fixture.Inventory, null);
            fixture.Context.CardModeCompletedTurns = 2;
            var invalidDeck = new List<CardData>(fixture.StarterDeck);
            invalidDeck[0] = invalidDeck[4];

            Assert.Throws<InvalidOperationException>(() => fixture.Initializer.Create(
                fixture.Context,
                invalidDeck,
                3,
                fixture.Inventory,
                fixture.Target,
                fixture.EnemyAction,
                new FixedRandom()));

            Assert.That(fixture.Inventory.EquippedWeaponId, Is.Null);
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(2));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Target.CurrentCardActionId, Is.Null);
            Assert.That(fixture.Target.CurrentActionId, Is.Null);
        }

        [Test]
        public void SessionSnapshot_DoesNotChangeWhenInventoryIsReequipped()
        {
            Fixture fixture = CreateFixture();
            using (CardModeSession session = fixture.Initializer.Create(
                       fixture.Context,
                       fixture.StarterDeck,
                       fixture.Inventory,
                       fixture.Target,
                       fixture.EnemyAction,
                       new FixedRandom()))
            {
                Assert.That(
                    fixture.Inventory.TryEquip(StandardWeaponIds.Rifle),
                    Is.True);
                Assert.That(
                    session.WeaponSnapshot.EquippedWeaponId,
                    Is.EqualTo(StandardWeaponIds.Sniper));
                Assert.That(
                    session.EffectiveWeaponId,
                    Is.EqualTo(StandardWeaponIds.Sniper));
                int sniperCount = 0;
                for (int index = 0;
                     index < session.DeckRuntime.Hand.Count;
                     index++)
                {
                    if (session.DeckRuntime.Hand[index].Data.Id
                        == BasicAttackCardCatalog.SniperCardId)
                    {
                        sniperCount++;
                    }
                }

                Assert.That(sniperCount, Is.EqualTo(3));
            }
        }

        [TestCase(StandardWeaponIds.Sniper, BasicAttackCardCatalog.SniperCardId)]
        [TestCase(StandardWeaponIds.Rifle, BasicAttackCardCatalog.RifleCardId)]
        [TestCase(
            StandardWeaponIds.Flamethrower,
            BasicAttackCardCatalog.FlamethrowerCardId)]
        public void Create_EquippedWeapon_ResolvesAllThreeSlotsForWholeSession(
            string weaponId,
            string expectedCardId)
        {
            Fixture fixture = CreateFixture();
            Assert.That(fixture.Inventory.TryEquip(weaponId), Is.True);

            using (CardModeSession session = fixture.Initializer.Create(
                       fixture.Context,
                       fixture.StarterDeck,
                       fixture.Inventory,
                       fixture.Target,
                       fixture.EnemyAction,
                       new FixedRandom()))
            {
                Assert.That(session.EffectiveWeaponId, Is.EqualTo(weaponId));
                int resolvedAttackCount = 0;
                for (int index = 0;
                     index < session.DeckRuntime.Hand.Count;
                     index++)
                {
                    string id = session.DeckRuntime.Hand[index].Data.Id;
                    Assert.That(
                        id,
                        Is.Not.EqualTo(BasicAttackCardCatalog.SlotCardId));
                    if (id == expectedCardId)
                    {
                        resolvedAttackCount++;
                    }
                }

                Assert.That(resolvedAttackCount, Is.EqualTo(3));
            }
        }

        [Test]
        public void Create_BlankEquipmentAndFailedStart_RollsBackWithoutSniperRecovery()
        {
            Fixture fixture = CreateFixture();
            EnemyCardPatternData pattern = CreateEnemyCardPattern();
            SetEquippedWeaponId(fixture.Inventory, null);
            fixture.Context.CardModeCompletedTurns = 2;
            pattern.Steps[0].DamagePerHit = 0;
            typeof(EnemyState)
                .GetProperty(nameof(EnemyState.CurrentCardActionId))
                .SetValue(fixture.Target, "intent.keep");

            Assert.Throws<InvalidOperationException>(() =>
                fixture.Initializer.Create(
                    fixture.Context,
                    fixture.StarterDeck,
                    fixture.Inventory,
                    fixture.Target,
                    fixture.EnemyAction,
                    pattern,
                    new FixedRandom()));

            Assert.That(fixture.Inventory.EquippedWeaponId, Is.Null);
            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(2));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
            Assert.That(fixture.Target.CurrentCardActionId, Is.EqualTo("intent.keep"));
            Assert.That(fixture.Target.CurrentActionId, Is.Null);
        }

        [Test]
        public void Constructor_MissingDependency_ThrowsBeforeBattleMutation()
        {
            Fixture fixture = CreateFixture();
            fixture.Context.CardModeCompletedTurns = 2;

            Assert.Throws<ArgumentNullException>(() =>
                new CardModeSessionInitializer(
                    null,
                    CreateCatalog(),
                    new BasicAttackDeckResolver()));

            Assert.That(fixture.Context.CardModeCompletedTurns, Is.EqualTo(2));
            Assert.That(fixture.Context.IsCardTurnResolving, Is.False);
        }

        private static void SetEquippedWeaponId(
            WeaponInventory inventory,
            string weaponId)
        {
            PropertyInfo property = typeof(WeaponInventory).GetProperty(
                nameof(WeaponInventory.EquippedWeaponId),
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(property, Is.Not.Null);
            property.SetValue(inventory, weaponId);
        }

        private Fixture CreateFixture()
        {
            EnemyState target = new EnemyState("target", 100);
            BattleContext context = new BattleContext(
                new PlayerState(),
                new[] { target })
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true,
                SelectedCardTarget = target
            };
            BasicAttackCardCatalog catalog = CreateCatalog();
            var inventory = new WeaponInventory();
            inventory.TryRegister(StandardWeaponIds.Sniper);
            inventory.TryRegister(StandardWeaponIds.Rifle);
            inventory.TryRegister(StandardWeaponIds.Flamethrower);
            return new Fixture(
                context,
                target,
                CreateStarterDeck(catalog),
                CreateEnemyAction(),
                inventory,
                catalog,
                new CardModeSessionInitializer(
                    new DamageResolver(),
                    catalog,
                    new BasicAttackDeckResolver()));
        }

        private IReadOnlyList<CardData> CreateDeckWithOneSlot(
            BasicAttackCardCatalog catalog,
            int deckSize)
        {
            var cards = new List<CardData> { catalog.BasicAttackSlotCard };
            while (cards.Count < deckSize)
            {
                cards.Add(CreateDefenseCard());
            }

            return cards;
        }

        private static CardRuntime MoveSourceIndexOneToZone(
            DeckRuntime deck,
            DeckRuntime.PermanentCardZone zone)
        {
            CardRuntime target = deck.DrawPile[1];
            if (zone == DeckRuntime.PermanentCardZone.DrawPile)
            {
                return target;
            }

            if (zone == DeckRuntime.PermanentCardZone.Hand
                || zone == DeckRuntime.PermanentCardZone.DiscardPile)
            {
                deck.Draw(2);
                Assert.That(deck.Hand[1], Is.SameAs(target));
                if (zone == DeckRuntime.PermanentCardZone.DiscardPile)
                {
                    Assert.That(deck.TryDiscardFromHand(target), Is.True);
                }

                return target;
            }

            List<CardRuntime> drawPile = ReadZoneList(deck, "_drawPile");
            List<CardRuntime> exhaustPile = ReadZoneList(deck, "_exhaustPile");
            Assert.That(drawPile.Remove(target), Is.True);
            exhaustPile.Add(target);
            return target;
        }

        private static IReadOnlyList<CardRuntime> GetZone(
            DeckRuntime deck,
            DeckRuntime.PermanentCardZone zone)
        {
            switch (zone)
            {
                case DeckRuntime.PermanentCardZone.DrawPile:
                    return deck.DrawPile;
                case DeckRuntime.PermanentCardZone.Hand:
                    return deck.Hand;
                case DeckRuntime.PermanentCardZone.DiscardPile:
                    return deck.DiscardPile;
                case DeckRuntime.PermanentCardZone.ExhaustPile:
                    return deck.ExhaustPile;
                default:
                    throw new ArgumentOutOfRangeException(nameof(zone), zone, null);
            }
        }

        private static List<CardRuntime> ReadZoneList(
            DeckRuntime deck,
            string fieldName)
        {
            FieldInfo field = typeof(DeckRuntime).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (List<CardRuntime>)field.GetValue(deck);
        }

        private static CardRuntime[] Copy(IReadOnlyList<CardRuntime> cards)
        {
            var copy = new CardRuntime[cards.Count];
            for (int index = 0; index < cards.Count; index++)
            {
                copy[index] = cards[index];
            }

            return copy;
        }

        private static int IndexOfReference(
            IReadOnlyList<CardRuntime> cards,
            CardRuntime target)
        {
            for (int index = 0; index < cards.Count; index++)
            {
                if (ReferenceEquals(cards[index], target))
                {
                    return index;
                }
            }

            return -1;
        }

        private IReadOnlyList<CardData> CreateStarterDeck(
            BasicAttackCardCatalog catalog)
        {
            CardData[] cards = new CardData[5];
            for (int i = 0; i < 3; i++)
            {
                CardData card = ScriptableObject.CreateInstance<CardData>();
                card.Id = BasicAttackCardCatalog.SlotCardId;
                card.DisplayName = card.Id;
                card.Cost = 0;
                card.CardType = CardType.Slot;
                card.TargetType = CardTargetType.SingleEnemy;
                card.Effects = Array.Empty<CardEffectData>();
                _assets.Add(card);
                cards[i] = card;
            }

            cards[3] = CreateDefenseCard();
            cards[4] = CreateDefenseCard();
            return cards;
        }

        private CardData CreateDefenseCard()
        {
            CardEffectData effect =
                ScriptableObject.CreateInstance<CardEffectData>();
            effect.EffectType = CardEffectType.GainBlock;
            effect.TargetRule = CardTargetRule.Self;
            effect.BaseValue = 3;
            _assets.Add(effect);

            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = "card.test.defense";
            card.DisplayName = "테스트 방어";
            card.Cost = 1;
            card.CardType = CardType.Defense;
            card.TargetType = CardTargetType.Self;
            card.Effects = new[] { effect };
            _assets.Add(card);
            return card;
        }

        private BasicAttackCardCatalog CreateCatalog()
        {
            BasicAttackCardCatalog catalog =
                ScriptableObject.CreateInstance<BasicAttackCardCatalog>();
            _assets.Add(catalog);
            catalog.BasicAttackSlotCard = CreateSlotDefinition();
            catalog.WeaponMappings = new[]
            {
                CreateMapping(StandardWeaponIds.Sniper, BasicAttackCardCatalog.SniperCardId),
                CreateMapping(StandardWeaponIds.Rifle, BasicAttackCardCatalog.RifleCardId),
                CreateMapping(
                    StandardWeaponIds.Flamethrower,
                    BasicAttackCardCatalog.FlamethrowerCardId),
                CreateMapping(StandardWeaponIds.Shotgun, BasicAttackCardCatalog.ShotgunCardId),
                CreateMapping(
                    StandardWeaponIds.GrenadeLauncher,
                    BasicAttackCardCatalog.GrenadeLauncherCardId),
                CreateMapping(StandardWeaponIds.Handgun, BasicAttackCardCatalog.HandgunCardId)
            };
            return catalog;
        }

        private CardData CreateSlotDefinition()
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = BasicAttackCardCatalog.SlotCardId;
            card.DisplayName = "slot";
            card.Cost = 0;
            card.CardType = CardType.Slot;
            card.TargetType = CardTargetType.SingleEnemy;
            card.Effects = Array.Empty<CardEffectData>();
            _assets.Add(card);
            return card;
        }

        private BasicAttackCardCatalog.WeaponCardMapping CreateMapping(
            string weaponId,
            string cardId)
        {
            CardEffectData effect = ScriptableObject.CreateInstance<CardEffectData>();
            effect.EffectType = CardEffectType.Damage;
            effect.TargetRule = CardTargetRule.SelectedTarget;
            effect.BaseValue = 5;
            _assets.Add(effect);
            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = cardId;
            card.DisplayName = cardId;
            card.CardType = CardType.Attack;
            card.TargetType = CardTargetType.SingleEnemy;
            card.Effects = new[] { effect };
            _assets.Add(card);
            return new BasicAttackCardCatalog.WeaponCardMapping
            {
                WeaponId = weaponId,
                AttackCard = card
            };
        }

        private EnemyActionData CreateEnemyAction()
        {
            EnemyActionData action = ScriptableObject.CreateInstance<EnemyActionData>();
            action.Id = "session-enemy-action";
            action.IntentType = IntentType.Attack;
            action.DamagePerHit = 3;
            action.HitCount = 1;
            _assets.Add(action);
            return action;
        }

        private EnemyCardPatternData CreateEnemyCardPattern()
        {
            EnemyCardPatternData pattern =
                ScriptableObject.CreateInstance<EnemyCardPatternData>();
            pattern.Id = "pattern.session";
            pattern.Steps = new[]
            {
                new EnemyCardPatternStepData
                {
                    Id = "pattern.session.1",
                    ActionType = EnemyCardActionType.Attack,
                    DamagePerHit = 3,
                    HitCount = 1
                },
                new EnemyCardPatternStepData
                {
                    Id = "pattern.session.2",
                    ActionType = EnemyCardActionType.Attack,
                    DamagePerHit = 4,
                    HitCount = 1
                }
            };
            _assets.Add(pattern);
            return pattern;
        }

        private sealed class FixedRandom : IRandomProvider
        {
            public int Range(int minInclusive, int maxExclusive) => minInclusive;
            public float Value => 0f;
        }

        private sealed class Fixture
        {
            public Fixture(
                BattleContext context,
                EnemyState target,
                IReadOnlyList<CardData> starterDeck,
                EnemyActionData enemyAction,
                WeaponInventory inventory,
                BasicAttackCardCatalog catalog,
                CardModeSessionInitializer initializer)
            {
                Context = context;
                Target = target;
                StarterDeck = starterDeck;
                EnemyAction = enemyAction;
                Inventory = inventory;
                Catalog = catalog;
                Initializer = initializer;
            }

            public BattleContext Context { get; }
            public EnemyState Target { get; }
            public IReadOnlyList<CardData> StarterDeck { get; }
            public EnemyActionData EnemyAction { get; }
            public WeaponInventory Inventory { get; }
            public BasicAttackCardCatalog Catalog { get; }
            public CardModeSessionInitializer Initializer { get; }
        }
    }
}
