// 유니폼과 축구화. 무늬 텍스처는 자리만 나누고(r 보조색, g 강조색, b 그늘) 색은 팀과 플레이어의 선택을 입힌다.
Shader "Futsal/Cloth"
{
    Properties
    {
        [MainTexture] _BaseMap ("Pattern", 2D) = "black" {}
        [MainColor] _BaseColor ("Primary", Color) = (1,1,1,1)
        _Secondary ("Secondary", Color) = (0,0,0,1)
        _Accent ("Accent", Color) = (1,1,1,1)
        _Smoothness ("Smoothness", Range(0,1)) = .3
        [Normal] _BumpMap ("Folds", 2D) = "bump" {}
        _Knit ("Knit size (0 = smooth)", Float) = 0
        _Sheen ("Edge sheen", Range(0,1)) = .3
        [HideInInspector] _Cull ("Cull", Float) = 0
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

            struct CharacterSurface { half3 albedo; half occlusion, smoothness; };
            half4 _Secondary, _Accent; float _Knit; half _Sheen;

            half3 ShadeLight(Light light, InputData data, CharacterSurface s)
            {
                half facing = dot(data.normalWS, light.direction);
                half diffuse = saturate((facing + .12) / 1.2544);
                diffuse = lerp(diffuse, smoothstep(.02, .72, diffuse), .5);
                half shine = GgxSpecular(data.normalWS, light.direction, data.viewDirectionWS, s.smoothness, .04);
                // 그늘에서도 색이 탁해지지 않고 더 진해진다.
                half3 color = lerp(s.albedo * s.albedo * 1.3, s.albedo, saturate(diffuse * 1.8));
                return light.color * light.distanceAttenuation * light.shadowAttenuation *
                    (color * diffuse + shine * .5 * saturate(facing) * s.occlusion);
            }
            #include "CharacterLighting.hlsl"

            half4 frag(Varyings input, half side : VFACE) : SV_Target
            {
                half3 pattern = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 normalTS = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv));
                CharacterSurface s;
                s.albedo = lerp(lerp(_BaseColor.rgb, _Secondary.rgb, pattern.r), _Accent.rgb, pattern.g) * (1 - .62 * pattern.b);
                s.occlusion = 1 - .5 * pattern.b;
                s.smoothness = _Smoothness;
                // 가까이서만 보이는 그물 결. 멀어지면 반짝이지 않게 사라진다.
                float2 knit = input.uv * _Knit; knit.x += .5 * frac(floor(knit.y) * .5) * 2;
                half close = saturate(1.3 - 2.4 * max(fwidth(knit.x), fwidth(input.uv.y * _Knit))) * (_Knit > 0);
                half hole = smoothstep(.34, .20, length(frac(knit) - .5));
                s.albedo *= 1 - .22 * hole * close;
                InputData data;
                InitializeInputData(input, normalTS, data);
                InitializeBakedGIData(input, data);
                if (side < 0) { data.normalWS = -data.normalWS; s.occlusion *= .5; s.albedo *= .5; }
                half3 result = ShadeAllLights(data, s);
                half graze = pow(1 - saturate(dot(data.normalWS, data.viewDirectionWS)), 3);
                result += graze * _Sheen * s.albedo * (data.bakedGI + _MainLightColor.rgb * .12);
                return half4(MixFog(result, data.fogCoord), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
