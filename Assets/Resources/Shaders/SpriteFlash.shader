// 피격 플래시용 스프라이트 셰이더: 텍스처의 알파(실루엣)만 유지하고
// 색은 _FlashColor 단색으로 칠한다. 라이팅을 무시하는 풀브라이트 —
// "하얗게 번쩍"이 목적이므로 의도된 동작이다. Resources 폴더에 두어
// 빌드에 항상 포함되게 한다 (코드에서 Resources.Load로만 참조).
Shader "Game/SpriteFlash"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _FlashColor ("Flash Color", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _FlashColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed alpha = tex2D(_MainTex, i.uv).a * _FlashColor.a;
                // 프리멀티플라이드 알파 (Blend One OneMinusSrcAlpha)
                return fixed4(_FlashColor.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
