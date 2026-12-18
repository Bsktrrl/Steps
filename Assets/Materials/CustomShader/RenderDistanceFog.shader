Shader "Hidden/Steps/RenderDistanceFog"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/GlobalSamplers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_CustomDepthTexture);
            float2 _FogRange;
            float3 _FogOffset;
            half3 _Zenith, _Horizon, _Nadir;

            float4 Vert(uint vertexID : SV_VertexID) : SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(vertexID);
            }

            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(positionCS);
                float depth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    // The project's custom pass also records transparent water and waterfalls.
                    depth = max(depth, SAMPLE_TEXTURE2D(_CustomDepthTexture, sampler_PointClamp, uv).r);
                #else
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, depth);
                #endif

                // Eye depth alone leaves visible corners on a wide screen.
                float3 ray = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP) - _WorldSpaceCameraPos;
                // Only the fade follows the eased center. The sky stays aligned with the view.
                half fade = smoothstep(_FogRange.x, _FogRange.y, length(ray - _FogOffset));
                half elevation = ray.y * rsqrt(max(dot(ray, ray), 1e-8));
                half3 pole = elevation > 0 ? _Zenith : _Nadir;
                return half4(lerp(_Horizon, pole, abs(elevation)), fade);
            }
            ENDHLSL
        }
    }
}
