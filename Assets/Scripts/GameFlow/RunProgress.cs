using System.Collections.Generic;
using System.Collections.ObjectModel;
using Game.Cards;
using Game.Infrastructure.Randomness;
using UnityEngine;

namespace Game.GameFlow
{
    public enum RewardOpportunityCompletionKind
    {
        TechnicalFailure = 0,
        RewardSelected = 1,
        ExplicitSkip = 2,
        EmptyCandidateAutoComplete = 3,
        UnopenedChestAbandoned = 4
    }

    public readonly struct RewardOpportunityCompletionToken : System.IEquatable<RewardOpportunityCompletionToken>
    {
        internal RewardOpportunityCompletionToken(long runGeneration, long opportunityId)
        {
            RunGeneration = runGeneration;
            OpportunityId = opportunityId;
        }

        internal long RunGeneration { get; }
        internal long OpportunityId { get; }

        public bool IsValid => RunGeneration != 0 && OpportunityId != 0;

        public bool Equals(RewardOpportunityCompletionToken other)
        {
            return RunGeneration == other.RunGeneration && OpportunityId == other.OpportunityId;
        }

        public override bool Equals(object obj)
        {
            return obj is RewardOpportunityCompletionToken other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (RunGeneration.GetHashCode() * 397) ^ OpportunityId.GetHashCode();
            }
        }

