using System.Collections.Generic;
using Game.Cards;
using Game.Rewards;
using Game.UI.Rewards;
using NUnit.Framework;
using UnityEngine;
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
                slots[index] = CreateSlot(panelObject.transform, index);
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
            Text name = slots[0].transform.Find("Name").GetComponent<Text>();
            Text description = slots[0].transform.Find("Description").GetComponent<Text>();
            Image artwork = slots[0].transform.Find("Artwork").GetComponent<Image>();
            Assert.That(name.horizontalOverflow, Is.EqualTo(HorizontalWrapMode.Wrap));
            Assert.That(name.resizeTextMinSize, Is.EqualTo(16));
            Assert.That(description.resizeTextMinSize, Is.EqualTo(12));
            Assert.That(artwork.preserveAspect, Is.True);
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
            slot.Selectable.GetComponent<Button>().onClick.Invoke();
            Assert.That(selectedCalled, Is.True);
            Assert.That(selected.Kind, Is.EqualTo(RewardSlotKind.CardRemoval));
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
