Shader "CarpFlow/S_Vortex_Swirl"
{
    Properties
    {
        _Alpha ("Opacity", Range(0, 1)) = 1.0
        _SwirlSpeed ("Swirl Speed", Float) = 8.5
        _SwirlPhase ("Integrated Swirl Phase", Float) = 0.0
        _HitFlash ("Hit Flash", Range(0, 1)) = 0.0
        _CoreGlow ("Core Glow", Range(0, 1)) = 0.55
        _PrimaryColor ("Deep Vortex Color", Color) = (0.03, 0.22, 0.46, 1.0)
        _FoamColor ("Aqua Foam Color", Color) = (0.12, 0.64, 0.88, 1.0)
        _CoreColor ("Golden Core Color", Color) = (1.0, 0.88, 0.42, 1.0)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent+8"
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
            float _SwirlSpeed;
            float _SwirlPhase;
            float _HitFlash;
            float _CoreGlow;
            fixed4 _PrimaryColor;
            fixed4 _FoamColor;
            fixed4 _CoreColor;

            half hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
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
                float2 p2 = float2(p.x * 0.80 - p.y * 0.60, p.x * 0.60 + p.y * 0.80) * 2.12 + float2(3.1, 5.7);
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
                if (r2 >= 1.0816) return fixed4(0, 0, 0, 0);
                float r = sqrt(r2);

                float theta = atan2(p.y, p.x);
                float t = _SwirlPhase > 0.0001 ? _SwirlPhase : (_Time.y * _SwirlSpeed);

                // Accelerating physical vortex twist: faster & tighter as water plunges into the eye
                float logR = log(max(r, 0.035));
                float twist = logR * 6.5 - 1.15 / (r + 0.20);

                // Turbulent rotating noise coordinates so outer rim & foam look violently churned
                float sAng = twist + t * 0.45;
                float cs = cos(sAng * 0.35);
                float sn = sin(sAng * 0.35);
                float2 rotUv = float2(p.x * cs - p.y * sn, p.x * sn + p.y * cs);
                half turb = fbm2(rotUv * 4.2 + float2(t * 0.22, -t * 0.18));
                half turbFine = valueNoise(float2(theta * 2.2 + twist * 0.9 + t * 0.7, r * 11.0 + t * 1.1));

                // Choppy organic suction perimeter (not a smooth geometric circle!)
                half outerPerturb = (turb - 0.5h) * 0.20h + (turbFine - 0.5h) * 0.08h;
                half rEdge = (half)r + outerPerturb;
                half outerFade = 1.0h - smoothstep(0.68h, 0.99h, rEdge);
                if (outerFade <= 0.001h) return fixed4(0, 0, 0, 0);

                // 4 churning primary ocean surge walls warped by turbulence
                float wallArg = theta * 4.0 + twist + t + ((float)turb - 0.5) * 2.8;
                half wall1 = (half)(sin(wallArg) * 0.5 + 0.5);
                half wall2 = (half)(sin(theta * 7.0 + twist * 1.38 + t * 1.35 + (float)turbFine * 2.1) * 0.5 + 0.5);
                half surge = saturate(wall1 * 0.68h + wall2 * 0.32h);

                // Layer 1: Deep abyssal funnel eye (pitch navy-black suction depth!)
                half3 abyssCol = half3(0.01h, 0.04h, 0.12h);
                half eyeAbyss = 1.0h - smoothstep(0.06h, 0.28h, (half)r);
                half funnelSlope = (half)exp(-r * 2.05);

                // Luminous turbulent turquoise inner lip ringing the dark abyss (r ~ 0.20..0.34)
                half lipD = (half)((r - 0.27) * 10.5263);
                half innerLip = exp(-(lipD * lipD));
                half lipGlow = innerLip * (0.55h + 0.45h * (half)_CoreGlow + turbFine * 0.35h);

                // Layer 2: Dark-to-bright sapphire-teal water ridges
                half3 midWater = lerp((half3)_PrimaryColor.rgb, (half3)_FoamColor.rgb, smoothstep(0.28h, 0.86h, surge));
                midWater = lerp(midWater, half3(0.02h, 0.10h, 0.26h), (1.0h - surge) * 0.55h);

                // Layer 3: Sharp violent frothy whitewater foam ribbons & spray specks
                half foamRibbon = smoothstep(0.62h, 0.90h, wall1 * 0.62h + turb * 0.55h) * smoothstep(0.14h, 0.30h, (half)r);
                half spraySpecks = smoothstep(0.76h, 0.92h, turbFine * 0.72h + wall2 * 0.42h) * smoothstep(0.18h, 0.42h, (half)r) * (1.0h - smoothstep(0.72h, 0.96h, (half)r));
                half whiteFoam = saturate(foamRibbon * 0.88h + spraySpecks * 0.75h + innerLip * smoothstep(0.45h, 0.85h, wall2) * 0.70h);
                half3 foamWhite = half3(0.90h, 0.98h, 1.00h);

                // Crackling golden-white seal-strain arcs around the eye as player taps to break it
                half arcWave = (half)sin(theta * 6.0 - t * 2.1 + (float)turb * 6.0);
                half sealArc = smoothstep(0.82h, 0.96h, arcWave) * innerLip * saturate((half)_CoreGlow * 0.95h + (half)_HitFlash * 0.75h);

                // Compose depth -> churning surge -> roaring cyan lip -> whitewater foam -> golden seal strain -> hit flash
                half3 col = lerp(midWater, abyssCol, eyeAbyss * 0.92h);
                col = lerp(col, half3(0.20h, 0.92h, 1.00h), saturate(lipGlow * 0.85h));
                col = lerp(col, foamWhite, whiteFoam * 0.90h);
                col = lerp(col, (half3)_CoreColor.rgb, saturate(sealArc * 0.95h));

                // Hit destabilization electric ripple radiating outward
                half shockD = (half)((r - (0.18 + (1.0 - _HitFlash) * 0.72)) * 7.1428);
                half shockRipple = exp(-(shockD * shockD)) * (half)_HitFlash;
                col = lerp(col, half3(0.92h, 0.99h, 1.00h), saturate((half)_HitFlash * 0.48h + shockRipple * 0.85h));

                half alpha = saturate((funnelSlope * 0.82h + surge * 0.56h + whiteFoam * 0.65h + eyeAbyss * 0.92h + lipGlow * 0.40h) * outerFade) * (half)_Alpha;
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}
