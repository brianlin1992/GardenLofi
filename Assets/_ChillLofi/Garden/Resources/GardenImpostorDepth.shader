// Used only while baking a billboard: writes how far each surface lies behind the billboard plane
// (along the camera forward) into a float texture.
Shader "Hidden/Garden/ImpostorDepth"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _GardenBakePlane;    // a point on the billboard plane
            float4 _GardenBakeForward;  // camera forward

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                return float4(dot(i.positionWS - _GardenBakePlane.xyz, _GardenBakeForward.xyz), 0, 0, 1);
            }
            ENDHLSL
        }
    }
}
