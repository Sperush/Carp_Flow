// Zen Water Pond Shader (Mobile-Optimized):
// - 2 counter-scrolling LUT caustics layers with vertex-precomputed UVs & thresholds
// - Split global keywords (_WATER_TAP_ON, _WATER_TRAIL_ON, _WATER_DANGER_ON)
// - CPU-precomputed 7-segment swipe wake & fast polynomial bell envelopes (zero exp2/sqrt in loops)
// - Full customizable parameters in Material & Pond Inspector + UI Stencil/ClipRect support
Shader "CarpFlow/S_Pond_ZenWater"
{
    Properties
    {
        [PerRendererData] _MainTex ("Pond Texture", 2D) = "white" {}
        _ShallowColor ("Shallow Jade Color", Color) = (0.592, 0.890, 0.890, 1) // #97E3E3
        _DeepColor ("Deep Teal Color", Color) = (0.114, 0.561, 0.643, 1)       // #1D8FA4

        [Header(Caustics Settings)]
        [NoScaleOffset] _CausticsTex ("Caustics LUT (F1 Worley)", 2D) = "gray" {}
        _CausticsColor ("Caustics Color", Color) = (1, 1, 1, 1)
        _CausticsIntensity ("Caustics Intensity", Range(0, 2)) = 0.22
        _CausticsSpeed ("Caustics Speed", Float) = 0.45
        [HideInInspector] _UseCausticsPhase ("Use Caustics Phase", Float) = 0
        [HideInInspector] _CausticsPhase ("Caustics Phase", Float) = 0
        _CausticsScale ("Caustics Scale", Range(1, 20)) = 5.5
        _CausticsAspect ("Caustics Aspect (X, Y)", Vector) = (1.0, 1.0, 0, 0)
        _CausticsSoftness ("Caustics Min Threshold", Range(0.0, 0.8)) = 0.11
        _CausticsThickness ("Caustics Max Threshold", Range(0.1, 1.0)) = 0.64
        _CausticsContrast ("Caustics Brightness Boost", Range(0.5, 5.0)) = 2.2
        _CausticsWarp ("Caustics Organic Morph", Range(0, 0.15)) = 0.035
        _CausticsLayer2Scale ("Layer 2 Scale Ratio", Range(0.5, 2.5)) = 1.13
        _CausticsLayer2Blend ("Layer 2 Blend (0=Web, 1=Sparkle)", Range(0, 1)) = 1.0
        _CausticsFlowDir ("Caustics Flow Dir (L1 XY, L2 ZW)", Vector) = (1.0, 0.7, -0.8, 0.5)
        _CausticsRefractScale ("Caustics Ripple Refraction", Range(0, 5)) = 2.2

        [Header(Tap Ripple Settings)]
        _TapRippleRadius ("Tap Max Radius", Float) = 2.4
        _TapRippleWidth ("Tap Ring Sharpness", Float) = 8.5
        _TapRippleFreq ("Tap Wave Frequency", Float) = 22.0
        _TapRippleRefraction ("Tap Refraction Strength", Range(0, 0.15)) = 0.032
        _TapRippleCrest ("Tap Crest Brightness", Range(0, 2)) = 0.90

        [Header(Continuous Swipe Trail Settings)]
        _TrailWidth ("Swipe Trail Width", Float) = 0.36
        _TrailSpread ("Swipe Wake Tail Spread", Float) = 1.85
        _TrailRefraction ("Swipe Refraction Strength", Range(0, 0.15)) = 0.045
        _TrailCrestIntensity ("Swipe Crest Brightness", Range(0, 2)) = 0.95
        _TrailTroughIntensity ("Swipe Furrow Depth", Range(0, 1)) = 0.55
        _RippleCrestColor ("Ripple Crest Color", Color) = (0.90, 0.99, 1.0, 1)

        [Header(Danger Rim)]
        _DangerPulse ("Danger Pulse (0..1)", Range(0, 1)) = 0
        _DangerColor ("Danger Rim Color", Color) = (0.92, 0.18, 0.22, 1)

        // UI Stencil & Masking Properties
        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _WATER_TAP_ON
            #pragma multi_compile _ _WATER_TRAIL_ON
            #pragma multi_compile _ _WATER_DANGER_ON
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
                half4 color   : COLOR;
            };

            struct v2f
            {
                float4 pos          : SV_POSITION;
                float2 uv           : TEXCOORD0;
                half4 color         : COLOR;
                float4 causticUV    : TEXCOORD1;
                half4 causticParams : TEXCOORD2;
                #ifdef UNITY_UI_CLIP_RECT
                float2 localPos     : TEXCOORD3;
                #endif
                #if defined(_WATER_TAP_ON) || defined(_WATER_TRAIL_ON)
                float2 worldPos     : TEXCOORD4;
                #endif
                float4 warpPhase    : TEXCOORD5;
            };

            sampler2D _MainTex;
            sampler2D _CausticsTex;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            fixed4 _ShallowColor;
            fixed4 _DeepColor;
            fixed4 _CausticsColor;
            float _CausticsIntensity;
            float _CausticsSpeed;
            float _UseCausticsPhase;
            float _CausticsPhase;
            float _CausticsScale;
            float4 _CausticsAspect;
            float _CausticsThickness;
            float _CausticsSoftness;
            float _CausticsContrast;
            float _CausticsWarp;
            float _CausticsLayer2Scale;
            float _CausticsLayer2Blend;
            float4 _CausticsFlowDir;
            float _CausticsRefractScale;

            float _TapRippleRadius;
            float _TapRippleWidth;
            float _TapRippleFreq;
            float _TapRippleRefraction;
            float _TapRippleCrest;

            float _TrailWidth;
            float _TrailSpread;
            float _TrailRefraction;
            float _TrailCrestIntensity;
            float _TrailTroughIntensity;
            fixed4 _RippleCrestColor;

            float _DangerPulse;
            fixed4 _DangerColor;

            #ifdef _WATER_TAP_ON
            // Radial tap / fish-landing ripples: (worldX, worldY, age 0..1, strength 0..1)
            float4 _TapRipples[4];
            float4 _TapBounds;
            #endif

            #ifdef _WATER_TRAIL_ON
            // CPU-precomputed swipe segments:
            // _SwipeSegA[k]  = (a.x, a.y, midAge 0..1, midStrength 0..1)
            // _SwipeSegAB[k] = (ab.x, ab.y, invAbLenSq, 0)
            int _SwipeSegCount;
            float4 _SwipeSegA[7];
            float4 _SwipeSegAB[7];
            float4 _TrailBounds;
            #endif

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;

                #ifdef UNITY_UI_CLIP_RECT
                o.localPos = v.vertex.xy;
                #endif

                #if defined(_WATER_TAP_ON) || defined(_WATER_TRAIL_ON)
                o.worldPos = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xy;
                #endif

                float causticT = _UseCausticsPhase > 0.5 ? _CausticsPhase : (_Time.y * _CausticsSpeed);
                float tSpeed = causticT * 0.25;
                float2 aspectUV = v.uv * max(float2(0.1, 0.1), _CausticsAspect.xy);
                float scale1 = _CausticsScale * 0.25;
                float scale2 = scale1 * _CausticsLayer2Scale;
                o.causticUV = float4(
                    aspectUV * scale1 + _CausticsFlowDir.xy * tSpeed,
                    aspectUV * scale2 + _CausticsFlowDir.zw * tSpeed);

                float wt = causticT * 1.15;
                float2 wCoord = aspectUV * (_CausticsScale * 0.85);
                o.warpPhase = float4(
                    wCoord.x + wCoord.y * 0.40 + wt,
                    wCoord.y - wCoord.x * 0.35 - wt * 0.85,
                    wCoord.x * 0.70 - wCoord.y * 0.85 - wt * 1.10,
                    wCoord.y * 0.80 + wCoord.x * 0.65 + wt * 0.90);

                half edgeLo = (half)_CausticsSoftness;
                half invRange = (half)(1.0 / max(0.02, _CausticsThickness - _CausticsSoftness));
                half cScale = (half)(_CausticsContrast * _CausticsIntensity * _CausticsColor.a);
                o.causticParams = half4(edgeLo, invRange, cScale, (half)_CausticsLayer2Blend);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 tex = (half4)(tex2D(_MainTex, i.uv) + _TextureSampleAdd);

                #ifdef UNITY_UI_CLIP_RECT
                tex.a *= (half)UnityGet2DClipping(i.localPos, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(tex.a - 0.001h);
                #endif

                if (tex.a <= 0.001h) return half4(0.0h, 0.0h, 0.0h, 0.0h);

                half3 baseRgb = tex.rgb;
                float4 cUv = i.causticUV;

                #if defined(_WATER_TAP_ON) || defined(_WATER_TRAIL_ON)
                half totalCrest = 0.0h;
                half totalTrough = 0.0h;
                float2 totalRefract = float2(0.0, 0.0);
                float2 wPos = i.worldPos;
                #endif

                #ifdef _WATER_TAP_ON
                bool inTapBounds = wPos.x >= _TapBounds.x && wPos.x <= _TapBounds.z
                                && wPos.y >= _TapBounds.y && wPos.y <= _TapBounds.w;
                if (inTapBounds)
                {
                    float tapRad = max(0.2, _TapRippleRadius);
                    half tapWidth = (half)max(1.0, _TapRippleWidth);
                    half tapFreq = (half)_TapRippleFreq;
                    half tapRefract = (half)_TapRippleRefraction;
                    half tapCrestMul = (half)_TapRippleCrest;

                    [unroll]
                    for (int r = 0; r < 4; r++)
                    {
                        float4 rp = _TapRipples[r];
                        if (rp.w > 0.001)
                        {
                            float2 delta = wPos - rp.xy;
                            float radius = rp.z * tapRad;
                            float maxR = radius + 0.60;
                            float distSq = dot(delta, delta);
                            if (distSq < maxR * maxR)
                            {
                                float invDist = rsqrt(distSq + 1e-5);
                                float dist = distSq * invDist;
                                half band = (half)(dist - radius);
                                if (abs(band) < 0.60h)
                                {
                                    half age = (half)rp.z;
                                    half strength = (half)rp.w;
                                    half e = saturate(1.0h - band * band * tapWidth * 0.45h);
                                    half env = e * e * strength * saturate((half)dist * 8.0h);
                                    half phase = band * tapFreq - age * 10.0h;
                                    half waveSin, waveCos;
                                    sincos(phase, waveSin, waveCos);
                                    waveCos *= env;
                                    waveSin *= env;

                                    float2 dir = delta * invDist;
                                    totalRefract += dir * (float)(waveSin * tapRefract);
                                    totalCrest = max(totalCrest, saturate((waveCos - 0.10h) * 2.38h) * strength * tapCrestMul);
                                    totalTrough = max(totalTrough, saturate((-waveCos - 0.10h) * 2.22h) * strength * 0.45h);
                                }
                            }
                        }
                    }
                }
                #endif

                #ifdef _WATER_TRAIL_ON
                int segCount = clamp(_SwipeSegCount, 0, 7);
                bool inTrailBounds = (segCount > 0)
                    && wPos.x >= _TrailBounds.x && wPos.x <= _TrailBounds.z
                    && wPos.y >= _TrailBounds.y && wPos.y <= _TrailBounds.w;

                if (inTrailBounds)
                {
                    half trRefract = (half)_TrailRefraction;
                    half trCrestMul = (half)_TrailCrestIntensity;
                    half trTroughMul = (half)_TrailTroughIntensity;
                    float trWidth = max(0.02, _TrailWidth);
                    float trSpread = max(0.4, _TrailSpread);

                    float bestUSq = 1.69; // 1.3^2
                    half bestAge = 1.0h;
                    half bestStrength = 0.0h;
                    float2 bestDiff = float2(0.0, 0.0);

                    for (int k = 0; k < 7; k++)
                    {
                        if (k >= segCount) break;
                        float4 sA = _SwipeSegA[k];
                        if (sA.w <= 0.001) continue;

                        float4 sAB = _SwipeSegAB[k];
                        float2 rel = wPos - sA.xy;
                        float segT = saturate(dot(rel, sAB.xy) * sAB.z);
                        float2 diff = rel - sAB.xy * segT;
                        float dSq = dot(diff, diff);

                        float segRad = clamp(trWidth * (0.24 + sA.z * trSpread), 0.08, 1.45);
                        float segRadSq = segRad * segRad;
                        if (dSq < bestUSq * segRadSq)
                        {
                            bestUSq = dSq / segRadSq;
                            bestAge = (half)sA.z;
                            bestStrength = (half)sA.w;
                            bestDiff = diff;
                        }
                    }

                    if (bestUSq < 1.69 && bestStrength > 0.001h)
                    {
                        half u = (half)sqrt(bestUSq);
                        half p1 = (u - 0.56h) * 3.8h;
                        half c1 = saturate(1.0h - p1 * p1);
                        half primaryCrest = c1 * c1;

                        half p2 = (u - 0.86h) * 5.0h;
                        half c2 = saturate(1.0h - p2 * p2);
                        half secondaryCrest = c2 * c2 * 0.42h * (1.0h - bestAge * 0.35h);

                        half cf = saturate(1.0h - u * u * 3.4h);
                        half centerFurrow = cf * cf * (1.0h - bestAge * 0.40h);

                        half pushT = saturate(u * 1.15h);
                        half pushProfile = pushT * (1.0h - pushT) * 4.0h * saturate((1.28h - u) * 2.5h);
                        float2 perp = bestDiff * rsqrt(dot(bestDiff, bestDiff) + 1e-5);

                        totalRefract += perp * (float)(pushProfile * bestStrength * trRefract);
                        totalCrest = max(totalCrest, saturate(primaryCrest + secondaryCrest) * bestStrength * trCrestMul);
                        totalTrough = max(totalTrough, centerFurrow * bestStrength * trTroughMul);
                    }
                }
                #endif

                #if defined(_WATER_TAP_ON) || defined(_WATER_TRAIL_ON)
                if (dot(totalRefract, totalRefract) > 1e-6)
                {
                    float2 refrUV = saturate(i.uv + totalRefract * 0.35);
                    baseRgb = (half3)(tex2D(_MainTex, refrUV) + _TextureSampleAdd).rgb;
                    float2 refrBase = totalRefract * (_CausticsRefractScale * _CausticsScale * 0.25);
                    cUv.xy += refrBase;
                    cUv.zw += refrBase * _CausticsLayer2Scale;
                }
                #endif

                // 3. Two independent counter-scrolling LUT caustics layers
                half caustics = 0.0h;
                if (i.causticParams.z > 0.001h)
                {
                    half warpAmt = (half)_CausticsWarp;
                    if (warpAmt > 0.0005h)
                    {
                        half2 ws1, wc1;
                        sincos((half2)i.warpPhase.xy, ws1, wc1);
                        half2 ws2 = sin((half2)i.warpPhase.zw);
                        cUv.xy += (float2)((half2(ws1.y, wc1.x) * 0.70h + ws2 * 0.40h) * warpAmt);
                        cUv.zw += (float2)((half2(-ws2.y, ws2.x) * 0.65h + half2(wc1.y, -ws1.x) * 0.45h) * (warpAmt * 1.2h));
                    }
                    half d1 = (half)tex2D(_CausticsTex, cUv.xy).r;
                    half d2 = (half)tex2D(_CausticsTex, cUv.zw).g;
                    half edgeLo = i.causticParams.x;
                    half invRange = i.causticParams.y;
                    half c1 = saturate((d1 - edgeLo) * invRange);
                    half c2 = saturate((d2 - edgeLo) * invRange);
                    half webMix = max(c1, c2 * 0.75h);
                    half sparkleMix = c1 * c2;
                    caustics = saturate(lerp(webMix, sparkleMix, i.causticParams.w) * i.causticParams.z);
                }

                half2 uvCentered = (half2)i.uv - 0.5h;
                half radialSq = dot(uvCentered, uvCentered);
                half radial = saturate(radialSq * 2.8h);
                half3 waterTint = lerp((half3)_ShallowColor.rgb, (half3)_DeepColor.rgb, radial * 0.45h);
                half3 col = baseRgb * lerp(half3(1.0h, 1.0h, 1.0h), waterTint, 0.28h)
                          + (half3)_CausticsColor.rgb * caustics;

                #if defined(_WATER_TAP_ON) || defined(_WATER_TRAIL_ON)
                col = lerp(col, col * (half3)_DeepColor.rgb * 0.78h, saturate(totalTrough * 0.85h));
                half crestAlpha = saturate(totalCrest) * 0.72h;
                half3 crestHighlight = lerp(saturate(col + half3(0.28h, 0.34h, 0.36h)), (half3)_RippleCrestColor.rgb, 0.65h);
                col = lerp(col, crestHighlight, crestAlpha);
                #endif

                #ifdef _WATER_DANGER_ON
                half rimMask = saturate((radialSq - 0.10h) * 6.67h);
                col = lerp(col, (half3)_DangerColor.rgb, rimMask * (half)_DangerPulse * 0.65h);
                #endif

                return half4(saturate(col), tex.a) * i.color;
            }
            ENDCG
        }
    }
}
