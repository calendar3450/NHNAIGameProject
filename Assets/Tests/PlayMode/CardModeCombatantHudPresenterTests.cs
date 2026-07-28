using System;
using System.Collections;
using System.Reflection;
using Game.Cards.Presentation;
using Game.Core.Runtime;
using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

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
            Assert.That(ReadText(blockText), Is.EqualTo("+5"));
            Assert.That(shieldRoot.transform.localScale.x, Is.GreaterThan(1f));
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.That(ReadText(blockText), Is.EqualTo("5"));

            player.ApplyDamage(5);
            Assert.That(shieldRoot.activeSelf, Is.True);
            Assert.That(ReadText(blockText), Is.EqualTo("5 - 5"));
            yield return new WaitForSecondsRealtime(0.35f);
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

        private static void InvokeInitialize(object target, params object[] arguments)
        {
            MethodInfo method = target.GetType().GetMethod(
                "Initialize",
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(method, Is.Not.Null);
            method.Invoke(target, arguments);
        }

        private static string ReadText(Component text)
        {
            return (string)text.GetType().GetProperty("text").GetValue(text);
        }
    }
}
