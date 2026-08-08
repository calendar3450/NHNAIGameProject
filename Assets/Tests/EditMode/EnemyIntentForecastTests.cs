using Game.Cards;
using Game.Core.Runtime;
using Game.Enemies;
using Game.GameFlow;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class EnemyIntentForecastTests
    {
        [Test]
        public void Attack_FloorTwoForecastMatchesScaledResolvedDamage()
        {
            RunProgress.ResetRun();
            try
            {
                long generation = RunProgress.CurrentRunGeneration;
                RunProgress.TryCommitPlayableFloor(generation, 1);
                RunProgress.TryCompleteCurrentFloor(generation, 1, null);
                RunProgress.TryCommitPlayableFloor(generation, 2);
                var player = new PlayerState();
                var enemy = new EnemyState("enemy", 30);
                using (var block = new BlockRuntime(enemy, 1))
                {
                    var action = new EnemyCardPatternStepData
                    {
                        Id = "attack",
                        ActionType = EnemyCardActionType.Attack,
                        DamagePerHit = 10,
                        HitCount = 1
                    };

                    EnemyIntentForecast forecast = EnemyIntentForecast.Create(action, enemy, player, block);

                    Assert.That(forecast.DamagePerHit, Is.EqualTo(11));
                    Assert.That(forecast.TotalDamage, Is.EqualTo(11));
                }
            }
            finally
            {
                RunProgress.ResetRun();
            }
        }

        [Test]
        public void Attack_SlowedOneByFiveForecastsZeroByFiveWithoutBlock()
        {
            var player = new PlayerState();
            player.GainBlock(99);
            var enemy = new EnemyState("enemy", 30);
            StatusEffects.ApplySlow(enemy, 1, "slow");
            using (var block = new BlockRuntime(enemy, 1))
            {
                var action = new EnemyCardPatternStepData
                {
                    Id = "attack",
                    ActionType = EnemyCardActionType.Attack,
                    DamagePerHit = 1,
                    HitCount = 5
                };

                EnemyIntentForecast forecast = EnemyIntentForecast.Create(
                    action,
                    enemy,
                    player,
                    block);

                Assert.That(forecast.DamagePerHit, Is.Zero);
                Assert.That(forecast.HitCount, Is.EqualTo(5));
                Assert.That(forecast.TotalDamage, Is.Zero);
            }
        }

        [Test]
        public void Block_ExpiringBeforeActionShowsPostExpiryGain()
        {
            var player = new PlayerState();
            var enemy = new EnemyState("enemy", 30);
            enemy.GainBlock(12);
            using (var block = new BlockRuntime(enemy, 1))
            {
                var action = new EnemyCardPatternStepData
                {
                    Id = "block",
                    ActionType = EnemyCardActionType.Block,
                    BlockAmount = 7,
                    BlockLifetimeUnits = 2,
                    BlockCap = 12
                };

                EnemyIntentForecast forecast = EnemyIntentForecast.Create(
                    action,
                    enemy,
                    player,
                    block);

                Assert.That(forecast.BlockGained, Is.EqualTo(7));
                Assert.That(forecast.FinalBlock, Is.EqualTo(7));
                Assert.That(forecast.BlockLifetimeUnits, Is.EqualTo(2));
                Assert.That(forecast.BlockCap, Is.EqualTo(12));
            }
        }

        [Test]
        public void Block_WithTwoUnitsRemainingShowsCurrentCap()
        {
            var player = new PlayerState();
            var enemy = new EnemyState("enemy", 30);
            enemy.GainBlock(12);
            using (var block = new BlockRuntime(enemy, 2))
            {
                var action = new EnemyCardPatternStepData
                {
                    Id = "block",
                    ActionType = EnemyCardActionType.Block,
                    BlockAmount = 7,
                    BlockLifetimeUnits = 2,
                    BlockCap = 12
                };

                EnemyIntentForecast forecast = EnemyIntentForecast.Create(
                    action,
                    enemy,
                    player,
                    block);

                Assert.That(forecast.BlockGained, Is.Zero);
                Assert.That(forecast.FinalBlock, Is.EqualTo(12));
            }
        }

        [Test]
        public void ExistingPlayerBurnShowsRawDamageAndLethalWarning()
        {
            var player = new PlayerState(5);
            var enemy = new EnemyState("enemy", 30);
            StatusEffects.ApplyBurn(player, 3, "burn");
            using (var block = new BlockRuntime(enemy, 1))
            {
                var action = new EnemyCardPatternStepData
                {
                    Id = "prepare",
                    ActionType = EnemyCardActionType.Prepare
                };

                EnemyIntentForecast forecast = EnemyIntentForecast.Create(
                    action,
                    enemy,
                    player,
                    block);

                Assert.That(forecast.PlayerBurnDamage, Is.EqualTo(9));
                Assert.That(forecast.PlayerBurnIsLethal, Is.True);
            }
        }
    }
}
