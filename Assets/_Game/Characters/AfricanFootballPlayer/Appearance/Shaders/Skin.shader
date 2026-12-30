// 피부. 빛이 살 속에서 번져 그늘 경계가 붉어지고, 가까이서는 모공이 보인다.
Shader "Futsal/Skin"
{
    Properties
    {
        [MainTexture] _BaseMap ("Color", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = .4
        [Normal] _BumpMap ("Relief", 2D) = "bump" {}
        [Normal] _DetailNormalMap ("Pores", 2D) = "bump" {}
        _PoreTiling ("Pore tiling", Float) = 26
        _PoreDepth ("Pore depth", Range(0,1)) = .35
        _CoveredBelow ("Hidden by the shirt below this v", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _Cutoff ("Cutoff", Float) = .4
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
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
            #include "CharacterSpecular.hlsl"

            struct CharacterSurface { half3 albedo; half occlusion, smoothness; half3 broad; };
            float _PoreTiling, _CoveredBelow; half _PoreDepth;

            half3 ShadeLight(Light light, InputData data, CharacterSurface s)
            {
                // 붉은빛일수록 살 속에서 멀리 번지므로 채널마다 그늘을 다르게 넘긴다.
                const half3 wrap = half3(.38, .16, .10);
                half3 facing = half3(dot(lerp(data.normalWS, s.broad, .75), light.direction),
                    dot(lerp(data.normalWS, s.broad, .35), light.direction), dot(data.normalWS, light.direction));
                half3 diffuse = saturate((facing + wrap) / ((1 + wrap) * (1 + wrap)));
                // 밝은 면과 그늘진 면이 넓게 나뉘어 보이도록 경계를 조금 좁힌다.
                diffuse = lerp(diffuse, smoothstep(.04, .74, diffuse), .55);
                half shadow = light.shadowAttenuation;
                half3 softShadow = half3(sqrt(shadow), shadow, shadow);
                half lit = saturate(dot(data.normalWS, light.direction));
                half shine = GgxSpecular(data.normalWS, light.direction, data.viewDirectionWS, s.smoothness, .028) * .6 +
                    GgxSpecular(data.normalWS, light.direction, data.viewDirectionWS, saturate(s.smoothness + .22), .028) * .10;
                return light.color * light.distanceAttenuation *
                    (lerp(s.albedo * s.albedo * 1.25, s.albedo, saturate(diffuse * 1.6)) * diffuse * softShadow + shine * lit * shadow * s.occlusion);
            }
            #include "CharacterLighting.hlsl"

            half4 frag(Varyings input) : SV_Target
            {
                // 체형을 줄이거나 몸을 비틀 때 셔츠 밖으로 살이 비치지 않게, 셔츠가 늘 덮는 가슴과 등은 그리지 않는다.
                clip(frac(input.uv.y) - _CoveredBelow);
                half4 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half4 relief = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv);
                half3 normalTS = UnpackNormal(relief);
                half3 pores = UnpackNormalScale(SAMPLE_TEXTURE2D(_DetailNormalMap, sampler_DetailNormalMap, input.uv * _PoreTiling), _PoreDepth);
                InputData data;
                InitializeInputData(input, BlendNormal(normalTS, pores), data);
                InitializeBakedGIData(input, data);
                CharacterSurface s;
                s.albedo = color.rgb * _BaseColor.rgb;
                s.smoothness = saturate(_Smoothness * color.a);
                s.occlusion = 1;
                s.broad = normalize(input.normalWS);
                half3 result = ShadeAllLights(data, s);
                return half4(MixFog(result, data.fogCoord), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
