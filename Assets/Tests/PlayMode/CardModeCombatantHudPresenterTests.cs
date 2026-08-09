using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game.Cards;
using Game.Cards.Presentation;
using Game.Core.Runtime;
using Game.Enemies;
using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using TMPro;

namespace Game.Tests.PlayMode
{
    public sealed class CardModeCombatantHudPresenterTests
    {
        private GameObject root;
        private CardModeCombatantHudPresenter presenter;
        private Component healthText;
        private Component blockText;
        private GameObject shieldRoot;
        private BlockHudPresenter blockPresenter;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("CardModeCombatantHudPresenterTests");
            Image portrait = new GameObject("Portrait").AddComponent<Image>();
            portrait.transform.SetParent(root.transform);
            Slider healthBar = new GameObject("HealthBar").AddComponent<Slider>();
            healthBar.transform.SetParent(root.transform);
            Type textType = Type.GetType(
                "TMPro.TextMeshProUGUI, Unity.TextMeshPro",
                throwOnError: true);
            healthText = new GameObject("HealthText").AddComponent(textType);
            healthText.transform.SetParent(root.transform);
            shieldRoot = new GameObject("ShieldRoot");
            shieldRoot.transform.SetParent(root.transform);
            blockText = new GameObject("BlockText").AddComponent(textType);
            blockText.transform.SetParent(shieldRoot.transform);

            // The presenter lives on the persistent combatant root; shieldRoot is
            // only the visibility target and may be disabled at zero Block.
            blockPresenter = root.AddComponent<BlockHudPresenter>();
            InvokeInitialize(blockPresenter, shieldRoot, blockText);
            presenter = root.AddComponent<CardModeCombatantHudPresenter>();
            InvokeInitialize(
                presenter,
                portrait,
                healthBar,
                healthText,
                blockPresenter);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(root);
        }

