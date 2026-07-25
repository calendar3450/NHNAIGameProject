using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Creates a looping AnimationClip from a sliced sprite sheet texture.
/// Select the texture in the Project window, then
/// Tools &gt; Pixel Art &gt; Create Animation Clip From Sheet.
/// </summary>
public static class SpriteSheetAnimationBuilder
{
    const float FramesPerSecond = 6f;

    [MenuItem("Tools/Pixel Art/Create Animation Clip From Sheet")]
    static void CreateClip()
    {
        var texture = Selection.activeObject as Texture2D;
        string path = AssetDatabase.GetAssetPath(texture);
        var sprites = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<Sprite>()
            .OrderBy(s => s.name, System.StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (sprites.Length == 0)
        {
            EditorUtility.DisplayDialog("Pixel Art",
                "Select a sliced sprite sheet texture in the Project window first.", "OK");
            return;
        }

        var clip = new AnimationClip { frameRate = FramesPerSecond };
        var binding = new EditorCurveBinding
        {
            type = typeof(SpriteRenderer),
            path = "",
            propertyName = "m_Sprite",
        };
        var keys = sprites.Select((sprite, i) => new ObjectReferenceKeyframe
        {
            time = i / FramesPerSecond,
            value = sprite,
        }).ToArray();
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        string clipPath = Path.Combine(
            Path.GetDirectoryName(path),
            Path.GetFileNameWithoutExtension(path).Replace("_sheet", "") + ".anim");
        AssetDatabase.CreateAsset(clip, AssetDatabase.GenerateUniqueAssetPath(clipPath));
        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath));
    }

    [MenuItem("Tools/Pixel Art/Create Animation Clip From Sheet", true)]
    static bool ValidateCreateClip() => Selection.activeObject is Texture2D;
}
