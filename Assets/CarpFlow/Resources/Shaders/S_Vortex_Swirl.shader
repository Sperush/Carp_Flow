Shader "CarpFlow/S_Vortex_Swirl"
{
    Properties
    {
        _Alpha ("Opacity", Range(0, 1)) = 1.0
        _SwirlSpeed ("Swirl Speed", Float) = 6.5
        _HitFlash ("Hit Flash", Range(0, 1)) = 0.0
        _CoreGlow ("Core Glow", Range(0, 1)) = 0.55
        _PrimaryColor ("Deep Vortex Color", Color) = (0.04, 0.24, 0.48, 1.0)
        _FoamColor ("Aqua Foam Color", Color) = (0.45, 0.95, 1.0, 1.0)
        _CoreColor ("Golden Core Color", Color) = (1.0, 0.88, 0.42, 1.0)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent+8"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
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
            float _HitFlash;
            float _CoreGlow;
            fixed4 _PrimaryColor;
            fixed4 _FoamColor;
            fixed4 _CoreColor;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * 2.0;
                float r = length(p);
                if (r >= 1.0 || _Alpha <= 0.001) return fixed4(0, 0, 0, 0);

                float theta = atan2(p.y, p.x);
                float logR = log(max(r, 0.045));
                float t = _Time.y * _SwirlSpeed;

                float arm1 = sin(theta * 3.0 + logR * 7.8 + t);
                float arm2 = sin(theta * 5.0 + logR * 12.0 + t * 1.45);
                float ribbon = smoothstep(0.15, 0.90, arm1 * 0.68 + arm2 * 0.32);

                float outerFade = 1.0 - smoothstep(0.62, 0.98, r);
                float eyeMask = 1.0 - smoothstep(0.06, 0.28, r);
                float depthMask = exp(-r * 2.4);

                fixed3 col = lerp(_PrimaryColor.rgb, _FoamColor.rgb, ribbon * (0.45 + 0.55 * (1.0 - r)));
                col = lerp(col, _CoreColor.rgb, eyeMask * saturate(_CoreGlow + _HitFlash * 0.4));
                col = lerp(col, fixed3(1, 1, 1), _HitFlash * 0.65);

                float alpha = saturate((depthMask * 0.72 + ribbon * 0.62 + eyeMask * 0.55) * outerFade) * _Alpha;
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}
