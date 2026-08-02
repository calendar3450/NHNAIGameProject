using System;
using Game.Core.Runtime;

namespace Game.ActionMode
{
    /// <summary>플레이어 투사체가 발사 시점에 보존할 직접 피해와 속도 값이다.</summary>
    public readonly struct PlayerProjectileSnapshot
    {
        public PlayerProjectileSnapshot(int damage, float speed)
        {
            Damage = damage;
            Speed = speed;
        }

        public int Damage { get; }

        public float Speed { get; }
    }

    /// <summary>
    /// 플레이어 Slow를 새 투사체의 직접 피해에 한 번만 반영하는 순수 정책이다.
    /// 속도와 이미 발사된 투사체는 변경하지 않는다.
    /// </summary>
    public static class PlayerProjectileSnapshotPolicy
    {
        public static PlayerProjectileSnapshot Create(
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

            int damage = slowed
                ? (int)Math.Floor(baseDamage * (double)StatusEffects.SlowMultiplier)
                : baseDamage;
            return new PlayerProjectileSnapshot(damage, baseSpeed);
        }
    }
}
