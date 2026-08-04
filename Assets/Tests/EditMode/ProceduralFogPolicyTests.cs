using System.Collections.Generic;
using Game.GameFlow.ProceduralLevel;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class ProceduralFogPolicyTests
    {
        [Test]
        public void AlphaForCell_HardRevealStaysClearAndFadesToHiddenAcrossFourCells()
        {
            var revealed = new HashSet<DungeonCell> { new DungeonCell(0, 0) };

            float clear = ProceduralFogPolicy.AlphaForCell(new DungeonCell(0, 0), revealed);
            float first = ProceduralFogPolicy.AlphaForCell(new DungeonCell(1, 0), revealed);
            float third = ProceduralFogPolicy.AlphaForCell(new DungeonCell(3, 0), revealed);
            float hidden = ProceduralFogPolicy.AlphaForCell(new DungeonCell(4, 0), revealed);

            Assert.That(clear, Is.Zero);
            Assert.That(first, Is.GreaterThan(clear));
            Assert.That(third, Is.GreaterThan(first));
            Assert.That(hidden, Is.EqualTo(ProceduralFogPolicy.HiddenAlpha));
        }

        [Test]
        public void AffectedCells_ExpandsOnlyFadeRadiusAroundChangedCells()
        {
            var changed = new[] { new DungeonCell(10, 20) };

            IReadOnlyCollection<DungeonCell> affected = ProceduralFogPolicy.AffectedCells(changed);

            Assert.That(affected, Has.Count.EqualTo(81));
            Assert.That(affected, Contains.Item(new DungeonCell(6, 16)));
            Assert.That(affected, Contains.Item(new DungeonCell(14, 24)));
            Assert.That(affected, Has.No.Member(new DungeonCell(15, 20)));
        }
    }
}
