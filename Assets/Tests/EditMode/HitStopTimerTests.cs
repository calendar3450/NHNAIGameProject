using Game.Infrastructure;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class HitStopTimerTests
    {
        [Test]
        public void TryBegin_AtNormalScale_BecomesActiveAndRemembersResumeScale()
        {
            var timer = new HitStopTimer();

            Assert.That(timer.TryBegin(currentScale: 1f, durationSeconds: 0.1f), Is.True);
            Assert.That(timer.IsActive, Is.True);
            Assert.That(timer.ResumeScale, Is.EqualTo(1f));
        }

        [Test]
        public void TryBegin_DuringBulletTime_IsRejected()
        {
            var timer = new HitStopTimer();

            Assert.That(timer.TryBegin(currentScale: 0.2f, durationSeconds: 0.1f), Is.False);
            Assert.That(timer.IsActive, Is.False);
        }

        [Test]
        public void TryBegin_DuringWorldFreeze_IsRejected()
        {
            var timer = new HitStopTimer();

            Assert.That(timer.TryBegin(currentScale: 0f, durationSeconds: 0.1f), Is.False);
        }

        [Test]
        public void TryBegin_ZeroDuration_IsRejected()
        {
            var timer = new HitStopTimer();

            Assert.That(timer.TryBegin(currentScale: 1f, durationSeconds: 0f), Is.False);
        }

        [Test]
        public void Tick_ElapsesDuration_ReportsFinishExactlyOnce()
        {
            var timer = new HitStopTimer();
            timer.TryBegin(currentScale: 1f, durationSeconds: 0.1f);

            Assert.That(timer.Tick(0.05f), Is.False);
            Assert.That(timer.Tick(0.06f), Is.True);
            Assert.That(timer.IsActive, Is.False);
            Assert.That(timer.Tick(1f), Is.False);   // 끝난 뒤 추가 Tick은 복구를 다시 알리지 않는다
        }

        [Test]
        public void TryBegin_WhileActive_ExtendsToLongerDurationOnly()
        {
            var timer = new HitStopTimer();
            timer.TryBegin(currentScale: 1f, durationSeconds: 0.1f);

            // 진행 중 재시작: 남은 0.1보다 짧은 0.02는 무시된다 (더 긴 쪽 유지)
            Assert.That(timer.TryBegin(currentScale: 0.05f, durationSeconds: 0.02f), Is.True);
            Assert.That(timer.Tick(0.05f), Is.False);
            Assert.That(timer.Tick(0.06f), Is.True);
        }

        [Test]
        public void TryBegin_WhileActive_KeepsOriginalResumeScale()
        {
            var timer = new HitStopTimer();
            timer.TryBegin(currentScale: 1f, durationSeconds: 0.1f);

            // 히트스톱 중에는 timeScale이 이미 낮으므로, 연장 시 복구 배율이 오염되면 안 된다
            timer.TryBegin(currentScale: 0.05f, durationSeconds: 0.2f);

            Assert.That(timer.ResumeScale, Is.EqualTo(1f));
        }

        [Test]
        public void Cancel_StopsWithoutReportingFinish()
        {
            var timer = new HitStopTimer();
            timer.TryBegin(currentScale: 1f, durationSeconds: 0.1f);

            timer.Cancel();

            Assert.That(timer.IsActive, Is.False);
            Assert.That(timer.Tick(1f), Is.False);
        }
    }
}
