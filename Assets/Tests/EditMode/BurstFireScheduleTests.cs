using System;
using Game.Enemies;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class BurstFireScheduleTests
    {
        [Test]
        public void Tick_BeforeInterval_FiresNothing()
        {
            var schedule = new BurstFireSchedule(2f, 1, 0.15f);

            Assert.That(schedule.Tick(1.9f), Is.Zero);
        }

        [Test]
        public void Tick_AtInterval_FiresOneShot()
        {
            var schedule = new BurstFireSchedule(2f, 1, 0.15f);

            Assert.That(schedule.Tick(2f), Is.EqualTo(1));
        }

        [Test]
        public void Tick_BurstFiresExactlyShotsPerBurst()
        {
            var schedule = new BurstFireSchedule(2f, 3, 0.1f);

            int total = 0;
            total += schedule.Tick(2f);      // 연발 시작: 1발
            total += schedule.Tick(0.1f);    // 2발
            total += schedule.Tick(0.1f);    // 3발
            total += schedule.Tick(0.1f);    // 연발 종료 — 다음 행동 간격 대기

            Assert.That(total, Is.EqualTo(3));
        }

        [Test]
        public void Tick_NextBurst_AfterActionInterval()
        {
            var schedule = new BurstFireSchedule(2f, 1, 0.15f);
            schedule.Tick(2f);

            Assert.That(schedule.Tick(1.9f), Is.Zero);
            Assert.That(schedule.Tick(0.1f), Is.EqualTo(1));
        }

        [Test]
        public void Tick_LargeDeltaTime_AccumulatesShots()
        {
            var schedule = new BurstFireSchedule(2f, 3, 0.1f);

            // 2초(1발) + 0.2초(2발) 를 한 프레임에 통과
            Assert.That(schedule.Tick(2.2f), Is.EqualTo(3));
        }

        [Test]
        public void Reset_RestartsFromActionInterval()
        {
            var schedule = new BurstFireSchedule(2f, 1, 0.15f);
            schedule.Tick(1.5f);

            schedule.Reset();

            Assert.That(schedule.Tick(1.9f), Is.Zero);
            Assert.That(schedule.Tick(0.1f), Is.EqualTo(1));
        }

        [Test]
        public void Tick_ZeroIntraShotInterval_FiresBurstSameFrame()
        {
            var schedule = new BurstFireSchedule(1f, 4, 0f);

            Assert.That(schedule.Tick(1f), Is.EqualTo(4));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void Constructor_NonPositiveActionInterval_Throws(float interval)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new BurstFireSchedule(interval, 1, 0.1f));
        }

        [Test]
        public void Tick_NegativeDeltaTime_Throws()
        {
            var schedule = new BurstFireSchedule(2f, 1, 0.1f);

            Assert.Throws<ArgumentOutOfRangeException>(() => schedule.Tick(-0.1f));
        }
    }
}
