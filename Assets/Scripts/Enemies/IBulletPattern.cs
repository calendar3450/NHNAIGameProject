using System.Collections.Generic;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 한 번의 발사에서 나갈 탄 방향들을 계산한다 (순수 C# — 발사 타이밍은 BurstFireSchedule,
    /// 실제 탄환 생성은 EnemyController 책임).
    /// </summary>
    public interface IBulletPattern
    {
        /// <summary>
        /// 조준 방향(정규화)을 받아 이번 발사의 모든 탄 방향을 results에 추가한다.
        /// results는 호출자가 재사용하는 버퍼다 — 구현체는 Clear 하지 않고 추가만 한다.
        /// </summary>
        void GetShotDirections(Vector2 toPlayer, List<Vector2> results);
    }
}
