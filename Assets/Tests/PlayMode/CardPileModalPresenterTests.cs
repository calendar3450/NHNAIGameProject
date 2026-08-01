using System.Collections.Generic;
using Game.Cards;
using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class CardPileModalPresenterTests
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

        [Test]
        public void Open_EmptySnapshot_ShowsEmptyStateAndResetsScroll()
        {
            Fixture fixture = CreateFixture();
            fixture.Scroll.verticalNormalizedPosition = 0.25f;
            fixture.Scroll.velocity = new Vector2(0f, -300f);

            fixture.Presenter.Open(
                new CardPileSnapshot(
                    CardPileKind.Draw,
                    new List<CardPileEntry>(),
                    0),
                null);

            Assert.That(fixture.EmptyState.activeSelf, Is.True);
            Assert.That(fixture.Scroll.velocity, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void Reopen_AfterScrolling_AlwaysReturnsToTop()
        {
            Fixture fixture = CreateFixture();
            var entries = new List<CardPileEntry>();
            for (int index = 0; index < 14; index++)
            {
                CardData card = ScriptableObject.CreateInstance<CardData>();
                created.Add(card);
                card.Id = $"card.{index}";
                card.DisplayName = $"카드 {index}";
                entries.Add(new CardPileEntry(card, 1));
            }

            var snapshot = new CardPileSnapshot(CardPileKind.Draw, entries, 14);
            fixture.Presenter.Open(snapshot, null);
            fixture.Scroll.verticalNormalizedPosition = 0f;
            fixture.Presenter.Close();
            fixture.Presenter.Open(snapshot, null);

            Assert.That(fixture.EmptyState.activeSelf, Is.False);
            Assert.That(fixture.Scroll.verticalNormalizedPosition, Is.EqualTo(1f));
            Assert.That(fixture.Content.childCount, Is.EqualTo(15));
        }

        private Fixture CreateFixture()
        {
            GameObject root = Create("Root", typeof(RectTransform), typeof(Canvas));
            GameObject modal = Create("Modal", typeof(RectTransform));
            modal.transform.SetParent(root.transform, false);
            modal.GetComponent<RectTransform>().sizeDelta = new Vector2(650f, 590f);
            GameObject viewport = Create(
                "Viewport",
                typeof(RectTransform),
                typeof(Image),
                typeof(RectMask2D));
            viewport.transform.SetParent(modal.transform, false);
            viewport.GetComponent<RectTransform>().sizeDelta =
                new Vector2(620f, 560f);
            GameObject contentObject = Create(
                "Content",
                typeof(RectTransform),
                typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter));
            contentObject.transform.SetParent(viewport.transform, false);
            RectTransform content = contentObject.GetComponent<RectTransform>();
            contentObject.GetComponent<ContentSizeFitter>().verticalFit =
                ContentSizeFitter.FitMode.PreferredSize;
            ScrollRect scroll = modal.AddComponent<ScrollRect>();
            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;

            GameObject templateObject = Create(
                "EntryTemplate",
                typeof(RectTransform),
                typeof(LayoutElement),
                typeof(CardPileModalEntryView));
            templateObject.transform.SetParent(content, false);
            templateObject.GetComponent<RectTransform>().sizeDelta =
                new Vector2(620f, 112f);
            templateObject.GetComponent<LayoutElement>().preferredHeight = 112f;
            templateObject.SetActive(false);

            GameObject empty = Create("EmptyState", typeof(RectTransform));
            empty.transform.SetParent(viewport.transform, false);
            Button close = Create("Close", typeof(RectTransform), typeof(Image), typeof(Button))
                .GetComponent<Button>();
            close.transform.SetParent(modal.transform, false);
            CardPileModalPresenter presenter = root.AddComponent<CardPileModalPresenter>();
            Assert.That(
                presenter.Initialize(
                    modal,
                    content,
                    templateObject.GetComponent<CardPileModalEntryView>(),
                    close,
                    null,
                    null,
                    scroll,
                    empty),
                Is.True);

            return new Fixture(presenter, scroll, content, empty);
        }

        private GameObject Create(string name, params System.Type[] components)
        {
            var gameObject = new GameObject(name, components);
            created.Add(gameObject);
            return gameObject;
        }

        private readonly struct Fixture
        {
            public Fixture(
                CardPileModalPresenter presenter,
                ScrollRect scroll,
                RectTransform content,
                GameObject emptyState)
            {
                Presenter = presenter;
                Scroll = scroll;
                Content = content;
                EmptyState = emptyState;
            }

            public CardPileModalPresenter Presenter { get; }
            public ScrollRect Scroll { get; }
            public RectTransform Content { get; }
            public GameObject EmptyState { get; }
        }
    }
}
