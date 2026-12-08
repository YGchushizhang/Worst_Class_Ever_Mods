Shader "LiangWufeng/FireOrb"
{
    Properties
    {
        _MainTex ("Flame", 2D) = "white" {}
        _Color ("Tint", Color) = (0.35, 0.95, 0.85, 1)
        _Intensity ("Intensity", Float) = 1.6
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _Intensity;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 viewNormal : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 worldNormal = UnityObjectToWorldNormal(v.normal);
                o.viewNormal = mul((float3x3)UNITY_MATRIX_V, worldNormal);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // 逐像素按视角法线采样火焰贴图；Alpha 混合保留贴图里的黑色镂空，
                // 和 Blender 材质（发光 + 黑色不透明块）一致
                float3 n = normalize(i.viewNormal);
                float2 uv = n.xy * 0.5 + 0.5;
                fixed4 tex = tex2D(_MainTex, uv);
                fixed4 c;
                c.rgb = tex.rgb * _Color.rgb * _Intensity;
                c.a = tex.a * _Color.a;
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
