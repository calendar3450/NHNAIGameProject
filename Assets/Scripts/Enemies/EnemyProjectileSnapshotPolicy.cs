using System;
using Game.Core.Runtime;

namespace Game.Enemies
{
    /// <summary>적 투사체가 발사 시점에 보존할 피해와 속도 값이다.</summary>
    public readonly struct EnemyProjectileSnapshot
    {
        public EnemyProjectileSnapshot(int damage, float speed)
        {
            Damage = damage;
            Speed = speed;
        }

        public int Damage { get; }

        public float Speed { get; }
    }

    /// <summary>Slow 상태를 발사 값에 한 번만 반영하는 순수 정책이다.</summary>
    public static class EnemyProjectileSnapshotPolicy
    {
        public static EnemyProjectileSnapshot Create(
            int baseDamage,
            float baseSpeed,
            bool slowed)
        {
            if (baseDamage < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(baseDamage));
            }

            if (float.IsNaN(baseSpeed)
                || float.IsInfinity(baseSpeed)
                || baseSpeed < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(baseSpeed));
            }

            if (!slowed)
            {
                return new EnemyProjectileSnapshot(baseDamage, baseSpeed);
            }

            int damage = (int)Math.Floor(
                baseDamage * (double)StatusEffects.SlowMultiplier);
            float speed = baseSpeed * StatusEffects.SlowMultiplier;
            return new EnemyProjectileSnapshot(damage, speed);
        }
    }
}
