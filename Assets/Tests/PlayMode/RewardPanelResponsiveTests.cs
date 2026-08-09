using System.Collections;
using System.Collections.Generic;
using Game.Cards;
using Game.Items;
using Game.Rewards;
using Game.UI;
using Game.UI.Rewards;
using Game.Weapons;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class RewardPanelResponsiveTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = created.Count - 1; index >= 0; index--)
            {
                Object.DestroyImmediate(created[index]);
            }

            created.Clear();
        }

        [TestCase(1280f, 3)]
        [TestCase(1280f, 5)]
        [TestCase(1920f, 3)]
        [TestCase(1920f, 5)]
        public void Show_CentersVisibleSlotsAndNormalizesTypography(
            float panelWidth,
            int candidateCount)
        {
            GameObject panelObject = Create("RewardPanel", typeof(RectTransform));
            RectTransform panelRect = panelObject.GetComponent<RectTransform>();
            panelRect.sizeDelta = new Vector2(panelWidth, 720f);
            RewardPanelPresenter presenter = panelObject.AddComponent<RewardPanelPresenter>();
            RewardSlotView[] slots = new RewardSlotView[5];
            for (int index = 0; index < slots.Length; index++)
            {
                slots[index] = CreateModernSlot(panelObject.transform, index);
            }

            Button skip = CreateButton(panelObject.transform, "Skip");
            Assert.That(presenter.Initialize(slots, skip), Is.True);
            var candidates = new List<RewardCandidate>();
            for (int index = 0; index < candidateCount; index++)
            {
                CardData card = ScriptableObject.CreateInstance<CardData>();
                created.Add(card);
                card.Id = $"card.reward.{index}";
                card.DisplayName = "긴 카드 이름 표시 검증 " + index;
                card.Description = "설명이 카드 경계를 넘어가지 않고 줄바꿈되는지 검증합니다.";
                candidates.Add(RewardCandidate.ForCard(card));
            }

            Assert.That(presenter.Show(candidates, _ => { }, () => { }), Is.True);

            RectTransform first = (RectTransform)slots[0].transform;
            RectTransform last = (RectTransform)slots[candidateCount - 1].transform;
            Assert.That(first.anchoredPosition.x, Is.EqualTo(-last.anchoredPosition.x).Within(0.01f));
            Assert.That(first.rect.xMin, Is.GreaterThanOrEqualTo(-panelWidth * 0.5f + 24f));
            Assert.That(last.rect.xMax, Is.LessThanOrEqualTo(panelWidth * 0.5f - 24f));
            TMP_Text name = slots[0].transform.Find("Name").GetComponent<TMP_Text>();
            TMP_Text description = slots[0].transform
                .Find("DescriptionPanel/Description")
                .GetComponent<TMP_Text>();
            Image artwork = slots[0].transform.Find("Artwork").GetComponent<Image>();
            Assert.That(first.rect.width, Is.EqualTo(224f).Within(0.01f));
            Assert.That(first.rect.height, Is.EqualTo(336f).Within(0.01f));
            Assert.That(name.text, Is.Not.Empty);
            Assert.That(description.text, Is.Not.Empty);
            Assert.That(artwork.preserveAspect, Is.False);
        }

        [Test]
        public void Show_CardRemovalSlotIsNeutralVisibleAndSelectable()
        {
            GameObject panelObject = Create("RewardPanel", typeof(RectTransform));
            RewardPanelPresenter presenter = panelObject.AddComponent<RewardPanelPresenter>();
            RewardSlotView slot = CreateSlot(panelObject.transform, 0);
            Button skip = CreateButton(panelObject.transform, "Skip");
            RewardCandidate selected = default;
            bool selectedCalled = false;
            Assert.That(presenter.Initialize(new[] { slot }, skip), Is.True);

            Assert.That(
                presenter.Show(
                    new[] { RewardCandidate.ForCardRemoval() },
                    candidate =>
                    {
                        selected = candidate;
                        selectedCalled = true;
                    },
                    () => { }),
                Is.True);

            Assert.That(slot.Selectable.interactable, Is.True);
            Assert.That(
                slot.transform.Find("Name").GetComponent<Text>().text,
                Is.EqualTo("카드 제거"));
            Assert.That(
                slot.transform.Find("Description").GetComponent<Text>().text,
                Does.Contain("영구 덱"));
            Assert.That(
                slot.transform.Find("Name").GetComponent<Text>().text,
                Is.Not.EqualTo("???"));
            Image artwork = slot.transform.Find("Artwork").GetComponent<Image>();
            Sprite expectedArtwork =
                Resources.Load<Sprite>("Sprites/Rewards/art_reward_card_removal");
            Assert.That(expectedArtwork, Is.Not.Null);
            Assert.That(artwork.enabled, Is.True);
            Assert.That(artwork.sprite, Is.SameAs(expectedArtwork));
            slot.Selectable.GetComponent<Button>().onClick.Invoke();
            Assert.That(selectedCalled, Is.True);
            Assert.That(selected.Kind, Is.EqualTo(RewardSlotKind.CardRemoval));
        }

        [TestCase(
            "적에게 둔화<sprite name=\"status_slow\">를 1턴 동안 적용합니다.",
            "적에게 둔화를 1턴 동안 적용합니다.")]
        [TestCase(
            "적에게 화상<sprite name=\"status_burn\">을 2 부여합니다.",
            "적에게 화상을 2 부여합니다.")]
        public void Show_CardDescriptionRemovesTmpSpriteTagButKeepsKeyword(
            string sourceDescription,
            string expectedDescription)
        {
            GameObject panelObject = Create("RewardPanel", typeof(RectTransform));
            RewardPanelPresenter presenter = panelObject.AddComponent<RewardPanelPresenter>();
            RewardSlotView slot = CreateSlot(panelObject.transform, 0);
            Button skip = CreateButton(panelObject.transform, "Skip");
            CardData card = ScriptableObject.CreateInstance<CardData>();
            created.Add(card);
            card.Id = "card.reward.status";
            card.DisplayName = "상태 카드";
            card.Description = sourceDescription;

            Assert.That(presenter.Initialize(new[] { slot }, skip), Is.True);
            Assert.That(
                presenter.Show(
                    new[] { RewardCandidate.ForCard(card) },
                    _ => { },
                    () => { }),
                Is.True);

            string actual = slot.transform.Find("Description").GetComponent<Text>().text;
            Assert.That(actual, Is.EqualTo(expectedDescription));
        }

        [Test]
        public void Show_PlainCardDescriptionIsUnchanged()
        {
            const string description = "카드를 1장 뽑습니다. <spriteName>";
            GameObject panelObject = Create("RewardPanel", typeof(RectTransform));
            RewardPanelPresenter presenter = panelObject.AddComponent<RewardPanelPresenter>();
            RewardSlotView slot = CreateSlot(panelObject.transform, 0);
            Button skip = CreateButton(panelObject.transform, "Skip");
            CardData card = ScriptableObject.CreateInstance<CardData>();
            created.Add(card);
            card.Id = "card.reward.plain";
            card.DisplayName = "일반 카드";
            card.Description = description;

            Assert.That(presenter.Initialize(new[] { slot }, skip), Is.True);
            Assert.That(
                presenter.Show(
                    new[] { RewardCandidate.ForCard(card) },
                    _ => { },
                    () => { }),
                Is.True);

            Assert.That(
                slot.transform.Find("Description").GetComponent<Text>().text,
                Is.EqualTo(description));
        }

        [Test]
        public void Bind_ModernSlotRebindingRestoresBadgeAndKeepsSingleListener()
        {
            RewardSlotView slot = CreateModernSlot(null, 0);
            GameObject costBadge = slot.transform.Find("CostBadge").gameObject;
            TMP_Text cost = costBadge.transform.Find("Cost").GetComponent<TMP_Text>();
            TMP_Text name = slot.transform.Find("Name").GetComponent<TMP_Text>();
            TMP_Text description = slot.transform
                .Find("DescriptionPanel/Description")
                .GetComponent<TMP_Text>();
            int firstClickCount = 0;
            int secondClickCount = 0;
            RewardCandidate delivered = default;

            Assert.That(
                slot.Bind(
                    RewardCandidate.ForCardRemoval(),
                    _ => firstClickCount++),
                Is.True);
            Assert.That(costBadge.activeSelf, Is.False);

            CardData card = ScriptableObject.CreateInstance<CardData>();
            created.Add(card);
            card.Id = "card.reward.modern";
            card.DisplayName = "현대 보상 카드";
            card.Cost = 2;
            card.Description = "둔화<sprite name=\"status_slow\">를 부여합니다.";

            Assert.That(
                slot.Bind(
                    RewardCandidate.ForCard(card),
                    candidate =>
                    {
                        secondClickCount++;
                        delivered = candidate;
                    }),
                Is.True);
            Assert.That(costBadge.activeSelf, Is.True);
            Assert.That(cost.text, Is.EqualTo("2"));
            Assert.That(name.text, Is.EqualTo(card.DisplayName));
            Assert.That(description.text, Is.EqualTo("둔화를 부여합니다."));

            slot.Selectable.GetComponent<Button>().onClick.Invoke();
            Assert.That(firstClickCount, Is.Zero);
            Assert.That(secondClickCount, Is.EqualTo(1));
            Assert.That(delivered.Card, Is.SameAs(card));
        }

        [Test]
        public void Bind_ModernSlotRebindingThroughGunUpdatesPresentationAndListener()
        {
            RewardSlotView slot = CreateModernSlot(null, 0);
            GameObject costBadge = slot.transform.Find("CostBadge").gameObject;
            TMP_Text name = slot.transform.Find("Name").GetComponent<TMP_Text>();
            TMP_Text description = slot.transform
                .Find("DescriptionPanel/Description")
                .GetComponent<TMP_Text>();
            Image artwork = slot.transform.Find("Artwork").GetComponent<Image>();
            CardData firstCard = CreateCard("card.reward.first", "첫 카드", 1);
            CardData finalCard = CreateCard("card.reward.final", "마지막 카드", 3);
            WeaponData weapon = ScriptableObject.CreateInstance<WeaponData>();
            created.Add(weapon);
            weapon.Id = StandardWeaponIds.Rifle;
            weapon.DisplayName = "돌격소총";
            weapon.Damage = 12;
            weapon.FireRate = 4f;
            weapon.MagazineCapacity = 30;
            RewardCandidate gunCandidate = RewardCandidate.ForGun(new GunItem(weapon));
            int firstCardClicks = 0;
            int gunClicks = 0;
            int finalCardClicks = 0;

            Assert.That(slot.Bind(RewardCandidate.ForCard(firstCard), _ => firstCardClicks++), Is.True);
            Assert.That(costBadge.activeSelf, Is.True);

            Assert.That(slot.Bind(gunCandidate, _ => gunClicks++), Is.True);
            Assert.That(costBadge.activeSelf, Is.False);
            Assert.That(name.text, Is.EqualTo(weapon.DisplayName));
            Assert.That(description.text, Does.Contain(weapon.Damage.ToString()));
            Assert.That(description.text, Does.Contain(weapon.MagazineCapacity.ToString()));
            Sprite expectedGunArtwork =
                Resources.Load<Sprite>("Sprites/Rewards/art_reward_weapon_ak47");
            Assert.That(expectedGunArtwork, Is.Not.Null);
            Assert.That(artwork.enabled, Is.True);
            Assert.That(artwork.sprite, Is.SameAs(expectedGunArtwork));
            slot.Selectable.GetComponent<Button>().onClick.Invoke();

            Assert.That(slot.Bind(RewardCandidate.ForCard(finalCard), _ => finalCardClicks++), Is.True);
            Assert.That(costBadge.activeSelf, Is.True);
            Assert.That(name.text, Is.EqualTo(finalCard.DisplayName));
            slot.Selectable.GetComponent<Button>().onClick.Invoke();

            Assert.That(firstCardClicks, Is.Zero);
            Assert.That(gunClicks, Is.EqualTo(1));
            Assert.That(finalCardClicks, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator InteractionFeedback_HoverScalesAndPressDarkensCard()
        {
            RewardSlotView slot = CreateModernSlot(null, 0);
            Button button = slot.Selectable.GetComponent<Button>();
            Image targetGraphic = button.targetGraphic as Image;
            UiButtonFeedback feedback = slot.GetComponent<UiButtonFeedback>();
            CardData card = CreateCard("card.reward.feedback", "반응 카드", 1);
            Assert.That(slot.Bind(RewardCandidate.ForCard(card), _ => { }), Is.True);
            Assert.That(feedback, Is.Not.Null);
            Assert.That(targetGraphic, Is.Not.Null);
            Assert.That(button.interactable, Is.True);
            Vector3 baseScale = slot.transform.localScale;
            var pointer = new PointerEventData(null)
            {
                button = PointerEventData.InputButton.Left,
            };

            feedback.OnPointerEnter(pointer);
            button.OnPointerEnter(pointer);
            for (int frame = 0; frame < 5; frame++)
            {
                yield return null;
            }

            Assert.That(slot.transform.localScale.x, Is.GreaterThan(baseScale.x));
            float hoverBrightness = targetGraphic.canvasRenderer.GetColor().grayscale;

            button.OnPointerDown(pointer);
            for (int frame = 0; frame < 5; frame++)
            {
                yield return null;
            }

            Assert.That(
                targetGraphic.canvasRenderer.GetColor().grayscale,
                Is.LessThan(hoverBrightness));

            button.OnPointerUp(pointer);
            button.OnPointerExit(pointer);
            feedback.OnPointerExit(pointer);
            for (int frame = 0;
                 frame < 120
                 && Mathf.Abs(slot.transform.localScale.x - baseScale.x) > 0.005f;
                 frame++)
            {
                yield return null;
            }

            Assert.That(slot.transform.localScale.x, Is.EqualTo(baseScale.x).Within(0.01f));
            Assert.That(
                targetGraphic.canvasRenderer.GetColor().grayscale,
                Is.EqualTo(button.colors.normalColor.grayscale).Within(0.05f));
        }

        private CardData CreateCard(string id, string displayName, int cost)
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            created.Add(card);
            card.Id = id;
            card.DisplayName = displayName;
            card.Cost = cost;
            card.Description = "테스트 설명";
            return card;
        }

        private RewardSlotView CreateSlot(Transform parent, int index)
        {
            GameObject slotObject = Create(
                $"RewardSlot_{index}",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            slotObject.transform.SetParent(parent, false);
            slotObject.GetComponent<RectTransform>().sizeDelta = new Vector2(240f, 340f);
            RewardSlotView view = slotObject.AddComponent<RewardSlotView>();
            Button button = slotObject.GetComponent<Button>();
            button.targetGraphic = slotObject.GetComponent<Image>();
            UiButtonFeedback.Apply(button);
            Assert.That(
                view.Initialize(
                    slotObject.GetComponent<Button>(),
                    CreateChild<Image>(slotObject.transform, "Artwork"),
                    CreateChild<Text>(slotObject.transform, "Cost"),
                    CreateChild<Text>(slotObject.transform, "Name"),
                    CreateChild<Text>(slotObject.transform, "Description"),
                    CreateChild<Text>(slotObject.transform, "Type")),
                Is.True);
            return view;
        }

        private RewardSlotView CreateModernSlot(Transform parent, int index)
        {
            GameObject slotObject = Create(
                $"RewardSlot_{index}",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            if (parent != null)
            {
                slotObject.transform.SetParent(parent, false);
            }

            slotObject.GetComponent<RectTransform>().sizeDelta = new Vector2(224f, 336f);
            Image artwork = CreateChild<Image>(slotObject.transform, "Artwork");
            GameObject costBadge = Create(
                "CostBadge",
                typeof(RectTransform),
                typeof(Image));
            costBadge.transform.SetParent(slotObject.transform, false);
            TMP_Text cost = CreateChild<TextMeshProUGUI>(costBadge.transform, "Cost");
            TMP_Text slotName = CreateChild<TextMeshProUGUI>(slotObject.transform, "Name");
            GameObject descriptionPanel = Create(
                "DescriptionPanel",
                typeof(RectTransform),
                typeof(Image));
            descriptionPanel.transform.SetParent(slotObject.transform, false);
            TMP_Text description = CreateChild<TextMeshProUGUI>(
                descriptionPanel.transform,
                "Description");
            RewardSlotView view = slotObject.AddComponent<RewardSlotView>();
            Button button = slotObject.GetComponent<Button>();
            button.targetGraphic = slotObject.GetComponent<Image>();
            UiButtonFeedback.Apply(button);
            Assert.That(
                view.InitializeModern(
                    button,
                    artwork,
                    cost,
                    slotName,
                    description,
                    costBadge),
                Is.True);
            return view;
        }

        private Button CreateButton(Transform parent, string name)
        {
            GameObject target = Create(name, typeof(RectTransform), typeof(Image), typeof(Button));
            target.transform.SetParent(parent, false);
            return target.GetComponent<Button>();
        }

        private T CreateChild<T>(Transform parent, string name) where T : Component
        {
            GameObject target = Create(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(T));
            target.transform.SetParent(parent, false);
            return target.GetComponent<T>();
        }

        private GameObject Create(string name, params System.Type[] components)
        {
            var target = new GameObject(name, components);
            created.Add(target);
            return target;
        }
    }
}
