using System.Collections.Generic;
using Game.Core.Runtime;
using Game.Enemies;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class AllyBlockSupportTests
    {
        [Test]
        public void GrantBlockToAllies_GrantsToLivingAlliesExceptCaster()
        {
            EnemyState caster = new EnemyState("caster", 50);
            EnemyState allyA = new EnemyState("allyA", 50);
            EnemyState allyB = new EnemyState("allyB", 50);
            var states = new List<EnemyState> { caster, allyA, allyB };

            int granted = AllyBlockSupport.GrantBlockToAllies(states, "caster", 6);

            Assert.That(granted, Is.EqualTo(2));
            Assert.That(caster.Block, Is.Zero);
            Assert.That(allyA.Block, Is.EqualTo(6));
            Assert.That(allyB.Block, Is.EqualTo(6));
        }

        [Test]
        public void GrantBlockToAllies_SkipsDeadAllies()
        {
            EnemyState caster = new EnemyState("caster", 50);
            EnemyState dead = new EnemyState("dead", 10);
            EnemyState living = new EnemyState("living", 50);
            new DamageResolver().Resolve(
                new DamageRequest("test", "dead", 10),
                dead);
            var states = new List<EnemyState> { caster, dead, living };

            int granted = AllyBlockSupport.GrantBlockToAllies(states, "caster", 4);

            Assert.That(granted, Is.EqualTo(1));
            Assert.That(dead.Block, Is.Zero);
            Assert.That(living.Block, Is.EqualTo(4));
        }

        [Test]
        public void GrantBlockToAllies_AccumulatesOnExistingBlock()
        {
            EnemyState caster = new EnemyState("caster", 50);
            EnemyState ally = new EnemyState("ally", 50);
            ally.GainBlock(3);
            var states = new List<EnemyState> { caster, ally };

            AllyBlockSupport.GrantBlockToAllies(states, "caster", 5);

            Assert.That(ally.Block, Is.EqualTo(8));
        }

        [Test]
        public void GrantBlockToAllies_CasterAlone_GrantsNothing()
        {
            var states = new List<EnemyState> { new EnemyState("caster", 50) };

            Assert.That(
                AllyBlockSupport.GrantBlockToAllies(states, "caster", 6),
                Is.Zero);
        }

        [Test]
        public void GrantBlockToAllies_InvalidInputs_GrantNothing()
        {
            EnemyState ally = new EnemyState("ally", 50);
            var states = new List<EnemyState> { ally };

            Assert.That(
                AllyBlockSupport.GrantBlockToAllies(null, "caster", 6),
                Is.Zero);
            Assert.That(
                AllyBlockSupport.GrantBlockToAllies(states, "caster", 0),
                Is.Zero);
            Assert.That(ally.Block, Is.Zero);
        }
    }
}
