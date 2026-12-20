// Ultra-lightweight 2D water shader for gameplay lanes:
// - 2 independent tex2D fetches per pixel (_MainTex + 1 LUT sample)
// - Zero ripple keywords, zero edge taps, minimal varyings
Shader "CarpFlow/Water2D_Lane"
{
    Properties
    {
        [PerRendererData] _MainTex ("MainTex", 2D) = "white" {}
        _UseWorldSpace ("Use World Space", Float) = 1
        _WorldScale ("World Scale", Float) = 0.09
        _ShallowColor ("Shallow Color", Color) = (0.5568628, 0.85810244, 0.8784314, 1)
        _DeepColor ("Deep Color", Color) = (0.3019608, 0.6407578, 0.76862746, 1)
        _GradientOffset ("Gradient Offset", Float) = 0
        _GradientSoftness ("Gradient Softness", Float) = 1.42
        _CausticColor ("Caustic Color", Color) = (0.92, 1, 0.98, 0.85)
        _CausticScale ("Caustic Scale", Float) = 11
        _CausticSpeed ("Caustic Speed", Float) = 0.2
        _CausticThickness ("Caustic Thickness", Float) = 0.025
        _CausticIntensity ("Caustic Intensity", Float) = 0.44
        _FlowDirection ("Flow Direction", Vector) = (0.3, 0.15, 0, 0)
        _TextureColorBlend ("Texture Color Blend", Float) = 1
        _EdgeColor ("Edge Color (Theme MPB)", Color) = (0.084905684, 0.070219986, 0.042052343, 0.88)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent-20"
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
                float2 uv     : TEXCOORD0;
                half4 color   : COLOR;
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                float2 uv    : TEXCOORD0;
                half4 color  : COLOR;
                float2 cUV   : TEXCOORD1;
                float2 warpPhase : TEXCOORD2;
            };

            sampler2D _MainTex;
            sampler2D _Water2DLutTex;

            float _UseWorldSpace;
            float _WorldScale;
            half4 _ShallowColor;
            half4 _DeepColor;
            half _GradientOffset;
            half _GradientSoftness;
            half4 _CausticColor;
            float _CausticScale;
            float _CausticSpeed;
            half _CausticThickness;
            half _CausticIntensity;
            float2 _FlowDirection;
            half _TextureColorBlend;
            half4 _EdgeColor;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;

                float2 wPos = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xy;
                float2 baseP = (_UseWorldSpace > 0.5) ? (wPos * _WorldScale) : v.uv;
                float t = _Time.y;
                float cSpeed = _CausticSpeed;
                float2 shift = _FlowDirection * (t * cSpeed * 0.0625) + float2(t * cSpeed * 0.04, -t * cSpeed * 0.03);
                o.cUV = (baseP * _CausticScale) * 0.25 + shift;
                o.warpPhase = baseP * 4.8 + float2(t * cSpeed * 2.1, -t * cSpeed * 1.7);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half4 tex = (half4)tex2D(_MainTex, i.uv);
                if (tex.a <= 0.001h) return half4(0.0h, 0.0h, 0.0h, 0.0h);

                half2 ws, wc;
                sincos((half2)i.warpPhase, ws, wc);
                float2 cUV = i.cUV + (float2)(half2(ws.y + wc.x * 0.45h, wc.y - ws.x * 0.45h) * 0.015h);
                half4 lut = (half4)tex2D(_Water2DLutTex, cUV);
                half d1 = lut.r * 0.25h;
                half baseN1 = lut.g - 0.5h;

                half th = max(_CausticThickness, 0.0001h);
                half caustic = saturate((th - d1) / max(th * 0.8h, 0.0001h)) * _CausticIntensity * _CausticColor.a;

                half g = ((half)i.uv.y - 0.5h + _GradientOffset) / max(_GradientSoftness, 0.001h) + 0.5h + baseN1 * 0.20h;
                half4 water = lerp(_DeepColor, _ShallowColor, saturate(g));

                half3 col = lerp(water.rgb, _CausticColor.rgb, saturate(caustic));
                col *= lerp(half3(1.0h, 1.0h, 1.0h), tex.rgb, _TextureColorBlend);

                return half4(col * i.color.rgb, saturate(tex.a * water.a * i.color.a));
            }
            ENDCG
        }
    }
}
