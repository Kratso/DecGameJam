Shader "Hidden/MarketMotion/Support"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _Left, _Right, _Centre;
            float _Unit;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 groundUV : TEXCOORD0;
            };

            Varyings Vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(vertex);
                o.groundUV = mul(unity_ObjectToWorld, vertex).xz / _Unit;
                return o;
            }

            float Contact(float2 p, float3 foot)
            {
                float h = max(0, foot.y);
                float2 d = (p - foot.xz) / (float2(.101, .173) + .21 * h);
                return exp2(-1.5 * dot(d, d)) * exp2(-11 * h);
            }

            float4 Frag(Varyings i) : SV_Target
            {
                // A translucent reference at y=0. Always leave the sole visible from underneath.
                clip(_WorldSpaceCameraPos.y);
                float2 p = i.groundUV;
                float2 grid = p * 4;
                float2 d = abs(frac(grid + .5) - .5) / max(fwidth(grid), .0001);
                float guideLine = 1 - smoothstep(.18, .98, min(d.x, d.y));
                float2 offset = (p - _Centre.xz) / float2(.49, .42);
                float body = exp2(-dot(offset, offset)) * exp2(-1.5 * max(_Centre.y - .85, 0));
                float feet = Contact(p, _Left.xyz) + Contact(p, _Right.xyz);
                float fade = 1 - smoothstep(.42, 2.45, length(p));
                float alpha = fade * (.048 + .10 * guideLine + .18 * body + .4 * feet);
                return float4(.046, .044, .037, saturate(alpha));
            }
            ENDCG
        }
    }
}
