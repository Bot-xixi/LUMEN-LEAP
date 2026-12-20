Shader "LumenLeap/SkyPanorama"
{
    Properties
    {
        _MainTex ("Equirectangular Sky", 2D) = "black" {}
        _Exposure ("Exposure", Float) = 1.0
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 _Tint;
            float _Exposure;
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };
            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = UnityObjectToWorldDir(v.vertex.xyz);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float u = atan2(d.z, d.x) / 6.28318530718 + 0.5;
                float v = asin(clamp(d.y, -1.0, 1.0)) / 3.14159265359 + 0.5;
                fixed4 c = tex2D(_MainTex, float2(u, v));
                c.rgb *= _Exposure * _Tint.rgb;
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
