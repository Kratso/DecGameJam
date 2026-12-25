Shader "Humanos vs Palomas/Neighbour Enamel"
{
    Properties
    {
        _MainTex ("Wood grain", 2D) = "white" {}
        [Normal] _BumpMap ("Pores", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;

        struct Input
        {
            float2 uv_MainTex;
            fixed4 color : COLOR;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            // Vertex RGB holds the paint and contact shading. Alpha encodes the finish.
            half brass = smoothstep(0.61h, 0.70h, IN.color.a);
            half grain = 1.0h - smoothstep(0.40h, 0.57h, IN.color.a);
            half3 tint = IN.color.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
                tint = GammaToLinearSpace(tint);
            #endif
            o.Albedo = tint * lerp(1.0h, tex2D(_MainTex, IN.uv_MainTex).rgb, grain);
            half3 normal = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            o.Normal = normalize(lerp(half3(0, 0, 1), normal, 0.72h * grain));
            o.Metallic = 0.52h * brass;
            o.Smoothness = IN.color.a;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
