using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game.Cards;
using Game.UI.Rewards;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class CardRemovalPanelPresenterTests
    {
        private readonly List<UnityEngine.Object> created =
            new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = created.Count - 1; index >= 0; index--)
            {
                UnityEngine.Object.DestroyImmediate(created[index]);
            }

            created.Clear();
        }

        [Test]
        public void Show_PreservesDuplicateRowsStableIndexesAndInformationHierarchy()
        {
            CardRemovalPanelPresenter presenter = CreatePresenter(6, out Harness ui);
            CardData slot = CreateSlotCard();
            CardData duplicate = CreateCard(
                "card.duplicate",
                "중복 카드",
                "중복이어도 각각 제거할 수 있습니다.",
                2,
                CardType.Utility);
            CardData[] deck = { slot, duplicate, duplicate };
            PermanentDeckRemovalEvaluation[] entries = Evaluate(deck);
            int confirmedIndex = -1;
            CardData confirmedCard = null;

            Assert.That(
                presenter.Show(
                    entries,
                    (index, card) =>
                    {
                        confirmedIndex = index;
                        confirmedCard = card;
                    },
                    () => { }),
                Is.True);

            Assert.That(ui.Rows[1].Index, Is.EqualTo(1));
            Assert.That(ui.Rows[2].Index, Is.EqualTo(2));
            Assert.That(ui.Rows[1].Card, Is.SameAs(duplicate));
            Assert.That(ui.Rows[2].Card, Is.SameAs(duplicate));
            Assert.That(ChildText(ui.Rows[1], "Name").text, Is.EqualTo("중복 카드"));
            Assert.That(ChildText(ui.Rows[1], "Cost").text, Is.EqualTo("2"));
            Assert.That(
                ChildText(ui.Rows[1], "Description").text,
                Is.EqualTo("중복이어도 각각 제거할 수 있습니다."));
            Assert.That(ui.Rows[1].DisplayedArtwork, Is.Not.Null);

            ui.Rows[2].Selectable.GetComponent<Button>().onClick.Invoke();
            Assert.That(
                ui.ConfirmationText.text,
                Does.Contain("중복 카드").And.Contain("영구 제거"));
            ui.Confirm.onClick.Invoke();
            ui.Confirm.onClick.Invoke();

            Assert.That(confirmedIndex, Is.EqualTo(2));
            Assert.That(confirmedCard, Is.SameAs(duplicate));
        }

        [Test]
        public void Show_DisablesLastBasicAttackSlotWithVisibleReason()
        {
            CardRemovalPanelPresenter presenter = CreatePresenter(4, out Harness ui);
            CardData[] deck =
            {
                CreateSlotCard(),
                CreateCard("card.other", "다른 카드", "효과", 1, CardType.Attack)
            };

            Assert.That(presenter.Show(Evaluate(deck), (_, __) => { }, () => { }), Is.True);

            Assert.That(ui.Rows[0].Card, Is.SameAs(deck[0]));
            Assert.That(ui.Rows[0].IsEligible, Is.False);
            Assert.That(ui.Rows[0].Selectable.interactable, Is.False);
            Assert.That(
                ChildText(ui.Rows[0], "DisabledReason").text,
                Does.Contain("기본 공격 슬롯").And.Contain("최소 1장"));
        }

        [Test]
        public void Show_BasicAttackSlotUsesHandgunArtworkAsset()
        {
            CardRemovalPanelPresenter presenter = CreatePresenter(2, out Harness ui);
            CardData slot = AssetDatabase.LoadAssetAtPath<CardData>(
                "Assets/ScriptableObjects/Cards/"
                + BasicAttackCardCatalog.SlotCardId
                + ".asset");
            CardData handgun = AssetDatabase.LoadAssetAtPath<CardData>(
                "Assets/ScriptableObjects/Cards/"
                + BasicAttackCardCatalog.HandgunCardId
                + ".asset");
            Assert.That(slot, Is.Not.Null);
            Assert.That(handgun, Is.Not.Null);
            Assert.That(handgun.Artwork, Is.Not.Null);

            Assert.That(
                presenter.Show(
                    Evaluate(new[] { slot }),
                    (_, __) => { },
                    () => { }),
                Is.True);

            Assert.That(ui.Rows[0].DisplayedArtwork, Is.Not.Null);
            Assert.That(
                AssetDatabase.GetAssetPath(ui.Rows[0].DisplayedArtwork),
                Is.EqualTo(AssetDatabase.GetAssetPath(handgun.Artwork)));
        }

        [Test]
        public void Cancel_FromSelectionAndConfirmation_UsesOriginalCancellationCallback()
        {
            CardRemovalPanelPresenter presenter = CreatePresenter(4, out Harness ui);
            CardData[] deck =
            {
                CreateSlotCard(),
                CreateCard("card.remove", "제거 대상", "효과", 1, CardType.Attack)
            };
            int cancelled = 0;
            Assert.That(
                presenter.Show(Evaluate(deck), (_, __) => { }, () => cancelled++),
                Is.True);
            ui.SelectionCancel.onClick.Invoke();
            ui.SelectionCancel.onClick.Invoke();
            Assert.That(cancelled, Is.EqualTo(1));

            Assert.That(
                presenter.Show(Evaluate(deck), (_, __) => { }, () => cancelled++),
                Is.True);
            ui.Rows[1].Selectable.GetComponent<Button>().onClick.Invoke();
            ui.ConfirmationCancel.onClick.Invoke();
            ui.ConfirmationCancel.onClick.Invoke();
            Assert.That(cancelled, Is.EqualTo(2));
        }

        [Test]
        public void Show_WithConfirmationCallback_NotifiesOncePerDisplayedSelection()
        {
            CardRemovalPanelPresenter presenter = CreatePresenter(4, out Harness ui);
            CardData[] deck =
            {
                CreateSlotCard(),
                CreateCard("card.notify", "확인 진입 대상", "효과", 1, CardType.Utility)
            };
            int confirmationStarted = 0;
            int confirmed = 0;
            int cancelled = 0;
            Action onConfirmationStarted = () =>
            {
                Assert.That(ui.SelectionPanel.activeSelf, Is.False);
                Assert.That(ui.ConfirmationPanel.activeSelf, Is.True);
                confirmationStarted++;
            };

            Assert.That(
                presenter.Show(
                    Evaluate(deck),
                    (_, __) => confirmed++,
                    () => cancelled++,
                    onConfirmationStarted),
                Is.True);
            ui.Rows[1].Selectable.GetComponent<Button>().onClick.Invoke();
            ui.Rows[1].Selectable.GetComponent<Button>().onClick.Invoke();
            Assert.That(confirmationStarted, Is.EqualTo(1));
            ui.ConfirmationCancel.onClick.Invoke();
            ui.ConfirmationCancel.onClick.Invoke();
            Assert.That(cancelled, Is.EqualTo(1));
            Assert.That(confirmationStarted, Is.EqualTo(1));

            Assert.That(
                presenter.Show(
                    Evaluate(deck),
                    (_, __) => confirmed++,
                    () => cancelled++,
                    onConfirmationStarted),
                Is.True);
            ui.Rows[1].Selectable.GetComponent<Button>().onClick.Invoke();
            Assert.That(confirmationStarted, Is.EqualTo(2));
            ui.Confirm.onClick.Invoke();
            ui.Confirm.onClick.Invoke();
            Assert.That(confirmed, Is.EqualTo(1));
            Assert.That(confirmationStarted, Is.EqualTo(2));
        }

        [Test]
        public void Focus_WaitsForNavigationAndIsConfinedToActiveOverlay()
        {
            GameObject eventSystemObject = Create("EventSystem", typeof(EventSystem));
            var outside = Create("Outside", typeof(RectTransform), typeof(Button));
            CardRemovalPanelPresenter presenter = CreatePresenter(4, out Harness ui);
            CardData[] deck =
            {
                CreateSlotCard(),
                CreateCard("card.first", "첫 대상", "효과", 1, CardType.Attack),
                CreateCard("card.second", "둘째 대상", "효과", 1, CardType.Defense)
            };

            Assert.That(presenter.Show(Evaluate(deck), (_, __) => { }, () => { }), Is.True);
            Assert.That(
                eventSystemObject.GetComponent<EventSystem>().currentSelectedGameObject,
                Is.Null);
            Assert.That(
                ui.Rows[1].Selectable.navigation.selectOnRight,
                Is.SameAs(ui.Rows[2].Selectable));

            EventSystem.current.SetSelectedGameObject(outside);
            InvokePrivate(presenter, "EnsureFocusInsideActivePanel");
            Assert.That(
                EventSystem.current.currentSelectedGameObject,
                Is.SameAs(ui.Rows[1].Selectable.gameObject));
        }

        [Test]
        public void EntryFocus_TogglesBorderWithoutTintingCardContent()
        {
            CardRemovalPanelPresenter presenter = CreatePresenter(4, out Harness ui);
            CardData[] deck =
            {
                CreateSlotCard(),
                CreateSlotCard(),
                CreateCard("card.focus", "포커스 대상", "효과", 1, CardType.Utility)
            };
            Assert.That(
                presenter.Show(Evaluate(deck), (_, __) => { }, () => { }),
                Is.True);

            CardRemovalEntryView entry = ui.Rows[2];
            GameObject focusFrame = entry.transform
                .Find("RemovalFocusFrame")
                .gameObject;
            Image background = entry.GetComponent<Image>();
            Image artwork = entry.transform.Find("Artwork").GetComponent<Image>();
            Color backgroundColor = background.color;
            Color artworkColor = artwork.color;

            entry.OnPointerEnter(null);
            Assert.That(focusFrame.activeSelf, Is.True);
            Assert.That(background.color, Is.EqualTo(backgroundColor));
            Assert.That(artwork.color, Is.EqualTo(artworkColor));

            entry.OnSelect(null);
            entry.OnPointerExit(null);
            Assert.That(focusFrame.activeSelf, Is.True);
            entry.OnDeselect(null);
            Assert.That(focusFrame.activeSelf, Is.False);

            CardRemovalPanelPresenter lastSlotPresenter =
                CreatePresenter(2, out Harness lastSlotUi);
            Assert.That(
                lastSlotPresenter.Show(
                    Evaluate(new[] { CreateSlotCard() }),
                    (_, __) => { },
                    () => { }),
                Is.True);
            lastSlotUi.Rows[0].OnPointerEnter(null);
            Assert.That(
                lastSlotUi.Rows[0].transform.Find("RemovalFocusFrame").gameObject.activeSelf,
                Is.False);
        }

        [Test]
        public void Show_ExpandsRowsBeyondAuthoredCapacity_AndKeepsStableIndex()
        {
            CardRemovalPanelPresenter presenter = CreatePresenter(2, out Harness ui);
            var deck = new List<CardData> { CreateSlotCard() };
            for (int index = 1; index < 25; index++)
            {
                deck.Add(CreateCard(
                    "card.dynamic." + index,
                    "동적 카드 " + index,
                    "효과",
                    1,
                    CardType.Utility));
            }

            int confirmedIndex = -1;
            CardData confirmedCard = null;
            Assert.That(
                presenter.Show(
                    Evaluate(deck),
                    (index, card) =>
                    {
                        confirmedIndex = index;
                        confirmedCard = card;
                    },
                    () => { }),
                Is.True);

            CardRemovalEntryView[] rows =
                ui.Content.GetComponentsInChildren<CardRemovalEntryView>(true);
            Assert.That(rows, Has.Length.EqualTo(25));
            CardRemovalEntryView last = Array.Find(rows, row => row.Index == 24);
            Assert.That(last, Is.Not.Null);
            last.Selectable.GetComponent<Button>().onClick.Invoke();
            ui.Confirm.onClick.Invoke();

            Assert.That(confirmedIndex, Is.EqualTo(24));
            Assert.That(confirmedCard, Is.SameAs(deck[24]));
        }

        [Test]
        public void FocusedEntry_BelowViewport_AutoScrollsIntoView()
        {
            Create("EventSystem", typeof(EventSystem));
            CardRemovalPanelPresenter presenter = CreatePresenter(12, out Harness ui);
            var deck = new List<CardData> { CreateSlotCard() };
            for (int index = 0; index < 10; index++)
            {
                deck.Add(CreateCard(
                    "card.focus." + index,
                    "포커스 대상 " + index,
                    "효과",
                    1,
                    CardType.Utility));
            }

            Assert.That(
                presenter.Show(Evaluate(deck), (_, __) => { }, () => { }),
                Is.True);
            Canvas.ForceUpdateCanvases();
            ui.Scroll.verticalNormalizedPosition = 1f;
            EventSystem.current.SetSelectedGameObject(ui.Rows[10].Selectable.gameObject);

            InvokePrivate(presenter, "Update");

            Assert.That(ui.Scroll.verticalNormalizedPosition, Is.LessThan(1f));
        }

        [UnityTest]
        public IEnumerator InputSystemSubmit_AdvancesOneStageAtATimeWhileEscapeCancels()
        {
            GameObject eventSystemObject = Create(
                "EventSystem",
                typeof(EventSystem),
                typeof(InputSystemUIInputModule));
            InputSystemUIInputModule inputModule =
                eventSystemObject.GetComponent<InputSystemUIInputModule>();
            inputModule.AssignDefaultActions();
            CardRemovalPanelPresenter presenter = CreatePresenter(4, out Harness ui);
            CardData[] deck =
            {
                CreateSlotCard(),
                CreateCard("card.keyboard", "키보드 대상", "효과", 1, CardType.Utility)
            };
            int confirmed = 0;
            int cancelled = 0;
            Keyboard keyboard = null;
            try
            {
                keyboard = InputSystem.AddDevice<Keyboard>();
                keyboard.MakeCurrent();
                yield return null;
                Assert.That(
                    presenter.Show(
                        Evaluate(deck),
                        (_, __) => confirmed++,
                        () => cancelled++),
                    Is.True);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.Null);

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
                yield return null;
                Assert.That(ui.ConfirmationPanel.activeSelf, Is.False);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.DownArrow));
                yield return null;
                Assert.That(
                    EventSystem.current.currentSelectedGameObject,
                    Is.SameAs(ui.Rows[1].Selectable.gameObject));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
                yield return null;
                Assert.That(ui.ConfirmationPanel.activeSelf, Is.True);
                Assert.That(ui.ConfirmationText.text, Does.Contain("키보드 대상"));
                Assert.That(confirmed, Is.Zero);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
                yield return null;
                Assert.That(confirmed, Is.EqualTo(1));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;

                Assert.That(
                    presenter.Show(
                        Evaluate(deck),
                        (_, __) => confirmed++,
                        () => cancelled++),
                    Is.True);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                Assert.That(cancelled, Is.EqualTo(1));
            }
            finally
            {
                if (keyboard != null && keyboard.added)
                {
                    InputSystem.RemoveDevice(keyboard);
                }
            }
        }

        [UnityTest]
        public IEnumerator InputSystemGamepadCancel_UsesTheSameCancellationPath()
        {
            GameObject eventSystemObject = Create(
                "EventSystem",
                typeof(EventSystem),
                typeof(InputSystemUIInputModule));
            eventSystemObject.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            CardRemovalPanelPresenter presenter = CreatePresenter(2, out _);
            CardData[] deck =
            {
                CreateSlotCard(),
                CreateCard("card.gamepad", "게임패드 대상", "효과", 1, CardType.Utility)
            };
            int cancelled = 0;
            Gamepad gamepad = null;
            try
            {
                gamepad = InputSystem.AddDevice<Gamepad>();
                gamepad.MakeCurrent();
                yield return null;
                Assert.That(
                    presenter.Show(Evaluate(deck), (_, __) => { }, () => cancelled++),
                    Is.True);

                InputSystem.QueueStateEvent(
                    gamepad,
                    new GamepadState().WithButton(GamepadButton.B));
                yield return null;
                InputSystem.QueueStateEvent(gamepad, new GamepadState());
                yield return null;

                Assert.That(cancelled, Is.EqualTo(1));
            }
            finally
            {
                if (gamepad != null && gamepad.added)
                {
                    InputSystem.RemoveDevice(gamepad);
                }
            }
        }

        [Test]
        public void ProductionPrefab_OpensAndDrivesSerializedRemovalControls()
        {
            const string prefabPath = "Assets/Prefabs/UI/CardRemovalOverlay.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.That(prefab, Is.Not.Null);
            Create("EventSystem", typeof(EventSystem));
            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            created.Add(instance);
            CardRemovalPanelPresenter presenter =
                instance.GetComponent<CardRemovalPanelPresenter>();
            Assert.That(presenter, Is.Not.Null);

            CardData[] deck =
            {
                CreateSlotCard(),
                CreateCard("card.production", "실제 Prefab 카드", "효과", 1, CardType.Utility)
            };
            int confirmedIndex = -1;
            CardData confirmedCard = null;
            int cancelled = 0;
            Assert.That(
                presenter.Show(
                    Evaluate(deck),
                    (index, card) =>
                    {
                        confirmedIndex = index;
                        confirmedCard = card;
                    },
                    () => cancelled++),
                Is.True);

            CardRemovalEntryView removable = Array.Find(
                instance.GetComponentsInChildren<CardRemovalEntryView>(true),
                row => row.Index == 1);
            Assert.That(removable, Is.Not.Null);
            removable.Selectable.GetComponent<Button>().onClick.Invoke();
            Button confirm = ReadPrivateField<Button>(presenter, "_confirmButton");
            confirm.onClick.Invoke();
            Assert.That(confirmedIndex, Is.EqualTo(1));
            Assert.That(confirmedCard, Is.SameAs(deck[1]));

            Assert.That(
                presenter.Show(Evaluate(deck), (_, __) => { }, () => cancelled++),
                Is.True);
            ReadPrivateField<Button>(presenter, "_selectionCancelButton")
                .onClick.Invoke();
            Assert.That(cancelled, Is.EqualTo(1));
            presenter.ShowFailure("카드 상태가 변경되었습니다. 다시 선택해 주세요.");
            Assert.That(
                ReadPrivateField<GameObject>(presenter, "_failureBanner").activeSelf,
                Is.True);
        }

        [Test]
        public void ShowFailure_CanDisplayBannerWithoutReopeningBlockingOverlay()
        {
            CardRemovalPanelPresenter presenter = CreatePresenter(4, out Harness ui);
            presenter.Hide();

            presenter.ShowFailure("카드 상태가 변경되었습니다. 다시 선택해 주세요.");

            Assert.That(presenter.gameObject.activeSelf, Is.True);
            Assert.That(ui.SelectionPanel.activeSelf, Is.False);
            Assert.That(ui.ConfirmationPanel.activeSelf, Is.False);
            Assert.That(ui.FailureBanner.activeSelf, Is.True);
            Assert.That(ui.FailureText.text, Does.Contain("다시 선택"));
            Assert.That(ui.FailureText.text, Does.Not.Contain("card."));

            presenter.ShowFailure("card.internal_id transaction mismatch");
            Assert.That(ui.FailureText.text, Does.Not.Contain("card.internal_id"));
            Assert.That(ui.FailureText.text, Does.Contain("다시 시도"));
        }

        [TestCase(1280f, 720f)]
        [TestCase(1920f, 1080f)]
        public void Show_UsesScrollableResponsiveCardGrid(float width, float height)
        {
            CardRemovalPanelPresenter presenter = CreatePresenter(12, out Harness ui);
            ((RectTransform)presenter.transform).sizeDelta = new Vector2(width, height);
            ui.Scroll.viewport.sizeDelta = new Vector2(width * 0.8f, height * 0.72f);
            var deck = new List<CardData> { CreateSlotCard() };
            for (int index = 0; index < 10; index++)
            {
                deck.Add(CreateCard(
                    "card." + index,
                    "긴 카드 이름 표시 검증 " + index,
                    "긴 비활성 사유와 카드 설명이 행 경계를 넘지 않고 표시되는지 검증합니다.",
                    1,
                    CardType.Utility));
            }

            Assert.That(
                presenter.Show(Evaluate(deck), (_, __) => { }, () => { }),
                Is.True);

            RectTransform first = (RectTransform)ui.Rows[0].transform;
            RectTransform last = (RectTransform)ui.Rows[9].transform;
            Assert.That(first.anchorMin.x, Is.EqualTo(0f));
            Assert.That(first.anchorMax.x, Is.EqualTo(0f));
            Assert.That(first.rect.width, Is.EqualTo(224f).Within(0.01f));
            Assert.That(first.rect.height, Is.EqualTo(336f).Within(0.01f));
            Assert.That(
                ReadPrivateValue<int>(presenter, "_columnCount"),
                Is.EqualTo(width <= 1280f ? 4 : 6));
            Assert.That(last.anchoredPosition.y, Is.LessThan(first.anchoredPosition.y));
            Assert.That(ui.Scroll.vertical, Is.True);
            Assert.That(ui.Content.rect.height, Is.GreaterThanOrEqualTo(ui.Scroll.viewport.rect.height));
        }

        private CardRemovalPanelPresenter CreatePresenter(
            int rowCapacity,
            out Harness ui)
        {
            GameObject root = Create("CardRemovalOverlay", typeof(RectTransform));
            ((RectTransform)root.transform).sizeDelta = new Vector2(1280f, 720f);
            CardRemovalPanelPresenter presenter =
                root.AddComponent<CardRemovalPanelPresenter>();
            GameObject selection = CreateChild(root.transform, "SelectionPanel");
            GameObject viewportObject = CreateChild(selection.transform, "Viewport");
            var viewport = (RectTransform)viewportObject.transform;
            viewport.sizeDelta = new Vector2(1000f, 520f);
            GameObject contentObject = CreateChild(viewport, "Content");
            var content = (RectTransform)contentObject.transform;
            var scroll = selection.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            var rows = new CardRemovalEntryView[rowCapacity];
            for (int index = 0; index < rows.Length; index++)
            {
                rows[index] = CreateRow(content, index);
            }

            Button selectionCancel = CreateButton(selection.transform, "SelectionCancel");
            GameObject confirmation = CreateChild(root.transform, "ConfirmationPanel");
            Text confirmationText = CreateText(confirmation.transform, "ConfirmationText");
            Button confirm = CreateButton(confirmation.transform, "Confirm");
            Button confirmationCancel = CreateButton(confirmation.transform, "ConfirmationCancel");
            GameObject failureBanner = CreateChild(root.transform, "FailureBanner");
            Text failureText = CreateText(failureBanner.transform, "FailureText");
            Assert.That(
                presenter.Initialize(
                    selection,
                    scroll,
                    content,
                    rows,
                    selectionCancel,
                    confirmation,
                    confirmationText,
                    confirm,
                    confirmationCancel,
                    failureBanner,
                    failureText),
                Is.True);
            ui = new Harness(
                selection,
                scroll,
                content,
                rows,
                selectionCancel,
                confirmation,
                confirmationText,
                confirm,
                confirmationCancel,
                failureBanner,
                failureText);
            return presenter;
        }

        private CardRemovalEntryView CreateRow(Transform parent, int index)
        {
            GameObject row = Create(
                "Entry_" + index,
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            row.transform.SetParent(parent, false);
            Button rowButton = row.GetComponent<Button>();
            rowButton.transition = Selectable.Transition.None;
            rowButton.targetGraphic = row.GetComponent<Image>();
            CardRemovalEntryView view = row.AddComponent<CardRemovalEntryView>();
            Image artwork = CreateImage(row.transform, "Artwork");
            GameObject disabledOverlay = CreateChild(row.transform, "RemovalDisabledOverlay");
            TMP_Text disabledReason = CreateTmpText(
                disabledOverlay.transform,
                "DisabledReason");
            GameObject focusFrame = CreateChild(row.transform, "RemovalFocusFrame");
            Assert.That(
                view.Initialize(
                    rowButton,
                    artwork,
                    CreateTmpText(row.transform, "Name"),
                    CreateTmpText(row.transform, "Cost"),
                    CreateTmpText(row.transform, "Description"),
                    disabledOverlay,
                    disabledReason,
                    focusFrame,
                    CreateSprite()),
                Is.True);
            return view;
        }

        private static PermanentDeckRemovalEvaluation[] Evaluate(
            IReadOnlyList<CardData> deck)
        {
            var entries = new PermanentDeckRemovalEvaluation[deck.Count];
            for (int index = 0; index < entries.Length; index++)
            {
                entries[index] = PermanentDeckRemovalPolicy.Evaluate(deck, index);
            }

            return entries;
        }

        private CardData CreateSlotCard()
        {
            CardData card = ScriptableObject.CreateInstance<CardData>();
            created.Add(card);
            card.Id = BasicAttackCardCatalog.SlotCardId;
            card.DisplayName = "기본 공격 슬롯";
            card.Description = "장착 무기에 따라 기본 공격으로 변환됩니다.";
            card.Cost = 0;
            card.CardType = CardType.Slot;
            card.TargetType = CardTargetType.Self;
            card.Effects = Array.Empty<CardEffectData>();
            card.Tags = Array.Empty<string>();
            return card;
        }

        private CardData CreateCard(
            string id,
            string name,
            string description,
            int cost,
            CardType type)
        {
            var effect = ScriptableObject.CreateInstance<CardEffectData>();
            created.Add(effect);
            effect.EffectType = type == CardType.Defense
                ? CardEffectType.GainBlock
                : CardEffectType.Draw;
            effect.TargetRule = CardTargetRule.Self;
            effect.BaseValue = 1;
            effect.StackCount = 1;
            var card = ScriptableObject.CreateInstance<CardData>();
            created.Add(card);
            card.Id = id;
            card.DisplayName = name;
            card.Description = description;
            card.Cost = cost;
            card.CardType = type;
            card.TargetType = CardTargetType.Self;
            card.Effects = new[] { effect };
            card.Tags = Array.Empty<string>();
            return card;
        }

        private Text CreateText(Transform parent, string name)
        {
            GameObject target = Create(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Text));
            target.transform.SetParent(parent, false);
            return target.GetComponent<Text>();
        }

        private TMP_Text CreateTmpText(Transform parent, string name)
        {
            GameObject target = Create(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            target.transform.SetParent(parent, false);
            return target.GetComponent<TMP_Text>();
        }

        private Image CreateImage(Transform parent, string name)
        {
            GameObject target = Create(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            target.transform.SetParent(parent, false);
            return target.GetComponent<Image>();
        }

        private Sprite CreateSprite()
        {
            var texture = new Texture2D(2, 2);
            created.Add(texture);
            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, 2f, 2f),
                new Vector2(0.5f, 0.5f));
            created.Add(sprite);
            return sprite;
        }

        private Button CreateButton(Transform parent, string name)
        {
            GameObject target = Create(
                name,
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            target.transform.SetParent(parent, false);
            return target.GetComponent<Button>();
        }

        private GameObject CreateChild(Transform parent, string name)
        {
            GameObject target = Create(name, typeof(RectTransform));
            target.transform.SetParent(parent, false);
            return target;
        }

        private GameObject Create(string name, params Type[] components)
        {
            var target = new GameObject(name, components);
            created.Add(target);
            return target;
        }

        private static TMP_Text ChildText(Component component, string name)
        {
            TMP_Text direct = component.transform.Find(name)?.GetComponent<TMP_Text>();
            if (direct != null)
            {
                return direct;
            }

            return Array.Find(
                component.GetComponentsInChildren<TMP_Text>(true),
                text => text.name == name);
        }

        private static void InvokePrivate(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, methodName);
            method.Invoke(target, null);
        }

        private static T ReadPrivateField<T>(object target, string fieldName)
            where T : class
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            return field.GetValue(target) as T;
        }

        private static T ReadPrivateValue<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            return (T)field.GetValue(target);
        }

        private readonly struct Harness
        {
            public Harness(
                GameObject selectionPanel,
                ScrollRect scroll,
                RectTransform content,
                CardRemovalEntryView[] rows,
                Button selectionCancel,
                GameObject confirmationPanel,
                Text confirmationText,
                Button confirm,
                Button confirmationCancel,
                GameObject failureBanner,
                Text failureText)
            {
                SelectionPanel = selectionPanel;
                Scroll = scroll;
                Content = content;
                Rows = rows;
                SelectionCancel = selectionCancel;
                ConfirmationPanel = confirmationPanel;
                ConfirmationText = confirmationText;
                Confirm = confirm;
                ConfirmationCancel = confirmationCancel;
                FailureBanner = failureBanner;
                FailureText = failureText;
            }

            public GameObject SelectionPanel { get; }
            public ScrollRect Scroll { get; }
            public RectTransform Content { get; }
            public CardRemovalEntryView[] Rows { get; }
            public Button SelectionCancel { get; }
            public GameObject ConfirmationPanel { get; }
            public Text ConfirmationText { get; }
            public Button Confirm { get; }
            public Button ConfirmationCancel { get; }
            public GameObject FailureBanner { get; }
            public Text FailureText { get; }
        }
    }
}
