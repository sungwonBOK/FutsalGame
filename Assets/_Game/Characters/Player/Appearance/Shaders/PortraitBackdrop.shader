// 미리보기 뒤에 까는 배경. 초점이 나간 저녁 경기장의 조명과 관중석을 텍스처 없이 그린다.
Shader "Futsal/Portrait Backdrop"
{
    Properties
    {
        _Low ("Low", Color) = (.012,.035,.05,1)
        _Middle ("Middle", Color) = (.03,.15,.19,1)
        _High ("High", Color) = (.008,.018,.035,1)
        _Warm ("Warm glow", Color) = (.95,.34,.08,1)
        _Aspect ("Width / height", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Low, _Middle, _High, _Warm; float _Aspect;
            CBUFFER_END
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(float4 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o; o.position = TransformObjectToHClip(position.xyz); o.uv = uv; return o;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // 초점이 나가 둥글게 번진 불빛. 칸마다 하나씩 조금씩 다른 자리와 크기로 놓는다.
            float Bokeh(float2 p, float size, float amount)
            {
                float sum = 0;
                for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
                {
                    float2 cell = floor(p) + float2(x, y); float seed = Hash(cell);
                    float2 centre = cell + .5 + (float2(Hash(cell + 7), Hash(cell + 19)) - .5) * .8;
                    float r = size * lerp(.6, 1.15, Hash(cell + 31)), d = length(p - centre);
                    sum += smoothstep(r, r * .86, d) * lerp(.55, 1, smoothstep(r * .5, r, d)) * step(1 - amount, seed) * lerp(.3, 1, Hash(cell + 3));
                }
                return sum;
            }

            float Lamps(float2 p)
            {
                float sum = 0;
                for (int k = -4; k <= 4; k++)
                {
                    float d = length(p - float2(k * .135 + (Hash(float2(k, 5)) - .5) * .03, (Hash(float2(k, 9)) - .5) * .02)), r = lerp(.026, .046, Hash(float2(k, 2)));
                    sum += smoothstep(r, r * .80, d) * lerp(.35, .8, smoothstep(0, r, d)) * lerp(.4, 1, Hash(float2(k, 1))) + .10 * exp(-d * 22);
                }
                return sum;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = float2((i.uv.x - .5) * _Aspect, i.uv.y);
                half3 color = lerp(_Low.rgb, _Middle.rgb, smoothstep(0, .42, p.y));
                color = lerp(color, _High.rgb, smoothstep(.45, 1.02, p.y));
                color += _Warm.rgb * .13 * exp(-dot((p - float2(.34, .30)) * float2(1.5, 2.6), (p - float2(.34, .30)) * float2(1.5, 2.6)) * 3);
                color += _Middle.rgb * 1.3 * exp(-dot((p - float2(-.36, .62)) * float2(1.9, 1.7), (p - float2(-.36, .62)) * float2(1.9, 1.7)) * 3);
                float stand = smoothstep(.22, .34, p.y) * smoothstep(.66, .46, p.y);
                color += (_Middle.rgb * .9 + _Warm.rgb * .10) * Bokeh(p * float2(15, 17), .42, .45) * stand * .5;
                float arc = p.y - .84 - .12 * p.x * p.x; // 지붕을 따라 늘어선 조명
                color += half3(.55, .85, 1) * Lamps(float2(p.x, arc)) * .34;
                color += half3(.35, .55, .62) * .10 * exp(-abs(p.y - .84) * 7);
                // 계단처럼 끊기는 색 띠를 막는 아주 약한 잡음
                color += (Hash(i.position.xy) - .5) * .006;
                return half4(max(color, 0), 1);
            }
            ENDHLSL
        }
    }
}
