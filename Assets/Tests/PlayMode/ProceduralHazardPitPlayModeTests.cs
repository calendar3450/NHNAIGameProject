using System.Collections;
using Game.ActionMode;
using Game.Core.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class ProceduralHazardPitPlayModeTests
    {
        [UnityTest]
        public IEnumerator InjectedScaledDelta_CompletesFallWithoutRealtimeWait()
        {
            var player = new GameObject("PitSequencePlayer");
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            var sequence = player.AddComponent<PitFallSequence>();
            sequence.ConfigureTimeSource(new FixedTimeSource(0.6f));
            var state = new PlayerState(100);

            sequence.Play(Vector2.right, Vector2.left * 2f, 10, state);
            yield return null;
            yield return null;
            yield return null;

            Assert.That(sequence.IsFalling, Is.False);
            Assert.That((Vector2)player.transform.position, Is.EqualTo(Vector2.left * 2f));
            Assert.That(state.CurrentHealth, Is.EqualTo(90));
            Assert.That(body.simulated, Is.True);
            Object.Destroy(player);
        }

        [UnityTest]
        public IEnumerator CancelAndRestore_ReenablesPhysicsAndRestoresTransform()
        {
            var player = new GameObject("CancelledPitSequencePlayer");
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            player.transform.localScale = new Vector3(2f, 2f, 1f);
            var sequence = player.AddComponent<PitFallSequence>();
            sequence.ConfigureTimeSource(new FixedTimeSource(0f));

            sequence.Play(Vector2.one, Vector2.zero, 10, new PlayerState(100));
            yield return null;
            Assert.That(sequence.IsFalling, Is.True);
            Assert.That(body.simulated, Is.False);

            sequence.CancelAndRestore();
            Assert.That(sequence.IsFalling, Is.False);
            Assert.That(body.simulated, Is.True);
            Assert.That(player.transform.localScale, Is.EqualTo(new Vector3(2f, 2f, 1f)));
            Object.Destroy(player);
        }

        private sealed class FixedTimeSource : IHazardPitTimeSource
        {
            public FixedTimeSource(float deltaTime)
            {
                DeltaTime = deltaTime;
            }

            public float DeltaTime { get; }
        }
    }
}
