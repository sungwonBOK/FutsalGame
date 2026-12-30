// 중립 피부 텍스처에 피부색·짧은 머리·눈썹·수염을 칠해 한 장으로 합성한다(Graphics.Blit 전용).
// 0번 패스는 색(알파는 윤기), 1번 패스는 모공·주름·짧은 털의 높이로 만든 법선이다.
Shader "Hidden/Futsal/HeadCompose"
{
    Properties { _MainTex ("Skin", 2D) = "white" {} }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex, _HairMask, _BrowMask, _BrowMaskMore, _DetailMask, _ReliefMap, _ScalpMap;
    float4 _HairMask_TexelSize;
    float4 _SkinTint, _HairTint, _BeardTint, _HairWeights, _BrowWeights, _BrowWeightsMore, _DetailWeights;
    float4 _ScalpPaint; // 옆 진하기, 위 진하기, 페이드 시작, 페이드 끝
    float4 _ScalpBare;  // 벗겨진 이마, 벗겨진 정수리
    float4 _SkinExtra;  // 홍조, 윤기, 눈썹 진하기
    float _HasRelief;

    // 털 마스크: x 두피, y 전체 수염, z 콧수염, w 턱수염
    float4 HairAt(float2 uv)
    {
        float4 place = tex2D(_ScalpMap, uv);
        float fade = smoothstep(_ScalpPaint.z, _ScalpPaint.w, place.g);
        // 가닥만 칠하면 점처럼 흩어져 보이므로 살짝 번진 털을 밑에 깐다.
        float dense = saturate(max(_HairWeights.y, max(_HairWeights.z, _HairWeights.w)) - 1); // 긴 수염은 밑을 더 고르게 채운다
        float4 hair = lerp(tex2D(_HairMask, uv), tex2Dbias(_HairMask, float4(uv, 0, 3)), .5);
        hair.yzw = lerp(hair.yzw, smoothstep(.04, .34, tex2Dbias(_HairMask, float4(uv, 0, 5)).yzw), dense);
        // 페이드가 시작되는 곳에서는 가닥이 하나씩 드물어진다.
        float side = _ScalpPaint.x * smoothstep(0, .35, place.g + .12 + (1 - _ScalpPaint.z));
        float scalp = lerp(side * lerp(1, hair.x, .3), _ScalpPaint.y, fade);
        scalp *= smoothstep(_ScalpBare.x - .05, _ScalpBare.x + .03, place.b + (_ScalpBare.x <= 0));
        scalp *= smoothstep(_ScalpBare.y - .08, _ScalpBare.y + .05, place.a + (_ScalpBare.y <= 0));
        hair.x = max(saturate(hair.x * 1.8), lerp(.9, 1, fade) * smoothstep(.5, .8, place.r)) * scalp;
        hair.yzw *= _HairWeights.yzw;
        return saturate(hair);
    }
    float BrowAt(float2 uv) { return saturate((dot(tex2D(_BrowMask, uv), _BrowWeights) + dot(tex2D(_BrowMaskMore, uv), _BrowWeightsMore)) * _SkinExtra.z); }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag

            float4 frag(v2f_img i) : SV_Target
            {
                float4 relief = lerp(float4(.5, 0, 1, .62), tex2D(_ReliefMap, i.uv), _HasRelief);
                float3 color = tex2D(_MainTex, i.uv).rgb;
                float grey = dot(color, float3(.3, .5, .2));
                // 볼·코·귀의 붉은 기는 중립 텍스처의 색 차이로 들어 있다. 홍조 값으로 그 차이를 키우거나 줄인다.
                color = grey + (color - grey) * (.72 + _SkinExtra.x * .9);
                color *= _SkinTint.rgb;
                float4 detail = saturate(tex2D(_DetailMask, i.uv) * _DetailWeights);
                color *= 1 - detail.r * float3(.20, .27, .29);
                color *= 1 - detail.g * float3(.34, .50, .58);
                color *= 1 - detail.b * float3(.50, .56, .54);
                color = lerp(color, color * float3(1.02, .50, .55), detail.a);
                color *= lerp(float3(.42, .22, .19), 1, relief.b);
                float4 hair = HairAt(i.uv);
                float brow = BrowAt(i.uv);
                float beard = max(hair.y, max(hair.z, hair.w));
                // 피부 밑에 비치는 수염 뿌리는 푸르스름하게 어둡다.
                color = lerp(color, _BeardTint.rgb * lerp(.75, .35, saturate(max(_HairWeights.y, max(_HairWeights.z, _HairWeights.w)) - 1)) + color * float3(.10, .13, .15), beard * .92);
                color = lerp(color, _HairTint.rgb * .8 + color * .08, hair.x);
                color = lerp(color, _HairTint.rgb * .55, brow * .94);
                float gloss = saturate(relief.a * lerp(.4, 1, relief.b) * (1 + _SkinExtra.y * .6)) * (1 - .5 * saturate(hair.x + brow + beard));
                return float4(color, gloss);
            }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag

            float Height(float2 uv)
            {
                float4 relief = tex2D(_ReliefMap, uv);
                float4 hair = HairAt(uv);
                return (relief.r - .5) * 1.5 - relief.g * _DetailWeights.x * 1.9 +
                    .22 * max(hair.x, max(hair.y, max(hair.z, hair.w))) + .28 * BrowAt(uv);
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float2 texel = float2(1.0 / 2048, 0);
                float2 slope = float2(Height(i.uv + texel.xy) - Height(i.uv - texel.xy), Height(i.uv + texel.yx) - Height(i.uv - texel.yx));
                float3 normal = normalize(float3(-slope * .55, 1));
                // UnpackNormal이 어느 압축 방식으로 읽어도 같은 값이 나오도록 알파를 1로 둔다.
                return float4(normal * .5 + .5, 1);
            }
            ENDCG
        }
    }
}
