
Shader "Thornwatch/CloudDome"
{
    Properties
    {
        _CloudColor ("Lit colour", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shadow colour", Color) = (0.62, 0.67, 0.75, 1)
        _Coverage ("Coverage", Range(0, 1)) = 0.47
        _Softness ("Softness", Range(0.01, 0.5)) = 0.17
        _Scale ("Scale", Float) = 0.9
        _Wind ("Wind (xy)", Vector) = (0.006, 0.0025, 0, 0)
        _Opacity ("Opacity", Range(0, 1)) = 0.88
        _HorizonFade ("Horizon fade", Range(0.01, 0.6)) = 0.16
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-100" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "PreviewType" = "Skybox" }

        Pass
        {
            Name "Clouds"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CloudColor;
                half4 _ShadeColor;
                half _Coverage;
                half _Softness;
                float _Scale;
                float4 _Wind;
                half _Opacity;
                half _HorizonFade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(world);
                o.dir = world - GetCameraPositionWS();
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float sum = 0.0, amp = 0.5;
                for (int o = 0; o < 5; o++)
                {
                    sum += amp * Noise(p);
                    p = p * 2.03 + float2(17.1, 9.7);
                    amp *= 0.5;
                }
                return sum;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                clip(d.y - 0.005);
                float2 uv = d.xz / (d.y + 0.12) * _Scale + _Wind.xy * _Time.y * 10.0;
                float density = Fbm(uv);
                float cloud = smoothstep(1.0 - _Coverage, 1.0 - _Coverage + _Softness, density);
       
                Light sun = GetMainLight();
                float toward = Fbm(uv + sun.direction.xz * 0.12);
                half lit = saturate(0.55 + (density - toward) * 3.0);
                half3 colour = lerp(_ShadeColor.rgb, _CloudColor.rgb, lit);
                half alpha = cloud * _Opacity * smoothstep(0.0, _HorizonFade, d.y);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
