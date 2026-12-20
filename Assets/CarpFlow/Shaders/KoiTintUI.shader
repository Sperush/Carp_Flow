// UI-compatible Koi Tint shader for Unity Canvas Image rendering.
// Supports dual-color procedural kohaku patch pattern matching the gameplay shader,
// as well as Grayscale mode for locked fish.
Shader "CarpFlow/UI/KoiTintUI"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _ColorA ("Color A", Color) = (1, 0.3, 0.2, 1)
        _ColorB ("Color B", Color) = (1, 0.9, 0.2, 1)
        _Seed ("Pattern Seed", Float) = 0
        _PatternScale ("Pattern Scale", Float) = 2.0
        _Rainbow ("Rainbow", Range(0, 1)) = 0
        _LumBoost ("Luminance Boost", Float) = 1.35
        _SpecularStrength ("Specular Strength", Range(0, 1)) = 0.45
        _Grayscale ("Grayscale Mode", Float) = 0 // 0 = Full Color, 1 = Grayscale Locked
        _GrayscaleTint ("Grayscale Tint", Color) = (0.4, 0.42, 0.48, 1)

        // Divine Blessing Ritual Properties
        _BlessingIntensity ("Blessing Intensity", Range(0, 1)) = 0
        _BlessingFlash ("Blessing Flash", Range(0, 1)) = 0
        _BlessingColor ("Blessing Tint Color", Color) = (1.0, 0.88, 0.32, 1.0)
        _TierColor ("Tier Aura Color", Color) = (0.49, 0.91, 1.0, 1.0)
        _TierGlow ("Tier Glow Intensity", Range(0, 1)) = 0
        _TierSpeed ("Tier Wave Speed", Float) = 2.0
        _TierPrismatic ("Tier Prismatic Max", Range(0, 1)) = 0
        _SpineA ("Spine Stations 0..3", Vector) = (0, 0, 0, 0)
        _SpineB ("Spine Stations 4..7", Vector) = (0, 0, 0, 0)
        _Cartoon3D ("3D Cartoon Koi Mode", Float) = 1

        // UI Stencil & Masking Properties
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
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float2 localPos : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            fixed4 _ColorA;
            fixed4 _ColorB;
            float _Seed;
            float _PatternScale;
            float _Rainbow;
            half _LumBoost;
            half _SpecularStrength;
            float _Grayscale;
            fixed4 _GrayscaleTint;
            float _BlessingIntensity;
            float _BlessingFlash;
            fixed4 _BlessingColor;
            fixed4 _TierColor;
            float _TierGlow;
            float _TierSpeed;
            float _TierPrismatic;
            float4 _SpineA;
            float4 _SpineB;
            float _Cartoon3D;

            float3 hue2rgb(float h)
            {
                float3 k = abs(frac(h + float3(0, 2.0/3.0, 1.0/3.0)) * 6.0 - 3.0) - 1.0;
                return saturate(k);
            }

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

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.localPos = v.vertex.xy;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                half4 tex = (tex2D(_MainTex, IN.texcoord) + _TextureSampleAdd);

                #ifdef UNITY_UI_CLIP_RECT
                tex.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(tex.a - 0.001);
                #endif

                if (tex.a <= 0.001) return fixed4(0, 0, 0, 0);

                half lum = dot(tex.rgb, half3(0.299h, 0.587h, 0.114h));

                // 1. Tối ưu: Thoát sớm cho cá bị khóa (Grayscale Mode) - không tính toán màu/noise
                if (_Grayscale > 0.5)
                {
                    return fixed4(lum * _GrayscaleTint.rgb, tex.a) * IN.color;
                }

                half3 col;
                if (_Cartoon3D > 0.5)
                {
                    // Eye pixels carry a subtle cool-white tag (B - R > 0.022) or dark neutral pupil
                    bool isEye = (tex.b - tex.r > 0.022h) || (lum < 0.34h && (tex.r - tex.b) < 0.12h);
                    if (isEye)
                    {
                        col = half3(saturate(tex.r * 1.09h), saturate(tex.g * 1.03h), tex.b);
                    }
                    else
                    {
                        half spotMask = smoothstep(0.14h, 0.38h, tex.r - tex.b);
                        half shade = saturate(max(tex.r, max(tex.g, tex.b)) * 1.05h);
                        bool isBi = any(abs(_ColorA.rgb - _ColorB.rgb) > 0.01h);
                        half3 bodyCol = isBi
                            ? lerp((half3)_ColorA.rgb, (half3)_ColorB.rgb, spotMask)
                            : lerp((half3)_ColorA.rgb, saturate((half3)_ColorA.rgb * 0.80h + 0.04h), spotMask * 0.50h);

                        if (_Rainbow > 0.001)
                        {
                            half3 rainbow = (half3)hue2rgb(IN.texcoord.x * 1.25 - _Time.y * 0.75);
                            bodyCol = lerp(bodyCol, rainbow, (half)_Rainbow);
                        }

                        half s2 = shade * shade;
                        half s6 = s2 * s2 * s2;
                        col = bodyCol * (shade * 0.88h + 0.16h) + s6 * 0.16h;
                    }
                }
                else
                {
                    // 2. Đồng bộ UV giữa koi_body.png (320x157) và Koi_Frame/frame_*.png (1280x720 / 512x288)
                    float isPaddedFrame = step(400.0, _MainTex_TexelSize.z);
                    float2 fishUV = lerp(IN.texcoord, (IN.texcoord - float2(0.202, 0.253)) / float2(0.578, 0.489), isPaddedFrame);

                    // Đơn sắc (Mono-color) dùng trực tiếp ColorA; Nhị sắc (Bi-color) dùng hoa văn đốm Kohaku truyền thống khớp 100% với KoiTint.shader
                    half3 baseCol = (half3)_ColorA.rgb;
                    if (any(abs(_ColorA.rgb - _ColorB.rgb) > 0.01))
                    {
                        float u = fishUV.x;
                        float v = fishUV.y - 0.5;

                        float ys = sampleSpineY(u);
                        float dydU = (sampleSpineY(u + 0.07) - sampleSpineY(u - 0.07)) * 7.1428;

                        float dv = v - ys;
                        float dvRot = clamp(dv, -0.14, 0.14);
                        float slopeSq = 0.2265 * dydU * dydU;
                        float uRest = u + (0.35 * dvRot * dydU) / (1.0 + slopeSq);
                        float vRest = dv * rsqrt(1.0 + slopeSq);

                        float s = _Seed * 6.2831;
                        float2 p = float2((uRest - 0.5) * 1.65, vRest * 0.95 * smoothstep(0.08, 0.26, uRest));
                        float n = sin(p.x * 11.0 + s) * sin(p.y * 9.0 + s * 1.7) + 0.6 * sin((p.x + p.y) * 7.0 - s * 0.6);
                        half mask = (half)smoothstep(0.02, 0.18, n);
                        baseCol = lerp((half3)_ColorA.rgb, (half3)_ColorB.rgb, mask);
                    }

                    if (_Rainbow > 0.001)
                    {
                        half3 rainbow = (half3)hue2rgb(fishUV.x * 1.2 + _Time.y * 0.8);
                        baseCol = lerp(baseCol, rainbow, (half)_Rainbow);
                    }

                    // 3. Tối ưu: Thay thế pow(x, 8) nặng nề bằng 3 phép nhân ALU phần cứng siêu nhanh (x^8 = ((x^2)^2)^2)
                    half satLum = saturate(lum);
                    half l2 = satLum * satLum;
                    half l4 = l2 * l2;
                    half l8 = l4 * l4;
                    col = baseCol * saturate(lum * _LumBoost) + l8 * _SpecularStrength;
                }

                // 4. Hiệu ứng chúc phúc thần quang (Divine Blessing & Celestial Aura FX)
                if (_BlessingIntensity > 0.001 || _BlessingFlash > 0.001)
                {
                    // Sóng linh quang dâng trào dọc thân cá từ đuôi lên đầu (theo trục texcoord.y)
                    half wave = (half)(sin((IN.texcoord.y * 4.0 - _Time.y * 5.0) * 3.14159) * 0.5 + 0.5);
                    // Vảy cá ánh kim lấp lánh (celestial shimmering scales)
                    half shimmer = (half)(sin((IN.texcoord.x * 6.0 + IN.texcoord.y * 8.0 + _Time.y * 7.0) * 3.14159) * 0.5 + 0.5);
                    
                    // Bảng màu hào quang thần thánh: theo màu bậc nâng cấp hoặc Hoàng kim mặc định
                    half3 holyGold = (half3)_BlessingColor.rgb;
                    half3 celestialWhite = half3(1.0h, 0.98h, 0.92h);
                    half3 divineAmber = holyGold * half3(1.0h, 0.78h, 0.55h);
                    
                    // Kết hợp sóng năng lượng và ánh kim
                    half3 blessingColor = lerp(holyGold, celestialWhite, wave * 0.6h) * (1.15h + shimmer * 0.45h);
                    
                    // Hòa quyện vào thân cá: cá rực sáng hào quang vàng kim thần thánh
                    half3 blessedCol = col * holyGold * 1.4h + blessingColor * (lum * 0.75h + 0.35h) + divineAmber * (wave * 0.4h);
                    col = lerp(col, blessedCol, (half)_BlessingIntensity);
                    
                    // Điểm bùng nổ cực quang trắng vàng chói lọi khi thành công (Climax Divine Flash)
                    col = lerp(col, celestialWhite * 1.5h, (half)_BlessingFlash);
                }

                return fixed4(col, tex.a) * IN.color;
            }
            ENDCG
        }
    }
}
