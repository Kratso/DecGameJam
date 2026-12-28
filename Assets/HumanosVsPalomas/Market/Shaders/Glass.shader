Shader "Humanos vs Palomas/Market/Glass"
{
    Properties
    {
        _Color ("Tint", Color) = (0.70,0.84,0.91,0.075)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            half4 _Color;
            struct Varyings
            {
                float4 pos : SV_POSITION;
                half3 n : TEXCOORD0;
                float3 world : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };
            Varyings vert(appdata_base v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 v = normalize(UnityWorldSpaceViewDir(i.world));
                half3 n = normalize(i.n);
                half3 r = reflect(-v,n);
                half fresnel = pow(1 - saturate(dot(n,v)), 3.0h);
                half band = smoothstep(0.27h, 0.31h, r.y + r.x * 0.38h) * (1 - smoothstep(0.34h, 0.46h, r.y + r.x * 0.38h));
                half4 c = half4(_Color.rgb + band * 0.14h, _Color.a + 0.23h * fresnel + 0.064h * band);
                UNITY_APPLY_FOG(i.fogCoord,c);
                return c;
            }
            ENDCG
        }
    }
    Fallback Off
}
