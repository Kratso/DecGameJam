Shader "Humanos vs Palomas/Painted Wood"
{
    Properties
    {
        _MainTex ("Beech, enamel and trim", 2D) = "white" {}
        [Normal] _BumpMap ("Carving and thread", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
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
            // The FBX stores sRGB palette colours. Alpha is finish, never opacity.
            half3 paint = IN.color.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
                paint = GammaToLinearSpace(paint);
            #endif
            half finish = IN.color.a;
            half brass = smoothstep(0.61h, 0.66h, finish);
            half grain = 1.0h - smoothstep(0.43h, 0.59h, finish);
            o.Albedo = paint * lerp(1.0h, tex2D(_MainTex, IN.uv_MainTex).rgb, grain);
            half3 relief = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            o.Normal = normalize(lerp(half3(0,0,1), relief, 0.74h * grain));
            o.Metallic = 0.58h * brass;
            o.Smoothness = finish;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
