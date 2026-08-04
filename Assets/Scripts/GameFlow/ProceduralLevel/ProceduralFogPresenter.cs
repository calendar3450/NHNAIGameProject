using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Game.GameFlow.ProceduralLevel
{
    public sealed class ProceduralFogPresenter : MonoBehaviour
    {
        private static readonly Color FogColor = new Color(0.025f, 0.035f, 0.06f, 1f);

        private DungeonFloorPlan _plan;
        private RoomExplorationState _exploration;
        private Tilemap _fog;
        private int _appliedRevision = -1;

        public int AppliedRevision => _appliedRevision;
        public int UpdatedCellCount { get; private set; }

        public void Configure(
            DungeonFloorPlan plan,
            RoomExplorationState exploration,
            Tilemap fog)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _exploration = exploration ?? throw new ArgumentNullException(nameof(exploration));
            _fog = fog != null ? fog : throw new ArgumentNullException(nameof(fog));
            _appliedRevision = -1;
            Refresh();
        }

        public bool Refresh()
        {
            if (_plan == null || _exploration == null || _fog == null
                || _appliedRevision == _exploration.Revision)
            {
                UpdatedCellCount = 0;
                return false;
            }

            IEnumerable<DungeonCell> affected = _appliedRevision < 0
                ? BackdropCells(_plan.Geometry.WorldBounds)
                : ProceduralFogPolicy.AffectedCells(_exploration.LastChangedCells);
            int updated = 0;
            foreach (DungeonCell cell in affected)
            {
                Vector3Int tileCell = ProceduralGeometryProjection.TileCell(cell);
                if (!_fog.HasTile(tileCell))
                {
                    continue;
                }

                _fog.SetTileFlags(tileCell, TileFlags.None);
                Color color = FogColor;
                color.a = ProceduralFogPolicy.AlphaForCell(cell, _exploration.HardRevealedCells);
                _fog.SetColor(tileCell, color);
                updated++;
            }

            _appliedRevision = _exploration.Revision;
            UpdatedCellCount = updated;
            return true;
        }

        public void Clear()
        {
            _plan = null;
            _exploration = null;
            _fog = null;
            _appliedRevision = -1;
            UpdatedCellCount = 0;
        }

        private static IEnumerable<DungeonCell> BackdropCells(DungeonCellRect bounds)
        {
            const int padding = 24;
            for (int y = bounds.YMin - padding; y < bounds.YMax + padding; y++)
            {
                for (int x = bounds.XMin - padding; x < bounds.XMax + padding; x++)
                {
                    yield return new DungeonCell(x, y);
                }
            }
        }
    }
}
