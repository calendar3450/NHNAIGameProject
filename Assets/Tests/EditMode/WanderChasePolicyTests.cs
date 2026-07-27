using System;
using Game.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class WanderChasePolicyTests
    {
        /// <summary>고정 씨드로 결정적 재현 — 파라미터는 기본값과 동일하게 명시한다.</summary>
        private static WanderChasePolicy Create(
            int seed = 1234,
            float offsetRadius = 2.5f,
            float pauseSecondsMin = 0.25f,
            float pauseSecondsMax = 0.7f,
            float maxTravelSeconds = 3f)
        {
            return new WanderChasePolicy(
                new System.Random(seed),
                offsetRadius: offsetRadius,
                arriveTolerance: 0.3f,
                pauseSecondsMin: pauseSecondsMin,
                pauseSecondsMax: pauseSecondsMax,
                maxTravelSeconds: maxTravelSeconds,
                targetStaleDistance: 5f);
        }

        [Test]
        public void DistantPlayer_FirstDirection_IsNormalizedAndBroadlyTowardPlayer()
        {
            WanderChasePolicy policy = Create();

            // 목표점은 플레이어(20,0) 주변 반경 2.5 이내 → 원점 기준 방향은 대체로 +x
            Vector2 direction = policy.GetMoveDirection(Vector2.zero, new Vector2(20f, 0f));

            Assert.That(direction.magnitude, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(direction.x, Is.GreaterThan(0f));
        }

        [Test]
        public void SimulatedWalk_ArrivesThenPauses_ThenResumesMoving()
        {
            WanderChasePolicy policy = Create();
            Vector2 self = Vector2.zero;
            Vector2 player = new Vector2(6f, 0f);
            const float speed = 4f;
            const float dt = 0.02f;

            // 목표점까지 걸어가서 정지 단계에 들어가는 순간을 찾는다
            bool paused = false;
            for (int i = 0; i < 500 && !paused; i++)
            {
                policy.Tick(dt);
                Vector2 direction = policy.GetMoveDirection(self, player);
                if (direction == Vector2.zero)
                {
                    paused = true;
                    break;
                }

                self += direction * speed * dt;
            }

            Assert.That(paused, Is.True, "목표점 도착 후 정지 단계에 들어가야 합니다.");

            // 정지 시간(최대 0.7초)이 지나면 새 목표를 뽑아 다시 움직인다
            bool resumed = false;
            for (int i = 0; i < 100 && !resumed; i++)
            {
                policy.Tick(dt);
                resumed = policy.GetMoveDirection(self, player) != Vector2.zero;
            }

            Assert.That(resumed, Is.True, "정지 시간이 지나면 이동을 재개해야 합니다.");
        }

        [Test]
        public void TravelTimeout_GivesUpAndPauses()
        {
            // 정지 시간을 고정(0.5초)해 재개 시점을 결정적으로 만든다
            WanderChasePolicy policy = Create(
                pauseSecondsMin: 0.5f, pauseSecondsMax: 0.5f, maxTravelSeconds: 0.5f);
            Vector2 self = Vector2.zero;                 // 제자리 — 목표에 영영 도달 못 함
            Vector2 player = new Vector2(20f, 0f);

            Vector2 moving = policy.GetMoveDirection(self, player);
            Assert.That(moving, Is.Not.EqualTo(Vector2.zero));

            policy.Tick(0.6f);                           // 이동 제한 시간 초과 → 포기·정지
            Assert.That(policy.GetMoveDirection(self, player), Is.EqualTo(Vector2.zero));

            policy.Tick(0.6f);                           // 정지 시간 경과 → 새 목표로 재개
            Assert.That(policy.GetMoveDirection(self, player), Is.Not.EqualTo(Vector2.zero));
        }

        [Test]
        public void PlayerTeleportsFar_TargetIsRepicked_DirectionFollowsPlayer()
        {
            WanderChasePolicy policy = Create();

            Vector2 toRight = policy.GetMoveDirection(Vector2.zero, new Vector2(10f, 0f));
            Assert.That(toRight.x, Is.GreaterThan(0f));

            // 플레이어가 반대편으로 순간이동 — 기존 목표는 stale(거리 > 5) → 즉시 재선정
            Vector2 toLeft = policy.GetMoveDirection(Vector2.zero, new Vector2(-10f, 0f));
            Assert.That(toLeft.x, Is.LessThan(0f));
        }

        [Test]
        public void Constructor_InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new WanderChasePolicy(offsetRadius: 0f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new WanderChasePolicy(arriveTolerance: 0f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new WanderChasePolicy(pauseSecondsMin: -0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new WanderChasePolicy(pauseSecondsMin: 0.5f, pauseSecondsMax: 0.4f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new WanderChasePolicy(maxTravelSeconds: 0f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new WanderChasePolicy(offsetRadius: 2.5f, targetStaleDistance: 2.5f));
        }

        [Test]
        public void Tick_NegativeDeltaTime_Throws()
        {
            WanderChasePolicy policy = Create();

            Assert.Throws<ArgumentOutOfRangeException>(() => policy.Tick(-0.01f));
        }
    }
}
