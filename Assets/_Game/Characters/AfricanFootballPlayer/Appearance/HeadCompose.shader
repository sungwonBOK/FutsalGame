// 중립 피부 텍스처에 피부색·짧은 머리·눈썹·수염을 칠해 한 장으로 합성한다(Graphics.Blit 전용).
Shader "Hidden/Futsal/HeadCompose"
{
    Properties { _MainTex ("Skin", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _HairMask, _BrowMask, _DetailMask;
            float4 _SkinTint, _HairTint, _BeardTint, _HairWeights, _BrowWeights, _DetailWeights;

            float4 frag(v2f_img i) : SV_Target
            {
                float3 color = tex2D(_MainTex, i.uv).rgb * _SkinTint.rgb;
                float4 detail = saturate(tex2D(_DetailMask, i.uv) * _DetailWeights);
                color *= 1 - detail.r * float3(.36, .44, .46);
                color *= 1 - detail.g * float3(.34, .50, .58);
                color *= 1 - detail.b * float3(.50, .56, .54);
                color = lerp(color, color * float3(1.0, .52, .56), detail.a);
                float4 hair = saturate(tex2D(_HairMask, i.uv) * _HairWeights);
                float brow = saturate(dot(tex2D(_BrowMask, i.uv), _BrowWeights));
                color = lerp(color, _BeardTint.rgb, max(hair.y, max(hair.z, hair.w)) * 0.92);
                color = lerp(color, _HairTint.rgb, hair.x);
                color = lerp(color, _HairTint.rgb * 0.7, brow * 0.92);
                return float4(color, 1);
            }
            ENDCG
        }
    }
}
