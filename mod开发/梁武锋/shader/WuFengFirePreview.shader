// 仅供离线预览：与 WuFengFire.shader 代码一致，但不写 LightMode，
// 这样内置渲染管线也能绘制这个 Pass（游戏里用 SRPDefaultUnlit）。
Shader "LiangWufeng/FireOrbPreview"
{
    Properties
    {
        _MainTex ("Flame", 2D) = "white" {}
        _Color ("Tint", Color) = (0.35, 0.95, 0.85, 1)
        _Intensity ("Intensity", Float) = 1.6
        _UvScale ("Uv Scale", Float) = 2.0
        _UvOffset ("Uv Offset", Float) = 1.0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _Intensity;
            float _UvScale;
            float _UvOffset;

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
                float3 n = normalize(i.viewNormal);
                float2 uv = n.xy * _UvScale + _UvOffset;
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
