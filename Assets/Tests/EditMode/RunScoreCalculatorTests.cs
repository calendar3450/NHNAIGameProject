using Game.GameFlow;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class RunScoreCalculatorTests
    {
        private RunScoreCalculator _calculator;

        [SetUp]
        public void SetUp()
        {
            _calculator = new RunScoreCalculator(EndlessRunBalance.CreateDefault());
        }

        [Test]
        public void CalculateFloorTimeScore_FloorOneAtTenMinutes_ReturnsBGradeAndFixedScore()
        {
            FloorTimeScore score = _calculator.CalculateFloorTimeScore(1, 600d);

            Assert.That(score.Grade, Is.EqualTo(FloorGrade.B));
            Assert.That(score.Score, Is.EqualTo(150L));
        }

        [Test]
        public void CalculateFloorTimeScore_OverCThreshold_ReturnsOverLimitAndFiftyPoints()
        {
            FloorTimeScore score = _calculator.CalculateFloorTimeScore(1, 900.001d);

            Assert.That(score.Grade, Is.EqualTo(FloorGrade.OverLimit));
            Assert.That(score.Score, Is.EqualTo(50L));
        }

        [Test]
        public void CalculateKillScore_UsesDirectClassScores()
        {
            KillScoreBreakdown score = _calculator.CalculateKillScore(
                new RunKillStatistics(normalKills: 1, eliteKills: 1, bossKills: 1));

            Assert.That(score.NormalScore, Is.EqualTo(2L));
            Assert.That(score.EliteScore, Is.EqualTo(6L));
            Assert.That(score.BossScore, Is.EqualTo(20L));
            Assert.That(score.TotalScore, Is.EqualTo(28L));
        }

        [TestCase(1, 100L)]
        [TestCase(3, 110L)]
        [TestCase(10, 145L)]
        public void CalculateMultiplierPercent_UsesFivePercentPerFloor(int floor, long expected)
        {
            Assert.That(_calculator.CalculateMultiplierPercent(floor), Is.EqualTo(expected));
        }

        [Test]
        public void CalculateCompletedFloorScore_FloorThreeRepresentativeValue_Returns988()
        {
            FloorRunRecord record = _calculator.CalculateCompletedFloorScore(
                floor: 3,
                completionSeconds: 1200d,
                statistics: new RunKillStatistics(normalKills: 124, eliteKills: 0, bossKills: 0));

            Assert.That(record.ClearScore, Is.EqualTo(500L));
            Assert.That(record.KillScore.TotalScore, Is.EqualTo(248L));
            Assert.That(record.TimeScore, Is.EqualTo(150L));
            Assert.That(record.RawScore, Is.EqualTo(898L));
            Assert.That(record.MultiplierPercent, Is.EqualTo(110L));
            Assert.That(record.FinalScore, Is.EqualTo(988L));
        }

        [Test]
        public void CalculateIncompleteFloorScore_AppliesMultiplierToKillsOnly()
        {
            FloorRunRecord record = _calculator.CalculateIncompleteFloorScore(
                floor: 3,
                elapsedSeconds: 42d,
                statistics: new RunKillStatistics(normalKills: 1, eliteKills: 1, bossKills: 1));

            Assert.That(record.IsCompleted, Is.False);
            Assert.That(record.ClearScore, Is.Zero);
            Assert.That(record.TimeScore, Is.Zero);
            Assert.That(record.RawScore, Is.EqualTo(28L));
            Assert.That(record.FinalScore, Is.EqualTo(31L));
        }

        [Test]
        public void CalculateIncompleteFloorScore_ExactHalf_RoundsUp()
        {
            FloorRunRecord record = _calculator.CalculateIncompleteFloorScore(
                floor: 2,
                elapsedSeconds: 0d,
                statistics: new RunKillStatistics(normalKills: 5, eliteKills: 0, bossKills: 0));

            Assert.That(record.RawScore, Is.EqualTo(10L));
            Assert.That(record.FinalScore, Is.EqualTo(11L));
        }

        [Test]
        public void CalculateFinalFloorScore_ExtremeInputs_SaturatesWithoutOverflow()
        {
            long score = _calculator.CalculateFinalFloorScore(int.MaxValue, long.MaxValue);

            Assert.That(score, Is.EqualTo(long.MaxValue));
        }
    }
}
