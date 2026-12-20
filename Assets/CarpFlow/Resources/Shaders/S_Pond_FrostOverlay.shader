Shader "CarpFlow/S_Pond_FrostOverlay"
{
    Properties
    {
        [PerRendererData] _MainTex ("Pond Sprite Mask", 2D) = "white" {}
        [NoScaleOffset] _CausticsTex ("Caustics LUT", 2D) = "gray" {}
        _LocalBounds ("Sprite Local Bounds (minX, minY, sizeX, sizeY)", Vector) = (-5, -5, 10, 10)
        _FreezeProgress ("Freeze Progress (0..1)", Range(0, 1)) = 1.0
        _CrackFlash ("Crack Flash (0..1)", Range(0, 1)) = 0.0
        _CrackOrigin ("Last Swipe Origin UV", Vector) = (0.5, 0.5, 0, 0)
        _IceSectors0 ("Ice Sectors 0-3 (0=Solid, 1=Broken)", Vector) = (0, 0, 0, 0)
        _IceSectors1 ("Ice Sectors 4-7 (0=Solid, 1=Broken)", Vector) = (0, 0, 0, 0)
        _IceSectors2 ("Ice Sectors 8-11 (0=Solid, 1=Broken)", Vector) = (0, 0, 0, 0)
        _FrostColor ("Frost Mist Color", Color) = (0.76, 0.88, 0.94, 1.0)
        _EdgeFrostColor ("Edge Ice Color", Color) = (0.93, 0.97, 0.99, 1.0)
        _CrackColor ("Crack Vein Color", Color) = (0.98, 0.99, 1.0, 1.0)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent+5"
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
            sampler2D _CausticsTex;
            float4 _LocalBounds;
            float _FreezeProgress;
            float _CrackFlash;
            float4 _CrackOrigin;
            float4 _IceSectors0;
            float4 _IceSectors1;
            float4 _IceSectors2;
            fixed4 _FrostColor;
            fixed4 _EdgeFrostColor;
            fixed4 _CrackColor;

            float2 hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            half voronoiEdge(float2 x)
            {
                float2 n = floor(x);
                float2 f = frac(x);
                float d1 = 8.0;
                float d2 = 8.0;

                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 o = hash22(n + g);
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < d1)
                        {
                            d2 = d1;
                            d1 = d;
                        }
                        else if (d < d2)
                        {
                            d2 = d;
                        }
                    }
                }
                return (half)(d2 - d1);
            }

            float sampleSector(int idx)
            {
                // idx 0..11
                if (idx < 4)
                {
                    if (idx == 0) return _IceSectors0.x;
                    if (idx == 1) return _IceSectors0.y;
                    if (idx == 2) return _IceSectors0.z;
                    return _IceSectors0.w;
                }
                if (idx < 8)
                {
                    if (idx == 4) return _IceSectors1.x;
                    if (idx == 5) return _IceSectors1.y;
                    if (idx == 6) return _IceSectors1.z;
                    return _IceSectors1.w;
                }
                if (idx == 8) return _IceSectors2.x;
                if (idx == 9) return _IceSectors2.y;
                if (idx == 10) return _IceSectors2.z;
                return _IceSectors2.w;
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
                // Sample exact Pond (1) wavy silhouette alpha
                fixed4 pondMaskTex = tex2D(_MainTex, i.uv);
                half pondAlpha = smoothstep(0.08h, 0.45h, pondMaskTex.a);
                if (pondAlpha <= 0.001h || _FreezeProgress <= 0.001) return fixed4(0, 0, 0, 0);

                float2 centered = (i.localUv - 0.5) * 2.0;
                float dist = length(centered);

                // Exclude dark bank lip / outer ink outline baked into water.png (keep teal/blue water only across all themes)
                half waterChroma = smoothstep(0.11h, 0.22h, pondMaskTex.b - pondMaskTex.r);
                half outerBand = smoothstep(0.78h, 0.88h, (half)dist);
                half outerBrightWater = smoothstep(0.54h, 0.66h, min(pondMaskTex.g, pondMaskTex.b));
                half waterMask = pondAlpha * waterChroma * lerp(1.0h, outerBrightWater, outerBand);
                if (waterMask <= 0.001h) return fixed4(0, 0, 0, 0);

                // Voronoi crystalline sheet structure (single 9-tap Voronoi + cheap 2nd caustics tap)
                half edge1 = voronoiEdge(i.localUv * 6.8);
                half noiseLut = (half)tex2D(_CausticsTex, i.localUv * 2.2 + float2(_Time.y * 0.015, -_Time.y * 0.01)).r;
                half microCrack = (half)tex2D(_CausticsTex, i.localUv * 4.4 + float2(0.31, 0.74)).r;

                // Angular 12-sector shatter mask with Voronoi crystal edge perturbation (no clean pie slices)
                float rawAng = atan2(centered.y, centered.x); // -PI..PI
                float normAng = rawAng / 6.2831853;
                if (normAng < 0.0) normAng += 1.0;

                float crystalWarp = ((float)edge1 - 0.38) * 0.075 + ((float)noiseLut - 0.5) * 0.04;
                float sectorCoord = frac(normAng + crystalWarp + 1.0) * 12.0;
                float f0 = floor(sectorCoord);
                int s0 = (int)f0;
                if (s0 >= 12) s0 -= 12;
                int s1 = s0 + 1;
                if (s1 >= 12) s1 -= 12;
                half sectorFrac = smoothstep(0.25h, 0.75h, (half)frac(sectorCoord));
                half brokenVal = lerp((half)sampleSector(s0), (half)sampleSector(s1), sectorFrac);

                // Inner portal window clearance (keep center gate readable, but cover the swim track & ring)
                half innerGateClear = smoothstep(0.22h, 0.46h, (half)dist);
                half intactIce = 1.0h - smoothstep(0.45h, 0.85h, brokenVal);

                // Bright jagged crystalline fracture veins along cracked/border zones
                half crackZone = saturate(1.0h - abs(brokenVal - 0.52h) * 2.6h);
                half vein1 = 1.0h - smoothstep(0.0h, 0.088h, edge1);
                half vein2 = smoothstep(0.68h, 0.92h, microCrack);
                half frostVeins = saturate(vein1 * 0.68h + vein2 * 0.38h) * intactIce;
                half breakRimGlow = smoothstep(0.20h, 0.65h, brokenVal) * (1.0h - smoothstep(0.65h, 0.94h, brokenVal));

                // Shoreline crystalline frost gradient conforming to wavy water border
                half rimFrost = smoothstep(0.50h, 0.88h, (half)dist + (noiseLut - 0.5h) * 0.12h);
                half baseSheetAlpha = lerp(0.24h, 0.56h, rimFrost) * innerGateClear * intactIce;

                float2 tapDelta = i.localUv - _CrackOrigin.xy;
                half localFlash = (1.0h - smoothstep(0.0h, 0.1225h, (half)dot(tapDelta, tapDelta))) * (half)_CrackFlash;

                // Subtle cool slate-blue refractive depth inside thicker Voronoi ice plates
                half3 deepIce = half3(0.56h, 0.73h, 0.84h);
                half plateDepth = smoothstep(0.24h, 0.64h, edge1) * (1.0h - rimFrost * 0.55h);
                half3 sheetTone = lerp((half3)_FrostColor.rgb, deepIce, plateDepth * 0.42h);
                half3 iceCol = lerp(sheetTone, (half3)_EdgeFrostColor.rgb, saturate(rimFrost * 0.78h + frostVeins * 0.72h));
                half3 breakTint = lerp((half3)_EdgeFrostColor.rgb, (half3)_CrackColor.rgb, 0.75h);
                iceCol = lerp(iceCol, breakTint, saturate(frostVeins * 0.85h + breakRimGlow * 0.90h + crackZone * 0.35h + localFlash));

                half finalAlpha = saturate((baseSheetAlpha + frostVeins * 0.24h * innerGateClear + breakRimGlow * 0.45h + localFlash * 0.35h))
                                  * (half)_FreezeProgress * waterMask * i.color.a;
                return fixed4(iceCol, finalAlpha);
            }
            ENDCG
        }
    }
}
