using System.Collections.Generic;
using System.Linq;
using Game.GameFlow.ProceduralLevel;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    public sealed class ProceduralGeometryProjectionTests
    {
        [Test]
        public void CellCenterAndRect_ProjectToMatchingWorldBounds()
        {
            Assert.That(
                ProceduralGeometryProjection.CellCenter(new DungeonCell(-2, 3)),
                Is.EqualTo(new Vector2(-1.5f, 3.5f)));

            DungeonWorldRect world = ProceduralGeometryProjection.ToWorldRect(
                new DungeonCellRect(-2, 3, 4, 2));
            Assert.That(world.Center, Is.EqualTo(new Vector2(0f, 4f)));
            Assert.That(world.Size, Is.EqualTo(new Vector2(4f, 2f)));
        }

        [Test]
        public void MergeCellsToRectangles_CoversEveryCellExactlyOnce()
        {
            var cells = new HashSet<DungeonCell>
            {
                new DungeonCell(0, 0), new DungeonCell(1, 0),
                new DungeonCell(0, 1), new DungeonCell(1, 1),
                new DungeonCell(4, 0), new DungeonCell(4, 1), new DungeonCell(4, 2)
            };

            IReadOnlyList<DungeonCellRect> rectangles =
                ProceduralGeometryProjection.MergeCellsToRectangles(cells);

            CollectionAssert.AreEquivalent(cells, rectangles.SelectMany(rect => rect.Cells));
            Assert.That(rectangles, Has.Count.EqualTo(2));
        }

        [Test]
        public void MergeCellsToRectangles_EmptyInput_ReturnsEmpty()
        {
            Assert.That(
                ProceduralGeometryProjection.MergeCellsToRectangles(new DungeonCell[0]),
                Is.Empty);
        }
    }
}
