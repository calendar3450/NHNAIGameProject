namespace Game.Weapons
{
    /// <summary>탄약 변경 통지 인자 (HUD 구독용).</summary>
    public readonly struct AmmoChangedEventArgs
    {
        public AmmoChangedEventArgs(int magazineAmmo, int reserveAmmo)
        {
            MagazineAmmo = magazineAmmo;
            ReserveAmmo = reserveAmmo;
        }

        public int MagazineAmmo { get; }

        public int ReserveAmmo { get; }
    }
}