        [UnityTest]
        public IEnumerator BindAndRebind_OnlyCurrentCombatantUpdatesHud()
        {
            PlayerState player = new PlayerState(100);
            EnemyState enemy = new EnemyState("enemy-normal-1", 30);

            Assert.That(presenter.Bind(player, null), Is.True);
            player.ApplyDamage(10);
            Assert.That(ReadText(healthText), Is.EqualTo("90 / 100"));

            Assert.That(presenter.Bind(enemy, null), Is.True);
            Assert.That(ReadText(healthText), Is.EqualTo("30 / 30"));
            player.ApplyDamage(10);
            Assert.That(
                ReadText(healthText),
                Is.EqualTo("30 / 30"),
                "The previous combatant must no longer update the HUD.");
            enemy.ApplyDamage(5);
            Assert.That(ReadText(healthText), Is.EqualTo("25 / 30"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator BlockChanges_ShowAndHideShieldUsingSharedState()
        {
            PlayerState player = new PlayerState();
            Assert.That(presenter.Bind(player, null), Is.True);
            Assert.That(shieldRoot.activeSelf, Is.False);

            player.GainBlock(5);
            Assert.That(shieldRoot.activeSelf, Is.True);
            Assert.That(ReadText(blockText), Is.EqualTo("5"));
            Assert.That(shieldRoot.transform.localScale.x, Is.GreaterThan(1f));
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.That(ReadText(blockText), Is.EqualTo("5"));

            player.ApplyDamage(5);
            yield return null;
            Assert.That(shieldRoot.activeSelf, Is.False);
            Assert.That(ReadText(blockText), Is.EqualTo("0"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator DirectAttackOverflow_ShowsBrokenShieldBeforeHiding()
        {
            PlayerState player = new PlayerState(10);
            var resolver = new DamageResolver();
            Assert.That(presenter.Bind(player, null, resolver), Is.True);
            player.GainBlock(3);
            yield return new WaitForSecondsRealtime(0.35f);

            resolver.Resolve(
                new DamageRequest("enemy", "player", 4),
                player);

            Assert.That(player.Block, Is.Zero);
            Assert.That(player.CurrentHealth, Is.EqualTo(9));
            Assert.That(
                shieldRoot.activeSelf,
                Is.True,
                "A direct overflow hit keeps the broken shield visible briefly.");
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.That(shieldRoot.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator PartialAbsorb_ShowsFinalBlockWithoutArithmetic()
        {
            PlayerState player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 2);
            Assert.That(presenter.Bind(player, null), Is.True);
            runtime.Grant(10, declaredLifetimeUnits: 2);
            yield return new WaitForSecondsRealtime(0.35f);

            player.ApplyDamage(6);

            Assert.That(player.Block, Is.EqualTo(4));
            Assert.That(shieldRoot.activeSelf, Is.True);
            Assert.That(ReadText(blockText), Is.EqualTo("4"));
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.That(shieldRoot.activeSelf, Is.True);
            Assert.That(ReadText(blockText), Is.EqualTo("4"));
        }

        [UnityTest]
        public IEnumerator PartialAbsorbThenExpiry_HoldsFinalValueBeforeHide()
        {
            PlayerState player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            Assert.That(presenter.Bind(player, null), Is.True);
            runtime.Grant(5, declaredLifetimeUnits: 1);
            yield return new WaitForSecondsRealtime(0.35f);

            player.ApplyDamage(4);
            runtime.AdvanceUnit();

            Assert.That(player.Block, Is.Zero);
            Assert.That(shieldRoot.activeSelf, Is.True);
            Assert.That(ReadText(blockText), Is.EqualTo("1"));
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(shieldRoot.activeSelf, Is.True);
            Assert.That(ReadText(blockText), Is.EqualTo("1"));
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.That(shieldRoot.activeSelf, Is.False);
            Assert.That(ReadText(blockText), Is.EqualTo("0"));
        }

        [UnityTest]
        public IEnumerator BlockExpiry_HidesImmediatelyWithoutDecreasePresentation()
        {
            PlayerState player = new PlayerState();
            using var runtime = new BlockRuntime(player, durationUnits: 1);
            int presentationCount = 0;
            blockPresenter.OnPresentationRequested += _ => presentationCount++;
            Assert.That(presenter.Bind(player, null), Is.True);
            player.GainBlock(5);
            yield return new WaitForSecondsRealtime(0.35f);
            presentationCount = 0;

            runtime.AdvanceUnit();

            Assert.That(player.Block, Is.Zero);
            Assert.That(presentationCount, Is.Zero);
            Assert.That(shieldRoot.activeSelf, Is.False);
            Assert.That(ReadText(blockText), Is.EqualTo("0"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator PresentationClock_ContinuesWhileWorldTimeIsFrozen()
        {
            float previousTimeScale = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                yield return null;
                var clock = new UnityCardPresentationClock();
                Assert.That(Time.deltaTime, Is.Zero);
                Assert.That(clock.DeltaTime, Is.GreaterThan(0f));
            }
            finally
            {
                Time.timeScale = previousTimeScale;
            }
        }

        [UnityTest]
        public IEnumerator Disable_UnsubscribesAndClearsDisplay()
        {
            EnemyState enemy = new EnemyState("enemy-normal-1", 20);
            Assert.That(presenter.Bind(enemy, null), Is.True);

            root.SetActive(false);
            enemy.ApplyDamage(5);

            Assert.That(presenter.Owner, Is.Null);
            Assert.That(ReadText(healthText), Is.EqualTo("- / -"));
            yield return null;
        }

        [Test]
        public void EnemyIntent_RefreshesImmediatelyForHealthBlockStatusAndPhaseEvents()
        {
            var player = new PlayerState(100);
            var enemy = new EnemyState("intent-enemy", 100);
            var context = new BattleContext(player, new[] { enemy })
            {
                CurrentBattleMode = BattleMode.CardMode,
                IsCardDuelActive = true,
                SelectedCardTarget = enemy
            };
            CardEffectData cardEffect = ScriptableObject.CreateInstance<CardEffectData>();
            cardEffect.EffectType = CardEffectType.Damage;
            cardEffect.TargetRule = CardTargetRule.SelectedTarget;
            cardEffect.BaseValue = 1;
            CardData card = ScriptableObject.CreateInstance<CardData>();
            card.Id = "intent-card";
            card.DisplayName = "intent-card";
            card.CardType = CardType.Attack;
            card.TargetType = CardTargetType.SingleEnemy;
            card.Effects = new[] { cardEffect };
            var deck = new DeckRuntime(new[] { card, card, card, card, card });
            var step = new EnemyCardPatternStepData
            {
                Id = "intent-step",
                DisplayName = "기관총 연사",
                ActionType = EnemyCardActionType.Attack,
                DamagePerHit = 4,
                HitCount = 2
            };
            var secondStep = new EnemyCardPatternStepData
            {
                Id = "intent-step-2",
                ActionType = EnemyCardActionType.Attack,
                DamagePerHit = 2,
                HitCount = 1
            };
            EnemyCardPatternData pattern =
                ScriptableObject.CreateInstance<EnemyCardPatternData>();
            pattern.Id = "intent-pattern";
            pattern.Steps = new[] { step, secondStep };
            EnemyActionData legacyAction =
                ScriptableObject.CreateInstance<EnemyActionData>();
            legacyAction.Id = "legacy-action";
            legacyAction.IntentType = IntentType.Attack;
            legacyAction.DamagePerHit = 4;
            legacyAction.HitCount = 2;
            using var playerBlock = new BlockRuntime(player, 1);
            using var enemyBlock = new BlockRuntime(enemy, 1);
            var resolver = new DamageResolver();
            using var controller = new CardTurnController(
                context,
                deck,
                legacyAction,
                new EnemyCardPatternRuntime(pattern, enemy),
                new EnemyCardActionResolver(resolver),
                playerBlock,
                enemyBlock,
                resolver,
                attackReactionRuntime: null);

            Sprite icon = Sprite.Create(
                new Texture2D(2, 2),
                new Rect(0, 0, 2, 2),
                Vector2.zero);
            IntentPresentationCatalog catalog =
                ScriptableObject.CreateInstance<IntentPresentationCatalog>();
            catalog.Configure(
                fallback: icon,
                new List<IntentPresentationCatalog.Entry>
                {
                    new IntentPresentationCatalog.Entry(
                        IntentType.Attack,
                        IntentPresentationCategory.Attack,
                        icon)
                });
            GameObject intentObject = new GameObject(
                "EnemyIntent",
                typeof(RectTransform));
            intentObject.transform.SetParent(root.transform, false);
            Image intentImage = new GameObject(
                "IntentIcon",
                typeof(RectTransform),
                typeof(Image)).GetComponent<Image>();
            intentImage.transform.SetParent(intentObject.transform, false);
            TextMeshProUGUI intentValue = new GameObject(
                "IntentValue",
                typeof(RectTransform),
                typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            intentValue.transform.SetParent(intentObject.transform, false);
            TextMeshProUGUI intentName = new GameObject(
                "IntentName",
                typeof(RectTransform),
                typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            intentName.transform.SetParent(intentObject.transform, false);
            EnemyIntentHudPresenter intent =
                intentObject.AddComponent<EnemyIntentHudPresenter>();
            intent.Initialize(
                intentObject,
                intentImage,
                intentValue,
                catalog,
                displayName: intentName);

            Assert.That(intent.Bind(controller), Is.True);
            Assert.That(intent.CurrentPresentation.Value, Is.EqualTo("4 × 2"));
            Assert.That(intentName.text, Is.EqualTo("기관총 연사"));
            Assert.That(intentName.gameObject.activeSelf, Is.True);

            StatusEffects.ApplySlow(enemy, 1, "test.slow");
            Assert.That(intent.CurrentPresentation.Value, Is.EqualTo("3 × 2"));

            StatusEffects.ApplyBurn(player, 3, "test.burn");
            Assert.That(
                intent.CurrentPresentation.Tooltip,
                Is.EqualTo("적이 피해 수치 6으로 공격하려 합니다."));
            player.ApplyDamage(95);
            enemy.GainBlock(5);
            Assert.That(intent.CurrentPresentation.Value, Is.EqualTo("3 × 2"));

            Assert.That(controller.StartTurn().Succeeded, Is.True);
            Assert.That(intent.CurrentPresentation.Value, Is.EqualTo("3 × 2"));
            intent.Unbind();
            Assert.DoesNotThrow(() => StatusEffects.ApplySlow(enemy, 1, "after.unbind"));

            UnityEngine.Object.DestroyImmediate(cardEffect);
            UnityEngine.Object.DestroyImmediate(card);
            UnityEngine.Object.DestroyImmediate(pattern);
            UnityEngine.Object.DestroyImmediate(legacyAction);
            UnityEngine.Object.DestroyImmediate(catalog);
            UnityEngine.Object.DestroyImmediate(icon.texture);
        }

        private static void InvokeInitialize(object target, params object[] arguments)
        {
            MethodInfo method = target.GetType().GetMethod(
                "Initialize",
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(method, Is.Not.Null);
            ParameterInfo[] parameters = method.GetParameters();
            Assert.That(arguments.Length, Is.LessThanOrEqualTo(parameters.Length));
            var invocationArguments = new object[parameters.Length];
            for (int index = 0; index < parameters.Length; index++)
            {
                if (index < arguments.Length)
                {
                    invocationArguments[index] = arguments[index];
                    continue;
                }

                Assert.That(parameters[index].HasDefaultValue, Is.True, parameters[index].Name);
                invocationArguments[index] = parameters[index].DefaultValue;
            }

            method.Invoke(target, invocationArguments);
        }

        private static string ReadText(Component text)
        {
            return (string)text.GetType().GetProperty("text").GetValue(text);
        }
    }
}
