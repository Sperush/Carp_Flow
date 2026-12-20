Shader "CarpFlow/S_Gate_SealFog"
{
    Properties
    {
        _Alpha ("Opacity", Range(0, 1)) = 1.0
        _FlowDir ("Swirl Direction", Float) = 1.0
        _BounceFlash ("Bounce Flash", Range(0, 1)) = 0.0
        _FogDarkColor ("Deep Fog Color", Color) = (0.20, 0.03, 0.12, 1.0)
        _FogMidColor ("Mid Fog Color", Color) = (0.58, 0.11, 0.25, 1.0)
        _FogRimColor ("Wisp Glow Color", Color) = (1.00, 0.46, 0.52, 1.0)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent+7"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
            "PreviewType"="Plane"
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
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            float _Alpha;
            float _FlowDir;
            float _BounceFlash;
            fixed4 _FogDarkColor;
            fixed4 _FogMidColor;
            fixed4 _FogRimColor;

            half hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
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

            half fbm2(float2 p)
            {
                half v = valueNoise(p) * 0.66h;
                float2 p2 = float2(p.x * 0.80 - p.y * 0.60, p.x * 0.60 + p.y * 0.80) * 2.07 + float2(1.7, 9.2);
                v += valueNoise(p2) * 0.34h;
                return v;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                if (_Alpha <= 0.001) return fixed4(0, 0, 0, 0);

                float2 p = (i.uv - 0.5) * 2.0;
                float r2 = dot(p, p);
                if (r2 >= 1.08) return fixed4(0, 0, 0, 0);
                float r = sqrt(r2);

                float t = _Time.y;
                float dir = _FlowDir >= 0.0 ? 1.0 : -1.0;

                // Domain-warped curling swirl coordinates around the gate portal
                float swirlAng = (1.15 - saturate(r)) * 1.45 * dir + t * 0.34 * dir;
                float cs = cos(swirlAng);
                float sn = sin(swirlAng);
                float2 swirlP = float2(p.x * cs - p.y * sn, p.x * sn + p.y * cs);

                // Layer 1: heavy billowing fog curling organically around the portal (2-octave unrolled)
                half mist1 = fbm2(swirlP * 2.5 + float2(t * 0.24 * dir, -t * 0.16));

                // Layer 2: rising wispy cursed smoke domain-warped by mist1 (2.25x faster than 3x fbm3)
                float2 riseP = float2(p.x * 2.5 + (float)(mist1 - 0.5h) * 1.35, p.y * 2.2 - t * 0.58 + (float)(mist1 - 0.5h) * 0.65);
                half mist2 = fbm2(riseP);

                half clouds = saturate(mist1 * 0.72h + mist2 * 0.68h + 0.04h);

                // Organic ragged cloud edge (zero hard geometric ring!)
                half edgePerturb = (mist1 - 0.48h) * 0.34h + (mist2 - 0.50h) * 0.20h;
                half radialMask = 1.0h - smoothstep(0.46h, 0.99h, (half)r - edgePerturb);

                // Dense misty blanket enveloping the portal arch and eaves
                half portalBlanket = 1.0h - smoothstep(0.24h, 0.88h, (half)r);
                half portalArch = smoothstep(0.06h, 0.36h, (half)r) * (1.0h - smoothstep(0.50h, 0.98h, (half)r));
                half centerSoft = lerp(0.80h, 1.0h, smoothstep(0.06h, 0.38h, (half)r));

                half wispGlow = smoothstep(0.44h, 0.88h, clouds);
                half3 fogCol = lerp((half3)_FogDarkColor.rgb, (half3)_FogMidColor.rgb, smoothstep(0.14h, 0.64h, clouds));
                fogCol = lerp(fogCol, (half3)_FogRimColor.rgb, wispGlow * (0.58h + portalArch * 0.42h));

                // Bounce flare brightens fog crimson-coral when wrong-direction fish hits the gate
                fogCol = lerp(fogCol, half3(1.0h, 0.48h, 0.44h), (half)_BounceFlash * (0.40h + wispGlow * 0.55h));

                half density = saturate(clouds * 0.95h + portalBlanket * 0.32h + portalArch * 0.18h);
                half alpha = saturate(density * radialMask * centerSoft);
                alpha = saturate(alpha + (half)_BounceFlash * portalArch * radialMask * 0.28h) * (half)_Alpha;
                return fixed4(fogCol, alpha);
            }
            ENDCG
        }
    }
}
