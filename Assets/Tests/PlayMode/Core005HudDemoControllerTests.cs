using Game.Development;
using Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    [Category("UI")]
    public sealed class Core005HudDemoControllerTests
    {
        private GameObject root;
        private HealthHudPresenter playerHud;
        private HealthHudPresenter enemyHud;
        private Text playerText;
        private Text enemyText;
        private Core005HudDemoController controller;
        private Button cardDamageButton;
        private Button projectileDamageButton;
        private Button playerDamageButton;
        private Button playerHealButton;
        private Button resetButton;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Core005DemoTest");
            playerHud = CreateHud("PlayerHud", out playerText);
            enemyHud = CreateHud("EnemyHud", out enemyText);
            controller = root.AddComponent<Core005HudDemoController>();
            cardDamageButton = CreateButton("CardDamage");
            projectileDamageButton = CreateButton("ProjectileDamage");
            playerDamageButton = CreateButton("PlayerDamage");
            playerHealButton = CreateButton("PlayerHeal");
            resetButton = CreateButton("Reset");

            Assert.That(
                controller.Initialize(
                    playerHud,
                    enemyHud,
                    cardDamageButton,
                    projectileDamageButton,
                    playerDamageButton,
                    playerHealButton,
                    resetButton),
                Is.True);
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null)
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CardThenProjectileDamage_UpdateSameEnemyStateAndHud()
        {
            var sharedEnemy = controller.EnemyState;

            cardDamageButton.onClick.Invoke();

            Assert.That(controller.EnemyState, Is.SameAs(sharedEnemy));
            Assert.That(sharedEnemy.CurrentHealth, Is.EqualTo(60));
            Assert.That(enemyText.text, Is.EqualTo("60 / 100"));

            projectileDamageButton.onClick.Invoke();

            Assert.That(controller.EnemyState, Is.SameAs(sharedEnemy));
            Assert.That(sharedEnemy.CurrentHealth, Is.EqualTo(50));
            Assert.That(enemyText.text, Is.EqualTo("50 / 100"));
        }

        [Test]
        public void PlayerDamageHealAndReset_UpdatePlayerHud()
        {
            playerDamageButton.onClick.Invoke();
            Assert.That(playerText.text, Is.EqualTo("90 / 100"));

            playerHealButton.onClick.Invoke();
            Assert.That(playerText.text, Is.EqualTo("100 / 100"));

            controller.DealCardDamage();
            resetButton.onClick.Invoke();

            Assert.That(controller.PlayerState.CurrentHealth, Is.EqualTo(100));
            Assert.That(controller.EnemyState.CurrentHealth, Is.EqualTo(100));
            Assert.That(playerText.text, Is.EqualTo("100 / 100"));
            Assert.That(enemyText.text, Is.EqualTo("100 / 100"));
        }

        [Test]
        public void Disable_RemovesButtonListeners_EnableRegistersOnce()
        {
            root.SetActive(false);

            cardDamageButton.onClick.Invoke();
            Assert.That(controller.EnemyState.CurrentHealth, Is.EqualTo(100));

            root.SetActive(true);
            cardDamageButton.onClick.Invoke();

            Assert.That(controller.EnemyState.CurrentHealth, Is.EqualTo(60));
            Assert.That(enemyText.text, Is.EqualTo("60 / 100"));
        }

        [Test]
        public void Presenter_DoesNotOwnSeparateIntegerHealthField()
        {
            var fields = typeof(HealthHudPresenter).GetFields(
                System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.Public
                | System.Reflection.BindingFlags.NonPublic);

            for (int index = 0; index < fields.Length; index++)
            {
                Assert.That(
                    fields[index].FieldType,
                    Is.Not.EqualTo(typeof(int)),
                    fields[index].Name + " must not own a separate health value.");
            }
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

            text = new GameObject(
                "Text",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(hudObject.transform, false);

            HealthHudPresenter hud =
                hudObject.AddComponent<HealthHudPresenter>();
            Assert.That(hud.Initialize(slider, text), Is.True);
            return hud;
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
    }
}
