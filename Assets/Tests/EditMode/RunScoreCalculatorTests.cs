using Game.GameFlow;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class RunScoreCalculatorTests
    {
        private EndlessRunBalance _balance;
        private RunScoreCalculator _calculator;

        [SetUp]
        public void SetUp()
        {
            _balance = EndlessRunBalance.CreateDefault();
            _calculator = new RunScoreCalculator(_balance);
        }

        [Test]
        public void CalculateFloorTimeScore_FloorTwoAt270Seconds_ReturnsApprovedExample()
        {
            FloorTimeScore score = _calculator.CalculateFloorTimeScore(2, 270d);

            Assert.That(score.Grade, Is.EqualTo(FloorGrade.A));
            Assert.That(score.GradeBaseScore, Is.EqualTo(7500L));
            Assert.That(score.TimeBonusScore, Is.EqualTo(1666L));
            Assert.That(score.TotalScore, Is.EqualTo(9166L));
        }

        [Test]
        public void CalculateFloorTimeScore_OverCThreshold_HasNoGradeOrScore()
        {
            FloorTimeScore score = _calculator.CalculateFloorTimeScore(1, 420.001d);

            Assert.That(score.Grade, Is.EqualTo(FloorGrade.None));
            Assert.That(score.TotalScore, Is.Zero);
        }

        [Test]
        public void CalculateKillScore_SeparatesNormalEliteAndBossComponents()
        {
            KillScoreBreakdown score = _calculator.CalculateKillScore(
                new RunKillStatistics(normalKills: 1, eliteKills: 1, bossKills: 1));

            Assert.That(score.NormalScore, Is.EqualTo(100L));
            Assert.That(score.EliteScore, Is.EqualTo(500L));
            Assert.That(score.BossScore, Is.EqualTo(2000L));
            Assert.That(score.TotalScore, Is.EqualTo(2600L));
        }

        [Test]
        public void CalculateRunScore_UsesFloorPriorityAndSubordinateCap()
        {
            RunScoreBreakdown score = _calculator.CalculateRunScore(
                completedFloorCount: 2,
                accumulatedTimeScore: 900000L,
                killScore: new KillScoreBreakdown(100000L, 100000L, 100000L));

            Assert.That(score.FloorPriorityScore, Is.EqualTo(2000000L));
            Assert.That(score.RawSubordinateScore, Is.EqualTo(1200000L));
            Assert.That(score.AppliedSubordinateScore, Is.EqualTo(999999L));
            Assert.That(score.FinalScore, Is.EqualTo(2999999L));
        }

        [Test]
        public void CalculateRunScore_ExtremeInputs_SaturatesWithoutOverflow()
        {
            RunScoreBreakdown score = _calculator.CalculateRunScore(
                completedFloorCount: int.MaxValue,
                accumulatedTimeScore: long.MaxValue,
                killScore: new KillScoreBreakdown(long.MaxValue, long.MaxValue, long.MaxValue));

            Assert.That(score.FinalScore, Is.GreaterThan(0L));
            Assert.That(score.FinalScore, Is.LessThanOrEqualTo(long.MaxValue));
        }

        [Test]
        public void FloorRunRecord_CompletedAfterCThreshold_PreservesZeroScoreEntry()
        {
            var record = new FloorRunRecord(3, 1000d, FloorGrade.None, 0L, 0L);

            Assert.That(record.Floor, Is.EqualTo(3));
            Assert.That(record.Grade, Is.EqualTo(FloorGrade.None));
            Assert.That(record.TotalTimeScore, Is.Zero);
        }

        [Test]
        public void RunRecordComparison_UpdatesScoreAndFloorIndependently()
        {
            var previous = new RunBestRecord(5000L, 5);

            RunRecordComparison higherScore = RunRecordComparison.Create(previous, 6000L, 4);
            RunRecordComparison higherFloor = RunRecordComparison.Create(previous, 4000L, 6);

            Assert.That(higherScore.IsNewBestScore, Is.True);
            Assert.That(higherScore.IsNewHighestFloor, Is.False);
            Assert.That(higherScore.MergedRecord, Is.EqualTo(new RunBestRecord(6000L, 5)));
            Assert.That(higherFloor.IsNewBestScore, Is.False);
            Assert.That(higherFloor.IsNewHighestFloor, Is.True);
            Assert.That(higherFloor.MergedRecord, Is.EqualTo(new RunBestRecord(5000L, 6)));
        }
    }
}
