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
        _FrostColor ("Frost Mist Color", Color) = (0.72, 0.95, 1.0, 1.0)
        _EdgeFrostColor ("Edge Ice Color", Color) = (0.94, 0.99, 1.0, 1.0)
        _CrackColor ("Crack Vein Color", Color) = (1.0, 1.0, 1.0, 1.0)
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
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            float voronoiEdge(float2 x)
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
                return sqrt(d2) - sqrt(d1);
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
                float pondAlpha = smoothstep(0.08, 0.45, pondMaskTex.a);
                if (pondAlpha <= 0.001 || _FreezeProgress <= 0.001) return fixed4(0, 0, 0, 0);

                float2 centered = (i.localUv - 0.5) * 2.0;
                float dist = length(centered);

                // Exclude dark bank lip / outer ink outline baked into water.png (keep teal/blue water only across all themes)
                float waterChroma = smoothstep(0.11, 0.22, pondMaskTex.b - pondMaskTex.r);
                float outerBand = smoothstep(0.78, 0.88, dist);
                float outerBrightWater = smoothstep(0.54, 0.66, min(pondMaskTex.g, pondMaskTex.b));
                float waterMask = pondAlpha * waterChroma * lerp(1.0, outerBrightWater, outerBand);
                if (waterMask <= 0.001) return fixed4(0, 0, 0, 0);

                // Voronoi crystalline sheet structure
                float edge1 = voronoiEdge(i.localUv * 6.8);
                float edge2 = voronoiEdge(i.localUv * 13.5 + float2(3.1, 7.4));
                float noiseLut = tex2D(_CausticsTex, i.localUv * 2.2 + float2(_Time.y * 0.015, -_Time.y * 0.01)).r;

                // Angular 12-sector shatter mask with Voronoi crystal edge perturbation (no clean pie slices)
                float rawAng = atan2(centered.y, centered.x); // -PI..PI
                float normAng = rawAng / 6.2831853;
                if (normAng < 0.0) normAng += 1.0;

                float crystalWarp = (edge1 - 0.35) * 0.085 + (noiseLut - 0.5) * 0.04;
                float sectorCoord = frac(normAng + crystalWarp + 1.0) * 12.0;
                uint u0 = ((uint)floor(sectorCoord)) % 12u;
                int s0 = (int)u0;
                int s1 = (int)((u0 + 1u) % 12u);
                float sectorFrac = smoothstep(0.25, 0.75, frac(sectorCoord));
                float brokenVal = lerp(sampleSector(s0), sampleSector(s1), sectorFrac);

                // Inner portal window clearance (keep center gate readable, but cover the swim track & ring)
                float innerGateClear = smoothstep(0.22, 0.46, dist);
                float intactIce = 1.0 - smoothstep(0.45, 0.85, brokenVal);

                // Bright jagged crystalline fracture veins along cracked/border zones
                float crackZone = saturate(1.0 - abs(brokenVal - 0.52) * 2.6);
                float vein1 = 1.0 - smoothstep(0.0, 0.075, edge1);
                float vein2 = 1.0 - smoothstep(0.0, 0.055, edge2);
                float frostVeins = saturate(vein1 * 0.65 + vein2 * 0.40) * intactIce;
                float breakRimGlow = smoothstep(0.20, 0.65, brokenVal) * (1.0 - smoothstep(0.65, 0.94, brokenVal));

                // Shoreline crystalline frost gradient conforming to wavy teal water border
                float rimFrost = smoothstep(0.50, 0.88, dist + (noiseLut - 0.5) * 0.12);
                float baseSheetAlpha = lerp(0.18, 0.48, rimFrost) * innerGateClear * intactIce;

                float tapDist = length(i.localUv - _CrackOrigin.xy);
                float localFlash = (1.0 - smoothstep(0.0, 0.35, tapDist)) * _CrackFlash;

                fixed3 iceCol = lerp(_FrostColor.rgb, _EdgeFrostColor.rgb, saturate(rimFrost * 0.8 + frostVeins * 0.75));
                fixed3 breakTint = lerp(_EdgeFrostColor.rgb, _CrackColor.rgb, 0.75);
                iceCol = lerp(iceCol, breakTint, saturate(frostVeins * 0.85 + breakRimGlow * 0.90 + crackZone * 0.35 + localFlash));

                float finalAlpha = saturate((baseSheetAlpha + frostVeins * 0.24 * innerGateClear + breakRimGlow * 0.45 + localFlash * 0.35))
                                   * _FreezeProgress * waterMask * i.color.a;
                return fixed4(iceCol, finalAlpha);
            }
            ENDCG
        }
    }
}
