// 눈알. 그림의 밝기로 흰자와 홍채를 나누고, 눈꺼풀 밑을 어둡게 한다.
Shader "Futsal/Eye"
{
    Properties
    {
        [MainTexture] _BaseMap ("Color", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = .4
        _BumpMap ("Unused", 2D) = "bump" {}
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
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "CharacterSpecular.hlsl"

            struct CharacterSurface { half3 albedo; half occlusion, smoothness; };
            half3 ShadeLight(Light light, InputData data, CharacterSurface s)
            {
                half facing = saturate((dot(data.normalWS, light.direction) + .3) / 1.69);
                half shine = GgxSpecular(data.normalWS, light.direction, data.viewDirectionWS, s.smoothness, .03);
                return light.color * light.distanceAttenuation * light.shadowAttenuation *
                    (s.albedo * facing + min(shine, 12) * saturate(dot(data.normalWS, light.direction))) * s.occlusion;
            }
            #include "CharacterLighting.hlsl"

            half4 frag(Varyings input) : SV_Target
            {
                half3 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                InputData data;
                InitializeInputData(input, half3(0, 0, 1), data);
                InitializeBakedGIData(input, data);
                CharacterSurface s;
                // 윗눈꺼풀과 속눈썹이 눈알 위쪽에 드리우는 그늘.
                s.occlusion = lerp(.30, 1, smoothstep(.42, -.02, data.normalWS.y));
                s.smoothness = _Smoothness;
                // 그림의 밝은 곳은 흰자, 나머지는 홍채와 동공이다. 홍채는 밝기만 쓰고 고른 눈 색으로 물들인다.
                half white = smoothstep(.12, .26, texel.g);
                half3 iris = saturate(dot(texel, half3(.75, .5, .2)) - .03) * (7.5 * _BaseColor.rgb + .012);
                s.albedo = lerp(iris, half3(.52, .48, .455) * lerp(.8, 1.05, saturate(texel.g * 1.6 - .5)), white);
                return half4(MixFog(ShadeAllLights(data, s), data.fogCoord), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
