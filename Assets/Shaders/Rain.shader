Shader "ProjetoPSX/Rain"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Lighting/RetroLighting.hlsl"
            float _RainSafeRadius, _RainSafeFade;
            float4 _RainLightInfluence;
            float _RainMaxLights;
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 glow : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes input)
            {
                Varyings output; UNITY_SETUP_INSTANCE_ID(input); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz); output.positionCS = TransformWorldToHClip(output.positionWS); output.color = input.color; output.uv = input.uv;
                float lightStrength = 0;
                output.glow = 0;
                if (abs(_RainLightInfluence.x - _RainLightInfluence.z) > 0.0001 || _RainLightInfluence.y > 0 || _RainLightInfluence.w > 0)
                {
                    float3 light = RetroWeatherLights(output.positionWS, (int)_RainMaxLights);
                    float intensity = max(light.r, max(light.g, light.b));
                    float strength = RetroLightResponse(intensity);
                    lightStrength = strength;
                    float3 lightColor = light / max(intensity, 1e-5);
                    output.color.rgb = lerp(output.color.rgb, lightColor, strength * saturate(_RainLightInfluence.y));
                    output.glow = light * max(0, _RainLightInfluence.w);
                    output.color.rgb += output.glow;
                }
                output.color.a *= lerp(saturate(_RainLightInfluence.z), saturate(_RainLightInfluence.x), lightStrength);
                return output;
            }
            half RainAlpha(Varyings input)
            {
                half across = saturate(1.0h - abs(input.uv.x * 2.0h - 1.0h));
                half along = saturate(min(input.uv.y, 1.0h - input.uv.y) * 6.0h);
                float safe = 1.0;
                if (_RainSafeRadius > 0.0)
                    safe = saturate((distance(input.positionWS, _WorldSpaceCameraPos) - _RainSafeRadius) / max(_RainSafeFade, 0.0001));
                return saturate(input.color.a * across * along * safe);
            }
            half4 frag(Varyings input) : SV_Target
            {
                return half4(input.color.rgb, RainAlpha(input));
            }
            half4 fragGlow(Varyings input) : SV_Target
            {
                return half4(input.glow * RainAlpha(input), 0);
            }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ReactiveGlowMask" }
            Blend One One
            ZWrite Off ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment fragGlow
            ENDHLSL
        }
    }
}
