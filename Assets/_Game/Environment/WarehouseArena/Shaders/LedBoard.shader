Shader "Futsal/LED Board"
{
    Properties
    {
        [NoScaleOffset] _Mask ("Text (R) Pattern (G)", 2D) = "black" {}
        [HDR] _TextColor ("Text", Color) = (2, 2, 2, 1)
        [HDR] _PatternColor ("Pattern", Color) = (0, 1, 2, 1)
        _BackColor ("Background", Color) = (0.01, 0.015, 0.04, 1)
        _DotsPerMeter ("Dots per meter", Float) = 16.84
        _Speed ("Scroll dots per second", Float) = 14
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Mask);
        SAMPLER(sampler_Mask);
        CBUFFER_START(UnityPerMaterial)
            float4 _TextColor, _PatternColor, _BackColor, _Mask_TexelSize;
            float _DotsPerMeter, _Speed;
        CBUFFER_END
        struct Attributes { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
        struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; };
        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.position = TransformObjectToHClip(input.position.xyz);
            output.normal = TransformObjectToWorldNormal(input.normal);
            output.uv = input.uv;
            return output;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                float2 dots = input.uv * _DotsPerMeter;
                float2 footprint = fwidth(dots);
                dots.x += floor(_Time.y * _Speed);
                float2 cell = floor(dots) + 0.5;
                // 멀리서는 점이 한 픽셀보다 작아지므로 부드럽게 읽어 깜빡임을 막는다.
                float far = saturate(max(footprint.x, footprint.y) * 1.5 - 0.35);
                float2 sampleAt = lerp(cell, dots, far) * _Mask_TexelSize.xy;
                half4 mask = SAMPLE_TEXTURE2D_GRAD(_Mask, sampler_Mask, sampleAt,
                    float2(footprint.x, 0) * _Mask_TexelSize.x, float2(0, footprint.y) * _Mask_TexelSize.y);
                float2 local = frac(dots) - 0.5;
                float bulb = lerp(smoothstep(0.5, 0.32, length(local)) * 1.45, 0.8, far);
                half3 color = _BackColor.rgb + (mask.r * _TextColor.rgb + mask.g * _PatternColor.rgb) * bulb;
                return half4(color, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target { return input.position.z; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target { return half4(normalize(input.normal), 0); }
            ENDHLSL
        }
    }
}
