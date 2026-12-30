Shader "Humanos vs Palomas/Market/Painted"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Pigment", 2D) = "white" {}
        [NoScaleOffset][Normal] _BumpMap ("Tangent normal", 2D) = "bump" {}
        [NoScaleOffset] _Surface ("Roughness, metal, leaf / height, AO, gloss", 2D) = "black" {}
        _Stripe ("Canvas stripes or enamel", Color) = (1,1,1,1)
        _NormalStrength ("Brush relief", Range(0,2)) = 1
        [Toggle(MARKET_FLOOR)] _Floor ("Paving", Float) = 0
        _Parallax ("Height in UV space", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Culling", Float) = 2
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }
        Cull [_Cull]
        Pass
        {
            Name "PAINT"
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _ MARKET_FLOOR
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            sampler2D _MainTex, _BumpMap, _Surface;
            half4 _Stripe;
            half _NormalStrength, _Parallax;

            struct Input
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                half4 color : COLOR0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Interpolators
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half4 tangent : TEXCOORD3;
                half4 pigment : TEXCOORD4;
                UNITY_SHADOW_COORDS(5)
                UNITY_FOG_COORDS(6)
            };

            Interpolators vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Interpolators o;
                UNITY_INITIALIZE_OUTPUT(Interpolators, o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.tangent = half4(UnityObjectToWorldDir(v.tangent.xyz), v.tangent.w * unity_WorldTransformParams.w);
                // The FBX stores sqrt(linear tint / 6) in RGB8. The lift keeps dark painted areas smooth.
                o.pigment = half4(6.0h * v.color.rgb * v.color.rgb, v.color.a);
                UNITY_TRANSFER_SHADOW(o, v.uv);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half3 linearColor(half3 value)
            {
                #ifdef UNITY_COLORSPACE_GAMMA
                    return GammaToLinearSpace(value);
                #else
                    return value;
                #endif
            }

            half4 frag(Interpolators i, half side : VFACE) : SV_Target
            {
                half3 n = normalize(i.normal);
                half3 t = normalize(i.tangent.xyz);
                half3 b = cross(n,t) * i.tangent.w;
                half3 eye = normalize(UnityWorldSpaceViewDir(i.world));
                float2 uv = i.uv;

                #if defined(MARKET_FLOOR)
                    // Height in millimetres divided by the UV repeat. Fade grazing-angle offsets.
                    half h = tex2D(_Surface,uv).r - 0.5h;
                    half nv = saturate(dot(eye,n));
                    uv += h * _Parallax * half2(dot(eye,t),dot(eye,b)) / (nv + 0.32h) * smoothstep(0.01h,0.28h,nv);
                #endif

                half3 albedo = linearColor(tex2D(_MainTex,uv).rgb);
                half3 data = tex2D(_Surface,uv).rgb;
                half3 local = UnpackNormal(tex2D(_BumpMap,uv));
                n = normalize(n * local.z + (t * local.x + b * local.y) * _NormalStrength);
                n *= side >= 0 ? 1 : -1;
                #if defined(MARKET_FLOOR)
                    half rough = 1 - data.b;
                    half ao = data.g;
                    half metal = 0;
                    half leaf = 0;
                    half glow = 0;
                #else
                    half stripe = step(0.98h, i.pigment.a);
                    albedo *= i.pigment.rgb * lerp(half3(1,1,1), linearColor(_Stripe.rgb), stripe);
                    half ao = 1;
                    half rough = data.r;
                    half metal = data.g;
                    half leaf = data.b;
                    half glow = i.pigment.a * (1 - stripe);
                #endif

                UNITY_LIGHT_ATTENUATION(atten, i, i.world);
                half3 light = normalize(UnityWorldSpaceLightDir(i.world));
                half3 sun = _LightColor0.rgb * atten;
                half3 ambient = max(0, linearColor(ShadeSH9(half4(n,1))));
                half nl = dot(n,light);
                half3 diffuse = albedo * (ambient * ao + sun * saturate(0.94h * nl + 0.06h));
                diffuse += albedo * sun * (0.25h * leaf * saturate(-nl));
                half shine = 1 - saturate(rough);
                half hdot = saturate(dot(n,normalize(eye + light)));
                half hotSpot = pow(hdot, 10.0h + 105.0h * shine * shine);
                half3 sheen = lerp(half3(0.048h,0.048h,0.048h), albedo, metal);
                half3 spec = sun * sheen * (hotSpot * shine * 1.34h * saturate(4 * nl));
                half3 rgb = diffuse + spec + albedo * glow;
                #ifdef UNITY_COLORSPACE_GAMMA
                    rgb = LinearToGammaSpace(max(0,rgb));
                #endif
                half4 c = half4(rgb,1);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }

        Pass
        {
            Name "SHADOW"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex shadowVertex
            #pragma fragment shadowFragment
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct ShadowData { V2F_SHADOW_CASTER; };
            ShadowData shadowVertex(appdata_base v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                ShadowData o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 shadowFragment(ShadowData i) : SV_Target
            {
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    Fallback Off
}
