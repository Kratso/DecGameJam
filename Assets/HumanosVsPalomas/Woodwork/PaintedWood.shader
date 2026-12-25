Shader "Humanos vs Palomas/Painted Wood"
{
    Properties
    {
        _MainTex ("Grain and signwriting", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;

        struct Input
        {
            float2 uv_MainTex;
            fixed4 color : COLOR;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            // The FBX stores contact shading in RGB and finish in alpha.
            o.Albedo = tex2D(_MainTex, IN.uv_MainTex).rgb * IN.color.rgb;
            o.Smoothness = IN.color.a;
            // Only brass and copper have a polish above 0.5.
            o.Metallic = 0.46h * smoothstep(0.5h, 0.6h, IN.color.a);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
