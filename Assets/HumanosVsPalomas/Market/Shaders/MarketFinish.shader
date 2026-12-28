Shader "Hidden/Humanos vs Palomas/Market Finish"
{
    Properties
    {
        [HideInInspector] _MainTex ("Image", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _Light;
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        float4 _MainTex_TexelSize, _Lens;
        half4 _Grade;
        half _Glow;

        float rangeAt(float2 uv)
        {
            #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) uv.y = 1 - uv.y;
            #endif
            return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv));
        }

        // Reconstruct from depth, avoiding a normals prepass on all the market geometry.
        float3 offsetAt(float2 uv, float2 delta, float depth)
        {
            float other = rangeAt(uv + delta);
            float dz = other - depth;
            return float3((delta * other + (uv - .5) * dz) * _Lens.xy, dz);
        }

        float3 slopeAt(float2 uv, float2 stepUV, float depth)
        {
            float3 a = offsetAt(uv, stepUV, depth);
            float3 b = offsetAt(uv, -stepUV, depth);
            return abs(a.z) < abs(b.z) ? a : -b;
        }

        half proximity(float2 uv)
        {
            if (_Lens.w <= 0) return 0;
            float depth = rangeAt(uv);
            if (depth > 55) return 0;
            float2 pixel = abs(_MainTex_TexelSize.xy);
            float3 dx = slopeAt(uv, float2(pixel.x,0), depth);
            float3 dy = slopeAt(uv, float2(0,pixel.y), depth);
            float3 n = normalize(cross(dy,dx));
            float2 reach = min(_Lens.z / (_Lens.xy * depth), pixel * 92);
            float2 arm = float2(.92388, .382683);
            float amount = 0;
            [unroll] for (int j = 0; j < 12; ++j)
            {
                float2 delta = arm * reach * (.108 + j * .08);
                float3 d = offsetAt(uv, delta, depth);
                float l2 = max(.00001, dot(d,d));
                float a = saturate(dot(d,n) * rsqrt(l2) - .102);
                amount += a * saturate(1 - l2 / (_Lens.z * _Lens.z));
                arm = float2(-.73737 * arm.x - .67549 * arm.y, .67549 * arm.x - .73737 * arm.y);
            }
            return min(.38, amount * (.228 * _Lens.w)) * (1 - smoothstep(25,55,depth));
        }
        half3 display(half3 value)
        {
            #ifdef UNITY_COLORSPACE_GAMMA
                return value;
            #else
                return LinearToGammaSpace(max(0,value));
            #endif
        }

        half4 extract(v2f_img i) : SV_Target
        {
            half3 c = display(tex2D(_MainTex, i.uv).rgb);
            half energy = dot(c,half3(.24,.66,.10));
            return half4(c * smoothstep(.83,1.14,energy), proximity(i.uv));
        }

        // Different filter widths for light scatter and contact shadows.
        half4 soften(v2f_img i) : SV_Target
        {
            float2 texel = _MainTex_TexelSize.xy;
            half4 c = tex2D(_MainTex,i.uv);
            half3 bloom = c.rgb * .125;
            half contact = c.a * .25;
            [unroll] for(int j=0;j<4;++j)
            {
                float2 corner = float2((j%2)*2-1, (j/2)*2-1) * texel;
                contact += tex2D(_MainTex,i.uv + corner * .891).a * .1875;
                bloom += tex2D(_MainTex,i.uv + corner * 1.5).rgb * .125;
                bloom += tex2D(_MainTex,i.uv + float2(corner.x+corner.y,corner.x-corner.y) * 2.05).rgb * .09375;
            }
            return half4(bloom,contact);
        }

        half4 grade(float2 uv, half4 light)
        {
            half4 src = tex2D(_MainTex, uv);
            half3 c = display(src.rgb) * _Grade.x;
            c *= 1 - light.a * half3(.88,.81,.76);
            c += light.rgb * _Glow * saturate(1.11 - c);
            // Cool reflected light under the awnings, warm stone in the sun.
            half luma = dot(c,half3(.24,.66,.10));
            c = lerp(luma,c,_Grade.y);
            half3 wash = lerp(half3(-.011,.013,.047),half3(.026,.005,-.014),smoothstep(.2,.82,luma));
            c += wash * _Grade.w;
            c = (c - .45) * 1.038 + .45;
            half3 highlights = max(c - .81,0);
            c = min(c,.81) + highlights / (1 + highlights * 2.2);
            float2 corner = uv * 2 - 1;
            c *= 1 - _Grade.z * smoothstep(.24,2.1,dot(corner,corner));
            c = max(c,0);
            #ifndef UNITY_COLORSPACE_GAMMA
                c = GammaToLinearSpace(c);
            #endif
            return half4(c,src.a);
        }
        half4 composite(v2f_img i) : SV_Target
        {
            return grade(i.uv, tex2D(_Light,i.uv));
        }
        half4 colour(v2f_img i) : SV_Target
        {
            return grade(i.uv, 0);
        }
        ENDCG

        Pass
        {
            Name "CONTACT"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment extract
            ENDCG
        }
        Pass
        {
            Name "SOFTEN"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment soften
            ENDCG
        }
        Pass
        {
            Name "COMPOSITE"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment composite
            ENDCG
        }
        Pass
        {
            Name "COLOUR"
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment colour
            ENDCG
        }
    }
    Fallback Off
}
