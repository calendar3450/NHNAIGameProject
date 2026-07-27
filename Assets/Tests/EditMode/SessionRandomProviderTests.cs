using Game.Infrastructure.Randomness;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class SessionRandomProviderTests
    {
        [Test]
        public void DefaultConstruction_UsesDifferentSeedForEachSession()
        {
            var first = new SessionRandomProvider();
            var second = new SessionRandomProvider();

            Assert.That(second.Seed, Is.Not.EqualTo(first.Seed));
        }

        [Test]
        public void ExplicitSeed_ReplaysTheSameRandomSequence()
        {
            var first = new SessionRandomProvider(12345);
            var second = new SessionRandomProvider(12345);

            for (int index = 0; index < 10; index++)
            {
                Assert.That(
                    second.Range(0, 1000),
                    Is.EqualTo(first.Range(0, 1000)));
            }
        }
    }
}
