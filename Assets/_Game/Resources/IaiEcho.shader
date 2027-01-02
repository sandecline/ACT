Shader "UnityARPG/IaiEcho"
{
    Properties { _Tint ("Tint", Color) = (0.26, 0.84, 1, 0.5) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END
            struct Varyings
            {
                float4 vertex : SV_POSITION;
                half rim : TEXCOORD0;
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(position);
                output.vertex = TransformWorldToHClip(world);
                half facing = saturate(dot(TransformObjectToWorldNormal(normal), GetWorldSpaceNormalizeViewDir(world)));
                output.rim = (1 - facing) * (1 - facing);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                return half4(_Tint.rgb * (0.75h + input.rim), _Tint.a * (0.36h + input.rim));
            }
            ENDHLSL
        }
    }
}
