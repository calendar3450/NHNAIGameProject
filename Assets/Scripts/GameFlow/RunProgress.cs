using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.Cards;
using UnityEngine;

namespace Game.GameFlow
{
    public sealed class CarriedDeckState
    {
        internal CarriedDeckState(
            List<CardData> cards,
            string profileId,
            int requiredBasicAttackSlotCount)
        {
            Cards = new ReadOnlyCollection<CardData>(cards);
            ProfileId = profileId ?? string.Empty;
            RequiredBasicAttackSlotCount = requiredBasicAttackSlotCount;
        }

        public IReadOnlyList<CardData> Cards { get; }
        public string ProfileId { get; }
        public int RequiredBasicAttackSlotCount { get; }
    }

    /// <summary>
    /// 런(1회 플레이) 진행 상태 — 씬 재로드로 층을 전환해도 유지되어야 하는 값만 담는다
    /// (GAME_STATE_FLOW 22: FloorCompleted → NextFloor → RoomEntering).
    /// 층 이동은 씬을 다시 로드하므로 보유 덱을 여기 실어 다음 층의 CardDuelRunner가 이어받는다.
    /// 플레이 세션이 새로 시작되면 초기화된다 (도메인 리로드 비활성 설정도 지원).
    /// </summary>
    public static class RunProgress
    {
        // 층별 난이도 성장률 — 1층 대비 층마다 적 체력 +25%, 공격력 +15%
        private const float HealthGrowthPerFloor = 0.25f;
        private const float DamageGrowthPerFloor = 0.15f;

        private static CarriedDeckState _carriedDeckState;
        private static int? _carriedPlayerHealth;
        private static List<string> _carriedWeaponIds;
        private static string _carriedEquippedWeaponId;
        private static int? _carriedMagazineAmmo;
        private static int? _carriedReserveAmmo;

        /// <summary>현재 층 (1부터 시작).</summary>
        public static int CurrentFloor { get; private set; } = 1;

        /// <summary>현재 층의 적 공격력 배율 (1층 = 1.0).</summary>
        public static float EnemyDamageMultiplier => 1f + DamageGrowthPerFloor * (CurrentFloor - 1);

        /// <summary>기본 최대 체력을 현재 층 난이도로 환산한다 (최소 1 보장).</summary>
        public static int ScaleEnemyHealth(int baseMaxHealth)
        {
            float multiplier = 1f + HealthGrowthPerFloor * (CurrentFloor - 1);
            return Mathf.Max(1, Mathf.RoundToInt(baseMaxHealth * multiplier));
        }

        /// <summary>
        /// 다음 층으로 진행하며 보유 덱, 플레이어 체력, 무기 인벤토리와 장착 무기의 탄약을 실어 보낸다.
        /// 덱이 null이면 다음 층은 시작 덱으로, 체력이 null이면 최대 체력으로,
        /// 무기가 null이면 기본 무기(권총)로, 탄약이 null이면 가득 찬 탄창으로 시작한다.
        /// </summary>
        public static void AdvanceFloor(
            IEnumerable<CardData> deckCards,
            int? playerHealth = null,
            IEnumerable<string> weaponIds = null,
            string equippedWeaponId = null,
            int? magazineAmmo = null,
            int? reserveAmmo = null,
            string deckProfileId = null,
            int requiredBasicAttackSlotCount = 0)
        {
            CurrentFloor++;
            _carriedDeckState = deckCards != null
                ? new CarriedDeckState(
                    new List<CardData>(deckCards),
                    deckProfileId,
                    requiredBasicAttackSlotCount)
                : null;
            _carriedPlayerHealth = playerHealth;
            _carriedWeaponIds = weaponIds != null ? new List<string>(weaponIds) : null;
            _carriedEquippedWeaponId = equippedWeaponId;
            _carriedMagazineAmmo = magazineAmmo;
            _carriedReserveAmmo = reserveAmmo;
        }

        /// <summary>실려 온 덱을 꺼내고 비운다 (1회 소비). 없으면 null.</summary>
        public static IReadOnlyList<CardData> ConsumeCarriedDeck()
        {
            return ConsumeCarriedDeckState()?.Cards;
        }

        public static CarriedDeckState ConsumeCarriedDeckState()
        {
            CarriedDeckState carried = _carriedDeckState;
            _carriedDeckState = null;
            return carried;
        }

        /// <summary>실려 온 플레이어 체력을 꺼내고 비운다 (1회 소비). 없으면 null — 최대 체력으로 시작.</summary>
        public static int? ConsumeCarriedPlayerHealth()
        {
            int? carried = _carriedPlayerHealth;
            _carriedPlayerHealth = null;
            return carried;
        }

        /// <summary>실려 온 등록 무기 ID 목록을 꺼내고 비운다 (1회 소비). 없으면 null.</summary>
        public static IReadOnlyList<string> ConsumeCarriedWeaponIds()
        {
            List<string> carried = _carriedWeaponIds;
            _carriedWeaponIds = null;
            return carried;
        }

        /// <summary>실려 온 장착 무기 ID를 꺼내고 비운다 (1회 소비). 없으면 null — 기본 무기로 시작.</summary>
        public static string ConsumeCarriedEquippedWeaponId()
        {
            string carried = _carriedEquippedWeaponId;
            _carriedEquippedWeaponId = null;
            return carried;
        }

        /// <summary>실려 온 장착 무기의 탄창 탄약을 꺼내고 비운다 (1회 소비). 없으면 null — 가득 찬 탄창.</summary>
        public static int? ConsumeCarriedMagazineAmmo()
        {
            int? carried = _carriedMagazineAmmo;
            _carriedMagazineAmmo = null;
            return carried;
        }

        /// <summary>실려 온 장착 무기의 예비 탄약을 꺼내고 비운다 (1회 소비). 없으면 null — 최대 예비 탄약.</summary>
        public static int? ConsumeCarriedReserveAmmo()
        {
            int? carried = _carriedReserveAmmo;
            _carriedReserveAmmo = null;
            return carried;
        }

        public static void ResetRun()
        {
            CurrentFloor = 1;
            _carriedDeckState = null;
            _carriedPlayerHealth = null;
            _carriedWeaponIds = null;
            _carriedEquippedWeaponId = null;
            _carriedMagazineAmmo = null;
            _carriedReserveAmmo = null;
        }

        // Enter Play Mode Options에서 도메인 리로드를 꺼도 매 플레이가 새 런으로 시작하게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlayModeStart()
        {
            ResetRun();
        }
    }
}
