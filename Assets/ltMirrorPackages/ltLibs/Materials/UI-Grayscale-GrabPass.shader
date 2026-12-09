// Upgrade NOTE: replaced 'mul(UNITY_MATRIX_MVP,*)' with 'UnityObjectToClipPos(*)'

Shader "Custom/UI/GrayscaleGrabPass" {
	Properties{
		_Color("Main Color", Color) = (1,1,1,1)
		_MainTex("Tint Color (RGB)", 2D) = "white" {}
		_EffectAmount ("Effect Amount", Range (0, 1)) = 1.0
		_BrightnessAmount ("Brightness Amount", Range(0.0, 3)) = 1.0

		_StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255

        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0

	}

		Category{

			Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }

			SubShader {
				Stencil
				{
					Ref [_Stencil]
					Comp [_StencilComp]
					Pass [_StencilOp]
					ReadMask [_StencilReadMask]
					WriteMask [_StencilWriteMask]
				}
				GrabPass {
					Tags { "LightMode" = "Always" }
				}
				Pass {
					Tags { "LightMode" = "Always" }

					CGPROGRAM
					#pragma vertex vert
					#pragma fragment frag
					#pragma fragmentoption ARB_precision_hint_fastest
					#include "UnityCG.cginc"

					struct appdata_t {
						float4 vertex : POSITION;
						float4 color    : COLOR;
						float2 texcoord: TEXCOORD0;
					};

					struct v2f {
						float4 vertex : POSITION;
						float4 color    : COLOR;
						float4 uvgrab : TEXCOORD0;
					};

					fixed4 _Color;
					v2f vert(appdata_t v) {
						v2f o;
						o.vertex = UnityObjectToClipPos(v.vertex);
						#if UNITY_UV_STARTS_AT_TOP
						float scale = -1.0;
						#else
						float scale = 1.0;
						#endif
						o.uvgrab.xy = (float2(o.vertex.x, o.vertex.y*scale) + o.vertex.w) * 0.5;
						o.uvgrab.zw = o.vertex.zw;
						o.color = v.color * _Color;
						return o;
					}
					
					sampler2D _GrabTexture;
					float4 _GrabTexture_TexelSize;
					uniform float _EffectAmount;
					uniform float _BrightnessAmount;

					half4 frag(v2f i) : COLOR {

						half4 sum = half4(0,0,0,0);
						#define GRABPIXEL(weight,kernelx) tex2Dproj( _GrabTexture, UNITY_PROJ_COORD(float4(i.uvgrab.x + _GrabTexture_TexelSize.x * kernelx, i.uvgrab.y, i.uvgrab.z, i.uvgrab.w))) * weight
						sum += GRABPIXEL(1, 0);
						float3 brtColor = sum.rgb * _BrightnessAmount;
						sum.rgb = lerp(brtColor, dot(brtColor, float3(0.3, 0.59, 0.11)), _EffectAmount)  * i.color;
						return sum;
					}
					ENDCG
				}

				
			}
		}
}