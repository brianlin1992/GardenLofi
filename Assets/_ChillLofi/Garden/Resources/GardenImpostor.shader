// Draws one baked item billboard. Colour and depth were rendered from the current camera angle, so
// each pixel writes the item's real depth: fairies and other items sort against it per pixel,
// exactly like the 3D mesh would. A texture can hold several frames side by side (_FrameRect).
// _BakeShade is the same view with the sun blocked: where a live 3D item (a dragged item, a fairy)
// shadows this pixel in the realtime shadow map, the colour blends towards it. Baked items are not
// in that shadow map (their meshes are off), so their shadows are never applied twice.
Shader "Hidden/Garden/Impostor"
{
    Properties
    {
        _BakeColor ("Colour", 2D) = "white" {}
        _BakeDepth ("Depth", 2D) = "black" {}
        _BakeShade ("Colour without sun", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D(_BakeColor);
            SAMPLER(sampler_BakeColor);
            TEXTURE2D(_BakeShade);
            TEXTURE2D_FLOAT(_BakeDepth);
            float4 _BakeSize;     // texture width, height (pixels)
            float4 _BakeForward;  // camera forward at bake time (world)
            float4 _FrameRect;    // x: u offset of the frame, y: u width of a frame

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = float2(_FrameRect.x + i.uv.x * _FrameRect.y, i.uv.y);
                return o;
            }

            half4 frag(Varyings i, out float depth : SV_Depth) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BakeColor, sampler_BakeColor, i.uv);
                clip(c.a - 0.5h);
                int2 p = min(int2(i.uv * _BakeSize.xy), int2(_BakeSize.xy) - 1);
                float d = LOAD_TEXTURE2D(_BakeDepth, p).r;
                // The quad lies on a plane facing the camera; d is how far behind that plane the surface was.
                float3 surfaceWS = i.positionWS + _BakeForward.xyz * d;
                float4 cs = TransformWorldToHClip(surfaceWS);
                depth = cs.z / cs.w;

                half3 rgb = c.rgb;
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    half lit = MainLightRealtimeShadow(TransformWorldToShadowCoord(surfaceWS));
                    lit = lerp(lit, 1.0h, GetMainLightShadowFade(surfaceWS));
                    if (lit < 0.999h)
                    {
                        half3 shade = SAMPLE_TEXTURE2D(_BakeShade, sampler_BakeColor, i.uv).rgb;
                        rgb = lerp(shade, rgb, lit);
                    }
                #endif
                return half4(rgb, 1.0h);
            }
            ENDHLSL
        }
    }
}
