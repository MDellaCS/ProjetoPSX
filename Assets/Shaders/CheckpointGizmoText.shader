Shader "Hidden/ProjetoPSX/Checkpoint Gizmo Text"
{
    Properties
    {
        _MainTex ("Font Atlas", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _Color;
            float4 _MainTex_TexelSize;
            float _OutlineWidth;
            float _Filled;
            float3 _SphereCenter;
            float _SphereRadius;
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                if (_SphereRadius > 0.0)
                    positionWS = _SphereCenter + normalize(positionWS - _SphereCenter) * _SphereRadius;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half alpha = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a;
                // Preserve o contorno quando a letra ocupa poucos pixels na tela.
                float2 stepUv = max(_MainTex_TexelSize.xy * _OutlineWidth,
                    fwidth(input.uv) * 0.75);
                half inner = min(min(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(stepUv.x, 0)).a,
                                     SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv - float2(stepUv.x, 0)).a),
                                 min(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(0, stepUv.y)).a,
                                     SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv - float2(0, stepUv.y)).a));
                return half4(_Color.rgb, _Color.a * lerp(saturate(alpha - inner), alpha, _Filled));
            }
            ENDHLSL
        }
    }
}
