// Tints a grayscale koi sprite with one (mono) or two (bi-color) palette colors using a procedural
// "kohaku" patch mask, so all 28 koi kinds share a single texture. Also supports an animated rainbow mode.
Shader "CarpFlow/KoiTint"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _ColorA ("Color A", Color) = (1,0.3,0.2,1)
        _ColorB ("Color B", Color) = (1,0.9,0.2,1)
        _Seed ("Pattern Seed", Float) = 0
        _Rainbow ("Rainbow", Range(0,1)) = 0
        _Flash ("Flash", Range(0,1)) = 0
        _HitFlash ("Hit Flash", Range(0,1)) = 0
        _PatternScale ("Pattern Scale", Float) = 2.0
        _SwimFreq ("Swim Wave Frequency", Float) = 6.5
        _SwimAmp ("Swim Wave Amplitude", Float) = 0.0
        _FishSeed ("Fish Swim Phase Seed", Float) = 0.0
        _ColorIndexA ("Color Index A (0..6)", Float) = 0
        _ColorIndexB ("Color Index B (0..6)", Float) = 0
        _ColorblindGlyphs ("Colorblind Micro-Glyphs", Float) = 0
        _SpineA ("Spine Stations 0..3", Vector) = (0,0,0,0)
        _SpineB ("Spine Stations 4..7", Vector) = (0,0,0,0)
        _PathBend ("Path Curvature Bend", Float) = 0.0
        _AscendGlow ("Ascension Celestial Glow", Range(0,1)) = 0.0
        _Cartoon3D ("3D Cartoon Koi Mode", Float) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float2 localPos : TEXCOORD1; };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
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
            float _PathBend;
            float _AscendGlow;
            float _Cartoon3D;

            // Evaluates the C2-smooth spine vertical displacement y_s(u) in fishUV.y space
            // across 8 stations u = 0.10, 0.22, 0.34, 0.46, 0.58, 0.70, 0.82, 0.94.
            float sampleSpineY(float u)
            {
                float t = clamp((u - 0.10) * 8.3333, 0.0, 7.0);
                float4 dA = max(0.0, 1.0 - abs(t - float4(0.0, 1.0, 2.0, 3.0)) * 0.625);
                float4 dB = max(0.0, 1.0 - abs(t - float4(4.0, 5.0, 6.0, 7.0)) * 0.625);
                float4 wA = dA * dA * dA;
                float4 wB = dB * dB * dB;
                float sumW = dot(wA, 1.0) + dot(wB, 1.0) + 1e-5;
                // Negated because Bitmap +Y (down) is Unity -UV.y (up)
                return -(dot(wA, _SpineA) + dot(wB, _SpineB)) / sumW;
            }

            v2f vert (appdata v)
            {
                v2f o;
                float4 vertPos = v.vertex;
                if (_SwimAmp > 0.0001)
                {
                    vertPos.x += sin(_Time.y * _SwimFreq + v.uv.y * 4.5 + _FishSeed) * _SwimAmp * v.uv.y;
                }
                o.pos = UnityObjectToClipPos(vertPos);
                o.uv = v.uv;
                o.color = v.color;
                o.localPos = vertPos.xy;
                return o;
            }

            float3 hue2rgb(float h)
            {
                float3 k = abs(frac(h + float3(0, 2.0/3.0, 1.0/3.0)) * 6 - 3) - 1;
                return saturate(k);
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

            fixed4 frag (v2f i) : SV_Target
            {
                float2 sampleUV = i.uv;
                if (abs(_PathBend) > 0.001)
                {
                    float dx = i.uv.x - 0.54;
                    float yArc = _PathBend * (dx * dx - 0.07);
                    float slope = 2.0 * _PathBend * dx;
                    float dy = i.uv.y - 0.5 - yArc;
                    float invS = rsqrt(1.0 + slope * slope);
                    sampleUV = float2(i.uv.x + dy * slope * invS * 0.30, 0.5 + dy * invS);
                    if (sampleUV.x < 0.002 || sampleUV.x > 0.998 || sampleUV.y < 0.002 || sampleUV.y > 0.998)
                        return fixed4(0, 0, 0, 0);
                }

                fixed4 tex = tex2D(_MainTex, sampleUV);
                if (tex.a <= 0.001) return fixed4(0, 0, 0, 0);
                half lum = dot((half3)tex.rgb, half3(0.299h, 0.587h, 0.114h));

                // Normalize UV between tightly-cropped koi_body.png (320x157, used on TaskSlot)
                // and padded 16:9 Koi_Frame/frame_*.png (1280x720 / 512x288, used on Fish & UI)
                // so the bi-color pattern is 100% identical on both TaskSlot icons and swimming Fish.
                float isPaddedFrame = step(400.0, _MainTex_TexelSize.z);
                float2 fishUV = lerp(sampleUV, (sampleUV - float2(0.202, 0.253)) / float2(0.578, 0.489), isPaddedFrame);

                // Classic spotted Kohaku tattoo mask for all bi-color Koi (only active when A != B).
                // Orthogonally projects (fishUV.x, fishUV.y) onto the animated spine curve (_SpineA, _SpineB)
                // so the spotted pattern moves, bends, and tilts like a skin tattoo across all 100 swim frames.
                bool isBiColor = any(abs(_ColorA.rgb - _ColorB.rgb) > 0.01);
                bool needGlyphs = (_ColorblindGlyphs > 0.5 && _Rainbow < 0.5);
                bool useCartoon3D = (_Cartoon3D > 0.5 && _AscendGlow < 0.001);
                half3 col;
                float uRest = fishUV.x;
                float vRest = fishUV.y - 0.5;

                if (useCartoon3D)
                {
                    bool isEye = (tex.b - tex.r > 0.022h) || (lum < 0.34h && (tex.r - tex.b) < 0.12h);
                    if (isEye)
                    {
                        col = half3(saturate(tex.r * 1.09h), saturate(tex.g * 1.03h), tex.b);
                    }
                    else
                    {
                        half spotMask = smoothstep(0.14h, 0.38h, tex.r - tex.b);
                        half shade = saturate(max(tex.r, max(tex.g, tex.b)) * 1.05h);
                        half3 bodyCol = isBiColor
                            ? lerp((half3)_ColorA.rgb, (half3)_ColorB.rgb, spotMask)
                            : lerp((half3)_ColorA.rgb, saturate((half3)_ColorA.rgb * 0.80h + 0.04h), spotMask * 0.50h);

                        if (_Rainbow > 0.001)
                        {
                            half3 rainbow = (half3)hue2rgb(sampleUV.x * 1.25 - _Time.y * 0.75);
                            bodyCol = lerp(bodyCol, rainbow, (half)_Rainbow);
                        }

                        half s2 = shade * shade;
                        half s6 = s2 * s2 * s2;
                        col = bodyCol * (shade * 0.88h + 0.16h) + s6 * 0.16h;
                    }
                }
                else
                {
                    half3 baseCol = (half3)_ColorA.rgb;
                    uRest = 0.0;
                    vRest = 0.0;

                    if (isBiColor || needGlyphs)
                    {
                        float u = fishUV.x;
                        float v = fishUV.y - 0.5;
                        float ys = sampleSpineY(u);
                        float dydU = (sampleSpineY(u + 0.07) - sampleSpineY(u - 0.07)) * 7.1428;
                        float dv = v - ys;
                        float dvRot = clamp(dv, -0.14, 0.14);
                        float slopeSq = 0.2265 * dydU * dydU;
                        uRest = u + (0.35 * dvRot * dydU) / (1.0 + slopeSq);
                        vRest = dv * rsqrt(1.0 + slopeSq);

                        if (isBiColor)
                        {
                            float s = _Seed * 6.2831;
                            float2 p = float2((uRest - 0.5) * 1.65, vRest * 0.95 * smoothstep(0.08, 0.26, uRest));
                            float n = sin(p.x * 11.0 + s) * sin(p.y * 9.0 + s * 1.7) + 0.6 * sin((p.x + p.y) * 7.0 - s * 0.6);
                            half mask = (half)smoothstep(0.02, 0.18, n);
                            baseCol = lerp((half3)_ColorA.rgb, (half3)_ColorB.rgb, mask);
                        }
                    }

                    if (_Rainbow > 0.001)
                    {
                        half3 rainbow = (half3)hue2rgb(fishUV.x * 1.2 + _Time.y * 0.8);
                        baseCol = lerp(baseCol, rainbow, (half)_Rainbow);
                    }

                    // keep the sprite shading: dark lines stay dark, highlights go towards white
                    half satLum = saturate(lum);
                    half l2 = satLum * satLum;
                    half l4 = l2 * l2;
                    half l8 = l4 * l4;
                    col = baseCol * saturate(lum * 1.35h) + l8 * 0.45h;
                    if (_AscendGlow > 0.001)
                    {
                        // Enhance scale contrast and rich color saturation for the Dragon without washing out into white
                        half dragonContrast = smoothstep(0.12h, 0.92h, satLum);
                        half3 richDragon = baseCol * (0.22h + 0.98h * dragonContrast) + half3(1.0h, 0.92h, 0.55h) * (l8 * l4 * 0.38h);
                        col = lerp(col, richDragon, (half)saturate(_AscendGlow));
                    }
                }

                if (needGlyphs)
                {
                    float2 glyphPosA = float2((uRest - 0.68) * 14.0, vRest * 14.0);
                    half gA = (half)sampleMicroGlyph(glyphPosA, (int)round(_ColorIndexA));
                    half gB = 0.0h;
                    if (isBiColor)
                    {
                        float2 glyphPosB = float2((uRest - 0.34) * 14.0, vRest * 14.0);
                        gB = (half)sampleMicroGlyph(glyphPosB, (int)round(_ColorIndexB));
                    }
                    half gMask = saturate(gA + gB);
                    col = lerp(col, half3(1.0h, 1.0h, 1.0h), gMask * 0.92h);
                }

                col = lerp(col, half3(1.0h, 1.0h, 1.0h), (half)saturate(max(_Flash, _HitFlash)));

                return fixed4(col, tex.a) * i.color;
            }
            ENDCG
        }
    }
}
