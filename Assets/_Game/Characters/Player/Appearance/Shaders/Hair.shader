// 머리카락과 수염. 가닥을 따라 길게 번지는 두 겹의 윤기를 내고, 안쪽과 뿌리는 어둡게 한다.
Shader "Futsal/Hair"
{
    Properties
    {
        [MainTexture] _BaseMap ("Color", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = .4
        _BumpMap ("Unused", 2D) = "bump" {}
        _Cull ("Cull", Float) = 0
        _Cutoff ("Cutoff", Range(0,1)) = .38
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            AlphaToMask On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #define _NORMALMAP
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            struct CharacterSurface { half3 albedo; half occlusion; half3 strand; half shift; half depth; };

            half StrandShine(half3 strand, half3 normal, half shift, half3 halfway, half power)
            {
                half along = dot(normalize(strand + normal * shift), halfway);
                half across = sqrt(max(0, 1 - along * along));
                return smoothstep(-1, 0, along) * pow(max(across, .0001), power);
            }

            half3 ShadeLight(Light light, InputData data, CharacterSurface s)
            {
                half facing = dot(data.normalWS, light.direction);
                half3 light3 = light.color * light.distanceAttenuation * light.shadowAttenuation;
                half3 halfway = SafeNormalize(light.direction + data.viewDirectionWS);
                half lit = saturate(facing * 1.4 + .25);
                half first = StrandShine(s.strand, data.normalWS, .05 + s.shift, halfway, 190) * .16;
                half second = StrandShine(s.strand, data.normalWS, -.12 + s.shift, halfway, 38);
                half3 shine = (first + second * s.albedo * 1.5) * lit * s.depth * _Smoothness * 2.5;
                // 밝은 머리는 빛이 뒤에서 와도 가장자리로 새어 나온다.
                half through = pow(saturate(dot(-light.direction, data.viewDirectionWS)), 4) * .35 * s.depth;
                return light3 * (s.albedo * (saturate((facing + .45) / 2.1) + through) + shine) * s.occlusion;
            }
            #define CHARACTER_RIM .25 // 가닥마다 법선이 달라 강하면 먼지처럼 희끗해진다
            #include "CharacterLighting.hlsl"

            half4 frag(Varyings input, half side : VFACE) : SV_Target
            {
                half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                float shell = step(3.999, input.uv.y);
                float3 local = TransformWorldToObject(input.positionWS);
                // 껍질의 결은 가마에서 사방으로 뻗는 가는 줄로 그린다.
                float around = atan2(local.x, local.z + .044) * 110 + sin(local.y * 90) * .8;
                float fine = saturate(1.4 - fwidth(around) * .8 * step(fwidth(around), 50));
                float streak = lerp(.5, frac(sin(floor(around) * 12.9898) * 43758.5453), fine);
                float bend = lerp(.5, frac(sin(floor(around) * 78.233) * 43758.5453 + local.y * 24), fine);
                texel = lerp(texel, half4(lerp(.45, .95, streak), .62, .5, frac(input.uv.y) - .42 * lerp(streak, bend, .5) + .12), shell);
                // 카드의 뿌리는 반듯하게 잘려 있으므로 올마다 시작하는 자리를 달리해 이마선이 톱니처럼 보이지 않게 한다.
                float hair = frac(sin(floor(input.uv.x * 160) * 12.9898) * 43758.5453);
                texel.a *= lerp(smoothstep(0, .05, frac(input.uv.y) - .01 - hair * .14), 1, shell);
                // 멀어져 가닥이 뭉개져도 알파의 경계가 한 픽셀 넓이로 남게 한다.
                half alpha = saturate((texel.a - _Cutoff) / max(fwidth(texel.a), .0001) + .5);
                clip(alpha - .01);
                InputData data;
                InitializeInputData(input, half3(0, 0, 1), data);
                InitializeBakedGIData(input, data);
                half tone = lerp(frac(floor(input.uv.x) * .37 + .11), .4, shell), layer = lerp(saturate(floor(input.uv.y) / 3), .45, shell);
                half along = lerp(frac(input.uv.y), .4, shell);
                CharacterSurface s;
                s.strand = normalize(input.tangentWS.xyz);
                s.shift = (tone - .5) * .16 + (texel.r - .75) * .35;
                s.depth = lerp(.35, 1, layer) * lerp(.55, 1, texel.g) * lerp(.15, 1, smoothstep(.02, .4, along)); // 뿌리 쪽은 윤기가 덜하다
                s.occlusion = lerp(.55, 1, layer) * lerp(.62, 1, smoothstep(0, .35, along)) * lerp(.65, 1.05, texel.g);
                s.albedo = _BaseColor.rgb * lerp(.82, 1.22, tone) * lerp(.55, 1.15, texel.r) * lerp(.9, 1.12, along);
                return half4(MixFog(ShadeAllLights(data, s), data.fogCoord), alpha);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
