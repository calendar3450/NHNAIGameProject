using UnityEditor;
using UnityEngine;

/// <summary>
/// legacy UI Text용 한글 폰트 로더 — 씬 빌더들이 공용으로 사용한다.
/// LegacyRuntime.ttf(Liberation Sans)는 한글 글리프가 없어 에디터에서는 OS 폰트
/// 폴백으로 보이지만 WebGL 빌드에서는 한글이 통째로 사라진다.
/// 나눔고딕 TTF(includeFontData 포함)를 지정하면 빌드에도 폰트가 내장된다.
/// </summary>
internal static class KoreanFontUtility
{
    private const string KoreanTtfPath = "Assets/Art/Fonts/NanumGothic-Regular.ttf";

    /// <summary>나눔고딕 legacy Font를 로드한다. 없으면 LegacyRuntime으로 폴백.</summary>
    internal static Font LoadLegacyKoreanFont()
    {
        var font = AssetDatabase.LoadAssetAtPath<Font>(KoreanTtfPath);
        if (font == null)
        {
            Debug.LogWarning($"[KoreanFontUtility] {KoreanTtfPath} 없음 — LegacyRuntime.ttf로 폴백 (WebGL 한글 미지원)");
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        return font;
    }
}
