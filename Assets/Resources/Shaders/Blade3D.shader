Shader "LumenLeap/Blade3D"
{
    Properties
    {
        _Color ("Body Color", Color) = (1,1,1,1)
        _Emission ("Emission", Color) = (0,0.5,1,1)
        _Boost ("Emission Boost", Float) = 1.3
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "IgnoreProjector"="True" }
        Cull Off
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
            float _Boost;
            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.worldNormal);
                float3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
                float facing = saturate(abs(dot(n, v)));
                float rim = pow(1.0 - facing, 1.6);
                fixed3 c = _Color.rgb * (0.58 + 0.50 * facing) + _Emission.rgb * (_Boost + rim * 1.4);
                return fixed4(c, 1.0);
            }
            ENDCG
        }
    }
}
