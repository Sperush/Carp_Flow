Shader "CarpFlow/CaveCartoon3D"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _EmissionMap ("Emission Map", 2D) = "black" {}
        _EmissionColor ("Emission Tint", Color) = (0.35, 0.90, 1.0, 1)
        _EmissionStrength ("Emission Strength", Range(0, 3)) = 1.15
        _PulseSpeed ("Glow Pulse Speed", Range(0, 5)) = 1.6
        _PulseAmount ("Glow Pulse Amount", Range(0, 0.6)) = 0.18
        _ShadowTint ("Shadow Tint", Color) = (0.58, 0.68, 0.80, 1)
        _RimColor ("Rim Color", Color) = (0.55, 0.90, 1.0, 1)
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.24
        _WaterTint ("Underwater Tint", Color) = (0.14, 0.52, 0.66, 1)
        _WaterDepthStrength ("Underwater Depth Strength", Range(0, 0.6)) = 0.14
        _Alpha ("Alpha", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            float4 _BaseMap_ST;
            half4 _EmissionColor;
            float _EmissionStrength;
            float _PulseSpeed;
            float _PulseAmount;
            half4 _ShadowTint;
            half4 _RimColor;
            float _RimStrength;
            half4 _WaterTint;
            float _WaterDepthStrength;
            float _Alpha;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 emisTex = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb;

                float3 N = normalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                Light mainLight = GetMainLight();
                float hasLight = dot(mainLight.color, float3(1.0, 1.0, 1.0));
                float3 L = hasLight > 0.01 ? normalize(mainLight.direction) : normalize(float3(-0.35, 0.55, -0.76));

                half ndl = (half)(dot(N, L) * 0.5 + 0.5);
                half toon = smoothstep(0.28h, 0.72h, ndl);
                half3 litCol = baseTex.rgb * lerp(_ShadowTint.rgb, half3(1.05h, 1.04h, 1.02h), toon);

                half rim = pow(1.0h - saturate((half)dot(N, V)), 3.0h) * (half)_RimStrength;
                half3 finalCol = litCol + rim * _RimColor.rgb;

                // Subtle underwater tint
                half waterMix = (half)_WaterDepthStrength;
                finalCol = lerp(finalCol, finalCol * lerp(half3(1.0h, 1.0h, 1.0h), _WaterTint.rgb * 1.4h, 0.5h) + _WaterTint.rgb * 0.08h, waterMix);

                // Breathing bioluminescent cave & bubble glow
                float pulse = 1.0 + sin(_Time.y * _PulseSpeed) * _PulseAmount;
                finalCol += emisTex * _EmissionColor.rgb * (half)(_EmissionStrength * pulse);

                return half4(finalCol, saturate((half)_Alpha));
            }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/Lit"
}
