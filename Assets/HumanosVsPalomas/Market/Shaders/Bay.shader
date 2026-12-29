Shader "Humanos vs Palomas/Market/Bay"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Painted bay", 2D) = "white" {}
        _Turn ("Horizon rotation", Range(0,1)) = 0.17
        _Zenith ("Zenith", Color) = (0.117,0.449,0.819,1)
        _Sun ("Afternoon sun direction", Vector) = (-0.55,0.72,-0.43,0)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Turn;
            half4 _Zenith, _Sun;

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };
            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(vertex);
                o.dir = vertex.xyz;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                // Blend the edges over a strip of sky and open water. The horizon is at row 690.
                float u = frac(atan2(d.x,d.z) * (2.0 / (2 * UNITY_PI)) + _Turn);
                float e = asin(clamp(d.y,-1.0,1.0));
                float v = clamp(0.2216 + 0.776 * e, 0.003, 0.998);
                const float overlap = 0.087;
                float x = u * (1.0 - overlap);
                float2 dx = float2((d.z * ddx(d.x) - d.x * ddx(d.z)) * 0.29 / max(0.01,dot(d.xz,d.xz)),ddx(v));
                float2 dy = float2((d.z * ddy(d.x) - d.x * ddy(d.z)) * 0.29 / max(0.01,dot(d.xz,d.xz)),ddy(v));
                half3 sky = lerp(tex2Dgrad(_MainTex,float2(x + (1 - overlap),v),dx,dy).rgb,
                                 tex2Dgrad(_MainTex,float2(x,v),dx,dy).rgb, smoothstep(0,overlap,x));
                sky = lerp(sky,_Zenith.rgb,smoothstep(0.86,1.24,e));
                float sun = saturate(dot(normalize(_Sun.xyz),d));
                sky += half3(1,.714,.38) * (0.13h*pow(sun,9) + 0.34h*pow(sun,113));
                return half4(sky,1);
            }
            ENDCG
        }
    }
    Fallback Off
}
