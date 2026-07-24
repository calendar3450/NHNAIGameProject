using Game.Development;
using Game.Infrastructure.Randomness;
using Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    [Category("UI")]
    public sealed class CardRuntimeDemoControllerTests
    {
        private GameObject root;
        private CardRuntimeDemoController controller;
        private HealthHudPresenter playerHud;
        private HealthHudPresenter enemyHud;
        private Text playerHealthText;
        private Text enemyHealthText;
        private Text blockText;
        private Text energyText;
        private Text pileText;
        private Text handText;
        private Text resultText;
        private Button resetButton;
        private Button shuffleButton;
        private Button drawButton;
        private Button playAttackButton;
        private Button playDefenseButton;
        private Button discardHandButton;
        private Button refreshEnergyButton;
        private Button damagePlayerButton;
        private Button damageEnemyButton;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("CardRuntimeDemoTest");
            playerHud = CreateHud("PlayerHud", out playerHealthText);
            enemyHud = CreateHud("EnemyHud", out enemyHealthText);
            blockText = CreateText("Block");
            energyText = CreateText("Energy");
            pileText = CreateText("Piles");
            handText = CreateText("Hand");
            resultText = CreateText("Result");
            resetButton = CreateButton("Reset");
            shuffleButton = CreateButton("Shuffle");
            drawButton = CreateButton("Draw");
            playAttackButton = CreateButton("PlayAttack");
            playDefenseButton = CreateButton("PlayDefense");
            discardHandButton = CreateButton("DiscardHand");
            refreshEnergyButton = CreateButton("RefreshEnergy");
            damagePlayerButton = CreateButton("DamagePlayer");
            damageEnemyButton = CreateButton("DamageEnemy");

            controller = root.AddComponent<CardRuntimeDemoController>();
            Assert.That(
                controller.Initialize(
                    playerHud,
                    enemyHud,
                    blockText,
                    energyText,
                    pileText,
                    handText,
                    resultText,
                    resetButton,
                    shuffleButton,
                    drawButton,
                    playAttackButton,
                    playDefenseButton,
                    discardHandButton,
                    refreshEnergyButton,
                    damagePlayerButton,
                    damageEnemyButton),
                Is.True);
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InitialState_UsesSharedStatesAndExpectedDisplays()
        {
            Assert.That(controller.PlayerState.CurrentHealth, Is.EqualTo(100));
            Assert.That(controller.EnemyState.CurrentHealth, Is.EqualTo(100));
            Assert.That(controller.PlayerState.Block, Is.Zero);
            Assert.That(controller.DeckRuntime.CurrentEnergy, Is.EqualTo(3));
            Assert.That(controller.DeckRuntime.DrawPile, Is.Empty);
            Assert.That(controller.DeckRuntime.Hand, Has.Count.EqualTo(5));
            Assert.That(controller.BattleContext.PlayerState, Is.SameAs(controller.PlayerState));
            Assert.That(
                controller.BattleContext.SelectedCardTarget,
                Is.SameAs(controller.EnemyState));
            Assert.That(playerHealthText.text, Is.EqualTo("100 / 100"));
            Assert.That(enemyHealthText.text, Is.EqualTo("100 / 100"));
            Assert.That(blockText.text, Is.EqualTo("Block: 0"));
            Assert.That(energyText.text, Is.EqualTo("Energy: 3 / 3"));
            Assert.That(
                pileText.text,
                Is.EqualTo(
                    "Total 5 | Draw 0 | Hand 5 | Discard 0 | Exhaust 0"));
        }

        [Test]
        public void DrawAndPlayCards_UpdateSharedStateEnergyAndZones()
        {
            drawButton.onClick.Invoke();

            Assert.That(controller.DeckRuntime.DrawPile, Is.Empty);
            Assert.That(controller.DeckRuntime.Hand.Count, Is.EqualTo(5));
            Assert.That(
                pileText.text,
                Is.EqualTo(
                    "Total 5 | Draw 0 | Hand 5 | Discard 0 | Exhaust 0"));

            playAttackButton.onClick.Invoke();

            Assert.That(controller.EnemyState.CurrentHealth, Is.EqualTo(95));
            Assert.That(controller.DeckRuntime.CurrentEnergy, Is.EqualTo(2));
            Assert.That(controller.DeckRuntime.Hand.Count, Is.EqualTo(4));
            Assert.That(controller.DeckRuntime.DiscardPile.Count, Is.EqualTo(1));
            Assert.That(enemyHealthText.text, Is.EqualTo("95 / 100"));

            playDefenseButton.onClick.Invoke();

            Assert.That(controller.PlayerState.Block, Is.EqualTo(5));
            Assert.That(controller.DeckRuntime.CurrentEnergy, Is.EqualTo(1));
            Assert.That(controller.DeckRuntime.Hand.Count, Is.EqualTo(3));
            Assert.That(controller.DeckRuntime.DiscardPile.Count, Is.EqualTo(2));
            Assert.That(blockText.text, Is.EqualTo("Block: 5"));
            Assert.That(energyText.text, Is.EqualTo("Energy: 1 / 3"));
        }

        [Test]
        public void DefenseThenEnemyDamage_ConsumesSharedBlockBeforeHealth()
        {
            drawButton.onClick.Invoke();
            playDefenseButton.onClick.Invoke();

            damagePlayerButton.onClick.Invoke();

            Assert.That(controller.PlayerState.Block, Is.Zero);
            Assert.That(controller.PlayerState.CurrentHealth, Is.EqualTo(97));
            Assert.That(blockText.text, Is.EqualTo("Block: 0"));
            Assert.That(playerHealthText.text, Is.EqualTo("97 / 100"));
        }

        [Test]
        public void CardAndProjectileDamage_UseSameEnemyState()
        {
            drawButton.onClick.Invoke();
            var sharedEnemy = controller.EnemyState;

            playAttackButton.onClick.Invoke();
            damageEnemyButton.onClick.Invoke();

            Assert.That(controller.EnemyState, Is.SameAs(sharedEnemy));
            Assert.That(sharedEnemy.CurrentHealth, Is.EqualTo(85));
            Assert.That(enemyHealthText.text, Is.EqualTo("85 / 100"));
        }

        [Test]
        public void InsufficientEnergy_PreservesDefenseCardAndShowsFailure()
        {
            drawButton.onClick.Invoke();
            playAttackButton.onClick.Invoke();
            playAttackButton.onClick.Invoke();
            playAttackButton.onClick.Invoke();
            int handBefore = controller.DeckRuntime.Hand.Count;
            int discardBefore = controller.DeckRuntime.DiscardPile.Count;

            playDefenseButton.onClick.Invoke();

            Assert.That(controller.DeckRuntime.CurrentEnergy, Is.Zero);
            Assert.That(controller.PlayerState.Block, Is.Zero);
            Assert.That(controller.DeckRuntime.Hand.Count, Is.EqualTo(handBefore));
            Assert.That(
                controller.DeckRuntime.DiscardPile.Count,
                Is.EqualTo(discardBefore));
            StringAssert.Contains("InsufficientEnergy", controller.LastResult);
        }

        [Test]
        public void MissingCardType_ShowsFailureWithoutChangingZones()
        {
            drawButton.onClick.Invoke();
            playDefenseButton.onClick.Invoke();
            playDefenseButton.onClick.Invoke();
            int handBefore = controller.DeckRuntime.Hand.Count;
            int discardBefore = controller.DeckRuntime.DiscardPile.Count;

            playDefenseButton.onClick.Invoke();

            Assert.That(controller.DeckRuntime.Hand.Count, Is.EqualTo(handBefore));
            Assert.That(
                controller.DeckRuntime.DiscardPile.Count,
                Is.EqualTo(discardBefore));
            StringAssert.Contains("no defense card", controller.LastResult);
        }

        [Test]
        public void DiscardAndDraw_RecyclesAllCardInstances()
        {
            drawButton.onClick.Invoke();
            discardHandButton.onClick.Invoke();

            Assert.That(controller.DeckRuntime.Hand, Is.Empty);
            Assert.That(controller.DeckRuntime.DiscardPile.Count, Is.EqualTo(5));

            drawButton.onClick.Invoke();

            Assert.That(controller.DeckRuntime.DrawPile.Count, Is.Zero);
            Assert.That(controller.DeckRuntime.Hand.Count, Is.EqualTo(5));
            Assert.That(controller.DeckRuntime.DiscardPile.Count, Is.Zero);
            Assert.That(controller.DeckRuntime.ExhaustPile.Count, Is.Zero);
        }

        [Test]
        public void Reset_CreatesNewStateAndRebindsDisplays()
        {
            drawButton.onClick.Invoke();
            playDefenseButton.onClick.Invoke();
            damagePlayerButton.onClick.Invoke();
            var previousPlayer = controller.PlayerState;
            var previousDeck = controller.DeckRuntime;

            resetButton.onClick.Invoke();

            Assert.That(controller.PlayerState, Is.Not.SameAs(previousPlayer));
            Assert.That(controller.DeckRuntime, Is.Not.SameAs(previousDeck));
            Assert.That(controller.PlayerState.CurrentHealth, Is.EqualTo(100));
            Assert.That(controller.PlayerState.Block, Is.Zero);
            Assert.That(controller.DeckRuntime.CurrentEnergy, Is.EqualTo(3));
            Assert.That(controller.DeckRuntime.DrawPile, Is.Empty);
            Assert.That(controller.DeckRuntime.Hand, Has.Count.EqualTo(5));
            Assert.That(playerHealthText.text, Is.EqualTo("100 / 100"));
            Assert.That(blockText.text, Is.EqualTo("Block: 0"));
        }

        [Test]
        public void Reinitialize_UnbindsPreviousHudsFromPreviousStates()
        {
            var previousPlayer = controller.PlayerState;
            var previousEnemy = controller.EnemyState;
            Text previousPlayerText = playerHealthText;
            Text previousEnemyText = enemyHealthText;
            HealthHudPresenter newPlayerHud =
                CreateHud("ReplacementPlayerHud", out Text newPlayerText);
            HealthHudPresenter newEnemyHud =
                CreateHud("ReplacementEnemyHud", out Text newEnemyText);

            Assert.That(
                controller.Initialize(
                    newPlayerHud,
                    newEnemyHud,
                    blockText,
                    energyText,
                    pileText,
                    handText,
                    resultText,
                    resetButton,
                    shuffleButton,
                    drawButton,
                    playAttackButton,
                    playDefenseButton,
                    discardHandButton,
                    refreshEnergyButton,
                    damagePlayerButton,
                    damageEnemyButton),
                Is.True);

            Assert.That(previousPlayerText.text, Is.EqualTo("0 / 0"));
            Assert.That(previousEnemyText.text, Is.EqualTo("0 / 0"));
            Assert.That(newPlayerText.text, Is.EqualTo("100 / 100"));
            Assert.That(newEnemyText.text, Is.EqualTo("100 / 100"));

            previousPlayer.ApplyDamage(10);
            previousEnemy.ApplyDamage(10);

            Assert.That(previousPlayerText.text, Is.EqualTo("0 / 0"));
            Assert.That(previousEnemyText.text, Is.EqualTo("0 / 0"));
            Assert.That(newPlayerText.text, Is.EqualTo("100 / 100"));
            Assert.That(newEnemyText.text, Is.EqualTo("100 / 100"));
            Assert.That(controller.PlayerState, Is.Not.SameAs(previousPlayer));
            Assert.That(controller.EnemyState, Is.Not.SameAs(previousEnemy));
        }

        [Test]
        public void InvalidReinitialize_PreservesExistingSessionBindingsAndListeners()
        {
            var existingPlayer = controller.PlayerState;
            var existingEnemy = controller.EnemyState;
            var existingDeck = controller.DeckRuntime;
            LogAssert.Expect(
                LogType.Error,
                "CardRuntimeDemoController requires both health HUDs, all status texts, and all control buttons.");

            bool initialized = controller.Initialize(
                null,
                enemyHud,
                blockText,
                energyText,
                pileText,
                handText,
                resultText,
                resetButton,
                shuffleButton,
                drawButton,
                playAttackButton,
                playDefenseButton,
                discardHandButton,
                refreshEnergyButton,
                damagePlayerButton,
                damageEnemyButton);

            Assert.That(initialized, Is.False);
            Assert.That(controller.PlayerState, Is.SameAs(existingPlayer));
            Assert.That(controller.EnemyState, Is.SameAs(existingEnemy));
            Assert.That(controller.DeckRuntime, Is.SameAs(existingDeck));

            damageEnemyButton.onClick.Invoke();

            Assert.That(existingEnemy.CurrentHealth, Is.EqualTo(90));
            Assert.That(enemyHealthText.text, Is.EqualTo("90 / 100"));
            Assert.That(playerHealthText.text, Is.EqualTo("100 / 100"));
        }

        [Test]
        public void DisableAndEnable_DoesNotDuplicateButtonListeners()
        {
            root.SetActive(false);
            damageEnemyButton.onClick.Invoke();
            Assert.That(controller.EnemyState.CurrentHealth, Is.EqualTo(100));

            root.SetActive(true);
            damageEnemyButton.onClick.Invoke();

            Assert.That(controller.EnemyState.CurrentHealth, Is.EqualTo(90));
            Assert.That(enemyHealthText.text, Is.EqualTo("90 / 100"));
        }

        [Test]
        public void EnemyIntent_SelectsOneToThreeHitsForEachPlayerTurn()
        {
            var random = new SequenceRandomProvider(1, 3, 2);
            Assert.That(
                controller.Initialize(
                    playerHud,
                    enemyHud,
                    blockText,
                    energyText,
                    pileText,
                    handText,
                    resultText,
                    resetButton,
                    shuffleButton,
                    drawButton,
                    playAttackButton,
                    playDefenseButton,
                    discardHandButton,
                    refreshEnergyButton,
                    damagePlayerButton,
                    damageEnemyButton,
                    battleHud: null,
                    intentRandomProvider: random),
                Is.True);

            controller.CardTurnController.StartTurn();
            Assert.That(
                controller.CardTurnController.CurrentIntent.DamagePerHit,
                Is.EqualTo(3));
            Assert.That(
                controller.CardTurnController.CurrentIntent.HitCount,
                Is.EqualTo(1));

            controller.CardTurnController.RequestEndTurn();
            controller.CardTurnController.CompleteEnemyTurn();
            Assert.That(
                controller.CardTurnController.CurrentIntent.HitCount,
                Is.EqualTo(3));

            controller.CardTurnController.RequestEndTurn();
            controller.CardTurnController.CompleteEnemyTurn();
            Assert.That(
                controller.CardTurnController.CurrentIntent.HitCount,
                Is.EqualTo(2));
            Assert.That(random.CallCount, Is.EqualTo(3));
        }

        private HealthHudPresenter CreateHud(string name, out Text text)
        {
            var hudObject = new GameObject(name);
            hudObject.transform.SetParent(root.transform, false);

            Slider slider = new GameObject(
                "Slider",
                typeof(RectTransform),
                typeof(Slider)).GetComponent<Slider>();
            slider.transform.SetParent(hudObject.transform, false);

            text = CreateText(name + "Text");
            text.transform.SetParent(hudObject.transform, false);

            HealthHudPresenter hud =
                hudObject.AddComponent<HealthHudPresenter>();
            Assert.That(hud.Initialize(slider, text), Is.True);
            return hud;
        }

        private Text CreateText(string name)
        {
            var textObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Text));
            textObject.transform.SetParent(root.transform, false);
            return textObject.GetComponent<Text>();
        }

        private Button CreateButton(string name)
        {
            var buttonObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(root.transform, false);
            return buttonObject.GetComponent<Button>();
        }

        private sealed class SequenceRandomProvider : IRandomProvider
        {
            private readonly int[] values;
            private int index;

            public SequenceRandomProvider(params int[] values)
            {
                this.values = values;
            }

            public int CallCount => index;

            public int Range(int minInclusive, int maxExclusive)
            {
                int value = values[index++];
                Assert.That(value, Is.InRange(minInclusive, maxExclusive - 1));
                return value;
            }

            public float Value => 0f;
        }
    }
}
