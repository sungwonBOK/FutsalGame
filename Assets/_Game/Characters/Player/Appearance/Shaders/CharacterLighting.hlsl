#ifndef FUTSAL_CHARACTER_LIGHTING_INCLUDED
#define FUTSAL_CHARACTER_LIGHTING_INCLUDED

// 피부·머리카락·눈이 함께 쓰는 조명 반복문. 포함하는 셰이더가 CharacterSurface와 ShadeLight를 먼저 정의한다.
// 정점 단계와 전역 조명은 URP Lit의 것을 그대로 써서, 파이프라인 설정이 바뀌어도 다른 물체와 같은 빛을 받는다.

#ifndef CHARACTER_RIM
#define CHARACTER_RIM 1.1
#endif

// 윤곽을 따라 하늘빛이 걸려 인물이 배경에서 또렷하게 떨어져 보인다. 아래쪽 윤곽에는 거의 걸리지 않는다.
half3 RimGlow(InputData inputData, half3 albedo)
{
    half edge = smoothstep(.52, .95, 1 - saturate(dot(inputData.normalWS, inputData.viewDirectionWS)));
    half above = saturate(.45 + .55 * inputData.normalWS.y);
    half3 sky = SampleSH(half3(0, 1, 0)) * half3(1.0, 1.15, 1.35) + _MainLightColor.rgb * .10;
    return sky * edge * above * lerp(.12, 1, albedo) * CHARACTER_RIM;
}

half3 ShadeAllLights(InputData inputData, CharacterSurface surface)
{
    half4 shadowMask = CalculateShadowMask(inputData);
    AmbientOcclusionFactor occlusion = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
    uint layers = GetMeshRenderingLayer();
    half3 total = 0;

    Light mainLight = GetMainLight(inputData, shadowMask, occlusion);
    MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI);
#ifdef _LIGHT_LAYERS
    if (IsMatchingLightLayer(mainLight.layerMask, layers))
#endif
        total += ShadeLight(mainLight, inputData, surface);

#if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, occlusion);
        #ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(light.layerMask, layers))
        #endif
            total += ShadeLight(light, inputData, surface);
    }
    #endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, occlusion);
        #ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(light.layerMask, layers))
        #endif
            total += ShadeLight(light, inputData, surface);
    LIGHT_LOOP_END
#elif defined(_ADDITIONAL_LIGHTS_VERTEX)
    total += inputData.vertexLighting * surface.albedo;
#endif
    total += RimGlow(inputData, surface.albedo) * surface.occlusion;
    return total + inputData.bakedGI * surface.albedo * surface.occlusion * occlusion.indirectAmbientOcclusion;
}

#endif
