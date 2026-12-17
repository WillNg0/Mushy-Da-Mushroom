Shader "Mushy/Melee Swing Trail"
{
    Properties
    {
        [HideInInspector] _TrailProgress ("Trail Progress", Range(0, 1)) = 0
        [HideInInspector] _TrailOpacity ("Trail Opacity", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+100" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            // The arc is a range indicator, so nearby enemies and terrain cannot hide it.
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _TrailProgress;
                float _TrailOpacity;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Each part of the ribbon starts and fades after the sweep reaches it.
                float age = _TrailProgress - input.uv.x * 0.35;
                half reveal = smoothstep(0.0, 0.055, age);
                half fade = 1.0h - smoothstep(0.30, 0.65, age);
                half edgeDistance = abs(input.uv.y * 2.0h - 1.0h);
                half feather = 1.0h - smoothstep(0.88h, 1.0h, edgeDistance);
                return half4(1.0h, 1.0h, 1.0h, reveal * fade * feather * _TrailOpacity);
            }
            ENDHLSL
        }
    }
}
