// Zen Water Pond Shader:
// - 2 counter-scrolling procedural caustics layers
// - Tap Ripples (_TapRipples[4]): radial concentric rings when tapping or when fish land
// - Continuous Swipe Wake Trail (_SwipeTrail[16]): seamless ribbon wake when dragging/swiping
// - Full customizable parameters in Material & Pond Inspector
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
            #pragma multi_compile _ _WATER_RIPPLES_ON
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
                float4 color  : COLOR;
            };

            struct v2f
            {
                float4 pos      : SV_POSITION;
                float2 uv       : TEXCOORD0;
                float4 color    : COLOR;
                float3 worldPos : TEXCOORD1;
                float2 localPos : TEXCOORD2;
                float4 causticUV : TEXCOORD3;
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

            #ifdef _WATER_RIPPLES_ON
            // Radial tap / fish-landing ripples: (worldX, worldY, age 0..1, strength 0..1)
            float4 _TapRipples[4];
            // Continuous swipe polyline trail: (worldX, worldY, age 0..1, strength 0..1)
            int _SwipeTrailCount;
            float4 _SwipeTrail[16];
            float4 _TapBounds;
            float4 _TrailBounds;
            #endif

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                o.worldPos = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                o.localPos = v.vertex.xy;
                float tSpeed = _Time.y * _CausticsSpeed * 0.25;
                float2 aspectUV = v.uv * max(float2(0.1, 0.1), _CausticsAspect.xy);
                float scale1 = _CausticsScale * 0.25;
                float scale2 = scale1 * _CausticsLayer2Scale;
                o.causticUV = float4(
                    aspectUV * scale1 + _CausticsFlowDir.xy * tSpeed,
                    aspectUV * scale2 + _CausticsFlowDir.zw * tSpeed);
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
                half totalCrest = 0.0h;
                half totalTrough = 0.0h;
                float2 totalRefract = float2(0.0, 0.0);

                #ifdef _WATER_RIPPLES_ON
                float2 wPos = i.worldPos.xy;

                // 1. Radial Tap / Fish Land Ripples (gated by world AABB & per-ripple distance culling)
                bool hasTap = (_TapRipples[0].w + _TapRipples[1].w + _TapRipples[2].w + _TapRipples[3].w) > 0.001;
                float tapPad = max(0.0, _TapRippleRadius - 1.5) + 0.5;
                bool inTapBounds = hasTap
                    && wPos.x >= (_TapBounds.x - tapPad) && wPos.x <= (_TapBounds.z + tapPad)
                    && wPos.y >= (_TapBounds.y - tapPad) && wPos.y <= (_TapBounds.w + tapPad);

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
                            float maxR = radius + 1.15;
                            float distSq = dot(delta, delta);
                            if (distSq < maxR * maxR)
                            {
                                float dist = sqrt(distSq);
                                half age = (half)rp.z;
                                half strength = (half)rp.w;
                                half band = (half)(dist - radius);

                                half env = exp2(-1.442695h * band * band * tapWidth) * strength * smoothstep(0.02h, 0.14h, (half)dist);
                                half phase = band * tapFreq - age * 10.0h;
                                half waveSin, waveCos;
                                sincos(phase, waveSin, waveCos);
                                waveCos *= env;
                                waveSin *= env;

                                float2 dir = delta / (dist + 1e-4);
                                totalRefract += dir * (float)(waveSin * tapRefract);
                                totalCrest = max(totalCrest, smoothstep(0.10h, 0.52h, waveCos) * strength * tapCrestMul);
                                totalTrough = max(totalTrough, smoothstep(0.10h, 0.55h, -waveCos) * strength * 0.45h);
                            }
                        }
                    }
                }

                // 2. Continuous Kelvin V-Wake Swipe Trail (gated by world AABB & per-segment distance culling)
                int count = clamp(_SwipeTrailCount, 0, 16);
                float trailPad = 0.5;
                bool inTrailBounds = (count >= 2)
                    && wPos.x >= (_TrailBounds.x - trailPad) && wPos.x <= (_TrailBounds.z + trailPad)
                    && wPos.y >= (_TrailBounds.y - trailPad) && wPos.y <= (_TrailBounds.w + trailPad);

                if (inTrailBounds)
                {
                    float maxSegRad = max(0.05, _TrailWidth * (0.24 + max(0.4, _TrailSpread))) * 1.45;
                    float maxSegRadSq = maxSegRad * maxSegRad;
                    half trRefract = (half)_TrailRefraction;
                    half trCrestMul = (half)_TrailCrestIntensity;
                    half trTroughMul = (half)_TrailTroughIntensity;

                    float bestU = 999.0;
                    half bestAge = 1.0h;
                    half bestStrength = 0.0h;
                    float2 bestPerp = float2(0.0, 0.0);

                    for (int k = 0; k < 15; k++)
                    {
                        if (k >= count - 1) break;
                        float4 a = _SwipeTrail[k];
                        float4 b = _SwipeTrail[k + 1];
                        if (b.w <= 0.0001)
                        {
                            if (bestU < 1.35 && bestStrength > 0.001h)
                            {
                                half u = (half)bestU;
                                half p1 = (u - 0.56h) * 5.8h;
                                half p2 = (u - 0.86h) * 7.8h;
                                half p3 = (u - 0.68h) * 3.2h;
                                half primaryCrest = exp2(-1.442695h * p1 * p1);
                                half secondaryCrest = exp2(-1.442695h * p2 * p2) * 0.42h * (1.0h - bestAge * 0.35h);
                                half wakeOsc = max(0.0h, cos((u - 0.56h) * 16.0h - bestAge * 6.5h)) * exp2(-1.442695h * p3 * p3) * 0.25h;
                                half centerFurrow = exp2(-1.442695h * u * u * 7.5h) * (1.0h - bestAge * 0.40h);

                                half pushProfile = sin(saturate(u * 0.95238h) * 3.14159h) * (1.0h - smoothstep(0.85h, 1.30h, u));
                                totalRefract += bestPerp * (float)(pushProfile * bestStrength * trRefract);
                                totalCrest = max(totalCrest, saturate(primaryCrest + secondaryCrest + wakeOsc) * bestStrength * trCrestMul);
                                totalTrough = max(totalTrough, centerFurrow * bestStrength * trTroughMul);
                            }
                            bestU = 999.0;
                            bestAge = 1.0h;
                            bestStrength = 0.0h;
                            bestPerp = float2(0.0, 0.0);
                            continue;
                        }

                        float strengthA = (a.w < 0.0) ? 0.0 : a.w;
                        float strengthB = b.w;

                        float2 ab = b.xy - a.xy;
                        float abLen = length(ab);
                        float2 abDir = abLen > 1e-4 ? (ab / abLen) : float2(1.0, 0.0);
                        float proj = dot(wPos - a.xy, abDir);
                        float segT = abLen > 1e-4 ? saturate(proj / abLen) : 0.0;
                        float2 closest = a.xy + ab * segT;
                        float2 diff = wPos - closest;
                        float dSq = dot(diff, diff);
                        if (dSq > maxSegRadSq) continue;
                        float d = sqrt(dSq);

                        float segAge = saturate(lerp(a.z, b.z, segT));
                        float tStr = (a.w < 0.0) ? smoothstep(0.0, 1.0, segT) : segT;
                        float segStrength = saturate(lerp(strengthA, strengthB, tStr));
                        float segRadius = max(0.05, _TrailWidth * (0.24 + segAge * max(0.4, _TrailSpread)));

                        int nextIdx = min(k + 2, 15);
                        bool isStrokeTip = (k >= count - 2) || (_SwipeTrail[nextIdx].w <= 0.0001);
                        if (isStrokeTip && proj > abLen)
                        {
                            float ahead = proj - abLen;
                            segStrength *= 1.0 - 0.35 * smoothstep(0.0, segRadius * 0.85, ahead);
                        }

                        float u = d / segRadius;
                        if (u < bestU)
                        {
                            bestU = u;
                            bestAge = (half)segAge;
                            bestStrength = (half)segStrength;
                            bestPerp = diff / (d + 1e-4);
                        }
                    }

                    if (bestU < 1.35 && bestStrength > 0.001h)
                    {
                        half u = (half)bestU;
                        half p1 = (u - 0.56h) * 5.8h;
                        half p2 = (u - 0.86h) * 7.8h;
                        half p3 = (u - 0.68h) * 3.2h;
                        half primaryCrest = exp2(-1.442695h * p1 * p1);
                        half secondaryCrest = exp2(-1.442695h * p2 * p2) * 0.42h * (1.0h - bestAge * 0.35h);
                        half wakeOsc = max(0.0h, cos((u - 0.56h) * 16.0h - bestAge * 6.5h)) * exp2(-1.442695h * p3 * p3) * 0.25h;
                        half centerFurrow = exp2(-1.442695h * u * u * 7.5h) * (1.0h - bestAge * 0.40h);

                        half pushProfile = sin(saturate(u * 0.95238h) * 3.14159h) * (1.0h - smoothstep(0.85h, 1.30h, u));
                        totalRefract += bestPerp * (float)(pushProfile * bestStrength * trRefract);
                        totalCrest = max(totalCrest, saturate(primaryCrest + secondaryCrest + wakeOsc) * bestStrength * trCrestMul);
                        totalTrough = max(totalTrough, centerFurrow * bestStrength * trTroughMul);
                    }
                }

                if (dot(totalRefract, totalRefract) > 1e-7)
                {
                    float2 refrUV = saturate(i.uv + totalRefract * 0.35);
                    baseRgb = (half3)(tex2D(_MainTex, refrUV) + _TextureSampleAdd).rgb;
                }
                #endif

                // 3. Two counter-scrolling smooth F1 Worley caustics layers (no dependent warp read)
                half caustics = 0.0h;
                if (_CausticsIntensity > 0.001)
                {
                    float2 cUv1 = i.causticUV.xy;
                    float2 cUv2 = i.causticUV.zw;
                    #ifdef _WATER_RIPPLES_ON
                    float2 refrBase = totalRefract * (_CausticsRefractScale * _CausticsScale * 0.25);
                    cUv1 += refrBase;
                    cUv2 += refrBase * _CausticsLayer2Scale;
                    #endif
                    half d1 = (half)tex2D(_CausticsTex, cUv1).r;
                    half d2 = (half)tex2D(_CausticsTex, cUv2).g;
                    half edgeLo = (half)_CausticsSoftness;
                    half edgeHi = max(edgeLo + 0.02h, (half)_CausticsThickness);
                    half c1 = smoothstep(edgeLo, edgeHi, d1);
                    half c2 = smoothstep(edgeLo, edgeHi, d2);
                    half webMix = max(c1, c2 * 0.75h);
                    half sparkleMix = c1 * c2;
                    half combined = lerp(webMix, sparkleMix, (half)_CausticsLayer2Blend);
                    caustics = saturate(combined * (half)_CausticsContrast) * (half)_CausticsIntensity;
                }

                half radial = saturate((half)length(i.uv - 0.5) * 1.85h);
                half3 waterTint = lerp((half3)_ShallowColor.rgb, (half3)_DeepColor.rgb, radial * 0.45h);
                half3 col = baseRgb * lerp(half3(1.0h, 1.0h, 1.0h), waterTint, 0.28h)
                          + (half3)_CausticsColor.rgb * (caustics * (half)_CausticsColor.a);

                #ifdef _WATER_RIPPLES_ON
                col = lerp(col, col * (half3)_DeepColor.rgb * 0.78h, saturate(totalTrough * 0.85h));
                half crestAlpha = saturate(totalCrest) * 0.72h;
                half3 crestHighlight = lerp(saturate(col + half3(0.28h, 0.34h, 0.36h)), (half3)_RippleCrestColor.rgb, 0.65h);
                col = lerp(col, crestHighlight, crestAlpha);
                #endif

                if (_DangerPulse > 0.001)
                {
                    half rimMask = smoothstep(0.32h, 0.50h, (half)length(i.uv - 0.5));
                    col = lerp(col, (half3)_DangerColor.rgb, rimMask * (half)_DangerPulse * 0.65h);
                }

                return half4(saturate(col), tex.a) * (half4)i.color;
            }
            ENDCG
        }
    }
}
