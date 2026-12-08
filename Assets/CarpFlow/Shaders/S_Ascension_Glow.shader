// Ascension Glow & Fever Stream Shader: Premultiplied/Additive UV panning along LineRenderer or Sprite,
// transitioning to Golden Aura (#E3E397 -> #A4A41D) during Dragon Pearl Fever Mode.
Shader "CarpFlow/S_Ascension_Glow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Mask Texture", 2D) = "white" {}
        _ColorPrimary ("Primary Glow (#E3E397)", Color) = (0.890, 0.890, 0.592, 1)
        _ColorSecondary ("Secondary Gold (#A4A41D)", Color) = (0.643, 0.643, 0.114, 1)
        _ScrollSpeed ("UV Scroll Speed", Float) = 2.4
        _FeverMode ("Fever Mode (0..1)", Range(0, 1)) = 0
        _Intensity ("Glow Intensity", Range(0, 3)) = 1.35
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent+1"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
            "PreviewType"="Plane"
        }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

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
                float4 color  : COLOR;
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                float2 uv    : TEXCOORD0;
                float4 color : COLOR;
            };

            sampler2D _MainTex;
            fixed4 _ColorPrimary;
            fixed4 _ColorSecondary;
            float _ScrollSpeed;
            float _FeverMode;
            float _Intensity;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 scrolledUV = float2(i.uv.x - _Time.y * _ScrollSpeed, i.uv.y);
                fixed4 mask = tex2D(_MainTex, scrolledUV);

                float streamWave = 0.5 + 0.5 * sin(i.uv.x * 12.566 - _Time.y * (_ScrollSpeed * 3.5));
                float edgeSoft = sin(saturate(i.uv.y) * 3.14159);

                float3 normalAura = lerp(_ColorPrimary.rgb, _ColorSecondary.rgb, streamWave * 0.5);
                float3 feverAura = lerp(float3(1.0, 0.94, 0.55), _ColorSecondary.rgb * 1.35, streamWave);
                float3 glowCol = lerp(normalAura, feverAura, _FeverMode) * _Intensity;

                float alpha = saturate(mask.a * edgeSoft * i.color.a * (0.65 + 0.35 * streamWave));
                return fixed4(glowCol * i.color.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}

