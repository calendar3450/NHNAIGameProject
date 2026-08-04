using System;
using UnityEngine;

namespace Game.GameFlow.ProceduralLevel
{
    public sealed class ProceduralMinimapGraphic : IDisposable
    {
        private static readonly Color32 CorridorColor = new Color32(126, 139, 158, 230);
        private static readonly Color32 VisitedColor = new Color32(76, 137, 204, 255);
        private static readonly Color32 ClearedColor = new Color32(74, 185, 112, 255);
        private static readonly Color32 BossColor = new Color32(224, 67, 49, 255);
        private static readonly Color32 CurrentColor = new Color32(238, 245, 255, 255);

        public Texture2D Texture { get; private set; }
        public int BuildCount { get; private set; }

        public void Rebuild(ProceduralMinimapSnapshot snapshot, DungeonCellRect worldBounds)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            EnsureTexture(worldBounds.Width, worldBounds.Height);
            var pixels = new Color32[worldBounds.Width * worldBounds.Height];
            foreach (DungeonMinimapCorridor corridor in snapshot.Corridors)
            {
                Paint(corridor.FloorCells, CorridorColor, worldBounds, pixels);
            }

            foreach (DungeonMinimapRoom room in snapshot.Rooms)
            {
                if (room.IsUnknown)
                {
                    continue;
                }

                Color32 color = room.IsCurrent ? CurrentColor
                    : room.IsBoss ? BossColor
                    : room.IsCleared ? ClearedColor
                    : VisitedColor;
                Paint(room.FootprintCells, color, worldBounds, pixels);
            }

            Texture.SetPixels32(pixels);
            Texture.Apply(false, false);
            BuildCount++;
        }

        public void Dispose()
        {
            if (Texture == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(Texture);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(Texture);
            }

            Texture = null;
        }

        private void EnsureTexture(int width, int height)
        {
            if (Texture != null && Texture.width == width && Texture.height == height)
            {
                return;
            }

            Dispose();
            Texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "ProceduralMinimapSilhouette",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        private static void Paint(
            System.Collections.Generic.IEnumerable<DungeonCell> cells,
            Color32 color,
            DungeonCellRect bounds,
            Color32[] pixels)
        {
            foreach (DungeonCell cell in cells)
            {
                if (!bounds.Contains(cell))
                {
                    continue;
                }

                int index = (cell.Y - bounds.YMin) * bounds.Width + cell.X - bounds.XMin;
                pixels[index] = color;
            }
        }
    }
}
