using Game.Infrastructure;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// TimeScaleController 일시정지 우선순위 검증 — 정지 중 들어온 모드 요청은
    /// 즉시 적용되지 않고 해제 시점의 복귀 배율로만 반영된다.
    /// </summary>
    public sealed class TimeScaleControllerPauseTests
    {
        private GameObject _host;
        private TimeScaleController _controller;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            _host = new GameObject("TimeScaleControllerPauseTests");
            _controller = _host.AddComponent<TimeScaleController>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_host);
            Time.timeScale = 1f;
        }

        [Test]
        public void BeginPause_AtNormalTime_FreezesAndEndPauseRestores()
        {
            _controller.BeginPause();

            Assert.That(_controller.IsPaused, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            _controller.EndPause();

            Assert.That(_controller.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void BeginPause_DuringBulletTime_RestoresBulletTimeScale()
        {
            _controller.RequestBulletTime();
            float bulletTimeScale = Time.timeScale;

            _controller.BeginPause();
            _controller.EndPause();

            Assert.That(Time.timeScale, Is.EqualTo(bulletTimeScale));
        }

        [Test]
        public void BeginPause_DuringWorldFreeze_RestoresFreeze()
        {
            _controller.RequestWorldFreeze();

            _controller.BeginPause();
            _controller.EndPause();

            Assert.That(Time.timeScale, Is.EqualTo(0f));
        }

        [Test]
        public void BeginPause_DuringHitStop_RestoresHitStopResumeScale()
        {
            _controller.RequestHitStop(0.2f);
            Assert.That(Time.timeScale, Is.LessThan(1f));

            _controller.BeginPause();
            _controller.EndPause();

            // 히트스톱은 폐기되고 그 복귀 배율(정상 시간)로 돌아온다.
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void ModeRequests_WhilePaused_DeferUntilEndPause()
        {
            _controller.BeginPause();
            _controller.RequestNormalTime();

            Assert.That(Time.timeScale, Is.EqualTo(0f), "정지 중에는 배율이 바뀌지 않아야 한다");

            _controller.EndPause();

            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void RequestHitStop_WhilePaused_IsIgnored()
        {
            _controller.BeginPause();
            _controller.RequestHitStop(0.2f);

            Assert.That(Time.timeScale, Is.EqualTo(0f));

            _controller.EndPause();

            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [Test]
        public void BeginPause_Twice_KeepsOriginalResumeScale()
        {
            _controller.RequestBulletTime();
            float bulletTimeScale = Time.timeScale;

            _controller.BeginPause();
            _controller.BeginPause();   // 중복 호출은 무시 — 복귀 배율 0으로 덮어쓰지 않는다
            _controller.EndPause();

            Assert.That(Time.timeScale, Is.EqualTo(bulletTimeScale));
        }
    }
}
