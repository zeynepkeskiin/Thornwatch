
Shader "Thornwatch/StylisedWater"
{
    Properties
    {
        _ShallowColor ("Shallow colour", Color) = (0.36, 0.62, 0.66, 0.55)
        _DeepColor ("Deep colour", Color) = (0.10, 0.25, 0.33, 0.93)
        _DepthRange ("Depth for full deep colour (m)", Float) = 2.2
        _FoamColor ("Foam colour (alpha = strength)", Color) = (0.92, 0.96, 0.97, 0.9)
        _FoamWidth ("Foam width (m of depth)", Float) = 0.45
        _FlowDir ("Flow direction (XZ in x, z)", Vector) = (0.15, 0, -1, 0)
        _FlowSpeed ("Flow speed", Float) = 0.33
        _RippleScale ("Ripple scale", Float) = 0.19
        _RippleStrength ("Ripple strength", Range(0, 1)) = 0.33
        _Smoothness ("Smoothness", Range(0, 1)) = 0.88
        _ReflectionStrength ("Reflection strength", Range(0, 1)) = 0.55
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _DepthRange;
                half4 _FoamColor;
                float _FoamWidth;
                float4 _FlowDir;
                float _FlowSpeed;
                float _RippleScale;
                half _RippleStrength;
                half _Smoothness;
                half _ReflectionStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                half fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.screenPos = ComputeScreenPos(p.positionCS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            float Ripples(float2 uv, float2 flow) { return Noise(uv - flow) * 0.6 + Noise(uv * 1.7 + flow * 0.6 + 3.3) * 0.4; }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 dir = normalize(_FlowDir.xz + 1e-4);
                float2 flow = dir * _FlowSpeed * _Time.y;
                float2 uv = i.positionWS.xz * _RippleScale;
                const float e = 0.05;
                float h = Ripples(uv, flow);
                float hx = Ripples(uv + float2(e, 0), flow);
                float hz = Ripples(uv + float2(0, e), flow);
                float3 n = normalize(float3((h - hx) / e * _RippleStrength, 1.0, (h - hz) / e * _RippleStrength));

                float2 suv = i.screenPos.xy / i.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float depth = max(0.0, sceneDepth - i.screenPos.w);
                half4 col = lerp(_ShallowColor, _DeepColor, saturate(depth / _DepthRange));

                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half wrap = saturate(dot(n, light.direction)) * 0.5 + 0.5;
                col.rgb *= light.color * wrap * light.shadowAttenuation * 0.8 + SampleSH(n);

                half fresnel = pow(1.0 - saturate(dot(n, v)), 4.0);
                half3 reflection = GlossyEnvironmentReflection(reflect(-v, n), 1.0 - _Smoothness, 1.0);
                col.rgb = lerp(col.rgb, reflection, saturate(fresnel + 0.1) * _ReflectionStrength);
                float3 halfway = normalize(light.direction + v);
                col.rgb += pow(saturate(dot(n, halfway)), 180.0) * _Smoothness * light.shadowAttenuation * light.color;

                half foam = 1.0 - saturate(depth / _FoamWidth);
                foam *= step(0.45, Ripples(uv * 3.0, flow * 2.0) + foam * 0.5);
                col.rgb = lerp(col.rgb, _FoamColor.rgb, foam * _FoamColor.a);
                col.a = saturate(col.a + foam * 0.6 + fresnel * 0.2);
                col.rgb = MixFog(col.rgb, i.fogFactor);
                return col;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
