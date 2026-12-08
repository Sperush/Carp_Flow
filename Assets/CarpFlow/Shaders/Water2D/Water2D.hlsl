// Water2D.hlsl
// Custom Function cho Shader Graph "Water2D" - mặt nước 2D stylized có caustic động.
// Node Custom Function gọi: Water2D_float / Water2D_half

#ifndef WATER2D_INCLUDED
#define WATER2D_INCLUDED

// Pre-baked 256x256 seamless periodic (period=4) noise LUT bound by Pond.cs:
//   R = Voronoi border distance scaled into [0, 0.25] (decode: lut.r * 0.25h)
//   G = Gradient noise A mapped [-0.5, 0.5] -> [0, 1] (decode: lut.g - 0.5h)
//   B = Gradient noise B mapped [-0.5, 0.5] -> [0, 1] (decode: lut.b - 0.5h)
//   A = Smooth value noise in [0, 1] for caustic line variation
TEXTURE2D(_Water2DLutTex);
SAMPLER(sampler_Water2DLutTex);

// Global Tap Ripples, Continuous Swipe Trail & world AABB bounds set by Pond.cs
// _TapRipples[i] = (worldX, worldY, age 0..1, strength 0..1)
// _SwipeTrail[i] = (worldX, worldY, age 0..1, signedStrength: >0 connected to prev, <0 start of stroke)
// _TapBounds / _TrailBounds = (minX, minY, maxX, maxY)
float4 _TapRipples[4];
int _SwipeTrailCount;
float4 _SwipeTrail[16];
float4 _TapBounds;
float4 _TrailBounds;
float _DangerPulse;

