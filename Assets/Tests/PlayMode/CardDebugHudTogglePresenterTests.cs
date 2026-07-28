using Game.UI.Cards.Demo;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.PlayMode
{
    [Category("UI")]
    public sealed class CardDebugHudTogglePresenterTests
    {
        [Test]
        public void Initialize_DefaultOffAndToggle_DoesNotChangeOtherRoots()
        {
            var host = new GameObject("Host");
            var debugRoot = new GameObject("DebugRoot");
            var gameplayRoot = new GameObject("GameplayRoot");
            var presenter = host.AddComponent<CardDebugHudTogglePresenter>();

            Assert.That(presenter.Initialize(debugRoot), Is.True);
            Assert.That(debugRoot.activeSelf, Is.False);
            Assert.That(gameplayRoot.activeSelf, Is.True);

            presenter.Toggle();

            Assert.That(debugRoot.activeSelf, Is.True);
            Assert.That(gameplayRoot.activeSelf, Is.True);

            Object.DestroyImmediate(host);
            Object.DestroyImmediate(debugRoot);
            Object.DestroyImmediate(gameplayRoot);
        }
    }
}
