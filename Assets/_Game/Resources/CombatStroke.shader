Shader "UnityARPG/CombatStroke"
{
    Properties { _BaseColor ("Color", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Varyings
            {
                float4 clip : SV_POSITION;
                half4 tint : COLOR;
            };
            Varyings Vert(float3 positionOS : POSITION, half4 color : COLOR)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(positionOS);
                o.tint = color * _BaseColor;
                return o;
            }
            half4 Frag(Varyings input) : SV_Target { return input.tint; }
            ENDHLSL
        }
    }
}
