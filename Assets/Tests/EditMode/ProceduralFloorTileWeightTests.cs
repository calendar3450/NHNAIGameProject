using System;
using System.Collections.Generic;
using System.Linq;
using Game.GameFlow.ProceduralLevel;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Game.Tests.EditMode
{
    public sealed class ProceduralFloorTileWeightTests
    {
        private static readonly int[] DefaultWeights = { 35, 24, 18, 12, 8, 3 };
        private readonly List<UnityEngine.Object> _createdAssets = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object asset in _createdAssets)
            {
                if (asset != null)
                {
                    UnityEngine.Object.DestroyImmediate(asset);
                }
            }

            _createdAssets.Clear();
        }

        [Test]
        public void SelectIndex_SameSeedAndCells_ReturnsSameSequence()
        {
            int[] first = Sample(42);
            int[] second = Sample(42);

            CollectionAssert.AreEqual(first, second);
        }

        [Test]
        public void SelectIndex_DifferentSeed_ChangesMoreThanHalfOfCells()
        {
            int[] first = Sample(42);
            int[] second = Sample(43);

            Assert.That(first.Zip(second, (left, right) => left != right).Count(changed => changed),
                Is.GreaterThan(5000));
        }

        [Test]
        public void SelectIndex_OneHundredByOneHundredGrid_MatchesConfiguredWeights()
        {
            int[] counts = new int[DefaultWeights.Length];
            foreach (int index in Sample(42))
            {
                counts[index]++;
            }

            for (int index = 0; index < DefaultWeights.Length; index++)
            {
                float observedPercent = counts[index] / 100f;
                Assert.That(observedPercent, Is.EqualTo(DefaultWeights[index]).Within(2.5f),
                    $"tile index {index}");
            }
        }

        [TestCase(InvalidConfiguration.NullTile)]
        [TestCase(InvalidConfiguration.WeightCountMismatch)]
        [TestCase(InvalidConfiguration.NegativeWeight)]
        [TestCase(InvalidConfiguration.ZeroTotal)]
        public void ThemeValidate_InvalidFloorConfiguration_Throws(InvalidConfiguration invalid)
        {
            TileBase[] floorTiles = { CreateTile(), CreateTile() };
            int[] weights = { 1, 1 };
            switch (invalid)
            {
                case InvalidConfiguration.NullTile:
                    floorTiles[1] = null;
                    break;
                case InvalidConfiguration.WeightCountMismatch:
                    weights = new[] { 1 };
                    break;
                case InvalidConfiguration.NegativeWeight:
                    weights = new[] { 1, -1 };
                    break;
                case InvalidConfiguration.ZeroTotal:
                    weights = new[] { 0, 0 };
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(invalid), invalid, null);
            }

            TileBase wallTile = CreateTile();
            TileBase pitTile = CreateTile();
            Sprite doorSprite = CreateSprite();
            var theme = new ProceduralLevelTheme();
            theme.Configure(
                floorTiles,
                weights,
                new[] { wallTile },
                new[] { pitTile },
                doorSprite,
                doorSprite);

            Assert.Throws<InvalidOperationException>(theme.Validate);
        }

        private static int[] Sample(int seed)
        {
            var result = new int[10000];
            int offset = 0;
            for (int y = 0; y < 100; y++)
            {
                for (int x = 0; x < 100; x++)
                {
                    result[offset++] = DeterministicWeightedSelector.SelectIndex(
                        seed,
                        x,
                        y,
                        17,
                        DefaultWeights);
                }
            }

            return result;
        }

        private Tile CreateTile()
        {
            Tile tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = CreateSprite();
            _createdAssets.Add(tile);
            return tile;
        }

        private Sprite CreateSprite()
        {
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0f), 1f);
            _createdAssets.Add(texture);
            _createdAssets.Add(sprite);
            return sprite;
        }

        public enum InvalidConfiguration
        {
            NullTile,
            WeightCountMismatch,
            NegativeWeight,
            ZeroTotal
        }
    }
}
