Shader "Futsal/Light Shaft"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.1, 0.12, 0.14, 1)
        _Length ("Length in meters", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Length;
            CBUFFER_END
            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float depth : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs p = GetVertexPositionInputs(input.position.xyz);
                output.position = p.positionCS;
                output.uv = input.uv;
                output.depth = -p.positionVS.z;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float across = saturate(1 - abs(input.uv.x * 2 - 1));
                float along = saturate(input.uv.y / _Length);
                float nearFade = saturate((input.depth - 1.5) / 5);
                return half4(_Color.rgb * across * across * along * along * nearFade, 0);
            }
            ENDHLSL
        }
    }
}
