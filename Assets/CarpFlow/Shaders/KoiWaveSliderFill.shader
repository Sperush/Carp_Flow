// Animated SDF water wave & pond ripple shader for CarpFlow V4 Loading Koi Wave Slider.
// Supports 4-theme color palettes, leading bow surge, scrolling caustics/bubbles, and UI masking.
Shader "CarpFlow/UI/KoiWaveSliderFill"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        _FillAmount ("Fill Amount", Range(0, 1)) = 0.78
        _WavePhase ("Wave Phase", Float) = 0.0
        _WaveAmp ("Wave Amplitude", Range(0, 0.25)) = 0.09
        _SurgeBoost ("Surge Boost", Range(0, 1)) = 0.0
        _RectSize ("Track Rect Size (px)", Vector) = (658.5, 70.2, 0, 0)
        _PadPx ("Outer Shadow Pad (px)", Float) = 14.0
        _RimWidthPx ("Rim Width (px)", Float) = 4.4

        _TrackColor ("Track Bg Color", Color) = (0.016, 0.102, 0.196, 0.90)
        _RimColor ("Track Rim Color", Color) = (0.373, 0.894, 1.0, 0.92)
        _BackWaveColor ("Back Wave Color", Color) = (0.012, 0.412, 0.631, 0.56)
        _WaveColor0 ("Front Wave Left", Color) = (0.008, 0.518, 0.780, 1.0)
        _WaveColor1 ("Front Wave Mid", Color) = (0.024, 0.839, 0.910, 1.0)
        _WaveColor2 ("Front Wave Crest", Color) = (0.486, 0.969, 1.0, 1.0)
        _FoamColor ("Foam Crest Color", Color) = (0.902, 0.996, 1.0, 0.90)
        _AheadRippleColor ("Ahead Ripple Color", Color) = (0.435, 0.957, 1.0, 0.26)
        _ShadowColor ("Drop Shadow Color", Color) = (0.012, 0.039, 0.102, 0.65)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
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
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _ClipRect;

            float _FillAmount;
            float _WavePhase;
            float _WaveAmp;
            float _SurgeBoost;
            float4 _RectSize;
            float _PadPx;
            float _RimWidthPx;

            fixed4 _TrackColor;
            fixed4 _RimColor;
            fixed4 _BackWaveColor;
            fixed4 _WaveColor0;
            fixed4 _WaveColor1;
            fixed4 _WaveColor2;
            fixed4 _FoamColor;
            fixed4 _AheadRippleColor;
            fixed4 _ShadowColor;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = IN.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            float sdPill(float2 p, float2 halfSize, float r)
            {
                float2 inner = max(halfSize - float2(r, r), 0.0);
                float2 q = abs(p) - inner;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            fixed3 compositeOver(fixed3 dstRgb, fixed3 srcRgb, float srcA)
            {
                return lerp(dstRgb, srcRgb, saturate(srcA));
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 trackSize = max(_RectSize.xy, float2(64.0, 24.0));
                float pad = max(2.0, _PadPx);
                float2 fullSize = trackSize + float2(pad * 2.0, pad * 2.0);
                float2 pFull = IN.texcoord * fullSize;
                float2 p = pFull - 0.5 * fullSize;
                float2 halfTrack = 0.5 * trackSize;
                float radius = halfTrack.y;

                // 1. Pill signed distance & soft outer drop shadow (Figma: y=+4px down -> -8.8px in UI Y-up)
                float dPill = sdPill(p, halfTrack, radius);
                float dShadow = sdPill(p - float2(0.0, -7.5), halfTrack, radius);
                float shadowAlpha = _ShadowColor.a * exp(-max(dShadow, 0.0) * max(dShadow, 0.0) / 42.0) * smoothstep(-1.0, 1.5, dPill);

                float fill = saturate(_FillAmount);
                float u = saturate((p.x + halfTrack.x) / trackSize.x);
                float v = saturate((p.y + halfTrack.y) / trackSize.y);
                float xPx = p.x + halfTrack.x;
                float yPx = p.y + halfTrack.y;
                float fillPx = fill * trackSize.x;

                // 2. Pill Interior Base
                fixed3 rgb = _TrackColor.rgb;
                float trackBaseA = _TrackColor.a;

                // Animated Ahead Pond Ripples (visible ahead of wave front)
                float aheadMask = smoothstep(fillPx - 12.0, fillPx + 24.0, xPx);
                if (aheadMask > 0.01)
                {
                    float rWave = 0.49 + 0.055 * sin(u * 26.0 - _WavePhase * 0.9);
                    float dRip = abs((v - rWave) * trackSize.y);
                    float ripA = smoothstep(3.2, 0.8, dRip) * 0.85 * aheadMask;

                    // Drifting gentle ripples dots
                    float2 b1Pos = float2(lerp(fillPx + 18.0, trackSize.x - 16.0, frac(0.32 + _WavePhase * 0.025)), 0.62 * trackSize.y);
                    float2 b2Pos = float2(lerp(fillPx + 14.0, trackSize.x - 14.0, frac(0.74 + _WavePhase * 0.018)), 0.31 * trackSize.y);
                    float db1 = smoothstep(4.5, 2.2, length(float2(xPx, yPx) - b1Pos));
                    float db2 = smoothstep(3.8, 1.8, length(float2(xPx, yPx) - b2Pos));
                    float totalAhead = saturate(max(ripA, max(db1, db2))) * _AheadRippleColor.a * aheadMask;
                    rgb = compositeOver(rgb, _AheadRippleColor.rgb, totalAhead);
                }

                // 3. Fluid Leading Front & Dual-Layer Sinusoidal Waves
                float fillActive = smoothstep(0.0, 0.022, fill);
                float amp = _WaveAmp + _SurgeBoost * 0.032;

                // Curved surge nose around fillPx (rounded organic crest toward right)
                float noseCurve = (9.5 + _SurgeBoost * 4.0) * sin(v * 3.14159265)
                                + (3.2 + _SurgeBoost * 2.5) * sin(_WavePhase * 2.2 + v * 5.2);
                float backFrontX = fillPx - 6.0 + noseCurve * 0.85;
                float frontX = fillPx + noseCurve;
                float backHoriz = smoothstep(backFrontX + 2.5, backFrontX - 3.5, xPx) * fillActive;
                float frontHoriz = smoothstep(frontX + 2.5, frontX - 3.5, xPx) * fillActive;

                // Back darker wave layer
                float vBack = 0.69 + (amp * 1.05) * sin(u * 20.5 - _WavePhase * 1.15 + 1.3)
                                   + (amp * 0.40) * sin(u * 35.0 + _WavePhase * 0.72);
                float backYMask = smoothstep((vBack * trackSize.y) + 1.4, (vBack * trackSize.y) - 1.4, yPx);
                float backAlpha = backYMask * backHoriz * _BackWaveColor.a;
                rgb = compositeOver(rgb, _BackWaveColor.rgb, backAlpha);
                trackBaseA = max(trackBaseA, backAlpha);

                // Front gradient wave layer
                float swellTail = 0.11 * smoothstep(0.42, 0.96, u / max(fill, 0.02));
                float vFront = 0.56 + swellTail
                             + amp * sin(u * 19.5 - _WavePhase * 1.65)
                             + (amp * 0.36) * cos(u * 32.0 - _WavePhase * 2.30);
                float frontTopPx = vFront * trackSize.y;
                float frontYMask = smoothstep(frontTopPx + 1.4, frontTopPx - 1.4, yPx);
                float frontBodyAlpha = frontYMask * frontHoriz;

                // Horizontal 3-stop gradient along filled water (0 -> 0.62 -> 1.0 of active span)
                float gradT = saturate(xPx / max(fillPx, 24.0));
                fixed3 frontGrad = gradT < 0.62
                    ? lerp(_WaveColor0.rgb, _WaveColor1.rgb, gradT / 0.62)
                    : lerp(_WaveColor1.rgb, _WaveColor2.rgb, (gradT - 0.62) / 0.38);

                // Animated underwater caustic highlights & drifting bubbles inside front wave
                float caustic1Wave = 0.33 + 0.065 * sin(u * 16.0 - _WavePhase * 1.35 + 0.5);
                float caustic2Wave = 0.19 + 0.045 * cos(u * 19.0 - _WavePhase * 1.05);
                float dCaust1 = abs((v - caustic1Wave) * trackSize.y);
                float dCaust2 = abs((v - caustic2Wave) * trackSize.y);
                float caustMask1 = smoothstep(3.4, 1.0, dCaust1) * smoothstep(fillPx * 0.42, fillPx * 0.72, xPx) * smoothstep(fillPx - 4.0, fillPx - 18.0, xPx);
                float caustMask2 = smoothstep(2.6, 0.7, dCaust2) * smoothstep(fillPx * 0.55, fillPx * 0.80, xPx) * smoothstep(fillPx - 4.0, fillPx - 16.0, xPx);
                frontGrad = lerp(frontGrad, float3(1, 1, 1), saturate(caustMask1 * 0.42 + caustMask2 * 0.30));

                // 4 animated drifting micro-bubbles in water body behind koi
                float bMin = max(18.0, fillPx - 190.0);
                float bMax = max(bMin + 24.0, fillPx - 12.0);
                for (int bi = 0; bi < 4; bi++)
                {
                    float fi = (float)bi;
                    float scroll = frac(0.18 * fi + _WavePhase * (0.045 + 0.012 * fi));
                    float bx = lerp(bMax, bMin, scroll);
                    float by = (0.24 + 0.11 * fmod(fi * 1.7, 3.0) + 0.05 * sin(_WavePhase * 2.0 + fi)) * trackSize.y;
                    float br = 3.2 + 0.7 * (fi % 2);
                    float ba = smoothstep(br + 1.2, br - 0.8, length(float2(xPx - bx, yPx - by))) * (0.65 - 0.35 * scroll);
                    frontGrad = lerp(frontGrad, float3(1, 1, 1), saturate(ba));
                }

                rgb = compositeOver(rgb, frontGrad, frontBodyAlpha);
                trackBaseA = max(trackBaseA, frontBodyAlpha);

                // Crisp luminous wave crest foam ribbon along vFront + rounded bow tip
                float dCrest = abs(yPx - frontTopPx);
                float crestStroke = smoothstep(3.8, 1.1, dCrest) * frontHoriz;
                float bowHighlight = smoothstep(4.2, 1.2, abs(xPx - frontX)) * smoothstep(frontTopPx + 1.5, frontTopPx - 18.0, yPx) * step(yPx, frontTopPx + 1.5);
                float foamAlpha = saturate(max(crestStroke, bowHighlight * 0.75)) * _FoamColor.a * fillActive;
                rgb = compositeOver(rgb, _FoamColor.rgb, foamAlpha);

                // 4. Inner Track Top Inset Shadow + Top Glass Sheen
                float insetTop = smoothstep(trackSize.y - 14.0, trackSize.y, yPx) * 0.44;
                rgb = lerp(rgb, float3(0, 0, 0), insetTop);

                float sheenX = smoothstep(14.0, 26.0, xPx) * smoothstep(trackSize.x - 14.0, trackSize.x - 26.0, xPx);
                float sheenY = smoothstep(trackSize.y - 18.0, trackSize.y - 5.0, yPx) * smoothstep(trackSize.y - 1.5, trackSize.y - 5.0, yPx);
                rgb = lerp(rgb, float3(1, 1, 1), sheenX * sheenY * 0.28);

                // 5. Composite Pill Body with Outer Shadow + Crisp Rim Border
                float pillMask = smoothstep(1.0, -1.0, dPill);
                fixed4 outCol;
                outCol.rgb = lerp(_ShadowColor.rgb, rgb, pillMask);
                outCol.a = max(shadowAlpha, pillMask * trackBaseA);

                float dRim = abs(dPill + 0.5 * _RimWidthPx) - 0.5 * _RimWidthPx;
                float rimMask = smoothstep(1.0, -1.0, dRim) * _RimColor.a;
                outCol.rgb = lerp(outCol.rgb, _RimColor.rgb, saturate(rimMask / max(max(outCol.a, rimMask), 0.001)));
                outCol.a = max(outCol.a, rimMask);

                outCol.a *= IN.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                outCol.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(outCol.a - 0.001);
                #endif

                return outCol;
            }
            ENDCG
        }
    }
}
