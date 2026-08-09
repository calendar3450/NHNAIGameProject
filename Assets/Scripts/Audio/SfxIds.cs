namespace Game.Audio
{
    /// <summary>
    /// 표준 효과음 ID (StandardWeaponIds 관례). Tools/SFX/make_sfx.py의 파일명과 1:1이며,
    /// SoundDef.Id·SfxPlayer 라이브러리 등록은 AudioContentBuilder가 수행한다.
    /// </summary>
    public static class SfxIds
    {
        public const string PistolShot = "pistol_shot";
        public const string Reload = "reload";
        public const string FlamethrowerLoop = "flamethrower_loop";
        public const string EnemyHit = "enemy_hit";
        public const string PlayerHurt = "player_hurt";
        public const string Dash = "dash";
        public const string CardUse = "card_use";
        public const string Pickup = "pickup";
        public const string DoorOpen = "door_open";
        public const string Explosion = "explosion";
        public const string UiClick = "ui_click";
    }
}
