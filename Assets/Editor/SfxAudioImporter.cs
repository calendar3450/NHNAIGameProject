using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Auto-configures wavs under Assets/Audio/SFX for short one-shot playback:
/// PCM (no compression artifacts on tiny clips) and decompress-on-load.
/// Mirrors PixelArtSpriteImporter for the Tools/SFX/make_sfx.py pipeline.
/// </summary>
public sealed class SfxAudioImporter : AssetPostprocessor
{
    const string SfxRoot = "Assets/Audio/SFX";

    void OnPreprocessAudio()
    {
        if (!assetPath.Replace('\\', '/').StartsWith(SfxRoot, StringComparison.OrdinalIgnoreCase))
            return;

        var importer = (AudioImporter)assetImporter;
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.PCM;
        importer.defaultSampleSettings = settings;
    }
}
