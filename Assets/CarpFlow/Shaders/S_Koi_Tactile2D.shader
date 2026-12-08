// Tactile 2.5D Koi Shader with GPU Vertex Swim Wave, 3 Distinct Bi-Color Archetypes
// (Type A: Half-Split 55/45, Type B: Bold Kohaku Saddle with 2px White Rim, Type C: Glowing V-Fin & Spine),
// HitFlash, and Optional Colorblind Micro-Glyphs.
Shader "CarpFlow/S_Koi_Tactile2D"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _PatternMask ("Pattern Mask (R: Primary, G: Secondary, B: Rim)", 2D) = "white" {}
        _ColorA ("Color A", Color) = (1, 0.3, 0.2, 1)
        _ColorB ("Color B", Color) = (1, 0.9, 0.2, 1)
        _Seed ("Pattern Seed (0=Mono, 1=HalfSplit, 2=Saddle, 3=VFin)", Float) = 0
        _Rainbow ("Rainbow", Range(0, 1)) = 0
        _Flash ("Flash", Range(0, 1)) = 0
        _HitFlash ("Hit Flash", Range(0, 1)) = 0
        _PatternScale ("Pattern Scale", Float) = 2.0
        _SwimFreq ("Swim Wave Frequency", Float) = 6.5
        _SwimAmp ("Swim Wave Amplitude", Float) = 0.012
        _FishSeed ("Fish Swim Phase Seed", Float) = 0.0
        _ColorIndexA ("Color Index A (0..6)", Float) = 0
        _ColorIndexB ("Color Index B (0..6)", Float) = 0
        _ColorblindGlyphs ("Colorblind Micro-Glyphs", Float) = 0
        _SpineA ("Spine Stations 0..3", Vector) = (0, 0, 0, 0)
        _SpineB ("Spine Stations 4..7", Vector) = (0, 0, 0, 0)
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
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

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
                float2 localPos : TEXCOORD1;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            sampler2D _PatternMask;
            fixed4 _ColorA;
            fixed4 _ColorB;
            float _Seed;
            float _Rainbow;
            float _Flash;
            float _HitFlash;
            float _PatternScale;
            float _SwimFreq;
            float _SwimAmp;
            float _FishSeed;
            float _ColorIndexA;
            float _ColorIndexB;
            float _ColorblindGlyphs;
            float4 _SpineA;
            float4 _SpineB;

            float sampleSpineY(float u)
            {
                float t = clamp((u - 0.10) * 8.3333, 0.0, 7.0);
                float4 dA = max(0.0, 1.0 - abs(t - float4(0.0, 1.0, 2.0, 3.0)) * 0.625);
                float4 dB = max(0.0, 1.0 - abs(t - float4(4.0, 5.0, 6.0, 7.0)) * 0.625);
                float4 wA = dA * dA * dA;
                float4 wB = dB * dB * dB;
                float sumW = dot(wA, 1.0) + dot(wB, 1.0) + 1e-5;
                return -(dot(wA, _SpineA) + dot(wB, _SpineB)) / sumW;
            }

            v2f vert(appdata v)
            {
                v2f o;
                float4 vertPos = v.vertex;
                // GPU Vertex Sine Wave Deformation
                vertPos.x += sin(_Time.y * _SwimFreq + v.uv.y * 4.5 + _FishSeed) * _SwimAmp * v.uv.y;
                o.pos = UnityObjectToClipPos(vertPos);
                o.uv = v.uv;
                o.color = v.color;
                o.localPos = vertPos.xy;
                return o;
            }

            float3 hue2rgb(float h)
            {
                float3 k = abs(frac(h + float3(0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0;
                return saturate(k);
            }

            // Procedural SDF micro-glyphs for 7 base colors (0..6)
            float sampleMicroGlyph(float2 p, int idx)
            {
                float r = length(p);
                if (r > 1.05) return 0.0;
                float d = 1.0;
                if (idx == 0) // Circle
                {
                    d = r - 0.55;
                }
                else if (idx == 1) // Diamond / Star
                {
                    d = (abs(p.x) + abs(p.y)) - 0.68;
                }
                else if (idx == 2) // Triangle
                {
                    d = max(abs(p.x) * 0.866 + p.y * 0.5, -p.y) - 0.42;
                }
                else if (idx == 3) // Plus Cross
                {
                    d = min(max(abs(p.x) - 0.18, abs(p.y) - 0.62), max(abs(p.x) - 0.62, abs(p.y) - 0.18));
                }
                else if (idx == 4) // Ring
                {
                    d = abs(r - 0.52) - 0.16;
                }
                else if (idx == 5) // Two Bars
                {
                    d = max(abs(p.x) - 0.55, abs(abs(p.y) - 0.28) - 0.12);
                }
                else // Chevron / Wave
                {
                    d = abs(p.y - abs(p.x) * 0.65 + 0.18) - 0.16;
                    d = max(d, abs(p.x) - 0.58);
                }
                return 1.0 - smoothstep(-0.08, 0.08, d);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                if (tex.a <= 0.001) return fixed4(0, 0, 0, 0);
                float lum = dot(tex.rgb, float3(0.299, 0.587, 0.114));

                float isPaddedFrame = step(400.0, _MainTex_TexelSize.z);
                float2 fishUV = lerp(i.uv, (i.uv - float2(0.202, 0.253)) / float2(0.578, 0.489), isPaddedFrame);

                float u = fishUV.x;
                float v = fishUV.y - 0.5;
                float ys = sampleSpineY(u);
                float dydU = (sampleSpineY(u + 0.07) - sampleSpineY(u - 0.07)) * 7.1428;
                float dv = v - ys;
                float dvRot = clamp(dv, -0.14, 0.14);
                float slopeSq = 0.2265 * dydU * dydU;
                float uRest = u + (0.35 * dvRot * dydU) / (1.0 + slopeSq);
                float vRest = dv * rsqrt(1.0 + slopeSq);

                float3 baseCol = _ColorA.rgb;
                if (any(abs(_ColorA.rgb - _ColorB.rgb) > 0.01))
                {
                    float s = _Seed * 6.2831;
                    float2 p = float2((uRest - 0.5) * 1.65, vRest * 0.95 * smoothstep(0.08, 0.26, uRest));
                    float n = sin(p.x * 11.0 + s) * sin(p.y * 9.0 + s * 1.7) + 0.6 * sin((p.x + p.y) * 7.0 - s * 0.6);
                    float mask = smoothstep(0.02, 0.18, n);
                    baseCol = lerp(_ColorA.rgb, _ColorB.rgb, mask);
                }

                float3 rainbow = hue2rgb(fishUV.x * 1.2 + _Time.y * 0.8);
                baseCol = lerp(baseCol, rainbow, _Rainbow);

                float satLum = saturate(lum);
                float l2 = satLum * satLum;
                float l4 = l2 * l2;
                float l8 = l4 * l4;
                float3 col = baseCol * saturate(lum * 1.35) + l8 * 0.45;

                // Optional Colorblind Micro-Glyphs
                if (_ColorblindGlyphs > 0.5 && _Rainbow < 0.5)
                {
                    float2 glyphPosA = float2((uRest - 0.68) * 14.0, vRest * 14.0);
                    float gA = sampleMicroGlyph(glyphPosA, (int)round(_ColorIndexA));
                    float gB = 0.0;
                    if (any(abs(_ColorA.rgb - _ColorB.rgb) > 0.01))
                    {
                        float2 glyphPosB = float2((uRest - 0.34) * 14.0, vRest * 14.0);
                        gB = sampleMicroGlyph(glyphPosB, (int)round(_ColorIndexB));
                    }
                    float gMask = saturate(gA + gB);
                    col = lerp(col, float3(1.0, 1.0, 1.0), gMask * 0.92);
                }

                float flashVal = max(_Flash, _HitFlash);
                col = lerp(col, float3(1, 1, 1), saturate(flashVal));

                return fixed4(col, tex.a) * i.color;
            }
            ENDCG
        }
    }
}

