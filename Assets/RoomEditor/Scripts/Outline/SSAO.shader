Shader "Hidden/Custom/SSAO"
{
    Properties
    {
        _MainTex    ("MainTex", 2D) = "white" {}
        _Radius     ("Radius", Float) = 0.5
        _Intensity  ("Intensity", Float) = 1.0
        _Bias       ("Bias", Float) = 0.01
        _SampleCount ("Sample Count", Range(1,32)) = 12
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4    _MainTex_TexelSize; // x = 1/width, y = 1/height
            float     _Radius;
            float     _Intensity;
            float     _Bias;
            int       _SampleCount;

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            float GetLinearDepth(float2 uv)
            {
                float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv);
                return LinearEyeDepth(raw);
            }

            // simple pseudo-random based on uv
            float2 RandomDir(float2 uv)
            {
                float n = frac(sin(dot(uv * _ScreenParams.xy, float2(12.9898, 78.233))) * 43758.5453);
                float a = n * 6.2831853; // 2*pi
                return float2(cos(a), sin(a));
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;

                // Original color
                float4 col = tex2D(_MainTex, uv);

                float centerDepth = GetLinearDepth(uv);
                if (centerDepth <= 0.0)
                {
                    // skybox / background, no AO
                    return col;
                }

                // clamp to sensible range
                int samples = clamp(_SampleCount, 1, 32);

                float occlusion = 0.0;

                // small random rotation so samples don't pattern too hard
                float2 randDir = RandomDir(uv);

                // Predefined sample directions (screen-space circle)
                float2 dirs[8];
                dirs[0] = float2(1, 0);
                dirs[1] = float2(-1, 0);
                dirs[2] = float2(0, 1);
                dirs[3] = float2(0, -1);
                dirs[4] = normalize(float2(1, 1));
                dirs[5] = normalize(float2(-1, 1));
                dirs[6] = normalize(float2(1, -1));
                dirs[7] = normalize(float2(-1, -1));

                const int MAX_SAMPLES = 32;

                [unroll]
                for (int s = 0; s < MAX_SAMPLES; s++)
                {
                    if (s >= samples) break;

                    int idx = s % 8;
                    float t = (s + 1.0) / samples;      // 0..1 distribution
                    float2 dir = dirs[idx];

                    // Rotate with a small random dir to break symmetry
                    dir = normalize(dir + randDir * 0.25);

                    // Sample farther away for later samples (spread radius)
                    float stepRadius = _Radius * t;

                    float2 offset = dir * stepRadius;
                    // convert radius-ish to uv offsets scaled by screen size
                    float2 sampleUV = uv + offset * float2(_MainTex_TexelSize.x, _MainTex_TexelSize.y);

                    // clamp to screen
                    sampleUV = clamp(sampleUV, 0.001, 0.999);

                    float sampleDepth = GetLinearDepth(sampleUV);

                    // if sample is closer than center (minus bias), it occludes
                    float rangeCheck = saturate(_Radius / (abs(centerDepth - sampleDepth) + 1e-4));
                    float occluded = (sampleDepth > 0.0 && sampleDepth < centerDepth - _Bias) ? 1.0 : 0.0;

                    occlusion += occluded * rangeCheck;
                }

                occlusion /= samples;             // 0..1
                float ao = 1.0 - occlusion * _Intensity;
                ao = saturate(ao);

                float3 finalColor = col.rgb * ao;

                return float4(finalColor, col.a);
            }
            ENDCG
        }
    }

    FallBack Off
}
