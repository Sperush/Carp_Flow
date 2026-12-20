Shader "CarpFlow/KoiCartoon3D"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _ColorA ("Color A", Color) = (1, 0.22, 0.10, 1)
        _ColorB ("Color B", Color) = (1, 0.22, 0.10, 1)
        _Color ("Legacy Tint", Color) = (1, 1, 1, 1)
        _Seed ("Pattern Seed", Float) = 0
        _Rainbow ("Rainbow", Range(0, 1)) = 0
        _Flash ("Flash", Range(0, 1)) = 0
        _HitFlash ("Hit Flash", Range(0, 1)) = 0
        _Alpha ("Alpha", Range(0, 1)) = 1
        _ColorIndexA ("Color Index A (0..6)", Float) = 0
        _ColorIndexB ("Color Index B (0..6)", Float) = 0
        _ColorblindGlyphs ("Colorblind Micro-Glyphs", Float) = 0
        _ShadowTint ("Shadow Tint", Color) = (0.76, 0.80, 0.90, 1)
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.28
        _Gloss ("Cartoon Specular Gloss", Range(0, 1)) = 0.35
        _WaterTint ("Underwater Tint", Color) = (0.14, 0.52, 0.66, 1)
        _WaterDepthStrength ("Underwater Depth Strength", Range(0, 0.6)) = 0.24
        _BlinkRate ("Eye Blink Speed", Range(0, 3)) = 1.0
        _BlinkPhase ("Eye Blink Phase", Float) = 0.0
        _BlinkOverride ("Eye Blink Override", Range(0, 1)) = 0.0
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
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            float4 _BaseMap_ST;
            half4 _ColorA;
            half4 _ColorB;
            half4 _Color;
            float _Seed;
            float _Rainbow;
            float _Flash;
            float _HitFlash;
            float _Alpha;
            float _ColorIndexA;
            float _ColorIndexB;
            float _ColorblindGlyphs;
            half4 _ShadowTint;
            float _RimStrength;
            float _Gloss;
            half4 _WaterTint;
            float _WaterDepthStrength;
            float _BlinkRate;
            float _BlinkPhase;
            float _BlinkOverride;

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
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                float3 clipPosWS = posWS;
                clipPosWS.z -= 0.85 * unity_OrthoParams.w;
                OUT.positionCS = TransformWorldToHClip(clipPosWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half3 hue2rgb(float h)
            {
                float3 k = abs(frac(h + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0;
                return (half3)saturate(k);
            }

            float sampleMicroGlyph(float2 p, int idx)
            {
                float r = length(p);
                if (r > 1.05) return 0.0;
                float d = 1.0;
                if (idx == 0) d = r - 0.55;
                else if (idx == 1) d = (abs(p.x) + abs(p.y)) - 0.68;
                else if (idx == 2) d = max(abs(p.x) * 0.866 + p.y * 0.5, -p.y) - 0.42;
                else if (idx == 3) d = min(max(abs(p.x) - 0.18, abs(p.y) - 0.62), max(abs(p.x) - 0.62, abs(p.y) - 0.18));
                else if (idx == 4) d = abs(r - 0.52) - 0.16;
                else if (idx == 5) d = max(abs(p.x) - 0.55, abs(abs(p.y) - 0.28) - 0.12);
                else
                {
                    d = abs(p.y - abs(p.x) * 0.65 + 0.18) - 0.16;
                    d = max(d, abs(p.x) - 0.58);
                }
                return 1.0 - smoothstep(-0.08, 0.08, d);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);

                // Exact UV island bounds from Tools/generate_koi_cartoon.py
                bool isEye = (uv.x >= 0.59 && uv.x <= 0.99 && uv.y >= 0.61 && uv.y <= 0.99);
                bool isBody = (uv.x >= 0.01 && uv.x <= 0.57 && uv.y >= 0.17 && uv.y <= 0.99);

                float uBody = saturate((uv.x - 0.02) / 0.54);
                float vBody = saturate((uv.y - 0.18) / 0.80);
                float dDorsal = abs(vBody - 0.5) * 2.0; // 0 = top back, 1 = belly

                half3 albedo = tex.rgb;
                half eyelidMask = 0.0h;

                if (!isEye)
                {
                    // Cheek blush mask matching EYE_U=0.185, blush_u=0.245, blush_v=0.24 / 0.76
                    float cheekMask = 0.0;
                    float mouthMask = 0.0;
                    if (isBody)
                    {
                        float dR = length(float2((uBody - 0.245) / 0.055, (vBody - 0.240) / 0.065));
                        float dL = length(float2((uBody - 0.245) / 0.055, (vBody - 0.760) / 0.065));
                        cheekMask = max(saturate(1.0 - dR), saturate(1.0 - dL));
                        cheekMask = cheekMask * cheekMask;

                        float dBelly = min(vBody, 1.0 - vBody);
                        mouthMask = (1.0 - smoothstep(0.02, 0.075, uBody)) * (1.0 - smoothstep(0.06, 0.12, dBelly));
                    }

                    // Match KoiTint.shader & KoiTintUI.shader 1:1 (full single color for mono; ColorA + ColorB with zero white for bi-color)
                    float warmness = (float)(tex.r - tex.b);
                    float spotMask = smoothstep(0.14, 0.38, warmness) * (1.0 - cheekMask);
                    float isBiColor = any(abs(_ColorA.rgb - _ColorB.rgb) > 0.01h) ? 1.0 : 0.0;

                    half3 colA = _ColorA.rgb;
                    half3 colB = _ColorB.rgb;

                    if (isBody)
                    {
                        // Mono-color: 100% full solid ColorA across entire body
                        // Bi-color: ColorA base + ColorB Kohaku markings (zero white/cream)
                        half3 monoCol = colA;
                        half3 biCol = lerp(colA, colB, (half)spotMask);
                        albedo = lerp(monoCol, biCol, (half)isBiColor);

                        // Subtle painted scale shading detail without whitening
                        half scaleDetail = lerp(0.94h, 1.02h, saturate(tex.g * 1.04h));
                        albedo *= lerp(scaleDetail, 1.0h, (half)spotMask);

                        // Subtle mouth crease only
                        albedo = lerp(albedo, albedo * 0.78h, (half)(mouthMask * 0.45));
                    }
                    else
                    {
                        // All fins & tail (pectoral, dorsal, pelvic, anal, caudal, barbels): 100% full solid ColorA!
                        // Use max RGB channel (value) instead of tex.g so red pigment on fin roots never darkens the base.
                        half finVal = max(tex.r, max(tex.g, tex.b));
                        albedo = colA * lerp(0.94h, 1.03h, saturate(finVal));
                    }

                    // Animated Rainbow mode (full rainbow across body & fins without cream washout)
                    if (_Rainbow > 0.001)
                    {
                        half3 rainbow = hue2rgb((isBody ? uBody : uv.x) * 1.15 - _Time.y * 0.75);
                        if (!isBody)
                        {
                            half finVal = max(tex.r, max(tex.g, tex.b));
                            rainbow *= lerp(0.94h, 1.03h, saturate(finVal));
                        }
                        albedo = lerp(albedo, rainbow, (half)_Rainbow);
                    }

                    // Optional colorblind micro-glyphs stamped cleanly along the dorsal back
                    if (_ColorblindGlyphs > 0.5 && _Rainbow < 0.5 && isBody)
                    {
                        float vCentered = vBody - 0.5;
                        float2 glyphPosA = float2((uBody - 0.36) * 13.0, vCentered * 11.0);
                        float gA = sampleMicroGlyph(glyphPosA, (int)round(_ColorIndexA));
                        float gB = 0.0;
                        if (isBiColor > 0.5)
                        {
                            float2 glyphPosB = float2((uBody - 0.68) * 13.0, vCentered * 11.0);
                            gB = sampleMicroGlyph(glyphPosB, (int)round(_ColorIndexB));
                        }
                        half gMask = (half)saturate(gA + gB);
                        albedo = lerp(albedo, half3(1.0h, 1.0h, 1.0h), gMask * 0.92h);
                    }
                }
                else
                {
                    // Independent cute cartoon eye blinking (with occasional double-blink)
                    float blinkHash = frac(sin(_Seed * 12.9898 + _BlinkPhase * 78.233) * 43758.5453);
                    float blinkPeriod = 3.0 + blinkHash * 1.8;
                    float blinkTime = _Time.y * _BlinkRate + _BlinkPhase * 1.73 + _Seed * 0.61;
                    float cycleIdx = floor(blinkTime / blinkPeriod);
                    float tInCycle = blinkTime - cycleIdx * blinkPeriod;
                    float b1 = 1.0 - smoothstep(0.0, 0.085, abs(tInCycle - 0.10));
                    float isDouble = (frac(cycleIdx / 3.0) < 0.01) ? 1.0 : 0.0;
                    float b2 = isDouble * (1.0 - smoothstep(0.0, 0.08, abs(tInCycle - 0.31)));
                    float autoBlink = (_BlinkRate > 0.001) ? max(b1, b2) : 0.0;
                    float blink = saturate(max(_BlinkOverride, autoBlink));
                    if (blink > 0.002)
                    {
                        float blinkEase = smoothstep(0.0, 1.0, blink);
                        float2 eyeP = (uv - float2(0.79, 0.80)) / 0.160;
                        float arch = -0.16 * eyeP.x * eyeP.x;
                        float upperEdge = lerp(1.08, -0.22, blinkEase) + arch;
                        float lowerEdge = lerp(-1.08, -0.22, blinkEase * 0.68) + arch;
                        half upperMask = (half)smoothstep(upperEdge - 0.09, upperEdge + 0.09, eyeP.y);
                        half lowerMask = (half)(1.0 - smoothstep(lowerEdge - 0.09, lowerEdge + 0.09, eyeP.y));
                        eyelidMask = max(upperMask, lowerMask);

                        half3 lidCol = _ColorA.rgb;
                        if (_Rainbow > 0.001)
                        {
                            half3 rb = hue2rgb(0.22 - _Time.y * 0.75);
                            lidCol = lerp(lidCol, rb, (half)_Rainbow);
                        }
                        lidCol *= 0.94h;
                        albedo = lerp(albedo, lidCol, eyelidMask);

                        float lashBand = (1.0 - smoothstep(0.0, 0.13, abs(eyeP.y - upperEdge)))
                                       * step(abs(eyeP.x), 0.96)
                                       * smoothstep(0.12, 0.45, blinkEase);
                        albedo = lerp(albedo, half3(0.14h, 0.08h, 0.08h), (half)(lashBand * 0.92));
                    }
                }

                // Stylized cartoon URP lighting (wrapped half-Lambert + soft rim + glossy eyes)
                float3 N = normalize(IN.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                Light mainLight = GetMainLight();
                float hasLight = dot(mainLight.color, float3(1.0, 1.0, 1.0));
                float3 L = hasLight > 0.01 ? normalize(mainLight.direction) : normalize(float3(-0.35, 0.45, -0.82));
                float3 H = normalize(L + V);

                half ndl = (half)(dot(N, L) * 0.5 + 0.5);
                half toon = smoothstep(0.28h, 0.72h, ndl);
                half3 litCol = albedo * lerp(_ShadowTint.rgb, half3(1.06h, 1.05h, 1.03h), toon);

                half eyeSpecMask = isEye ? (1.0h - eyelidMask) : 0.0h;
                half specPow = isEye ? 48.0h : 20.0h;
                half specStrength = isEye ? (0.55h * eyeSpecMask) : (half)(_Gloss * 0.35);
                half spec = pow(saturate((half)dot(N, H)), specPow) * specStrength;

                half rim = pow(1.0h - saturate((half)dot(N, V)), 2.8h) * (half)_RimStrength;
                half3 finalCol = litCol + spec + rim * lerp(albedo, half3(1.0h, 1.0h, 1.0h), 0.42h);

                // Gentle underwater depth immersion & caustics based on true world Z (z < -0.22 = above surface / jumping)
                half submerge = (half)smoothstep(-0.22, 0.28, IN.positionWS.z);
                half waterMix = submerge * (half)_WaterDepthStrength;
                float c1 = sin(IN.positionWS.x * 4.8 + IN.positionWS.y * 3.6 + _Time.y * 1.9);
                float c2 = cos(IN.positionWS.x * 3.2 - IN.positionWS.y * 5.1 - _Time.y * 1.5);
                half caustic = (half)pow(saturate(c1 * c2 * 0.5 + 0.5), 4.0) * submerge * saturate((half)(-N.z)) * 0.10h;
                half3 waterAtten = lerp(half3(1.0h, 1.0h, 1.0h), _WaterTint.rgb * 1.35h, 0.60h);
                finalCol = lerp(finalCol, finalCol * waterAtten + _WaterTint.rgb * 0.12h, waterMix);
                finalCol += half3(0.55h, 0.92h, 1.0h) * caustic;

                // White flash for tap / hit / selectable pulse / gate ascension
                half flash = (half)saturate(max(_Flash, _HitFlash));
                finalCol = lerp(finalCol, half3(1.0h, 1.0h, 1.0h), flash);

                return half4(finalCol, saturate((half)_Alpha));
            }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/Lit"
}
