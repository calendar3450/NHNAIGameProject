using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Auto-configures textures under Assets/Art/Sprites and Assets/Resources/Sprites
/// for pixel art: point filter, no compression, PPU 20, and auto-slicing for
/// horizontal strip sheets named "*_sheet" (frame width == texture height).
/// </summary>
public sealed class PixelArtSpriteImporter : AssetPostprocessor
{
    static readonly string[] SpriteRoots =
    {
        "Assets/Art/Sprites",
        "Assets/Art/Effects",         // 투사체·폭발 등 월드 이펙트 — 월드 스프라이트와 같은 픽셀 밀도 유지
        "Assets/Resources/Sprites",   // 런타임 Resources.Load용 연출 프레임 (보상 상자·소환 조립 등)
    };

    const float PixelsPerUnit = 20f;

    void OnPreprocessTexture()
    {
        string normalizedPath = assetPath.Replace('\\', '/');
        if (!SpriteRoots.Any(root =>
                normalizedPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)))
            return;

        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.spritePixelsPerUnit = PixelsPerUnit;

        bool isSheet = Path.GetFileNameWithoutExtension(assetPath)
            .EndsWith("_sheet", StringComparison.OrdinalIgnoreCase);
        importer.spriteImportMode = isSheet ? SpriteImportMode.Multiple : SpriteImportMode.Single;

        if (isSheet && TryReadPngSize(assetPath, out int width, out int height) && height > 0 && width % height == 0)
            SliceHorizontalStrip(importer, width, height);
    }

    static void SliceHorizontalStrip(TextureImporter importer, int width, int height)
    {
        int frames = width / height;
        string baseName = Path.GetFileNameWithoutExtension(importer.assetPath)
            .Replace("_sheet", "", StringComparison.OrdinalIgnoreCase);

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();

        var existing = provider.GetSpriteRects();
        bool sameSlicing = existing.Length == frames && existing.All(r =>
            (int)r.rect.width == height && (int)r.rect.height == height);
        if (sameSlicing)
            return; // already sliced — keep stable sprite IDs (resized frames fall through and reslice)

        var rects = Enumerable.Range(0, frames).Select(i => new SpriteRect
        {
            name = $"{baseName}_{i}",
            spriteID = GUID.Generate(),
            rect = new Rect(i * height, 0, height, height),
            alignment = SpriteAlignment.BottomCenter,
            pivot = new Vector2(0.5f, 0f),
        }).ToArray();

        provider.SetSpriteRects(rects);
        var nameIdProvider = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
        if (nameIdProvider != null)
            nameIdProvider.SetNameFileIdPairs(rects.Select(r =>
                new SpriteNameFileIdPair(r.name, r.spriteID)).ToList());
        provider.Apply();
    }

    static bool TryReadPngSize(string path, out int width, out int height)
    {
        width = height = 0;
        try
        {
            using var stream = File.OpenRead(path);
            var header = new byte[24];
            if (stream.Read(header, 0, 24) < 24 || header[12] != 'I' || header[13] != 'H')
                return false;
            width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
            height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
            return width > 0 && height > 0;
        }
        catch (IOException)
        {
            return false;
        }
    }
}
