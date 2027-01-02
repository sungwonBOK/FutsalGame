#ifndef FUTSAL_CHARACTER_SPECULAR_INCLUDED
#define FUTSAL_CHARACTER_SPECULAR_INCLUDED

half GgxSpecular(half3 normal, half3 light, half3 view, half smoothness, half f0)
{
    half roughness = max(1 - smoothness, .05);
    half a2 = roughness * roughness * roughness * roughness;
    float3 h = SafeNormalize(float3(light) + float3(view));
    float nh = saturate(dot(normal, h));
    half lh = saturate(dot(light, h));
    float d = nh * nh * (a2 - 1) + 1.00001;
    half visible = a2 / (d * d * max(.1, lh * lh) * (roughness * roughness * 4 + 2));
    half fresnel = f0 + (1 - f0) * pow(1 - lh, 5);
    return min(visible * fresnel, 40);
}

#endif
