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
            float _FlowSign;
            fixed4 _RimColor;
            fixed4 _GlowColor;
            fixed4 _BoostColor;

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
                float pondAlpha = smoothstep(0.08, 0.45, pondMaskTex.a);
                if (pondAlpha <= 0.001 || _Alpha <= 0.001) return fixed4(0, 0, 0, 0);

                float2 p = (i.localUv - 0.5) * 2.0;
                float d = length(p);
                float theta = atan2(p.y, p.x);

                // Exclude dark bank lip / outer ink outline baked into water.png (keep teal/blue water only across all themes)
                float waterChroma = smoothstep(0.11, 0.22, pondMaskTex.b - pondMaskTex.r);
                float outerBand = smoothstep(0.78, 0.88, d);
                float outerBrightWater = smoothstep(0.54, 0.66, min(pondMaskTex.g, pondMaskTex.b));
                float waterMask = pondAlpha * waterChroma * lerp(1.0, outerBrightWater, outerBand);
                if (waterMask <= 0.001) return fixed4(0, 0, 0, 0);

                // Keep inner center clear so gate & fish stay vivid; swirl along outer wavy shore
                float innerFade = smoothstep(0.36, 0.72, d);
                float dir = _FlowSign >= 0.0 ? 1.0 : -1.0;
                float t = _Time.y * (_SwirlSpeed + _StormProgress * 3.5) * dir;

                float wind1 = 0.5 + 0.5 * sin(theta * 4.0 + d * 8.0 - t);
                float wind2 = 0.5 + 0.5 * sin(theta * 7.0 - d * 10.0 - t * 1.4);
                float streak = smoothstep(0.28, 0.92, wind1 * 0.65 + wind2 * 0.35);

                float boostMix = saturate(_StormProgress * 0.55 + _CrackGlow * 0.85);
                fixed3 col = lerp(_RimColor.rgb, _GlowColor.rgb, streak * 0.78);
                col = lerp(col, _BoostColor.rgb, saturate(streak * boostMix));

                float alpha = saturate(innerFade * (0.20 + streak * 0.38) + _CrackGlow * innerFade * 0.35)
                              * _Alpha * waterMask * i.color.a;
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}
