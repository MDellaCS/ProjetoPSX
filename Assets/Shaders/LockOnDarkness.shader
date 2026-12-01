Shader "Hidden/ProjetoPSX/LockOn Darkness"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "LockOnDarkness"
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float4 _LockSpotPosition;
            float4 _LockSpotParameters;
            float4 _LockSpotColor;
            float4 _LockSpotProtectedMin;
            float4 _LockSpotProtectedMax;

            // Intersecta o raio da camera com o cone finito, tanto de fora
            // quanto de dentro, e limita o trecho ao primeiro objeto visivel.
            float BeamThroughCone(float3 cameraPosition, float3 rayDirection, float maxDistance)
            {
                float3 offset = cameraPosition - _LockSpotPosition.xyz;
                float height = -offset.y;
                float verticalDirection = -rayDirection.y;
                float range = _LockSpotPosition.w;
                float start = 0.0;
                float end = maxDistance;
                if (abs(verticalDirection) < 0.00001)
                {
                    if (height < 0.0 || height > range) return 0.0;
                }
                else
                {
                    float capA = -height / verticalDirection;
                    float capB = (range - height) / verticalDirection;
                    start = max(start, min(capA, capB));
                    end = min(end, max(capA, capB));
                }
                if (end <= start) return 0.0;

                float tangentSquared = _LockSpotParameters.y * _LockSpotParameters.y;
                float a = dot(rayDirection.xz, rayDirection.xz) -
                    rayDirection.y * rayDirection.y * tangentSquared;
                float b = 2.0 * (dot(offset.xz, rayDirection.xz) -
                    offset.y * rayDirection.y * tangentSquared);
                float c = dot(offset.xz, offset.xz) - offset.y * offset.y * tangentSquared;
                float distanceInside = 0.0;
                if (abs(a) < 0.00001)
                {
                    if (abs(b) < 0.00001)
                        distanceInside = c <= 0.0 ? end - start : 0.0;
                    else
                    {
                        float crossing = -c / b;
                        distanceInside = b > 0.0
                            ? max(0.0, min(end, crossing) - start)
                            : max(0.0, end - max(start, crossing));
                    }
                }
                else
                {
                    float discriminant = b * b - 4.0 * a * c;
                    if (discriminant < 0.0)
                        distanceInside = a < 0.0 ? end - start : 0.0;
                    else
                    {
                        float root = sqrt(max(0.0, discriminant));
                        float rootA = (-b - root) / (2.0 * a);
                        float rootB = (-b + root) / (2.0 * a);
                        float first = min(rootA, rootB);
                        float second = max(rootA, rootB);
                        if (a > 0.0)
                            distanceInside = max(0.0, min(end, second) - max(start, first));
                        else
                            distanceInside = max(0.0, min(end, first) - start) +
                                max(0.0, end - max(start, second));
                    }
                }
                return saturate(distanceInside * 0.5) * saturate(_LockSpotParameters.w);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (_LockSpotColor.a <= 0.0) return color;
                float rawDepth = SampleSceneDepth(uv);
                float focus = 0.0;
                #if UNITY_REVERSED_Z
                bool hasDepth = rawDepth > 0.00001;
                #else
                bool hasDepth = rawDepth < 0.99999;
                rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
                #endif
                float3 world = 0.0;
                bool protectedTarget = false;
                if (hasDepth)
                {
                    world = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                    protectedTarget = _LockSpotProtectedMin.w > 0.5 &&
                        all(world >= _LockSpotProtectedMin.xyz) && all(world <= _LockSpotProtectedMax.xyz);
                    float vertical = _LockSpotPosition.y - world.y;
                    float radius = max(0.0, vertical) * _LockSpotParameters.y;
                    float horizontal = distance(world.xz, _LockSpotPosition.xz);
                    float softness = max(.01, _LockSpotParameters.z);
                    focus = (1.0 - smoothstep(radius, radius + softness, horizontal));
                    focus *= smoothstep(-softness, 0.0, vertical);
                    focus *= 1.0 - smoothstep(_LockSpotPosition.w, _LockSpotPosition.w + softness, vertical);
                }
                color.rgb *= 1.0 - saturate(_LockSpotParameters.x) * (1.0 - focus);
                float tint = saturate(focus) * saturate(_LockSpotColor.a);
                color.rgb = lerp(color.rgb, color.rgb * _LockSpotColor.rgb, tint);

                if (!protectedTarget && _LockSpotParameters.w > 0.0)
                {
                    #if UNITY_REVERSED_Z
                    float farDepth = 0.00001;
                    #else
                    float farDepth = 0.99999;
                    #endif
                    float3 endpoint = hasDepth ? world : ComputeWorldSpacePosition(uv, farDepth, UNITY_MATRIX_I_VP);
                    float3 ray = endpoint - _WorldSpaceCameraPos;
                    float rayLength = length(ray);
                    if (rayLength > 0.0001)
                    {
                        float beam = BeamThroughCone(_WorldSpaceCameraPos, ray / rayLength, rayLength);
                        color.rgb = lerp(color.rgb, _LockSpotColor.rgb, beam);
                    }
                }
                return color;
            }
            ENDHLSL
        }
    }
}