// ---------------------------------------------------------------------------
// Main
// ---------------------------------------------------------------------------
void Water2D_half(
    half2 UV,
    float3 WorldPos,
    bool UseWorldSpace,
    half WorldScale,
    UnityTexture2D MainTex,
    half4 VertexColor,
    half4 ShallowColor,
    half4 DeepColor,
    half GradientOffset,
    half GradientSoftness,
    half4 CausticColor,
    half CausticScale,
    half CausticSpeed,
    half CausticThickness,
    half CausticIntensity,
    half SecondLayerStrength,
    half LineVariation,
    half2 FlowDirection,
    half DistortionStrength,
    half DistortionScale,
    half DistortionSpeed,
    half4 EdgeColor,
    half EdgeWidth,
    half EdgeSharpness,
    half TextureColorBlend,
    out half3 Color,
    out half Alpha)
{
    // --- 0. Sample mask first & skip transparent pixels (74.7% of Pond, 32.6% of Lanes) ---
    half4 tex = (half4)SAMPLE_TEXTURE2D(MainTex.tex, MainTex.samplerstate, UV);
    if (tex.a <= 0.001h)
    {
        Color = half3(0.0h, 0.0h, 0.0h);
        Alpha = 0.0h;
        return;
    }

    float t = _Time.y;
    float2 wPos = WorldPos.xy;
    float2 baseP = UseWorldSpace ? wPos * (float)WorldScale : (float2)UV;
    float2 baseNUV = baseP * (float)DistortionScale;
    float2 shift1 = float2(t, t * 0.7) * (float)DistortionSpeed;
    float2 shift2 = float2(t * 0.8, t) * (float)DistortionSpeed;

    // 2 cheap bilinear LUT samples replace 2x GradientNoiseFast + ValueNoise2Fast
    half4 lutA = (half4)SAMPLE_TEXTURE2D(_Water2DLutTex, sampler_Water2DLutTex, (baseNUV + shift1) * 0.25);
    half4 lutB = (half4)SAMPLE_TEXTURE2D(_Water2DLutTex, sampler_Water2DLutTex, (baseNUV * 1.3 + float2(17.3, 5.1) - shift2) * 0.25);
    half baseN1 = lutA.g - 0.5h;
    half baseN2 = lutB.b - 0.5h;
    half vn = lutA.a;
    half vn2 = lutB.a;

    float2 totalWorldRefract = float2(0.0, 0.0);
    half rippleCrest = 0.0h;
    half rippleTrough = 0.0h;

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
        half organicWaveNoise = baseN1 * 0.14h + baseN2 * 0.10h;

        // 1. Radial Tap / Fish Land Ripples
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

                        half env = exp(-band * band * tapWidth) * strength * smoothstep(0.02h, 0.12h, (half)dist);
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

        // 2. Continuous Kelvin V-Wake Swipe Trail (per-stroke pure-geometric closest segment, zero tail seam)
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

                        half primaryCrest = exp(-(p1 * p1));
                        half secondaryCrest = exp(-(p2 * p2)) * 0.42h * (1.0h - bestAge * 0.35h);
                        half wakeOsc = max(0.0h, cos((uWavy - 0.54h) * 16.0h - bestAge * 6.5h)) * exp(-(p3 * p3)) * 0.25h;
                        half centerFurrow = exp(-(uWavy * uWavy) * 7.0h) * (1.0h - bestAge * 0.40h);
                        half interTrough = exp(-(p4 * p4)) * 0.42h;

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

                half primaryCrest = exp(-(p1 * p1));
                half secondaryCrest = exp(-(p2 * p2)) * 0.42h * (1.0h - bestAge * 0.35h);
                half wakeOsc = max(0.0h, cos((uWavy - 0.54h) * 16.0h - bestAge * 6.5h)) * exp(-(p3 * p3)) * 0.25h;
                half centerFurrow = exp(-(uWavy * uWavy) * 7.0h) * (1.0h - bestAge * 0.40h);
                half interTrough = exp(-(p4 * p4)) * 0.42h;

                half slopePush = sin(saturate(uWavy * 0.95238h) * 3.14159h) * (1.0h - smoothstep(0.85h, 1.30h, uWavy));
                totalWorldRefract += bestPerp * (float)(slopePush * bestStrength * trRefract * 10.0h);

                half causticMod = 0.78h + 0.44h * saturate(baseN1 + 0.5h);
                half wakeCrestVal = saturate(primaryCrest + secondaryCrest + wakeOsc) * causticMod * bestStrength * trCrestMul;
                half wakeTroughVal = saturate(centerFurrow + interTrough) * bestStrength * trTroughMul;

                rippleCrest = max(rippleCrest, wakeCrestVal);
                rippleTrough = max(rippleTrough, wakeTroughVal);
            }
        }
    }

    // --- 3. UV distortion (reuse baseN1/baseN2 directly even under refraction) ---
    float2 P = baseP;
    half n1 = baseN1;
    half n2 = baseN2;
    if (dot(totalWorldRefract, totalWorldRefract) > 1e-6)
    {
        P = UseWorldSpace
            ? (wPos + totalWorldRefract) * (float)WorldScale
            : (float2)UV + totalWorldRefract * 0.045;
    }
    float2 dUV = P + (float2)(half2(n1, n2) * DistortionStrength);

    // --- 4. Caustics (LUT Voronoi layers replacing 18-cell Voronoi per pixel) ---
    float2 flow = (float2)FlowDirection * (t * (float)CausticSpeed * 0.25);
    float2 scaledUV = dUV * (float)CausticScale;

    float2 cUV1 = (scaledUV + flow) * 0.25 + float2(t * (float)CausticSpeed * 0.04, -t * (float)CausticSpeed * 0.03);
    half d1 = (half)SAMPLE_TEXTURE2D(_Water2DLutTex, sampler_Water2DLutTex, cUV1).r * 0.25h;

    half thMul = lerp(1.0h, 0.35h + 1.3h * vn, LineVariation);
    half fade1 = lerp(1.0h, smoothstep(0.15h, 0.6h, vn2), LineVariation);

    half th = max(CausticThickness, 0.0001h) * thMul;
    half line1 = (1.0h - smoothstep(th * 0.2h, th, d1)) * fade1;
    half line2 = 0.0h;
    if (SecondLayerStrength > 0.001h)
    {
        float2 cUV2 = (scaledUV * 1.7 + float2(5.2, 1.3) - flow * 1.3) * 0.25 + float2(-t * (float)CausticSpeed * 0.032, t * (float)CausticSpeed * 0.042);
        half d2 = (half)SAMPLE_TEXTURE2D(_Water2DLutTex, sampler_Water2DLutTex, cUV2).r * 0.25h;
        half fade2 = lerp(1.0h, smoothstep(0.3h, 0.75h, 1.0h - vn2), LineVariation);
        line2 = (1.0h - smoothstep(th * 0.15h, th * 0.7h, d2)) * SecondLayerStrength * fade2;
    }
    half caustic = saturate(max(line1, line2)) * CausticIntensity * CausticColor.a;

    // --- 5. Water color gradient ---
    half g = (UV.y - 0.5h + GradientOffset) / max(GradientSoftness, 0.001h) + 0.5h;
    g += n1 * 0.25h - rippleTrough * 0.35h + rippleCrest * 0.15h;
    g = saturate(g);
    half4 water = lerp(DeepColor, ShallowColor, g);

    half3 col = water.rgb;
    col = lerp(col, CausticColor.rgb, saturate(caustic));

    // --- 6. Inner edge (4 diagonal taps, no pow when EdgeSharpness ~ 1) ---
    half edge = 0.0h;
    if (EdgeWidth > 0.0001h)
    {
        half ew = EdgeWidth * 0.70710678h;
        half sum = SAMPLE_TEXTURE2D(MainTex.tex, MainTex.samplerstate, UV + half2( ew,  ew)).a
                 + SAMPLE_TEXTURE2D(MainTex.tex, MainTex.samplerstate, UV + half2(-ew,  ew)).a
                 + SAMPLE_TEXTURE2D(MainTex.tex, MainTex.samplerstate, UV + half2( ew, -ew)).a
                 + SAMPLE_TEXTURE2D(MainTex.tex, MainTex.samplerstate, UV + half2(-ew, -ew)).a;
        half avg = sum * 0.25h;
        edge = saturate((1.0h - avg) * 2.0h);
        if (abs(EdgeSharpness - 1.0h) > 0.01h)
        {
            edge = pow(edge, max(EdgeSharpness, 0.01h));
        }
    }
    col = lerp(col, EdgeColor.rgb, edge * EdgeColor.a);

    // --- 7. Texture tint blend ---
    col *= lerp(half3(1.0h, 1.0h, 1.0h), tex.rgb, TextureColorBlend);

    // --- 8. Trough & Crest shading ---
    if (inTapBounds || inTrailBounds)
    {
        half innerMask = saturate(1.0h - edge * 0.85h);
        half3 crestCol = (half3)_RippleCrestColor.rgb;
        col = lerp(col, col * DeepColor.rgb * 0.72h, saturate(rippleTrough * innerMask * 0.85h));
        half3 crestTarget = lerp(saturate(col + half3(0.28h, 0.34h, 0.36h)), crestCol, 0.65h);
        col = lerp(col, crestTarget, saturate(rippleCrest * innerMask * (half)_RippleCrestColor.a * 0.72h));
    }

    Color = col * VertexColor.rgb;
    Alpha = saturate(tex.a * water.a * VertexColor.a);
}

