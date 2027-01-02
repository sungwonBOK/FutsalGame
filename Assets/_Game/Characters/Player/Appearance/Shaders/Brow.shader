// 눈썹. 피부 위에 얹은 판에 그리며, 그림을 판 위에서 옮기고 돌리고 늘려 피부와 따로 움직인다.
Shader "Futsal/Brow"
{
    Properties
    {
        [MainTexture] _BaseMap ("Brow (rgb 가닥 밝기, a 덮는 정도)", 2D) = "black" {}
        [MainColor] _BaseColor ("Color (a 진하기)", Color) = (.1,.08,.07,1)
        _Smoothness ("Smoothness", Range(0,1)) = .25
        _BumpMap ("Unused", 2D) = "bump" {}
        _BrowPlace ("x 바깥쪽 이동, y 위쪽 이동, z 길이 배율, w 굵기 배율", Vector) = (0,0,1,1)
        _BrowTurn ("기울기(라디안, 바깥쪽이 올라가면 양수)", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _Cutoff ("Cutoff", Float) = .4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Offset -1, -1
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

            float4 _BrowPlace;
            float _BrowTurn;
            // 판의 실제 크기(mm). 그림을 돌릴 때 찌그러지지 않게 한다.
            static const float2 CardSize = float2(81, 40);
            static const float2 CardCentre = float2(.514, .5);

            struct CharacterSurface { half3 albedo; half occlusion, smoothness; };
            half3 ShadeLight(Light light, InputData data, CharacterSurface s)
            {
                half facing = saturate((dot(data.normalWS, light.direction) + .3) / 1.3);
                half shine = GgxSpecular(data.normalWS, light.direction, data.viewDirectionWS, s.smoothness, .03);
                return light.color * light.distanceAttenuation * light.shadowAttenuation *
                    (s.albedo * facing + min(shine, 4) * saturate(dot(data.normalWS, light.direction)) * .35) * s.occlusion;
            }
            #define CHARACTER_RIM .3
            #include "CharacterLighting.hlsl"

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = (input.uv - CardCentre - _BrowPlace.xy) * CardSize;
                float s = sin(_BrowTurn), c = cos(_BrowTurn);
                p = float2(c * p.x + s * p.y, -s * p.x + c * p.y) / _BrowPlace.zw;
                float2 uv = p / CardSize + CardCentre;
                half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                // 판 가장자리에서는 그림이 잘려 보이지 않게 흐린다.
                float2 edge = min(input.uv, 1 - input.uv);
                half alpha = texel.a * _BaseColor.a * smoothstep(0, .06, min(edge.x, edge.y)) * all(uv > 0) * all(uv < 1);
                InputData data;
                InitializeInputData(input, half3(0, 0, 1), data);
                InitializeBakedGIData(input, data);
                CharacterSurface surface;
                surface.albedo = _BaseColor.rgb * lerp(.7, 1.5, texel.r);
                surface.occlusion = 1;
                surface.smoothness = _Smoothness;
                return half4(MixFog(ShadeAllLights(data, surface), data.fogCoord), alpha);
            }
            ENDHLSL
        }
    }
}
