using System;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Game.GameFlow.ProceduralLevel
{
    [Serializable]
    public sealed class ProceduralLevelTheme
    {
        private static readonly string[] WallRoleTileNames =
        {
            "temple_wall_0",
            "temple_wall_1",
            "temple_wall_2",
            "temple_wall_3",
            "temple_wall_4",
            "temple_wall_5"
        };

        [SerializeField] private TileBase[] _floorTiles;
        [SerializeField] private int[] _floorTileWeights;
        [SerializeField] private TileBase[] _wallTiles;
        [SerializeField] private TileBase[] _pitTiles;
        [SerializeField] private Sprite _doorSprite;
        [SerializeField] private Sprite _portalSprite;

        public TileBase[] FloorTiles => _floorTiles;
        public int[] FloorTileWeights => _floorTileWeights;
        public TileBase[] WallTiles => _wallTiles;
        public TileBase[] PitTiles => _pitTiles;
        public Sprite DoorSprite => _doorSprite;
        public Sprite PortalSprite => _portalSprite;

        public TileBase WallTileFor(ProceduralWallVisualRole role)
        {
            int index = (int)role;
            if (index < 0 || index >= WallRoleTileNames.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(role));
            }

            return _wallTiles[index];
        }

        public void Configure(
            TileBase[] floorTiles,
            int[] floorTileWeights,
            TileBase[] wallTiles,
            TileBase[] pitTiles,
            Sprite doorSprite,
            Sprite portalSprite)
        {
            _floorTiles = floorTiles;
            _floorTileWeights = floorTileWeights;
            _wallTiles = wallTiles;
            _pitTiles = pitTiles;
            _doorSprite = doorSprite;
            _portalSprite = portalSprite;
        }

        public void Validate()
        {
            ValidateTiles(_floorTiles, "floor");
            ValidateFloorTileWeights();
            ValidateTiles(_wallTiles, "wall");
            ValidateWallRoleTiles();
            ValidateTiles(_pitTiles, "pit");
            if (_doorSprite == null)
            {
                throw new InvalidOperationException("Procedural level theme is missing the door sprite.");
            }

            if (_portalSprite == null)
            {
                throw new InvalidOperationException("Procedural level theme is missing the portal sprite.");
            }
        }

        private void ValidateWallRoleTiles()
        {
            if (_wallTiles.Length != WallRoleTileNames.Length)
            {
                throw new InvalidOperationException(
                    "Procedural level theme requires temple_wall_0 through temple_wall_5 in role order.");
            }

            for (int index = 0; index < WallRoleTileNames.Length; index++)
            {
                if (!string.Equals(_wallTiles[index].name, WallRoleTileNames[index], StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Procedural level theme wall role {index} must use {WallRoleTileNames[index]}.");
                }
            }
        }

        private void ValidateFloorTileWeights()
        {
            if (_floorTileWeights == null || _floorTileWeights.Length != _floorTiles.Length)
            {
                throw new InvalidOperationException(
                    "Procedural level theme floor tile weights must match the floor tile set.");
            }

            DeterministicWeightedSelector.ValidateAndTotal(_floorTileWeights);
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
