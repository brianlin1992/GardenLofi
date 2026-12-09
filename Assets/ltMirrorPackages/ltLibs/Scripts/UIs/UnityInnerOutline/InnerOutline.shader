Shader "UI/InnerOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _EffectColor ("Effect Color", Color) = (0,0,0,1)
        _EffectDistance ("Effect Distance", Vector) = (1,1,0,0)
        _UseGraphicAlpha ("Use Graphic Alpha", Float) = 1
        _AlphaThreshold ("Alpha Threshold", Range(0,1)) = 0.1
        // 0 = composite outline into the graphic, 1 = output only the outline
        // ring (transparent elsewhere) for a separate overlay graphic.
        _OutlineOnly ("Outline Only", Float) = 0
        // 1 = the graphic is a Mask: cover every pixel the mask stencil lets children
        // draw on (alpha > 0.001) at full outline opacity, so no child pixels leak.
        _CoverMaskEdge ("Cover Mask Edge", Float) = 0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 localPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            fixed4 _EffectColor;
            float4 _EffectDistance;
            float _UseGraphicAlpha;
            float _AlphaThreshold;
            float _OutlineOnly;
            float _CoverMaskEdge;
            float4 _ClipRect;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.localPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float SampleAlpha(float2 uv)
            {
                return saturate(tex2D(_MainTex, uv).a + _TextureSampleAdd.a);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 d = _MainTex_TexelSize.xy * _EffectDistance.xy;
                fixed4 baseTex = tex2D(_MainTex, i.uv) + _TextureSampleAdd;
                float centerAlpha = saturate(baseTex.a);

                // Any transparent neighbor within the chosen radius marks
                // the current opaque pixel as part of the inner edge.
                float neighborMin = 1.0;
                neighborMin = min(neighborMin, SampleAlpha(i.uv + float2( d.x, 0)));
                neighborMin = min(neighborMin, SampleAlpha(i.uv + float2(-d.x, 0)));
                neighborMin = min(neighborMin, SampleAlpha(i.uv + float2(0,  d.y)));
                neighborMin = min(neighborMin, SampleAlpha(i.uv + float2(0, -d.y)));
                neighborMin = min(neighborMin, SampleAlpha(i.uv + float2( d.x,  d.y)));
                neighborMin = min(neighborMin, SampleAlpha(i.uv + float2(-d.x,  d.y)));
                neighborMin = min(neighborMin, SampleAlpha(i.uv + float2( d.x, -d.y)));
                neighborMin = min(neighborMin, SampleAlpha(i.uv + float2(-d.x, -d.y)));

                // UI Mask writes stencil where alpha > 0.001 (UNITY_UI_ALPHACLIP), and
                // children draw fully opaque there. When covering a mask edge, match
                // that cutoff and ignore the graphic's partial alpha.
                float coverMask = _CoverMaskEdge * _OutlineOnly;
                float gateAlpha = lerp(_AlphaThreshold, 0.001, coverMask);

                // Smooth on antialiased edges; only inside the existing alpha.
                float edge = saturate((1.0 - neighborMin) / max(0.001, 1.0 - _AlphaThreshold));
                edge *= step(gateAlpha, centerAlpha);
                edge *= step(0.0001, max(d.x, d.y));

                float4 tint = i.color;
                float graphicFactor = lerp(lerp(1.0, centerAlpha, _UseGraphicAlpha), 1.0, coverMask);
                float outlineOpacity = _EffectColor.a * graphicFactor;
                float mixAmount = saturate(edge * outlineOpacity);

                fixed4 composite;
                composite.rgb = lerp(baseTex.rgb * tint.rgb, _EffectColor.rgb, mixAmount);
                composite.a = centerAlpha * tint.a;

                fixed4 outlineOnly = fixed4(_EffectColor.rgb, mixAmount * tint.a);

                fixed4 result = lerp(composite, outlineOnly, _OutlineOnly);

                #ifdef UNITY_UI_CLIP_RECT
                result.a *= UnityGet2DClipping(i.localPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(result.a - 0.001);
                #endif

                return result;
            }
            ENDCG
        }
    }
}
