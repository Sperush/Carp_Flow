Shader "Unlit/Shield"
{
    Properties
    {
        _Texture ("Texture", 2D) = "white" {}
		_Speed("Speed", Float) = 0
		_Fresnel("Fresnel", Float) = 0
		_Mask ("Mask", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 100
Blend SrcAlpha One
		

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
				half3 normal : NORMAL;
                float2 uv : TEXCOORD0;
				fixed4 color : COLOR;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
				float fresnel : TEXCOORD1;
				float2 uvngu : TEXCOORD3;
				float4 color : TEXCOORD4;
                UNITY_FOG_COORDS(5)
                float4 vertex : SV_POSITION;
            };

            sampler2D _Texture;
            float4 _Texture_ST;
			sampler2D _Mask;
            float4 _Mask_ST;
			float _Speed;
			float _Fresnel;

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                float2 uva = TRANSFORM_TEX(v.uv, _Texture);
				o.uvngu = TRANSFORM_TEX(v.uv, _Mask);
				float3 viewDir = normalize(ObjSpaceViewDir(v.vertex));
				o.uv = float2(uva.x,uva.y+(_Time.y*_Speed));
				o.fresnel = pow((1.0 - saturate(dot(v.normal, viewDir))), _Fresnel);
				o.color = v.color;
                UNITY_TRANSFER_FOG(o,o.vertex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 a = tex2D(_Texture, i.uv);
				fixed4 b = tex2D(_Mask, i.uvngu);
				fixed4 col = ((a*i.fresnel*2) + (i.fresnel*1.2))*i.color;
				//fixed4 col = fixed4(cola.rgb,i.color.a);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
