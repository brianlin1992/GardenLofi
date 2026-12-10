Shader "Hidden/Custom/OutlinePost"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (0,0,0,1)
        _Thickness    ("Outline Thickness (px)", Float) = 1
        _MinDepthDiff ("Min Depth Difference", Float) = 0.01
        _MaxDepthDiff ("Max Depth Difference", Float) = 1.0
        _BaseOpacity  ("Base Opacity Multiplier", Float) = 1.0
        _MainTex      ("MainTex", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4    _MainTex_TexelSize;       // x = 1/width, y = 1/height
            float4    _OutlineColor;
            float     _Thickness;
            float     _MinDepthDiff;
            float     _MaxDepthDiff;
            float     _BaseOpacity;

            sampler2D _OutlineSpineMask;

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            float GetLinearDepth(float2 uv)
            {
                float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv);
                return LinearEyeDepth(raw);
            }
            float SampleEdge(float2 uv, float2 texel)
            {
                float centerDepth = GetLinearDepth(uv);

                float dL = GetLinearDepth(uv + float2(-texel.x, 0));
                float dR = GetLinearDepth(uv + float2( texel.x, 0));
                float dU = GetLinearDepth(uv + float2(0,  texel.y));
                float dD = GetLinearDepth(uv + float2(0, -texel.y));

                float diffL = abs(dL - centerDepth);
                float diffR = abs(dR - centerDepth);
                float diffU = abs(dU - centerDepth);
                float diffD = abs(dD - centerDepth);

                float maxDiff = max(max(diffL, diffR), max(diffU, diffD));

                float depthRange = max(_MaxDepthDiff - _MinDepthDiff, 1e-5);
                return saturate((maxDiff - _MinDepthDiff) / depthRange);
            }
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;

                // thickness in *pixels* → unified width regardless of distance
                float2 texel = _MainTex_TexelSize.xy * _Thickness;

                // Center depth
                float centerDepth = GetLinearDepth(uv);

                // Neighbor depths (4-neighborhood)
                float dL = GetLinearDepth(uv + float2(-texel.x, 0));
                float dR = GetLinearDepth(uv + float2( texel.x, 0));
                float dU = GetLinearDepth(uv + float2(0,  texel.y));
                float dD = GetLinearDepth(uv + float2(0, -texel.y));

                // Depth difference between this pixel and surrounding pixels
                float diffL = abs(dL - centerDepth);
                float diffR = abs(dR - centerDepth);
                float diffU = abs(dU - centerDepth);
                float diffD = abs(dD - centerDepth);

                float maxDiff = max(max(diffL, diffR), max(diffU, diffD));

                // Map depth difference → edge factor 0..1
                float depthRange = max(_MaxDepthDiff - _MinDepthDiff, 1e-5);
                // 1. Compute raw edge mask (0–1)
                float edge = SampleEdge(uv, texel);

                // 2. Anti-aliasing: blur the edge mask
                float blur = 0.0;
                blur += SampleEdge(uv + texel * float2(-1, -1), texel);
                blur += SampleEdge(uv + texel * float2( 0, -1), texel);
                blur += SampleEdge(uv + texel * float2( 1, -1), texel);

                blur += SampleEdge(uv + texel * float2(-1,  0), texel);
                blur += edge; // center
                blur += SampleEdge(uv + texel * float2( 1,  0), texel);

                blur += SampleEdge(uv + texel * float2(-1,  1), texel);
                blur += SampleEdge(uv + texel * float2( 0,  1), texel);
                blur += SampleEdge(uv + texel * float2( 1,  1), texel);

                // 3. Normalize 3×3 blur
                float smoothEdge = blur / 9.0;

                // 4. Apply full-opacity toggle
                float outlineAlpha = smoothEdge * _BaseOpacity;

                // Spine characters are not in the depth texture: hide outlines behind them
                outlineAlpha *= 1.0 - tex2D(_OutlineSpineMask, uv).r;

                // Original color
                float4 col = tex2D(_MainTex, uv);

                // Outline color (premultiplied with its own alpha)
                float3 outCol = _OutlineColor.rgb;

                // Composite: lerp from base to outline by outline alpha
                float3 finalRgb = lerp(col.rgb, outCol, outlineAlpha);

                return float4(finalRgb, col.a);
            }
            ENDCG
        }

        // Pass 1: Spine coverage mask, drawn by OutlinePostEffect
        Pass
        {
            Blend One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            struct v2f
            {
                float4 pos       : SV_POSITION;
                float2 uv        : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float  alpha     : TEXCOORD2;
            };

            v2f vert(float4 vertex : POSITION, float2 uv : TEXCOORD0, float4 color : COLOR)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.uv = uv;
                o.screenPos = ComputeScreenPos(o.pos);
                o.alpha = color.a;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Raw depth compare works for both the perspective and ortho camera modes
                float sceneDepth = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos));
                #if defined(UNITY_REVERSED_Z)
                clip(i.pos.z - sceneDepth);
                #else
                clip(sceneDepth - i.pos.z);
                #endif

                float coverage = tex2D(_MainTex, i.uv).a * i.alpha;
                return coverage.xxxx;
            }
            ENDCG
        }
    }
    FallBack Off
}
