Shader "UI/MaskedImageBW"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _MaskTex ("Mask Texture (BW)", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float2 uv       : TEXCOORD0;
                float4 color    : COLOR;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                float2 uvMain   : TEXCOORD0;
                float2 uvMask   : TEXCOORD1;
                float4 color    : COLOR;
            };

            sampler2D _MainTex;
            sampler2D _MaskTex;
            float4 _MaskTex_ST;
            fixed4 _Color;

            v2f vert (appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uvMain = v.uv;
                o.uvMask = TRANSFORM_TEX(v.uv, _MaskTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 mainCol = tex2D(_MainTex, i.uvMain);
                fixed4 maskCol = tex2D(_MaskTex, i.uvMask);

                // Multiply alpha by mask (BW texture)
                mainCol.a *= maskCol.r;

                return mainCol * i.color;
            }
            ENDCG
        }
    }
}