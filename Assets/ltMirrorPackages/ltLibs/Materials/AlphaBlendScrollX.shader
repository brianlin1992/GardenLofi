// Based on built-in "Mobile/Particles/Alpha Blended".
// Same behaviour (texture * vertex color, alpha blended, no lighting, no ZWrite, no culling)
// plus horizontal UV scrolling driven by _ScrollSpeedX (UV units per second).
Shader "ltLibs/Mobile/Particles/Alpha Blended Scroll X" {
Properties {
    _MainTex ("Particle Texture", 2D) = "white" {}
    _ScrollSpeedX ("Scroll Speed X", Float) = 0.5
}

Category {
    Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
    Blend SrcAlpha OneMinusSrcAlpha
    Cull Off Lighting Off ZWrite Off

    SubShader {
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _ScrollSpeedX;

            struct appdata_t {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_FOG_COORDS(1)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                // frac keeps the offset small so UV precision doesn't degrade over long play sessions
                o.texcoord.x += frac(_Time.y * _ScrollSpeedX);
                UNITY_TRANSFER_FOG(o, o.vertex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Wrap UV in-shader so the loop repeats even when the texture's Wrap Mode is Clamp.
                // Use derivatives of the unwrapped UV so mip selection doesn't break at the wrap seam.
                float2 uv = frac(i.texcoord);
                fixed4 col = tex2Dgrad(_MainTex, uv, ddx(i.texcoord), ddy(i.texcoord)) * i.color;
                // Fog toward black (alpha blended particles in the original use Fog Color (0,0,0,0))
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, fixed4(0,0,0,0));
                return col;
            }
            ENDCG
        }
    }
}
}
