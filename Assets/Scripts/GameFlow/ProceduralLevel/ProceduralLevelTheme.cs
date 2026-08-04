using System;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Game.GameFlow.ProceduralLevel
{
    [Serializable]
    public sealed class ProceduralLevelTheme
    {
        [SerializeField] private TileBase[] _floorTiles;
        [SerializeField] private TileBase[] _wallTiles;
        [SerializeField] private TileBase[] _pitTiles;
        [SerializeField] private Sprite _doorSprite;

        public TileBase[] FloorTiles => _floorTiles;
        public TileBase[] WallTiles => _wallTiles;
        public TileBase[] PitTiles => _pitTiles;
        public Sprite DoorSprite => _doorSprite;

        public void Configure(TileBase[] floorTiles, TileBase[] wallTiles, TileBase[] pitTiles, Sprite doorSprite)
        {
            _floorTiles = floorTiles;
            _wallTiles = wallTiles;
            _pitTiles = pitTiles;
            _doorSprite = doorSprite;
        }

        public void Validate()
        {
            ValidateTiles(_floorTiles, "floor");
            ValidateTiles(_wallTiles, "wall");
            ValidateTiles(_pitTiles, "pit");
            if (_doorSprite == null)
            {
                throw new InvalidOperationException("Procedural level theme is missing the door sprite.");
            }
        }

        private static void ValidateTiles(TileBase[] tiles, string label)
        {
            if (tiles == null || tiles.Length == 0 || Array.Exists(tiles, tile => tile == null))
            {
                throw new InvalidOperationException($"Procedural level theme has an invalid {label} tile set.");
            }

            foreach (TileBase tileBase in tiles)
            {
                if (!(tileBase is Tile tile)
                    || tile.sprite == null
                    || tile.transform != Matrix4x4.identity)
                {
                    throw new InvalidOperationException(
                        $"Procedural level theme {label} tiles must be plain Tile assets "
                        + "with a sprite and identity transform.");
                }
            }
        }
    }
}
