Shader "CarpFlow/Water2D_Mobile"
{
    Properties
    {
        [PerRendererData] _MainTex ("MainTex", 2D) = "white" {}
        _UseWorldSpace ("Use World Space", Float) = 1
        _WorldScale ("World Scale", Float) = 0.09
        _ShallowColor ("Shallow Color", Color) = (0.5568628, 0.85810244, 0.8784314, 1)
        _DeepColor ("Deep Color", Color) = (0.3019608, 0.6407578, 0.76862746, 1)
        _GradientOffset ("Gradient Offset", Float) = 0
        _GradientSoftness ("Gradient Softness", Float) = 1.42
        _CausticColor ("Caustic Color", Color) = (0.92, 1, 0.98, 0.85)
        _CausticScale ("Caustic Scale", Float) = 11
        _CausticSpeed ("Caustic Speed", Float) = 0.2
        _CausticThickness ("Caustic Thickness", Float) = 0.025
        _CausticIntensity ("Caustic Intensity", Float) = 0.44
        _SecondLayerStrength ("Second Layer Strength", Float) = 0.3
        _LineVariation ("Line Variation", Float) = 0.7
        _FlowDirection ("Flow Direction", Vector) = (0.3, 0.15, 0, 0)
        _DistortionStrength ("Distortion Strength", Float) = 0.102
        _DistortionScale ("Distortion Scale", Float) = 9.3
        _DistortionSpeed ("Distortion Speed", Float) = 0.49
        _EdgeColor ("Edge Color", Color) = (0.084905684, 0.070219986, 0.042052343, 0.88)
        _EdgeWidth ("Edge Width", Float) = 0.0149
        _EdgeSharpness ("Edge Sharpness", Float) = 1
        [Toggle(_WATER_EDGE_ON)] _EnableEdge ("Enable Inner Edge", Float) = 0
        _TextureColorBlend ("Texture Color Blend", Float) = 1

        [Header(Tap Ripple Settings)]
        _TapDuration ("Tap Duration", Float) = 0.75
        _TapRippleRadius ("Tap Max Radius", Float) = 1.5
        _TapRippleWidth ("Tap Ring Sharpness", Float) = 7.6
        _TapRippleFreq ("Tap Wave Frequency", Float) = 24
        _TapRippleRefraction ("Tap Refraction Strength", Float) = 0.035
        _TapRippleCrest ("Tap Crest Brightness", Float) = 0.85

        [Header(Continuous Swipe Trail Settings)]
        _TrailLifetime ("Trail Lifetime", Float) = 0.8
        _TrailNodeSpacing ("Trail Node Spacing", Float) = 0.094
        _TrailWidth ("Swipe Trail Width", Float) = 1.2
        _TrailSpread ("Swipe Wake Tail Spread", Float) = 4
        _TrailRefraction ("Swipe Refraction Strength", Float) = 0.048
        _TrailCrestIntensity ("Swipe Crest Brightness", Float) = 0.48
        _TrailTroughIntensity ("Swipe Furrow Depth", Float) = 0.45
        _RippleCrestColor ("Ripple Crest Color", Color) = (0.92, 0.98, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent-10"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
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
            #pragma multi_compile _ _WATER_TAP_ON
            #pragma multi_compile _ _WATER_TRAIL_ON
            #pragma shader_feature_local _WATER_EDGE_ON
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
                half4 color   : COLOR;
            };

            struct v2f
            {
                float4 pos       : SV_POSITION;
                float2 uv        : TEXCOORD0;
                half4 color      : COLOR;
                float4 causticUV : TEXCOORD1;
                float4 warpPhase : TEXCOORD3;
                #if defined(_WATER_TAP_ON) || defined(_WATER_TRAIL_ON)
                float2 worldPos  : TEXCOORD2;
                #endif
            };

            sampler2D _MainTex;
            // Global LUT set by Pond.cs via Shader.SetGlobalTexture("_Water2DLutTex", ...)
            sampler2D _Water2DLutTex;

            float _UseWorldSpace;
            float _WorldScale;
            half4 _ShallowColor;
            half4 _DeepColor;
            half _GradientOffset;
            half _GradientSoftness;
            half4 _CausticColor;
            float _CausticScale;
            float _CausticSpeed;
            half _CausticThickness;
            half _CausticIntensity;
            half _SecondLayerStrength;
            half _LineVariation;
            float2 _FlowDirection;
            half _DistortionStrength;
            float _DistortionScale;
            float _DistortionSpeed;
            half4 _EdgeColor;
            half _EdgeWidth;
            half _EdgeSharpness;
            half _TextureColorBlend;

            #ifdef _WATER_TAP_ON
            float _TapRippleRadius;
            float _TapRippleWidth;
            float _TapRippleFreq;
            float _TapRippleRefraction;
            float _TapRippleCrest;
            float4 _TapRipples[4];
            float4 _TapBounds;
            #endif

            #ifdef _WATER_TRAIL_ON
            float _TrailWidth;
            float _TrailSpread;
            float _TrailRefraction;
            float _TrailCrestIntensity;
            float _TrailTroughIntensity;
            int _SwipeSegCount;
            float4 _SwipeSegA[7];
            float4 _SwipeSegAB[7];
            float4 _TrailBounds;
            #endif

            #if defined(_WATER_TAP_ON) || defined(_WATER_TRAIL_ON)
            half4 _RippleCrestColor;
            #endif

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;

                float2 wPos = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xy;
                #if defined(_WATER_TAP_ON) || defined(_WATER_TRAIL_ON)
                o.worldPos = wPos;
                #endif

                float2 baseP = (_UseWorldSpace > 0.5) ? (wPos * _WorldScale) : v.uv;
                float2 scaledUV = baseP * _CausticScale;

                float t = _Time.y;
                float cSpeed = _CausticSpeed;
                float2 flow = _FlowDirection * (t * cSpeed * 0.25);
                float2 shift1 = flow * 0.25 + float2(t * cSpeed * 0.04, -t * cSpeed * 0.03);
                float2 shift2 = -flow * (1.3 * 0.25) + float2(-t * cSpeed * 0.032, t * cSpeed * 0.042);

                o.causticUV = float4(
                    scaledUV * 0.25 + shift1,
                    (scaledUV * 1.7 + float2(5.2, 1.3)) * 0.25 + shift2);

                float wt = t * _DistortionSpeed;
                float2 wCoord = baseP * (_DistortionScale * 0.55);
                o.warpPhase = float4(
                    wCoord.x + wCoord.y * 0.42 + wt * 1.15,
                    wCoord.y - wCoord.x * 0.38 - wt * 0.95,
                    wCoord.x * 0.72 - wCoord.y * 0.85 - wt * 1.30,
                    wCoord.y * 0.80 + wCoord.x * 0.65 + wt * 1.05);

                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                // 0. Sample sprite alpha first & skip transparent pixels
                half4 tex = (half4)tex2D(_MainTex, i.uv);
                if (tex.a <= 0.001h) return half4(0.0h, 0.0h, 0.0h, 0.0h);

                float4 cUV = i.causticUV;
                half rippleCrest = 0.0h;
                half rippleTrough = 0.0h;

                #if defined(_WATER_TAP_ON) || defined(_WATER_TRAIL_ON)
                bool hasRippleActivity = false;
                float2 wPos = i.worldPos;
                float2 totalWorldRefract = float2(0.0, 0.0);
                #endif

                #ifdef _WATER_TAP_ON
                bool inTapBounds = wPos.x >= _TapBounds.x && wPos.x <= _TapBounds.z
                                && wPos.y >= _TapBounds.y && wPos.y <= _TapBounds.w;
                if (inTapBounds)
                {
                    hasRippleActivity = true;
                    float tapRadius = max(0.1, _TapRippleRadius);
                    half tapWidth = (half)max(0.5, _TapRippleWidth);
                    half tapFreq = (half)max(1.0, _TapRippleFreq);
                    half tapRefract = (half)max(0.0, _TapRippleRefraction);
                    half tapCrestMul = (half)max(0.0, _TapRippleCrest);

                    [unroll]
                    for (int rIdx = 0; rIdx < 4; rIdx++)
                    {
                        float4 rp = _TapRipples[rIdx];
                        if (rp.w > 0.001)
                        {
                            float2 delta = wPos - rp.xy;
                            float radius = 0.12 + rp.z * tapRadius;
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
                                    half phase = band * tapFreq - age * 8.0h;
                                    half waveSin, waveCos;
                                    sincos(phase, waveSin, waveCos);
                                    waveCos *= env;
                                    waveSin *= env;

                                    float2 dir = delta * invDist;
                                    totalWorldRefract += dir * (float)(waveSin * tapRefract * 8.0h);

                                    half thinCrest = saturate((waveCos - 0.25h) * 1.75h) * strength * tapCrestMul;
                                    half trough = saturate((-waveCos - 0.20h) * 1.82h) * strength * 0.40h;
                                    rippleCrest = max(rippleCrest, thinCrest);
                                    rippleTrough = max(rippleTrough, trough);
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
                    hasRippleActivity = true;
                    float trWidth = max(0.02, _TrailWidth);
                    float trSpread = max(0.05, _TrailSpread);
                    half trRefract = (half)max(0.0, _TrailRefraction);
                    half trCrestMul = (half)max(0.0, _TrailCrestIntensity);
                    half trTroughMul = (half)max(0.0, _TrailTroughIntensity);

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
                        half p1 = (u - 0.54h) * 3.8h;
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

                        totalWorldRefract += perp * (float)(pushProfile * bestStrength * trRefract * 10.0h);
                        rippleCrest = max(rippleCrest, saturate(primaryCrest + secondaryCrest) * bestStrength * trCrestMul);
                        rippleTrough = max(rippleTrough, centerFurrow * bestStrength * trTroughMul);
                    }
                }
                #endif

                #if defined(_WATER_TAP_ON) || defined(_WATER_TRAIL_ON)
                if (dot(totalWorldRefract, totalWorldRefract) > 1e-6)
                {
                    float2 refrOffset = (_UseWorldSpace > 0.5)
                        ? (totalWorldRefract * (_WorldScale * _CausticScale * 0.25))
                        : (totalWorldRefract * (0.045 * _CausticScale * 0.25));
                    cUV.xy += refrOffset;
                    cUV.zw += refrOffset * 1.7;
                }
                #endif

                // Dynamic analytic organic wave bend (0 extra tex2D fetches, half ALU only)
                half warpAmt = clamp(_DistortionStrength, 0.0h, 0.5h) * 0.14h;
                half2 ws1, wc1;
                sincos((half2)i.warpPhase.xy, ws1, wc1);
                half2 ws2 = sin((half2)i.warpPhase.zw);
                cUV.xy += (float2)((half2(ws1.y, wc1.x) * 0.72h + ws2 * 0.42h) * warpAmt);
                cUV.zw += (float2)((half2(-ws2.y, ws2.x) * 0.68h + half2(wc1.y, -ws1.x) * 0.45h) * (warpAmt * 1.25h));

                // 3. Two independent LUT caustic fetches (also supply base noise G and variation A)
                half4 lut1 = (half4)tex2D(_Water2DLutTex, cUV.xy);
                half4 lut2 = (half4)tex2D(_Water2DLutTex, cUV.zw);

                half d1 = lut1.r * 0.25h;
                half d2 = lut2.r * 0.25h;
                half baseN1 = lut1.g - 0.5h;
                half vn = lut1.a;

                half thMul = lerp(1.0h, 0.35h + 1.3h * vn, _LineVariation);
                half fade1 = lerp(1.0h, saturate((vn - 0.15h) * 2.22h), _LineVariation);

                half th = max(_CausticThickness, 0.0001h) * thMul;
                half invTh = 1.0h / max(th * 0.8h, 0.0001h);
                half line1 = saturate((th - d1) * invTh) * fade1;
                half line2 = 0.0h;
                if (_SecondLayerStrength > 0.001h)
                {
                    half fade2 = lerp(1.0h, saturate((0.70h - vn) * 2.22h), _LineVariation);
                    line2 = saturate((th * 0.7h - d2) * (invTh * 1.45h)) * _SecondLayerStrength * fade2;
                }
                half caustic = saturate(max(line1, line2) + line1 * line2 * 0.45h) * _CausticIntensity * _CausticColor.a;

                // 4. Water gradient & caustics
                half g = ((half)i.uv.y - 0.5h + _GradientOffset) / max(_GradientSoftness, 0.001h) + 0.5h;
                g += baseN1 * 0.25h - rippleTrough * 0.35h + rippleCrest * 0.15h;
                g = saturate(g);
                half4 water = lerp(_DeepColor, _ShallowColor, g);

                half3 col = lerp(water.rgb, _CausticColor.rgb, saturate(caustic));

                // 5. Optional inner edge (off by default via _WATER_EDGE_ON)
                half edge = 0.0h;
                #ifdef _WATER_EDGE_ON
                if (_EdgeWidth > 0.0001h)
                {
                    half ew = _EdgeWidth;
                    half sum = (half)tex2D(_MainTex, i.uv + half2(0.0h, ew)).a
                             + (half)tex2D(_MainTex, i.uv + half2(0.866025h * ew, -0.5h * ew)).a
                             + (half)tex2D(_MainTex, i.uv + half2(-0.866025h * ew, -0.5h * ew)).a;
                    half avg = sum * 0.333333h;
                    edge = saturate((1.0h - avg) * 2.0h);
                    if (abs(_EdgeSharpness - 1.0h) > 0.01h)
                    {
                        edge = pow(edge, max(_EdgeSharpness, 0.01h));
                    }
                    col = lerp(col, _EdgeColor.rgb, edge * _EdgeColor.a);
                }
                #endif

                // 6. Texture tint blend
                col *= lerp(half3(1.0h, 1.0h, 1.0h), tex.rgb, _TextureColorBlend);

                // 7. Trough & Crest shading
                #if defined(_WATER_TAP_ON) || defined(_WATER_TRAIL_ON)
                if (hasRippleActivity)
                {
                    half innerMask = saturate(1.0h - edge * 0.85h);
                    half3 crestCol = _RippleCrestColor.rgb;
                    col = lerp(col, col * _DeepColor.rgb * 0.72h, saturate(rippleTrough * innerMask * 0.85h));
                    half3 crestTarget = lerp(saturate(col + half3(0.28h, 0.34h, 0.36h)), crestCol, 0.65h);
                    col = lerp(col, crestTarget, saturate(rippleCrest * innerMask * _RippleCrestColor.a * 0.72h));
                }
                #endif

                return half4(col * i.color.rgb, saturate(tex.a * water.a * i.color.a));
            }
            ENDCG
        }
    }
}
