Shader "LumenLeap/Flat"
{
    Properties
    {
        _Color ("Base Color", Color) = (0.2,0.3,0.6,1)
        _Emission ("Emission", Color) = (0,0,0,1)
        _EmissionBoost ("Emission Boost", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "IgnoreProjector"="True" }
        Cull Back
        Lighting Off
        ZWrite On
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            fixed4 _Color;
            fixed4 _Emission;
            float _EmissionBoost;
            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
            };
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.worldNormal);
                float3 lightDir = normalize(float3(0.35, 0.82, -0.45));
                float diff = saturate(dot(n, lightDir) * 0.42 + 0.60);
                float rim = pow(saturate(1.0 - abs(n.y)), 2.0) * 0.10;
                fixed3 c = _Color.rgb * diff + _Emission.rgb * _EmissionBoost + rim * _Color.rgb;
                return fixed4(c, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
