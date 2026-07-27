namespace Game.Enemies
{
    /// <summary>적 이동 패턴 종류. 기본값 Stationary는 기존 고정 포탑형과 호환된다.</summary>
    public enum MovePatternType
    {
        /// <summary>고정 포탑형 — 이동하지 않는다.</summary>
        Stationary,

        /// <summary>보스형 — 거리 유지 추적 (접근·후퇴·배회).</summary>
        Chase,

        /// <summary>영역형 — 스폰 지점 반경 안에서만 활동하고, 플레이어가 영역 안일 때만 추적한다.</summary>
        Territory,

        /// <summary>일반 졸형 — 플레이어 주변 랜덤 지점으로 이동·정지를 반복하는 배회 추적.</summary>
        WanderChase
    }
}
