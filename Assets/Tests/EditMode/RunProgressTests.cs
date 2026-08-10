using System.Collections.Generic;
using Game.Cards;
using Game.Core.Runtime;
using Game.GameFlow;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>층 전환 시 유지되는 런 상태(층 수·보유 덱 운반)를 검증한다 (GAME_STATE_FLOW 22).</summary>
    public sealed class RunProgressTests
    {
        private readonly List<ScriptableObject> _createdObjects = new List<ScriptableObject>();

        [SetUp]
        public void SetUp()
        {
            RunProgress.ResetRun();
        }

        [TearDown]
        public void TearDown()
        {
            RunProgress.ResetRun();

            foreach (ScriptableObject createdObject in _createdObjects)
            {
                if (createdObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdObject);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void BeginDungeonGeneration_RecordsInjectedSeedForDeterministicReplay()
        {
            int seed = RunProgress.BeginDungeonGeneration(12345);

            Assert.That(seed, Is.EqualTo(12345));
            Assert.That(RunProgress.CurrentDungeonSeed, Is.EqualTo(12345));
        }

        [Test]
        public void ResetRun_ClearsRecordedDungeonSeed()
        {
            RunProgress.BeginDungeonGeneration(12345);

            RunProgress.ResetRun();

            Assert.That(RunProgress.CurrentDungeonSeed, Is.Null);
        }

        [Test]
        public void RoomVisitObservation_PreservesPathAndDistinctRoomsUntilRegeneration()
        {
            RunProgress.BeginDungeonGeneration(42);
            RunProgress.RecordRoomVisit("Start");
            RunProgress.RecordRoomVisit("C1");
            RunProgress.RecordRoomVisit("Start");

            Assert.That(RunProgress.RoomVisitPath,
                Is.EqualTo(new[] { "Start", "C1", "Start" }));
            Assert.That(RunProgress.VisitedRoomIds,
                Is.EquivalentTo(new[] { "Start", "C1" }));

            RunProgress.BeginDungeonGeneration(43);
            Assert.That(RunProgress.RoomVisitPath, Is.Empty);
            Assert.That(RunProgress.VisitedRoomIds, Is.Empty);
        }

        [Test]
        public void DungeonObservation_RecordsMonotonicElapsedTimeSeedPathAndDistinctCount()
        {
            RunProgress.BeginDungeonGeneration(42);
            RunProgress.RecordRoomVisit("Start");
            RunProgress.RecordRoomVisit("C1");
            RunProgress.RecordRoomVisit("Start");
            RunProgress.RecordDungeonElapsedTime(12.5f);
            RunProgress.RecordDungeonElapsedTime(10f);

            DungeonRunObservation observation = RunProgress.CaptureDungeonObservation();

            Assert.That(observation.Seed, Is.EqualTo(42));
            Assert.That(observation.ElapsedSeconds, Is.EqualTo(12.5f));
            Assert.That(observation.RoomVisitPath,
                Is.EqualTo(new[] { "Start", "C1", "Start" }));
            Assert.That(observation.VisitedRoomCount, Is.EqualTo(2));
        }

        [TestCase(-0.01f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void RecordDungeonElapsedTime_InvalidValue_Throws(float elapsedSeconds)
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(
                () => RunProgress.RecordDungeonElapsedTime(elapsedSeconds));
        }

        [Test]
        public void NewRun_StartsAtFloorOne_WithNoCarriedDeck()
        {
            Assert.That(RunProgress.CurrentFloor, Is.EqualTo(1));
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);
            Assert.That(RunProgress.ConsumeCarriedDeck(), Is.Null);
        }

        [TestCase(RewardOpportunityCompletionKind.RewardSelected)]
        [TestCase(RewardOpportunityCompletionKind.ExplicitSkip)]
        [TestCase(RewardOpportunityCompletionKind.EmptyCandidateAutoComplete)]
        [TestCase(RewardOpportunityCompletionKind.UnopenedChestAbandoned)]
        public void NormalRewardCompletion_IncrementsExactlyOnce(
            RewardOpportunityCompletionKind completionKind)
        {
            RewardOpportunityCompletionToken token = RunProgress.BeginRewardOpportunity();

            Assert.That(RunProgress.TryCompleteRewardOpportunity(token, completionKind), Is.True);
            Assert.That(RunProgress.TryCompleteRewardOpportunity(token, completionKind), Is.False);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(1));
        }

        [Test]
        public void TechnicalFailure_DoesNotCompleteOrIncrementOpportunity()
        {
            RewardOpportunityCompletionToken token = RunProgress.BeginRewardOpportunity();

            Assert.That(
                RunProgress.TryCompleteRewardOpportunity(
                    token,
                    RewardOpportunityCompletionKind.TechnicalFailure),
                Is.False);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);

            Assert.That(
                RunProgress.TryCompleteRewardOpportunity(
                    token,
                    RewardOpportunityCompletionKind.RewardSelected),
                Is.True);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(1));
        }

        [Test]
        public void CompletionPrevalidation_DoesNotConsumeActiveTokenOrIncrementCounter()
        {
            RewardOpportunityCompletionToken token = RunProgress.BeginRewardOpportunity();

            Assert.That(
                RunProgress.CanCompleteRewardOpportunity(
                    token,
                    RewardOpportunityCompletionKind.RewardSelected),
                Is.True);
            Assert.That(
                RunProgress.CanCompleteRewardOpportunity(
                    token,
                    RewardOpportunityCompletionKind.RewardSelected),
                Is.True);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);
            Assert.That(
                RunProgress.TryCompleteRewardOpportunity(
                    token,
                    RewardOpportunityCompletionKind.RewardSelected),
                Is.True);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(1));
        }

        [Test]
        public void CompletionPrevalidation_RejectsStaleAndTechnicalTokensWithoutMutation()
        {
            RewardOpportunityCompletionToken stale = RunProgress.BeginRewardOpportunity();
            RewardOpportunityCompletionToken active = RunProgress.BeginRewardOpportunity();

            Assert.That(
                RunProgress.CanCompleteRewardOpportunity(
                    stale,
                    RewardOpportunityCompletionKind.RewardSelected),
                Is.False);
            Assert.That(
                RunProgress.CanCompleteRewardOpportunity(
                    active,
                    RewardOpportunityCompletionKind.TechnicalFailure),
                Is.False);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);
            Assert.That(
                RunProgress.TryCompleteRewardOpportunity(
                    active,
                    RewardOpportunityCompletionKind.ExplicitSkip),
                Is.True);
        }

        [Test]
        public void CancelledTechnicalFailure_CannotBecomeLaterNormalCompletion()
        {
            RewardOpportunityCompletionToken token =
                RunProgress.BeginRewardOpportunity();

            Assert.That(RunProgress.TryCancelRewardOpportunity(token), Is.True);
            Assert.That(RunProgress.TryCancelRewardOpportunity(token), Is.False);
            Assert.That(
                RunProgress.TryCompleteRewardOpportunity(
                    token,
                    RewardOpportunityCompletionKind.UnopenedChestAbandoned),
                Is.False);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);
        }

        [Test]
        public void PreviousOpportunityDelayedCallback_CannotCompleteCurrentOpportunity()
        {
            RewardOpportunityCompletionToken previous = RunProgress.BeginRewardOpportunity();
            RewardOpportunityCompletionToken current = RunProgress.BeginRewardOpportunity();

            Assert.That(
                RunProgress.TryCompleteRewardOpportunity(
                    previous,
                    RewardOpportunityCompletionKind.RewardSelected),
                Is.False);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);

            Assert.That(
                RunProgress.TryCompleteRewardOpportunity(
                    current,
                    RewardOpportunityCompletionKind.ExplicitSkip),
                Is.True);
            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(1));
        }

        [Test]
        public void ResetRun_InvalidatesOldTokenAndClearsCounter()
        {
            RewardOpportunityCompletionToken oldRunToken = RunProgress.BeginRewardOpportunity();
            RewardOpportunityCompletionToken completed = RunProgress.BeginRewardOpportunity();
            Assert.That(
                RunProgress.TryCompleteRewardOpportunity(
                    completed,
                    RewardOpportunityCompletionKind.RewardSelected),
                Is.True);

            RunProgress.ResetRun();

            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.Zero);
            Assert.That(
                RunProgress.TryCompleteRewardOpportunity(
                    oldRunToken,
                    RewardOpportunityCompletionKind.RewardSelected),
                Is.False);
        }

        [Test]
        public void CurrentRunGeneration_IsStableWithinRunAndChangesOnReset()
        {
            long generation = RunProgress.CurrentRunGeneration;
            RunProgress.BeginRewardOpportunity();

            Assert.That(RunProgress.CurrentRunGeneration, Is.EqualTo(generation));

            RunProgress.ResetRun();

            Assert.That(RunProgress.CurrentRunGeneration, Is.Not.EqualTo(generation));
        }

        [Test]
        public void AdvanceFloor_PreservesCompletedRewardOpportunityCount()
        {
            RewardOpportunityCompletionToken token = RunProgress.BeginRewardOpportunity();
            Assert.That(
                RunProgress.TryCompleteRewardOpportunity(
                    token,
                    RewardOpportunityCompletionKind.RewardSelected),
                Is.True);

            RunProgress.AdvanceFloor(null);

            Assert.That(RunProgress.CompletedRewardOpportunityCount, Is.EqualTo(1));
        }

        [Test]
        public void AdvanceFloor_CarriesWeaponInventory_SingleUse()
        {
            RunProgress.AdvanceFloor(
                null,
                playerHealth: null,
                weaponIds: new[] { "weapon.sniper", "weapon.rifle" },
                equippedWeaponId: "weapon.rifle");

            IReadOnlyList<string> carriedIds = RunProgress.ConsumeCarriedWeaponIds();
            Assert.That(carriedIds, Is.EqualTo(new[] { "weapon.sniper", "weapon.rifle" }));
            Assert.That(RunProgress.ConsumeCarriedWeaponIds(), Is.Null);

            Assert.That(RunProgress.ConsumeCarriedEquippedWeaponId(), Is.EqualTo("weapon.rifle"));
            Assert.That(RunProgress.ConsumeCarriedEquippedWeaponId(), Is.Null);
        }

        [Test]
        public void AdvanceFloor_WithoutWeapons_LeavesNoCarriedWeapons()
        {
            RunProgress.AdvanceFloor(null);

            Assert.That(RunProgress.ConsumeCarriedWeaponIds(), Is.Null);
            Assert.That(RunProgress.ConsumeCarriedEquippedWeaponId(), Is.Null);
            Assert.That(RunProgress.ConsumeCarriedMagazineAmmo(), Is.Null);
            Assert.That(RunProgress.ConsumeCarriedReserveAmmo(), Is.Null);
        }

        [Test]
        public void AdvanceFloor_CarriesEquippedWeaponAmmo_SingleUse()
        {
            RunProgress.AdvanceFloor(
                null,
                playerHealth: null,
                weaponIds: new[] { "weapon.rifle" },
                equippedWeaponId: "weapon.rifle",
                magazineAmmo: 17,
                reserveAmmo: 480);

            Assert.That(RunProgress.ConsumeCarriedMagazineAmmo(), Is.EqualTo(17));
            Assert.That(RunProgress.ConsumeCarriedMagazineAmmo(), Is.Null);
            Assert.That(RunProgress.ConsumeCarriedReserveAmmo(), Is.EqualTo(480));
            Assert.That(RunProgress.ConsumeCarriedReserveAmmo(), Is.Null);
        }

        [Test]
        public void ResetRun_ClearsCarriedWeapons()
        {
            RunProgress.AdvanceFloor(
                null,
                playerHealth: null,
                weaponIds: new[] { "weapon.rifle" },
                equippedWeaponId: "weapon.rifle");

            RunProgress.ResetRun();

            Assert.That(RunProgress.ConsumeCarriedWeaponIds(), Is.Null);
            Assert.That(RunProgress.ConsumeCarriedEquippedWeaponId(), Is.Null);
        }

        [Test]
        public void AdvanceFloor_IncrementsFloor_AndCarriesDeckCopy()
        {
            var deck = new List<CardData> { CreateCard("a"), CreateCard("b") };

            RunProgress.AdvanceFloor(deck);
            deck.Clear();   // 원본 변형이 운반본에 영향을 주면 안 된다

            Assert.That(RunProgress.CurrentFloor, Is.EqualTo(2));
            IReadOnlyList<CardData> carried = RunProgress.ConsumeCarriedDeck();
            Assert.That(carried, Has.Count.EqualTo(2));
            Assert.That(carried[0].Id, Is.EqualTo("a"));
        }

        [Test]
        public void ConsumeCarriedDeck_IsSingleUse()
        {
            RunProgress.AdvanceFloor(new[] { CreateCard("a") });

            Assert.That(RunProgress.ConsumeCarriedDeck(), Is.Not.Null);
            Assert.That(RunProgress.ConsumeCarriedDeck(), Is.Null);
        }

        [Test]
        public void AdvanceFloor_CarriesDeckProfileContract_Atomically()
        {
            CardData card = CreateCard("a");
            RunProgress.AdvanceFloor(
                new[] { card },
                deckProfileId: "deck.starter.block");

            CarriedDeckState carried = RunProgress.ConsumeCarriedDeckState();

            Assert.That(carried, Is.Not.Null);
            Assert.That(carried.Cards, Is.EqualTo(new[] { card }));
            Assert.That(carried.ProfileId, Is.EqualTo("deck.starter.block"));
            Assert.That(RunProgress.ConsumeCarriedDeckState(), Is.Null);
        }

        [Test]
        public void ResetRun_ClearsCarriedDeckProfileContract()
        {
            RunProgress.AdvanceFloor(
                new[] { CreateCard("a") },
                deckProfileId: "deck.starter.burn");

            RunProgress.ResetRun();

            Assert.That(RunProgress.ConsumeCarriedDeckState(), Is.Null);
        }

        [Test]
        public void AdvanceFloor_NullDeck_LeavesNoCarriedDeck()
        {
            RunProgress.AdvanceFloor(null);

            Assert.That(RunProgress.CurrentFloor, Is.EqualTo(2));
            Assert.That(RunProgress.ConsumeCarriedDeck(), Is.Null);
        }

        [Test]
        public void AdvanceFloor_CarriesPlayerHealth_SingleUse()
        {
            RunProgress.AdvanceFloor(null, playerHealth: 42);

            Assert.That(RunProgress.ConsumeCarriedPlayerHealth(), Is.EqualTo(42));
            Assert.That(RunProgress.ConsumeCarriedPlayerHealth(), Is.Null);
        }

        [TestCase(1, 30, 100, 80)]
        [TestCase(1, 80, 100, 100)]
        [TestCase(1, 20, 101, 71)]
        [TestCase(0, 30, 100, 100)]
        public void CalculateCarriedHealthAfterFloorClear_RecoversHalfMaximumHealth(
            int completedFloor,
            int currentHealth,
            int maximumHealth,
            int expectedHealth)
        {
            Assert.That(
                RunProgress.CalculateCarriedHealthAfterFloorClear(
                    completedFloor,
                    currentHealth,
                    maximumHealth),
                Is.EqualTo(expectedHealth));
        }

        [Test]
        public void AdvanceFloor_WithoutHealth_LeavesNoCarriedHealth()
        {
            RunProgress.AdvanceFloor(null);

            Assert.That(RunProgress.ConsumeCarriedPlayerHealth(), Is.Null);
        }

        [Test]
        public void ResetRun_ClearsCarriedHealth()
        {
            RunProgress.AdvanceFloor(null, playerHealth: 42);

            RunProgress.ResetRun();

            Assert.That(RunProgress.ConsumeCarriedPlayerHealth(), Is.Null);
        }

        [Test]
        public void FloorOne_UsesBaseEnemyStats()
        {
            Assert.That(RunProgress.ScaleEnemyHealth(30), Is.EqualTo(30));
            Assert.That(RunProgress.EnemyDamageMultiplier, Is.EqualTo(1f));
        }

        [Test]
        public void HigherFloor_ScalesEnemyHealthAndDamage()
        {
            RunProgress.AdvanceFloor(null);

            Assert.That(RunProgress.CurrentFloor, Is.EqualTo(2));
            Assert.That(RunProgress.ScaleEnemyHealth(30), Is.EqualTo(33));
            Assert.That(RunProgress.EnemyDamageMultiplier, Is.EqualTo(1.1f).Within(0.0001f));
        }

        [Test]
        public void BalanceSnapshot_DoesNotDriftWhenSceneReloadReinstallsSettings()
        {
            EndlessRunBalance defaults = EndlessRunBalance.CreateDefault();
            var custom = new EndlessRunBalance(
                new[]
                {
                    defaults.GetFloorTimeThresholds(1),
                    defaults.GetFloorTimeThresholds(2),
                    defaults.GetFloorTimeThresholds(3)
                },
                2d,
                defaults.FloorTimeExtensionMultiplier,
                defaults.ClearScore,
                defaults.STimeScore,
                defaults.ATimeScore,
                defaults.BTimeScore,
                defaults.CTimeScore,
                defaults.OverLimitTimeScore,
                defaults.NormalKillScore,
                defaults.EliteKillScore,
                defaults.BossKillScore,
                defaults.FloorScoreMultiplierStepPercent);
            RunProgress.InstallEndlessBalance(custom);
            RunProgress.InstallEndlessBalance(defaults);

            RunProgress.AdvanceFloor(null);

            Assert.That(RunProgress.ScaleEnemyHealth(30), Is.EqualTo(60));
        }

        [Test]
        public void ScaleEnemyHealth_NeverDropsBelowOne()
        {
            Assert.That(RunProgress.ScaleEnemyHealth(1), Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void PlayableFloorCommit_SealsPreviousFloorOnlyAfterTransition()
        {
            long generation = RunProgress.CurrentRunGeneration;
            Assert.That(RunProgress.TryCommitPlayableFloor(generation, 1), Is.True);
            RunProgress.TickActiveRun(12d, isPaused: false);
            Assert.That(
                RunProgress.TryRecordEnemyKill(
                    generation,
                    1,
                    new EnemyState("floor-one-normal", 10),
                    RunEnemyScoreClass.Normal),
                Is.True);

            Assert.That(
                RunProgress.TryCompleteCurrentFloor(generation, 1, null),
                Is.True);
            RunProgress.TickActiveRun(100d, isPaused: false);

            Assert.That(RunProgress.CompletedFloorRecords, Is.Empty);
            Assert.That(RunProgress.TryCommitPlayableFloor(generation, 2), Is.True);
            Assert.That(RunProgress.CompletedFloorRecords, Has.Count.EqualTo(1));
            Assert.That(RunProgress.CompletedFloorRecords[0].Floor, Is.EqualTo(1));
            Assert.That(RunProgress.CompletedFloorRecords[0].CompletionSeconds, Is.EqualTo(12d));
            Assert.That(
                RunProgress.CompletedFloorRecords[0].KillStatistics,
                Is.EqualTo(new RunKillStatistics(1, 0, 0)));
            Assert.That(RunProgress.CompletedFloorRecords[0].FinalScore, Is.EqualTo(752L));
            Assert.That(RunProgress.CurrentFloorKillStatistics, Is.EqualTo(new RunKillStatistics(0, 0, 0)));
            Assert.That(RunProgress.TotalActiveSeconds, Is.EqualTo(12d));
        }

        [Test]
        public void TutorialFloorZero_TransitionsToFloorOneWithoutScoreContribution()
        {
            long generation = RunProgress.CurrentRunGeneration;
            var tutorialEnemy = new EnemyState("tutorial", 10);

            Assert.That(RunProgress.TryBeginTutorialFloor(generation), Is.True);
            Assert.That(RunProgress.CurrentFloor, Is.Zero);
            Assert.That(RunProgress.ScaleEnemyHealth(30), Is.EqualTo(30));
            Assert.That(RunProgress.ScaleEnemyDirectDamage(8), Is.EqualTo(8));
            Assert.That(RunProgress.TryCommitPlayableFloor(generation, 0), Is.True);
            Assert.That(
                RunProgress.TryRecordEnemyKill(
                    generation,
                    0,
                    tutorialEnemy,
                    RunEnemyScoreClass.Normal),
                Is.False);

            Assert.That(RunProgress.TryCompleteCurrentFloor(generation, 0, null), Is.True);
            Assert.That(RunProgress.CurrentFloor, Is.EqualTo(1));
            Assert.That(RunProgress.TryCommitPlayableFloor(generation, 1), Is.True);
            Assert.That(RunProgress.CompletedFloorRecords, Is.Empty);
            Assert.That(RunProgress.KillStatistics, Is.EqualTo(new RunKillStatistics(0, 0, 0)));
        }

        [Test]
        public void CompleteCurrentFloor_DuplicateAndStaleRequestsDoNotAdvance()
        {
            long generation = RunProgress.CurrentRunGeneration;
            Assert.That(RunProgress.TryCommitPlayableFloor(generation, 1), Is.True);

            Assert.That(RunProgress.TryCompleteCurrentFloor(generation, 1, null), Is.True);
            Assert.That(RunProgress.TryCompleteCurrentFloor(generation, 1, null), Is.False);
            Assert.That(RunProgress.TryCompleteCurrentFloor(generation - 1, 2, null), Is.False);
            Assert.That(RunProgress.CurrentFloor, Is.EqualTo(2));
        }

        [Test]
        public void ResetRun_ClearsClockAndCompletedFloorLedger()
        {
            long generation = RunProgress.CurrentRunGeneration;
            RunProgress.TryCommitPlayableFloor(generation, 1);
            RunProgress.TickActiveRun(5d, isPaused: false);
            RunProgress.TryCompleteCurrentFloor(generation, 1, null);
            RunProgress.TryCommitPlayableFloor(generation, 2);

            RunProgress.ResetRun();

            Assert.That(RunProgress.TotalActiveSeconds, Is.Zero);
            Assert.That(RunProgress.CompletedFloorRecords, Is.Empty);
            Assert.That(RunProgress.TryCommitPlayableFloor(generation, 1), Is.False);
        }

        [Test]
        public void RecordEnemyKill_CountsClassesAndRejectsDuplicateOrStaleIdentity()
        {
            long generation = RunProgress.CurrentRunGeneration;
            Assert.That(RunProgress.TryCommitPlayableFloor(generation, 1), Is.True);
            var normal = new EnemyState("normal", 10);
            var elite = new EnemyState("elite", 10);
            var boss = new EnemyState("boss", 10);

            Assert.That(RunProgress.TryRecordEnemyKill(generation, 1, normal, RunEnemyScoreClass.Normal), Is.True);
            Assert.That(RunProgress.TryRecordEnemyKill(generation, 1, normal, RunEnemyScoreClass.Normal), Is.False);
            Assert.That(RunProgress.TryRecordEnemyKill(generation, 1, elite, RunEnemyScoreClass.Elite), Is.True);
            Assert.That(RunProgress.TryRecordEnemyKill(generation, 1, boss, RunEnemyScoreClass.Boss), Is.True);
            Assert.That(RunProgress.TryRecordEnemyKill(generation - 1, 1, new EnemyState("stale", 10), RunEnemyScoreClass.Normal), Is.False);

            Assert.That(RunProgress.KillStatistics, Is.EqualTo(new RunKillStatistics(1, 1, 1)));
        }

        [Test]
        public void SealDefeat_IncludesIncompleteFloorTimeWithoutIncompleteFloorTimeScore()
        {
            long generation = RunProgress.CurrentRunGeneration;
            Assert.That(RunProgress.TryCommitPlayableFloor(generation, 1), Is.True);
            RunProgress.TickActiveRun(10d, isPaused: false);
            Assert.That(RunProgress.TryCompleteCurrentFloor(generation, 1, null), Is.True);
            Assert.That(RunProgress.TryCommitPlayableFloor(generation, 2), Is.True);
            RunProgress.TickActiveRun(7d, isPaused: false);

            Assert.That(RunProgress.TrySealDefeat(generation, out RunResultSnapshot snapshot), Is.True);
            RunProgress.TickActiveRun(100d, isPaused: false);

            Assert.That(snapshot.ReachedFloor, Is.EqualTo(2));
            Assert.That(snapshot.TotalActiveSeconds, Is.EqualTo(17d));
            Assert.That(snapshot.CompletedFloors, Has.Count.EqualTo(1));
            Assert.That(snapshot.CompletedFloors[0].TimeScore, Is.GreaterThan(0L));
            Assert.That(snapshot.IncompleteFloor.Floor, Is.EqualTo(2));
            Assert.That(snapshot.IncompleteFloor.ClearScore, Is.Zero);
            Assert.That(snapshot.IncompleteFloor.TimeScore, Is.Zero);
            Assert.That(
                snapshot.Score.FinalScore,
                Is.EqualTo(snapshot.CompletedFloors[0].FinalScore + snapshot.IncompleteFloor.FinalScore));
            Assert.That(RunProgress.TotalActiveSeconds, Is.EqualTo(17d));
        }

        [Test]
        public void SealDefeat_KeepsCompletedAndIncompleteFloorKillsSeparated()
        {
            long generation = RunProgress.CurrentRunGeneration;
            Assert.That(RunProgress.TryCommitPlayableFloor(generation, 1), Is.True);
            Assert.That(
                RunProgress.TryRecordEnemyKill(
                    generation,
                    1,
                    new EnemyState("floor-one-normal", 10),
                    RunEnemyScoreClass.Normal),
                Is.True);
            Assert.That(RunProgress.TryCompleteCurrentFloor(generation, 1, null), Is.True);
            Assert.That(RunProgress.TryCommitPlayableFloor(generation, 2), Is.True);
            Assert.That(
                RunProgress.TryRecordEnemyKill(
                    generation,
                    2,
                    new EnemyState("floor-two-elite", 10),
                    RunEnemyScoreClass.Elite),
                Is.True);

            Assert.That(RunProgress.TrySealDefeat(generation, out RunResultSnapshot snapshot), Is.True);

            Assert.That(
                snapshot.CompletedFloors[0].KillStatistics,
                Is.EqualTo(new RunKillStatistics(1, 0, 0)));
            Assert.That(
                snapshot.IncompleteFloor.KillStatistics,
                Is.EqualTo(new RunKillStatistics(0, 1, 0)));
            Assert.That(snapshot.CompletedFloors[0].KillScore.TotalScore, Is.EqualTo(2L));
            Assert.That(snapshot.IncompleteFloor.KillScore.TotalScore, Is.EqualTo(6L));
        }

        [Test]
        public void SealDefeat_DuplicateReturnsSameSnapshotWithoutResealing()
        {
            long generation = RunProgress.CurrentRunGeneration;
            RunProgress.TryCommitPlayableFloor(generation, 1);

            Assert.That(RunProgress.TrySealDefeat(generation, out RunResultSnapshot first), Is.True);
            Assert.That(RunProgress.TrySealDefeat(generation, out RunResultSnapshot duplicate), Is.False);
            Assert.That(duplicate, Is.SameAs(first));
            Assert.That(RunProgress.TryCommitPlayableFloor(generation, 1), Is.False);
            Assert.That(
                RunProgress.TryRecordEnemyKill(
                    generation,
                    1,
                    new EnemyState("after-seal", 10),
                    RunEnemyScoreClass.Normal),
                Is.False);
            Assert.That(RunProgress.TryCompleteCurrentFloor(generation, 1, null), Is.False);
            Assert.That(RunProgress.SealedRunResult, Is.SameAs(first));
        }

        [Test]
        public void ResetRun_RestoresInitialState()
        {
            RunProgress.AdvanceFloor(new[] { CreateCard("a") });

            RunProgress.ResetRun();

            Assert.That(RunProgress.CurrentFloor, Is.EqualTo(1));
            Assert.That(RunProgress.ConsumeCarriedDeck(), Is.Null);
        }

        private CardData CreateCard(string id)
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = id;
            card.DisplayName = id;
            _createdObjects.Add(card);
            return card;
        }
    }
}
