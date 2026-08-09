using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Auto-configures wavs under Assets/Audio/SFX for short one-shot playback:
/// PCM (no compression artifacts on tiny clips) and decompress-on-load.
/// BGM tracks under Assets/Audio/BGM are the opposite: long music clips,
/// so Vorbis + streaming to keep memory flat.
/// Mirrors PixelArtSpriteImporter for the Tools/SFX/make_sfx.py pipeline.
/// </summary>
public sealed class SfxAudioImporter : AssetPostprocessor
{
    const string SfxRoot = "Assets/Audio/SFX";
    const string BgmRoot = "Assets/Audio/BGM";

    void OnPreprocessAudio()
    {
        string path = assetPath.Replace('\\', '/');
        var importer = (AudioImporter)assetImporter;
        var settings = importer.defaultSampleSettings;
        if (path.StartsWith(SfxRoot, StringComparison.OrdinalIgnoreCase))
        {
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
        }
        else if (path.StartsWith(BgmRoot, StringComparison.OrdinalIgnoreCase))
        {
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            importer.loadInBackground = true;
        }
        else
        {
            return;
        }

        importer.defaultSampleSettings = settings;
    }
}
