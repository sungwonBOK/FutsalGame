// 눈알. 홍채 텍스처의 자리(UV)로 동공·홍채·흰자를 구분하고, 눈동자 둘레와 눈꺼풀 밑을 어둡게 한다.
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
                float2 uv = frac(input.uv);
                half3 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                InputData data;
                InitializeInputData(input, half3(0, 0, 1), data);
                InitializeBakedGIData(input, data);
                CharacterSurface s;
                // 윗눈꺼풀과 속눈썹이 눈알 위쪽에 드리우는 그늘.
                s.occlusion = lerp(.34, 1, smoothstep(.48, -.06, data.normalWS.y));
                s.smoothness = _Smoothness;
                if (uv.y < .5)
                {
                    // 홍채와 동공은 같은 원 안에 있고, 모델의 홍채는 반지름 0.19에서 끝난다.
                    float radius = length(uv - float2(uv.x < .5 ? .25 : .75, .254)) / .19;
                    half3 iris = _BaseColor.rgb * lerp(.55, 2.3, texel.r * texel.r);
                    iris *= lerp(1.35, .9, smoothstep(.4, .75, radius));
                    iris *= 1 - .85 * smoothstep(.72, 1, radius);
                    s.albedo = iris * smoothstep(.34, .41, radius);
                }
                else
                {
                    float radius = length(uv - float2(uv.x < .5 ? .25 : .75, .75)) / .235;
                    half3 white = lerp(half3(.50, .40, .36), half3(.62, .57, .53), saturate(texel.g * 1.2 - .1));
                    s.albedo = white * lerp(.35, 1, smoothstep(.16, .30, radius)) * lerp(1, .62, smoothstep(.45, .95, radius));
                }
                return half4(MixFog(ShadeAllLights(data, s), data.fogCoord), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
