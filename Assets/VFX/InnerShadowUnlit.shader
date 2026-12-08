Shader "Custom/UIInnerShadow"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (1,1,1,1)
        
        // Điều chỉnh độ lặp lại của họa tiết chấm bi
        _RepeatCount ("Họa tiết lặp lại", Float) = 10 

        _InnerShadowColor ("Shadow Color", Color) = (0,0,0,1)
        _InnerShadowWidth ("Shadow Width", Range(0,0.5)) = 0.1
        _InnerShadowStrength ("Shadow Strength", Range(0,1)) = 0.5

        _ShadowLeft ("Shadow Left", Float) = 1
        _ShadowRight ("Shadow Right", Float) = 1
        _ShadowTop ("Shadow Top", Float) = 1
        _ShadowBottom ("Shadow Bottom", Float) = 1
    }

    SubShader
    {
        Tags { 
            "RenderPipeline"="UniversalPipeline"
            "Queue"="Transparent"
            "RenderType"="Transparent"
        }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            float4 _Color;
            float4 _MainTex_ST;
            float _RepeatCount;

            float4 _InnerShadowColor;
            float _InnerShadowWidth;
            float _InnerShadowStrength;

            float _ShadowLeft;
            float _ShadowRight;
            float _ShadowTop;
            float _ShadowBottom;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionHCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                // Tạo UV mới để lặp lại họa tiết theo chiều dài (X)
                float2 tiledUV = i.uv;
                tiledUV.x *= _RepeatCount; 

                // Lấy màu từ Texture với UV đã tile
                float4 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, tiledUV) * _Color;

                // Tính toán Shadow dựa trên UV gốc (0-1) để viền luôn đúng ở mép
                float left = (1 - smoothstep(0, _InnerShadowWidth, i.uv.x)) * _ShadowLeft;
                float right = (1 - smoothstep(0, _InnerShadowWidth, 1 - i.uv.x)) * _ShadowRight;
                float top = (1 - smoothstep(0, _InnerShadowWidth, 1 - i.uv.y)) * _ShadowTop;
                float bottom = (1 - smoothstep(0, _InnerShadowWidth, i.uv.y)) * _ShadowBottom;

                float shadow = max(max(left, right), max(top, bottom));

                col.rgb = lerp(col.rgb, _InnerShadowColor.rgb, shadow * _InnerShadowStrength);

                return col;
            }

            ENDHLSL
        }
    }
}