using Game.Core.Runtime;
using Game.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Development
{
    /// <summary>
    /// CORE-005 개발 Scene에서 공유 체력과 HUD 연결을 수동 검증한다.
    /// </summary>
    public sealed class Core005HudDemoController : MonoBehaviour
    {
        private const int InitialHealth = 100;

        [SerializeField]
        private HealthHudPresenter playerHealthHud;

        [SerializeField]
        private HealthHudPresenter enemyHealthHud;

        [SerializeField]
        private Button cardDamageButton;

        [SerializeField]
        private Button projectileDamageButton;

        [SerializeField]
        private Button playerDamageButton;

        [SerializeField]
        private Button playerHealButton;

        [SerializeField]
        private Button resetBattleButton;

        private readonly DamageResolver damageResolver = new DamageResolver();
        private bool isInitialized;
        private bool areListenersRegistered;

        public PlayerState PlayerState { get; private set; }

        public EnemyState EnemyState { get; private set; }

        public BattleContext BattleContext { get; private set; }

        public bool Initialize(
            HealthHudPresenter playerHud,
            HealthHudPresenter enemyHud,
            Button cardDamage,
            Button projectileDamage,
            Button damagePlayer,
            Button healPlayer,
            Button resetBattle)
        {
            if (playerHud == null
                || enemyHud == null
                || cardDamage == null
                || projectileDamage == null
                || damagePlayer == null
                || healPlayer == null
                || resetBattle == null)
            {
                Debug.LogError(
                    "Core005HudDemoController requires both HUD presenters and all control buttons.",
                    this);
                return false;
            }

            UnregisterListeners();

            playerHealthHud = playerHud;
            enemyHealthHud = enemyHud;
            cardDamageButton = cardDamage;
            projectileDamageButton = projectileDamage;
            playerDamageButton = damagePlayer;
            playerHealButton = healPlayer;
            resetBattleButton = resetBattle;
            isInitialized = true;

            ResetBattle();

            if (isActiveAndEnabled)
            {
                RegisterListeners();
            }

            return true;
        }

        public void DealCardDamage()
        {
            ResolveDamage("core005-card", EnemyState, 40);
        }

        public void DealProjectileDamage()
        {
            ResolveDamage("core005-projectile", EnemyState, 10);
        }

        public void DamagePlayer()
        {
            ResolveDamage("core005-enemy-attack", PlayerState, 10);
        }

        public void HealPlayer()
        {
            PlayerState?.Heal(10);
        }

        public void ResetBattle()
        {
            if (!isInitialized || !HasValidReferences())
            {
                return;
            }

            PlayerState = new PlayerState(InitialHealth);
            EnemyState = new EnemyState("core005-enemy", InitialHealth);
            BattleContext = new BattleContext(
                PlayerState,
                new[] { EnemyState })
            {
                SelectedCardTarget = EnemyState,
                IsCardDuelActive = true
            };

            playerHealthHud.Bind(PlayerState);
            enemyHealthHud.Bind(EnemyState);
        }

        private void Awake()
        {
            if (HasValidReferences())
            {
                isInitialized = true;
                ResetBattle();
            }
        }

        private void OnEnable()
        {
            if (isInitialized)
            {
                RegisterListeners();
            }
        }

        private void OnDisable()
        {
            UnregisterListeners();
        }

        private void OnDestroy()
        {
            UnregisterListeners();
            playerHealthHud?.Unbind();
            enemyHealthHud?.Unbind();
        }

        private void ResolveDamage(
            string sourceId,
            CombatantState target,
            int amount)
        {
            if (target == null)
            {
                return;
            }

            var request = new DamageRequest(
                sourceId,
                GetTargetId(target),
                amount);

            CombatantState source = ReferenceEquals(target, PlayerState)
                ? EnemyState
                : PlayerState;
            damageResolver.Resolve(request, target, source);
        }

        private static string GetTargetId(CombatantState target)
        {
            return target is EnemyState enemy
                ? enemy.EnemyId
                : "player";
        }

        private void RegisterListeners()
        {
            if (areListenersRegistered || !HasValidReferences())
            {
                return;
            }

            cardDamageButton.onClick.AddListener(DealCardDamage);
            projectileDamageButton.onClick.AddListener(DealProjectileDamage);
            playerDamageButton.onClick.AddListener(DamagePlayer);
            playerHealButton.onClick.AddListener(HealPlayer);
            resetBattleButton.onClick.AddListener(ResetBattle);
            areListenersRegistered = true;
        }

        private void UnregisterListeners()
        {
            if (!areListenersRegistered)
            {
                return;
            }

            cardDamageButton?.onClick.RemoveListener(DealCardDamage);
            projectileDamageButton?.onClick.RemoveListener(DealProjectileDamage);
            playerDamageButton?.onClick.RemoveListener(DamagePlayer);
            playerHealButton?.onClick.RemoveListener(HealPlayer);
            resetBattleButton?.onClick.RemoveListener(ResetBattle);
            areListenersRegistered = false;
        }

        private bool HasValidReferences()
        {
            return playerHealthHud != null
                && enemyHealthHud != null
                && cardDamageButton != null
                && projectileDamageButton != null
                && playerDamageButton != null
                && playerHealButton != null
                && resetBattleButton != null;
        }
    }
}
