using System;
using Game.Core.Runtime;
using Game.Weapons;

namespace Game.Cards
{
    /// <summary>
    /// Owns the transient runtime objects created for one card-mode entry.
    /// It deliberately does not own the surrounding battle mode, target selection, or UI.
    /// </summary>
    public sealed class CardModeSession : IDisposable
    {
        private bool _isDisposed;

        internal CardModeSession(
            DeckRuntime deckRuntime,
            CardBattleController cardBattleController,
            CardTurnController cardTurnController,
            CardAttackReactionRuntime attackReactionRuntime,
            BlockRuntime playerBlockRuntime,
            bool ownsPlayerBlockRuntime,
            BlockRuntime enemyBlockRuntime,
            bool ownsEnemyBlockRuntime,
            WeaponInventory weaponInventory,
            WeaponInventorySnapshot weaponSnapshot,
            string effectiveWeaponId,
            bool requiresSniperRecovery)
        {
            DeckRuntime = deckRuntime ?? throw new ArgumentNullException(nameof(deckRuntime));
            CardBattleController = cardBattleController
                ?? throw new ArgumentNullException(nameof(cardBattleController));
            CardTurnController = cardTurnController
                ?? throw new ArgumentNullException(nameof(cardTurnController));
            AttackReactionRuntime = attackReactionRuntime
                ?? throw new ArgumentNullException(nameof(attackReactionRuntime));
            PlayerBlockRuntime = playerBlockRuntime
                ?? throw new ArgumentNullException(nameof(playerBlockRuntime));
            OwnsPlayerBlockRuntime = ownsPlayerBlockRuntime;
            EnemyBlockRuntime = enemyBlockRuntime
                ?? throw new ArgumentNullException(nameof(enemyBlockRuntime));
            OwnsEnemyBlockRuntime = ownsEnemyBlockRuntime;
            WeaponInventory = weaponInventory
                ?? throw new ArgumentNullException(nameof(weaponInventory));
            WeaponSnapshot = weaponSnapshot
                ?? throw new ArgumentNullException(nameof(weaponSnapshot));
            EffectiveWeaponId = !string.IsNullOrWhiteSpace(effectiveWeaponId)
                ? effectiveWeaponId
                : throw new ArgumentException(
                    "Effective weapon ID is required.",
                    nameof(effectiveWeaponId));
            RequiresSniperRecovery = requiresSniperRecovery;
        }

        public DeckRuntime DeckRuntime { get; }

        public CardBattleController CardBattleController { get; }

        public CardTurnController CardTurnController { get; }

        internal CardAttackReactionRuntime AttackReactionRuntime { get; }

        internal BlockRuntime PlayerBlockRuntime { get; }

        internal bool OwnsPlayerBlockRuntime { get; }

        internal BlockRuntime EnemyBlockRuntime { get; }

        internal bool OwnsEnemyBlockRuntime { get; }

        public WeaponInventory WeaponInventory { get; }

        /// <summary>진입 시점의 불변 장착 상태. 세션 중 재장착은 이 값을 바꾸지 않는다.</summary>
        public WeaponInventorySnapshot WeaponSnapshot { get; }

        public string EffectiveWeaponId { get; }

        public bool RequiresSniperRecovery { get; }

        public bool IsDisposed => _isDisposed;

        /// <summary>
        /// 전체 카드 모드 진입이 성공한 마지막 단계에서만 권총 복구를 확정한다.
        /// 초기화 및 HUD 배선 실패 전에는 Inventory를 변경하지 않는다.
        /// </summary>
        public bool TryCommitWeaponRecovery(out string error)
        {
            if (_isDisposed)
            {
                error = "Disposed card sessions cannot commit weapon recovery.";
                return false;
            }

            if (!RequiresSniperRecovery)
            {
                error = string.Empty;
                return true;
            }

            if (!string.IsNullOrWhiteSpace(WeaponInventory.EquippedWeaponId))
            {
                error =
                    "Weapon inventory changed after the card-session snapshot was captured.";
                return false;
            }

            if (!WeaponInventory.TryEquip(StandardWeaponIds.Sniper))
            {
                error = "Sniper recovery could not be committed.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        /// <summary>
        /// Releases subscriptions owned by the transient card turn runtime.
        /// This is idempotent and does not alter mode, target, or battle-result fields.
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            CardTurnController.Dispose();
            AttackReactionRuntime.Dispose();
            if (OwnsPlayerBlockRuntime)
            {
                PlayerBlockRuntime.Dispose();
            }

            if (OwnsEnemyBlockRuntime)
            {
                EnemyBlockRuntime.Dispose();
            }

            _isDisposed = true;
        }
    }
}
