// 차 전조등 빛을 받는 대상(사람, 차)의 몸 위에 얹는 덧칠. 몸 그림과 같은 모양을 더하기(Additive)로 그리되,
// 픽셀마다 그 자리(월드)가 전조등 빛 안인지 보고 빛이 닿는 픽셀만 밝힌다 (발밑 한 점으로 몸 전체를 칠하지 않는다).
// 빛 목록과 모양은 HeadlightReceiver가 전역 값으로 넘긴다 (모양 값은 HeadlightBeamShape와 같다).
// 구조는 URP의 Sprite-Unlit-Default와 같다 (SpriteRenderer의 색은 unity_SpriteColor로 넘어온다).
Shader "Farmtender/Sprite Headlight Receive"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha One   // 그림의 색 x 알파를 밑에 더한다
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex ReceiveVertex
            #pragma fragment ReceiveFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
                float2 worldXY : TEXCOORD5;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            #define MAX_HEADLIGHTS 16
            float4 _HeadlightBeams[MAX_HEADLIGHTS]; // (시작 x, y, 방향 x, y)
            float _HeadlightBeamCount;
            float4 _HeadlightShape;                 // (길이, 가까운 폭, 먼 폭, 밝기)
            float _HeadlightRoundEnd;
            float4 _HeadlightIgnore;                // (시작 x, y, 쓰는지 0/1): 자기 차의 빛은 빼고 본다
            float _HeadlightPixelsPerUnit;          // 빛 경계를 이 픽셀 격자에 맞춘다

            float BeamLevel(float2 p)
            {
                float best = 0;
                int count = (int)_HeadlightBeamCount;
                for (int i = 0; i < MAX_HEADLIGHTS; i++)
                {
                    if (i >= count) break;
                    float4 beam = _HeadlightBeams[i];
                    if (_HeadlightIgnore.z > 0.5 && distance(beam.xy, _HeadlightIgnore.xy) < 0.01) continue;
                    float2 rel = p - beam.xy;
                    float forward = dot(rel, beam.zw);
                    float side = rel.x * beam.w - rel.y * beam.z;
                    if (forward < 0 || forward > _HeadlightShape.x) continue;
                    float halfWidth = lerp(_HeadlightShape.y, _HeadlightShape.z, forward / _HeadlightShape.x) * 0.5;
                    float r = sqrt(side * side * _HeadlightRoundEnd + forward * forward) / _HeadlightShape.x;
                    if (abs(side) > halfWidth || r > 1) continue;
                    best = max(best, _HeadlightShape.w);
                }
                return best;
            }

            Varyings ReceiveVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor; // 빛 색과 진하기
                o.worldXY = TransformObjectToWorld(input.positionOS).xy;
                return o;
            }

            half4 ReceiveFragment(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                float ppu = max(1.0, _HeadlightPixelsPerUnit);
                float2 p = (floor(input.worldXY * ppu) + 0.5) / ppu; // 픽셀풍: 빛 경계가 픽셀 단위로 끊어지게
                float level = BeamLevel(p);
                return half4(input.color.rgb * tex.rgb, tex.a * input.color.a * level);
            }
            ENDHLSL
        }
    }
}
