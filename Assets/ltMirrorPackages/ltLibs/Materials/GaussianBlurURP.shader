Shader "Custom/GaussianBlurURP"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _BlurSize ("Blur Size", Range(0, 10)) = 1
        _Sigma ("Sigma", Range(0.1, 10.0)) = 2.0
        _Color ("Tint Color", Color) = (1,1,1,1)
    }
    
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 100

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color    : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                fixed4 color    : COLOR;
                float4 vertex : SV_POSITION;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BlurSize;
            float _Sigma;
            float4 _Color; // Added Color property

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            float Gaussian(float x, float sigma)
            {
                return exp(- (x * x) / (2.0 * sigma * sigma)) / (2.0 * 3.141592 * sigma * sigma);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Gaussian kernel radius based on blur size
                int radius = int(ceil(_BlurSize * 2));
                
                // Calculate Gaussian weights
                float sum = 0.0;
                float3 color = float3(0.0, 0.0, 0.0);

                for (int x = -radius; x <= radius; ++x)
                {
                    for (int y = -radius; y <= radius; ++y)
                    {
                        float2 offset = float2(x, y) * _BlurSize * _MainTex_TexelSize.xy;
                        float weight = Gaussian(length(float2(x, y)), _Sigma);
                        color += tex2D(_MainTex, i.uv + offset).rgb * weight;
                        sum += weight;
                    }
                }

                float4 finalColor = float4(color / sum, 1.0);
                return finalColor * _Color * i.color; // Apply tint color
            }
            ENDCG
        }
    }
    
    FallBack "Diffuse"
}
