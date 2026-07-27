namespace Game.Core.Runtime
{
    /// <summary>피해를 발생시킨 규칙 계층. 공격 반응형 효과의 실행 여부를 구분한다.</summary>
    public enum DamageCause
    {
        Attack = 0,
        Status = 1,
        Environment = 2
    }
}
