Shader "CarpFlow/S_Pond_StormRim"
{
    Properties
    {
        [PerRendererData] _MainTex ("Pond Sprite Mask", 2D) = "white" {}
        _LocalBounds ("Sprite Local Bounds (minX, minY, sizeX, sizeY)", Vector) = (-5, -5, 10, 10)
        _Alpha ("Opacity", Range(0, 1)) = 1.0
        _StormProgress ("Tailwind Progress (0..1)", Range(0, 1)) = 0.0
        _CrackGlow ("Tailwind Flash (0..1)", Range(0, 1)) = 0.0
        _SwirlSpeed ("Wind Swirl Speed", Float) = 3.2
        _StormPhase ("Integrated Storm Phase", Float) = 0.0
        _FlowSign ("Flow Direction (+1/-1)", Float) = 1.0
        _RimColor ("Storm Violet Color", Color) = (0.48, 0.24, 0.92, 1.0)
        _GlowColor ("Inner Mist Color", Color) = (0.76, 0.56, 1.0, 1.0)
        _BoostColor ("Tailwind Gold Color", Color) = (1.0, 0.88, 0.35, 1.0)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent+6"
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
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 localUv : TEXCOORD1;
                fixed4 color : COLOR;
            };

            sampler2D _MainTex;
            float4 _LocalBounds;
            float _Alpha;
            float _StormProgress;
            float _CrackGlow;
            float _SwirlSpeed;
            float _StormPhase;
            float _FlowSign;
            fixed4 _RimColor;
            fixed4 _GlowColor;
            fixed4 _BoostColor;

            half hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 41.7);
                return (half)frac(p.x * p.y);
            }

            half valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                half a = hash21(i);
                half b = hash21(i + float2(1.0, 0.0));
                half c = hash21(i + float2(0.0, 1.0));
                half d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, (half)u.x), lerp(c, d, (half)u.x), (half)u.y);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                float2 sizeSafe = max(abs(_LocalBounds.zw), float2(0.001, 0.001));
                o.localUv = (v.vertex.xy - _LocalBounds.xy) / sizeSafe;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 pondMaskTex = tex2D(_MainTex, i.uv);
                half pondAlpha = smoothstep(0.08h, 0.45h, pondMaskTex.a);
                if (pondAlpha <= 0.001h || _Alpha <= 0.001) return fixed4(0, 0, 0, 0);

                float2 p = (i.localUv - 0.5) * 2.0;
                float d2 = dot(p, p);
                if (d2 <= 0.1156) return fixed4(0, 0, 0, 0);
                float d = sqrt(d2);

                // Exclude dark bank lip / outer ink outline baked into water.png
                half waterChroma = smoothstep(0.11h, 0.22h, pondMaskTex.b - pondMaskTex.r);
                half outerBand = smoothstep(0.78h, 0.88h, (half)d);
                half outerBrightWater = smoothstep(0.54h, 0.66h, min(pondMaskTex.g, pondMaskTex.b));
                half waterMask = pondAlpha * waterChroma * lerp(1.0h, outerBrightWater, outerBand);
                if (waterMask <= 0.001h) return fixed4(0, 0, 0, 0);

                float theta = atan2(p.y, p.x);

                // Keep inner center (d < 0.34) clear so gate & fish stay readable
                half innerFade = smoothstep(0.34h, 0.64h, (half)d);
                float dir = _FlowSign >= 0.0 ? 1.0 : -1.0;
                float normTheta = theta * dir / 6.2831853 + 10.0;
                float speed = _StormPhase > 0.0001 ? _StormPhase : (_Time.y * _SwirlSpeed * 0.14);

                // Turbulent radial lane warping for organic gust ribbons
                half gustNoise = valueNoise(float2(normTheta * 6.0 - speed * 3.0, d * 7.0));
                float dWarp = d + ((float)gustNoise - 0.5) * 0.09;

                // Asymmetric comet wind band 1 (outer forceful wind lane: sharp bright front, long wispy tail)
                half phase1 = (half)frac(normTheta * 3.0 - speed + dWarp * 0.35);
                half comet1 = smoothstep(0.18h, 0.90h, phase1) * (1.0h - smoothstep(0.90h, 0.99h, phase1));
                half l1 = (half)((dWarp - 0.72) * 7.1428);
                half lane1 = exp(-(l1 * l1));

                // Asymmetric comet wind band 2 (inner faster wind lane offset in phase)
                half phase2 = (half)frac(normTheta * 4.0 - speed * 1.38 - dWarp * 0.28 + 0.37);
                half comet2 = smoothstep(0.24h, 0.89h, phase2) * (1.0h - smoothstep(0.89h, 0.99h, phase2));
                half l2 = (half)((dWarp - 0.54) * 9.0909);
                half lane2 = exp(-(l2 * l2));

                half windStreak = saturate(comet1 * lane1 * 1.05h + comet2 * lane2 * 0.90h);
                half headGlow = saturate((smoothstep(0.74h, 0.90h, phase1) * lane1 + smoothstep(0.76h, 0.89h, phase2) * lane2) * (1.0h - smoothstep(0.90h, 0.99h, phase1) * 0.5h));

                half boostMix = saturate((half)_StormProgress * 0.55h + (half)_CrackGlow * 0.30h);
                half3 stormBase = lerp((half3)_RimColor.rgb, (half3)_GlowColor.rgb, windStreak * 0.75h);
                half3 headTint = lerp(half3(0.88h, 0.85h, 0.98h), (half3)_BoostColor.rgb, boostMix);
                half3 col = lerp(stormBase, (half3)_BoostColor.rgb, saturate(windStreak * boostMix * 0.72h));
                col = lerp(col, headTint, headGlow * 0.62h);

                half alpha = saturate(innerFade * (0.12h + windStreak * (0.48h + (half)_CrackGlow * 0.14h) + headGlow * (0.20h + (half)_CrackGlow * 0.10h)))
                             * (half)_Alpha * waterMask * i.color.a;
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}
