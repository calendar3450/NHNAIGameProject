using System.Collections;
using System.Reflection;
using Game.GameFlow;
using Game.GameFlow.ProceduralLevel;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class FloorTransitionPresenterPlayModeTests
    {
        private GameObject _root;
        private FloorTransitionPresenter _presenter;
        private CanvasGroup _travel;
        private CanvasGroup _title;
        private TMP_Text _titleText;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _root = new GameObject("FloorTransitionPresenterTest");
            _root.SetActive(false);
            _travel = CreateGroup("Travel");
            _title = CreateGroup("Title");
            _titleText = new GameObject("TitleText").AddComponent<TextMeshProUGUI>();
            _titleText.transform.SetParent(_root.transform, false);
            _presenter = _root.AddComponent<FloorTransitionPresenter>();
            SetField("_travelGroup", _travel);
            SetField("_floorTitleGroup", _title);
            SetField("_floorTitleText", _titleText);
            SetField("_travelFadeSeconds", 0f);
            SetField("_minimumTravelSeconds", 0f);
            SetField("_floorTitleFadeInSeconds", 0f);
            SetField("_floorTitleHoldSeconds", 0.1f);
            SetField("_floorTitleFadeOutSeconds", 0f);
            _root.SetActive(true);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_root);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PortalTransition_CoversScreenBeforeReloadCallback()
        {
            bool callbackObservedCoveredScreen = false;

            Assert.That(_presenter.TryBeginPortalTransition(
                () => callbackObservedCoveredScreen = _presenter.IsTravelVisible), Is.True);
            yield return null;

            Assert.That(callbackObservedCoveredScreen, Is.True);
            Assert.That(_presenter.IsTravelVisible, Is.True);
        }

        [UnityTest]
        public IEnumerator FloorReady_WaitsForMinimumTravelTime()
        {
            SetField("_minimumTravelSeconds", 0.1f);
            bool callbackInvoked = false;

            Assert.That(_presenter.TryBeginPortalTransition(() => callbackInvoked = true), Is.True);
            yield return null;

            Assert.That(_presenter.IsTravelVisible, Is.True);
            Assert.That(callbackInvoked, Is.True);

            _presenter.NotifyFloorReady(2);
            yield return null;
            Assert.That(_presenter.IsTravelVisible, Is.True);

            yield return new WaitForSecondsRealtime(0.15f);
            Assert.That(_presenter.IsTravelVisible, Is.False);
        }

        [UnityTest]
        public IEnumerator SlowGeneration_KeepsTravelVisibleAfterMinimumUntilFloorReady()
        {
            SetField("_minimumTravelSeconds", 0.05f);

            Assert.That(_presenter.TryBeginPortalTransition(() => { }), Is.True);
            yield return new WaitForSecondsRealtime(0.1f);

            Assert.That(_presenter.IsTravelVisible, Is.True);
            Assert.That(_presenter.IsTravelTransitionActive, Is.True);

            _presenter.NotifyFloorReady(2);
            yield return null;
            Assert.That(_presenter.IsTravelVisible, Is.False);
            Assert.That(_presenter.IsTravelTransitionActive, Is.False);
        }

        [UnityTest]
        public IEnumerator DungeonGeneratingPresenter_IsSuppressedDuringTravelButErrorsRemainVisible()
        {
            ProceduralLevelLoadingPresenter loading =
                _root.AddComponent<ProceduralLevelLoadingPresenter>();
            loading.Show();
            Assert.That(loading.ShouldRender, Is.True);

            Assert.That(_presenter.TryBeginPortalTransition(() => { }), Is.True);
            yield return null;
            Assert.That(loading.ShouldRender, Is.False);

            loading.ShowError("generation failed", () => { });
            Assert.That(loading.ShouldRender, Is.True);
        }

        [UnityTest]
        public IEnumerator FloorReady_ShowsCurrentFloorOverGameplayThenClears()
        {
            _presenter.NotifyFloorReady(7);
            yield return null;

            Assert.That(_presenter.DisplayedFloor, Is.EqualTo(7));
            Assert.That(_titleText.text, Is.EqualTo("7층"));
            Assert.That(_title.gameObject.activeSelf, Is.True);

            yield return new WaitForSecondsRealtime(0.15f);
            Assert.That(_title.gameObject.activeSelf, Is.False);
        }

        private CanvasGroup CreateGroup(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(_root.transform, false);
            return child.AddComponent<CanvasGroup>();
        }

        private void SetField(string name, object value)
        {
            FieldInfo field = typeof(FloorTransitionPresenter).GetField(
                name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            field.SetValue(_presenter, value);
        }
    }
}