        public static bool operator ==(
            RewardOpportunityCompletionToken left,
            RewardOpportunityCompletionToken right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            RewardOpportunityCompletionToken left,
            RewardOpportunityCompletionToken right)
        {
            return !left.Equals(right);
        }
    }

    public sealed class CarriedDeckState
    {
        internal CarriedDeckState(
            List<CardData> cards,
            string profileId)
        {
            Cards = new ReadOnlyCollection<CardData>(cards);
            ProfileId = profileId ?? string.Empty;
        }

        public IReadOnlyList<CardData> Cards { get; }
        public string ProfileId { get; }
    }

    public readonly struct DungeonRunObservation
    {
        internal DungeonRunObservation(
            int? seed,
            float elapsedSeconds,
            List<string> roomVisitPath,
            int visitedRoomCount)
        {
            Seed = seed;
            ElapsedSeconds = elapsedSeconds;
            RoomVisitPath = new ReadOnlyCollection<string>(roomVisitPath);
            VisitedRoomCount = visitedRoomCount;
        }

        public int? Seed { get; }
        public float ElapsedSeconds { get; }
        public IReadOnlyList<string> RoomVisitPath { get; }
        public int VisitedRoomCount { get; }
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
        private static long _runGeneration = 1;
        private static long _nextRewardOpportunityId = 1;
        private static long _activeRewardOpportunityId;
        private static readonly List<string> _roomVisitPath = new List<string>();
        private static readonly HashSet<string> _visitedRoomIds = new HashSet<string>();

        /// <summary>현재 층 (1부터 시작).</summary>
        public static int CurrentFloor { get; private set; } = 1;

        /// <summary>Number of reward opportunities normally completed during the current run.</summary>
        public static int CompletedRewardOpportunityCount { get; private set; }

        /// <summary>
        /// Read-only identity for the current run. Long-lived observers can use it to
        /// discard work captured before <see cref="ResetRun"/> without coupling reset
        /// logic to those observers.
        /// </summary>
        public static long CurrentRunGeneration => _runGeneration;

        /// <summary>
        /// The active floor's internally recorded generation seed. It is exposed for
        /// development diagnostics and deterministic tests, never as player-facing input.
        /// </summary>
        public static int? CurrentDungeonSeed { get; private set; }
        public static float CurrentDungeonElapsedSeconds { get; private set; }
        public static IReadOnlyList<string> RoomVisitPath => _roomVisitPath;
        public static IReadOnlyCollection<string> VisitedRoomIds => _visitedRoomIds;

        public static int BeginDungeonGeneration(int? seedOverride = null)
        {
            int seed = seedOverride ?? new SessionRandomProvider().Seed;
            CurrentDungeonSeed = seed;
            CurrentDungeonElapsedSeconds = 0f;
            _roomVisitPath.Clear();
            _visitedRoomIds.Clear();
            return seed;
        }

        public static void RecordDungeonElapsedTime(float elapsedSeconds)
        {
            if (float.IsNaN(elapsedSeconds) || float.IsInfinity(elapsedSeconds) || elapsedSeconds < 0f)
            {
                throw new System.ArgumentOutOfRangeException(
                    nameof(elapsedSeconds),
                    "Dungeon elapsed time must be finite and non-negative.");
            }

            CurrentDungeonElapsedSeconds = Mathf.Max(CurrentDungeonElapsedSeconds, elapsedSeconds);
        }

        public static DungeonRunObservation CaptureDungeonObservation()
        {
            return new DungeonRunObservation(
                CurrentDungeonSeed,
                CurrentDungeonElapsedSeconds,
                new List<string>(_roomVisitPath),
                _visitedRoomIds.Count);
        }

        public static void RecordRoomVisit(string roomId)
        {
            if (string.IsNullOrEmpty(roomId))
            {
                throw new System.ArgumentException("Room id is required.", nameof(roomId));
            }

            _roomVisitPath.Add(roomId);
            _visitedRoomIds.Add(roomId);
        }

        /// <summary>현재 층의 적 공격력 배율 (1층 = 1.0).</summary>
        public static float EnemyDamageMultiplier => 1f + DamageGrowthPerFloor * (CurrentFloor - 1);

        /// <summary>기본 최대 체력을 현재 층 난이도로 환산한다 (최소 1 보장).</summary>
        public static int ScaleEnemyHealth(int baseMaxHealth)
        {
            float multiplier = 1f + HealthGrowthPerFloor * (CurrentFloor - 1);
            return Mathf.Max(1, Mathf.RoundToInt(baseMaxHealth * multiplier));
        }

        /// <summary>
        /// Starts a reward opportunity and invalidates callbacks from any previously active opportunity.
        /// </summary>
        public static RewardOpportunityCompletionToken BeginRewardOpportunity()
        {
            long opportunityId = _nextRewardOpportunityId++;
            if (opportunityId == 0)
            {
                opportunityId = _nextRewardOpportunityId++;
            }

            _activeRewardOpportunityId = opportunityId;
            return new RewardOpportunityCompletionToken(_runGeneration, opportunityId);
        }

        /// <summary>
        /// Checks whether the supplied token could complete the active opportunity without
        /// consuming it or changing the completed-opportunity counter.
        /// </summary>
        public static bool CanCompleteRewardOpportunity(
            RewardOpportunityCompletionToken token,
            RewardOpportunityCompletionKind completionKind)
        {
            return IsNormalCompletion(completionKind)
                && token.IsValid
                && token.RunGeneration == _runGeneration
                && token.OpportunityId == _activeRewardOpportunityId;
        }

        /// <summary>
        /// Completes the active opportunity exactly once for a normal terminal outcome.
        /// Technical failures, stale tokens, duplicate callbacks and default tokens are rejected.
        /// </summary>
        public static bool TryCompleteRewardOpportunity(
            RewardOpportunityCompletionToken token,
            RewardOpportunityCompletionKind completionKind)
        {
            if (!CanCompleteRewardOpportunity(token, completionKind))
            {
                return false;
            }

            _activeRewardOpportunityId = 0;
            CompletedRewardOpportunityCount++;
            return true;
        }

        /// <summary>
        /// Cancels the active opportunity after a technical failure without
        /// advancing encounter eligibility. A cancelled token cannot later be
        /// misclassified as a normal selection, skip, or abandonment.
        /// </summary>
        public static bool TryCancelRewardOpportunity(
            RewardOpportunityCompletionToken token)
        {
            if (!token.IsValid
                || token.RunGeneration != _runGeneration
                || token.OpportunityId != _activeRewardOpportunityId)
            {
                return false;
            }

            _activeRewardOpportunityId = 0;
            return true;
        }

        private static bool IsNormalCompletion(RewardOpportunityCompletionKind completionKind)
        {
            return completionKind == RewardOpportunityCompletionKind.RewardSelected
                || completionKind == RewardOpportunityCompletionKind.ExplicitSkip
                || completionKind == RewardOpportunityCompletionKind.EmptyCandidateAutoComplete
                || completionKind == RewardOpportunityCompletionKind.UnopenedChestAbandoned;
        }

        /// <summary>
        /// 다음 층으로 진행하며 보유 덱, 플레이어 체력, 무기 인벤토리와 장착 무기의 탄약을 실어 보낸다.
        /// 덱이 null이면 다음 층은 시작 덱으로, 체력이 null이면 최대 체력으로,
        /// 무기가 null이면 씬에 설정된 기본 무기(현재 유탄발사기)로, 탄약이 null이면 가득 찬 탄창으로 시작한다.
        /// </summary>
        public static void AdvanceFloor(
            IEnumerable<CardData> deckCards,
            int? playerHealth = null,
            IEnumerable<string> weaponIds = null,
            string equippedWeaponId = null,
            int? magazineAmmo = null,
            int? reserveAmmo = null,
            string deckProfileId = null)
        {
            CurrentFloor++;
            _carriedDeckState = deckCards != null
                ? new CarriedDeckState(
                    new List<CardData>(deckCards),
                    deckProfileId)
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
            CompletedRewardOpportunityCount = 0;
            CurrentDungeonSeed = null;
            CurrentDungeonElapsedSeconds = 0f;
            _roomVisitPath.Clear();
            _visitedRoomIds.Clear();
            _activeRewardOpportunityId = 0;
            _nextRewardOpportunityId = 1;
            _runGeneration++;
            if (_runGeneration == 0)
            {
                _runGeneration = 1;
            }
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