void Water2D_float(
    float2 UV,
    float3 WorldPos,
    bool UseWorldSpace,
    float WorldScale,
    UnityTexture2D MainTex,
    float4 VertexColor,
    float4 ShallowColor,
    float4 DeepColor,
    float GradientOffset,
    float GradientSoftness,
    float4 CausticColor,
    float CausticScale,
    float CausticSpeed,
    float CausticThickness,
    float CausticIntensity,
    float SecondLayerStrength,
    float LineVariation,
    float2 FlowDirection,
    float DistortionStrength,
    float DistortionScale,
    float DistortionSpeed,
    float4 EdgeColor,
    float EdgeWidth,
    float EdgeSharpness,
    float TextureColorBlend,
    out float3 Color,
    out float Alpha)
{
    half3 c;
    half a;
    Water2D_half(
        (half2)UV, WorldPos, UseWorldSpace, (half)WorldScale, MainTex,
        (half4)VertexColor, (half4)ShallowColor, (half4)DeepColor, (half)GradientOffset, (half)GradientSoftness,
        (half4)CausticColor, (half)CausticScale, (half)CausticSpeed, (half)CausticThickness, (half)CausticIntensity,
        (half)SecondLayerStrength, (half)LineVariation, (half2)FlowDirection,
        (half)DistortionStrength, (half)DistortionScale, (half)DistortionSpeed,
        (half4)EdgeColor, (half)EdgeWidth, (half)EdgeSharpness, (half)TextureColorBlend, c, a);
    Color = (float3)c;
    Alpha = (float)a;
}

#endif // WATER2D_INCLUDED
