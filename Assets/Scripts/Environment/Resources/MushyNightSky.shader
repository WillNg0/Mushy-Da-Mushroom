Shader "Mushy/Night Sky Overlay"
{
    Properties
    {
        [HideInInspector] _SkyOpacity("Sky Opacity", Float) = 0
        [HideInInspector] _MoonDirection("Moon Direction", Vector) = (0, 1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" "RenderType" = "Transparent" }

        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _SkyOpacity;
                float4 _MoonDirection;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = float4(positionOS.xy, UNITY_RAW_FAR_CLIP_VALUE, 1.0);
                return output;
            }

            float StarHash(float2 cell)
            {
                float3 seed = frac(cell.xyx * 0.1031);
                seed += dot(seed, seed.yzx + 33.33);
                return frac((seed.x + seed.y) * seed.z);
            }

            float Stars(float3 ray)
            {
                float2 angles = float2(atan2(ray.x, ray.z), asin(clamp(ray.y, -1.0, 1.0)));
                float2 grid = (angles * (1.0 / TWO_PI) + 0.5) * 384.0;
                float2 cell = floor(grid);
                float random = StarHash(cell);
                float2 offset = float2(StarHash(cell + 73.0), StarHash(cell + 151.0)) * 0.5 + 0.25;
                float distanceToStar = length(frac(grid) - offset);
                float radius = lerp(0.026, 0.085, StarHash(cell + 29.0));
                return (1.0 - smoothstep(radius * 0.35, radius, distanceToStar))
                    * step(0.974, random) * smoothstep(0.02, 0.20, ray.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float3 farPoint = ComputeWorldSpacePosition(uv, UNITY_RAW_FAR_CLIP_VALUE, UNITY_MATRIX_I_VP);
                float3 ray = normalize(farPoint - GetCameraPositionWS());
                float3 sky = lerp(float3(0.038, 0.052, 0.092), float3(0.008, 0.012, 0.035), saturate(ray.y));

                float moonFacing = dot(ray, _MoonDirection.xyz);
                float moonDisc = smoothstep(0.9993, 0.9995, moonFacing);
                float moonGlow = pow(saturate(moonFacing), 420.0) * 0.14;
                float3 moonColor = float3(0.70, 0.81, 1.0);
                sky += (Stars(ray) * (1.0 - moonDisc) * 0.62 + moonGlow) * moonColor;
                sky = lerp(sky, moonColor, moonDisc);

                return half4(sky, _SkyOpacity);
            }
            ENDHLSL
        }
    }
}
