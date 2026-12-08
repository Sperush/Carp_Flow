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
            "Queue"="Transparent"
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
            #pragma multi_compile _ _WATER_RIPPLES_ON
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
                half4 color   : COLOR;
            };

            struct v2f
            {
                float4 pos      : SV_POSITION;
                float2 uv       : TEXCOORD0;
                half4 color     : COLOR;
                float2 worldPos : TEXCOORD1;
                float2 baseP    : TEXCOORD2;
                float2 baseNUV  : TEXCOORD3;
                float4 causticShift : TEXCOORD4;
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

            #ifdef _WATER_RIPPLES_ON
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
            half4 _RippleCrestColor;

            float4 _TapRipples[4];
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

                float2 wPos = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xy;
                o.worldPos = wPos;

                float2 baseP = (_UseWorldSpace > 0.5) ? (wPos * _WorldScale) : v.uv;
                o.baseP = baseP;

                float t = _Time.y;
                float2 shift1 = float2(t, t * 0.7) * _DistortionSpeed;
                o.baseNUV = (baseP * _DistortionScale + shift1) * 0.25;

                float cSpeed = _CausticSpeed;
                float2 flow = _FlowDirection * (t * cSpeed * 0.25);
                o.causticShift = float4(
                    flow * 0.25 + float2(t * cSpeed * 0.04, -t * cSpeed * 0.03),
                    -flow * (1.3 * 0.25) + float2(-t * cSpeed * 0.032, t * cSpeed * 0.042));

                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                // 0. Sample sprite alpha first & skip transparent pixels
                half4 tex = (half4)tex2D(_MainTex, i.uv);
                if (tex.a <= 0.001h) return half4(0.0h, 0.0h, 0.0h, 0.0h);

                // Single bilinear LUT sample supplies base noise G/B and caustic variation A
                half4 lutA = (half4)tex2D(_Water2DLutTex, i.baseNUV);
                half baseN1 = lutA.g - 0.5h;
                half baseN2 = lutA.b - 0.5h;
                half vn = lutA.a;

                float2 P = i.baseP;
                half rippleCrest = 0.0h;
                half rippleTrough = 0.0h;
                bool hasRippleActivity = false;

                #ifdef _WATER_RIPPLES_ON
                float2 wPos = i.worldPos;
                float2 totalWorldRefract = float2(0.0, 0.0);

                bool hasTap = (_TapRipples[0].w + _TapRipples[1].w + _TapRipples[2].w + _TapRipples[3].w) > 0.001;
                int count = clamp(_SwipeTrailCount, 0, 16);
                bool hasTrail = count >= 2;

                bool inTapBounds = hasTap
                    && wPos.x >= _TapBounds.x && wPos.x <= _TapBounds.z
                    && wPos.y >= _TapBounds.y && wPos.y <= _TapBounds.w;
                bool inTrailBounds = hasTrail
                    && wPos.x >= _TrailBounds.x && wPos.x <= _TrailBounds.z
                    && wPos.y >= _TrailBounds.y && wPos.y <= _TrailBounds.w;

                if (inTapBounds || inTrailBounds)
                {
                    hasRippleActivity = true;
                    half organicWaveNoise = baseN1 * 0.14h + baseN2 * 0.10h;

                    if (inTapBounds)
                    {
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
                                float maxR = 0.12 + rp.z * tapRadius + 1.1;
                                float distSq = dot(delta, delta);
                                if (distSq < maxR * maxR)
                                {
                                    float dist = sqrt(distSq);
                                    half age = (half)rp.z;
                                    half strength = (half)rp.w;
                                    half radius = 0.12h + age * (half)tapRadius;
                                    half wavyDist = (half)dist + organicWaveNoise * (0.15h + 0.35h * age);
                                    half band = wavyDist - radius;

                                    half env = exp2(-1.442695h * band * band * tapWidth) * strength * smoothstep(0.02h, 0.12h, (half)dist);
                                    half phase = band * tapFreq - age * 8.0h;
                                    half waveSin, waveCos;
                                    sincos(phase, waveSin, waveCos);
                                    waveCos *= env;
                                    waveSin *= env;

                                    float2 dir = delta / (dist + 1e-4);
                                    totalWorldRefract += dir * (float)(waveSin * tapRefract * 8.0h);

                                    half thinCrest = smoothstep(0.25h, 0.82h, waveCos) * strength * tapCrestMul;
                                    half trough = smoothstep(0.20h, 0.75h, -waveCos) * strength * 0.40h;
                                    rippleCrest = max(rippleCrest, thinCrest);
                                    rippleTrough = max(rippleTrough, trough);
                                }
                            }
                        }
                    }

                    if (inTrailBounds)
                    {
                        float trWidth = max(0.02, _TrailWidth);
                        float trSpread = max(0.05, _TrailSpread);
                        float maxSegRad = max(0.04, trWidth * (0.24 + trSpread)) * 1.5;
                        float maxSegRadSq = maxSegRad * maxSegRad;
                        half trRefract = (half)max(0.0, _TrailRefraction);
                        half trCrestMul = (half)max(0.0, _TrailCrestIntensity);
                        half trTroughMul = (half)max(0.0, _TrailTroughIntensity);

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
                                    half uWavy = max(0.0h, (half)bestU + organicWaveNoise * (0.18h + 0.45h * bestAge));

                                    half p1 = (uWavy - 0.54h) * 5.6h;
                                    half p2 = (uWavy - 0.86h) * 7.6h;
                                    half p3 = (uWavy - 0.68h) * 3.2h;
                                    half p4 = (uWavy - 0.72h) * 8.0h;

                                    half primaryCrest = exp2(-1.442695h * p1 * p1);
                                    half secondaryCrest = exp2(-1.442695h * p2 * p2) * 0.42h * (1.0h - bestAge * 0.35h);
                                    half wakeOsc = max(0.0h, cos((uWavy - 0.54h) * 16.0h - bestAge * 6.5h)) * exp2(-1.442695h * p3 * p3) * 0.25h;
                                    half centerFurrow = exp2(-1.442695h * uWavy * uWavy * 7.0h) * (1.0h - bestAge * 0.40h);
                                    half interTrough = exp2(-1.442695h * p4 * p4) * 0.42h;

                                    half slopePush = sin(saturate(uWavy * 0.95238h) * 3.14159h) * (1.0h - smoothstep(0.85h, 1.30h, uWavy));
                                    totalWorldRefract += bestPerp * (float)(slopePush * bestStrength * trRefract * 10.0h);

                                    half causticMod = 0.78h + 0.44h * saturate(baseN1 + 0.5h);
                                    half wakeCrestVal = saturate(primaryCrest + secondaryCrest + wakeOsc) * causticMod * bestStrength * trCrestMul;
                                    half wakeTroughVal = saturate(centerFurrow + interTrough) * bestStrength * trTroughMul;

                                    rippleCrest = max(rippleCrest, wakeCrestVal);
                                    rippleTrough = max(rippleTrough, wakeTroughVal);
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
                            float segRadius = max(0.04, trWidth * (0.24 + segAge * trSpread));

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
                            half uWavy = max(0.0h, (half)bestU + organicWaveNoise * (0.18h + 0.45h * bestAge));

                            half p1 = (uWavy - 0.54h) * 5.6h;
                            half p2 = (uWavy - 0.86h) * 7.6h;
                            half p3 = (uWavy - 0.68h) * 3.2h;
                            half p4 = (uWavy - 0.72h) * 8.0h;

                            half primaryCrest = exp2(-1.442695h * p1 * p1);
                            half secondaryCrest = exp2(-1.442695h * p2 * p2) * 0.42h * (1.0h - bestAge * 0.35h);
                            half wakeOsc = max(0.0h, cos((uWavy - 0.54h) * 16.0h - bestAge * 6.5h)) * exp2(-1.442695h * p3 * p3) * 0.25h;
                            half centerFurrow = exp2(-1.442695h * uWavy * uWavy * 7.0h) * (1.0h - bestAge * 0.40h);
                            half interTrough = exp2(-1.442695h * p4 * p4) * 0.42h;

                            half slopePush = sin(saturate(uWavy * 0.95238h) * 3.14159h) * (1.0h - smoothstep(0.85h, 1.30h, uWavy));
                            totalWorldRefract += bestPerp * (float)(slopePush * bestStrength * trRefract * 10.0h);

                            half causticMod = 0.78h + 0.44h * saturate(baseN1 + 0.5h);
                            half wakeCrestVal = saturate(primaryCrest + secondaryCrest + wakeOsc) * causticMod * bestStrength * trCrestMul;
                            half wakeTroughVal = saturate(centerFurrow + interTrough) * bestStrength * trTroughMul;

                            rippleCrest = max(rippleCrest, wakeCrestVal);
                            rippleTrough = max(rippleTrough, wakeTroughVal);
                        }
                    }

                    if (dot(totalWorldRefract, totalWorldRefract) > 1e-6)
                    {
                        P = (_UseWorldSpace > 0.5)
                            ? (wPos + totalWorldRefract) * _WorldScale
                            : i.uv + totalWorldRefract * 0.045;
                    }
                }
                #endif

                // 3. UV distortion & LUT caustics
                float2 dUV = P + (float2)(half2(baseN1, baseN2) * _DistortionStrength);
                float2 scaledUV = dUV * _CausticScale;

                float2 cUV1 = scaledUV * 0.25 + i.causticShift.xy;
                half d1 = (half)tex2D(_Water2DLutTex, cUV1).r * 0.25h;

                half thMul = lerp(1.0h, 0.35h + 1.3h * vn, _LineVariation);
                half fade1 = lerp(1.0h, smoothstep(0.15h, 0.6h, vn), _LineVariation);

                half th = max(_CausticThickness, 0.0001h) * thMul;
                half line1 = (1.0h - smoothstep(th * 0.2h, th, d1)) * fade1;
                half line2 = 0.0h;
                if (_SecondLayerStrength > 0.001h)
                {
                    float2 cUV2 = (scaledUV * 1.7 + float2(5.2, 1.3)) * 0.25 + i.causticShift.zw;
                    half d2 = (half)tex2D(_Water2DLutTex, cUV2).r * 0.25h;
                    half fade2 = lerp(1.0h, smoothstep(0.3h, 0.75h, 1.0h - vn), _LineVariation);
                    line2 = (1.0h - smoothstep(th * 0.15h, th * 0.7h, d2)) * _SecondLayerStrength * fade2;
                }
                half caustic = saturate(max(line1, line2)) * _CausticIntensity * _CausticColor.a;

                // 4. Water gradient & caustics
                half g = ((half)i.uv.y - 0.5h + _GradientOffset) / max(_GradientSoftness, 0.001h) + 0.5h;
                g += baseN1 * 0.25h - rippleTrough * 0.35h + rippleCrest * 0.15h;
                g = saturate(g);
                half4 water = lerp(_DeepColor, _ShallowColor, g);

                half3 col = lerp(water.rgb, _CausticColor.rgb, saturate(caustic));

                // 5. Inner edge (3 equilateral-triangle taps instead of 4)
                half edge = 0.0h;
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
                }
                col = lerp(col, _EdgeColor.rgb, edge * _EdgeColor.a);

                // 6. Texture tint blend
                col *= lerp(half3(1.0h, 1.0h, 1.0h), tex.rgb, _TextureColorBlend);

                // 7. Trough & Crest shading
                #ifdef _WATER_RIPPLES_ON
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
