namespace Game.Weapons
{
    /// <summary>
    /// Shared stable identifiers for weapons that can participate in battle composition.
    /// Actual rifle and flamethrower action-mode content is implemented by later work.
    /// </summary>
    public static class StandardWeaponIds
    {
        public const string Pistol = "weapon.pistol";
        public const string Rifle = "weapon.rifle";
        public const string Flamethrower = "weapon.flamethrower";

        // 계획 총기 (CONTENT_DATA 4.3) — WeaponData 에셋만 존재하며 카드 모드 치환
        // 카드가 없어 아직 보상 풀·전투 조립에는 편입하지 않는다.
        public const string Shotgun = "weapon.shotgun";
        public const string GrenadeLauncher = "weapon.grenade_launcher";

        // 튜토리얼 시작 무기 — 보상 풀에는 편입하지 않는다.
        // (weapon.pistol은 저격총으로 전용된 역사적 ID라 권총은 별도 ID를 쓴다)
        public const string Handgun = "weapon.handgun";
    }
}
