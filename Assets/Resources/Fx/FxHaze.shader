// 공기 일렁임: 뒤 화면(_CameraOpaqueTexture)을 살짝 밀어 다시 그림. 다른 이펙트보다 먼저 그려서 배경만 휘게 함
//  _Mode 0 막(가장자리에서 꺾임: 충격파 · 철벽) · 1 결(노이즈로 흔들림: 검기 · 돌진 길). StealFx.Sheet 값(_State · _Clock)을 같이 씀
Shader "SEOMROE/FxHaze"
{
    Properties
    {
        _Mode ("Mode", Float) = 0
        _State ("Dissolve, Alpha, Head, Wipe", Vector) = (0, 1, 9, -9)
        _Clock ("Clock, Seed, Strength, Near Fade", Vector) = (0, 0, 1, 0.5)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma editor_sync_compilation // 에디터에서 처음 그릴 때 청록색 임시 셰이더가 안 보이게
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _State, _Clock;
                float _Mode;
            CBUFFER_END

            struct Attributes { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 normal : TEXCOORD2; float eye : TEXCOORD3; };

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.world = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.uv = i.uv;
                o.eye = -TransformWorldToView(o.world).z;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float2 screen = i.pos.xy / _ScaledScreenParams.xy;
                float2 push;
                if (_Mode < 0.5)
                {
                    float3 n = normalize(i.normal);
                    float graze = 1 - abs(dot(n, normalize(_WorldSpaceCameraPos - i.world)));
                    float band = smoothstep(0.2, 0.7, graze) * (1 - smoothstep(0.72, 1, graze)); // 맨 끝은 0으로 → 잘린 선이 안 보임
                    push = TransformWorldToViewDir(n).xy * band * 0.045;
                }
                else
                {
                    float2 edge = abs(i.uv * 2 - 1);
                    float mask = saturate((1 - edge.x) * 3) * (1 - edge.y * edge.y);
                    mask *= saturate((_State.z - i.uv.x) * 7) * saturate((i.uv.x - _State.w) * 3.5);
                    float2 p = i.uv * float2(16, 3) + _Clock.y;
                    push = (float2(Noise(p + float2(-7, 1.5) * _Clock.x), Noise(p + 31 + float2(-6, -2) * _Clock.x)) - 0.5) * mask * 0.055;
                }
                float gap = LinearEyeDepth(SampleSceneDepth(screen), _ZBufferParams) - i.eye;
                push *= _Clock.z * _State.y * saturate(gap * 2) * saturate((i.eye - _Clock.w) * 1.5) / max(1, i.eye * 0.16); // 멀수록 화면에서 작게
                push.y *= -_ProjectionParams.x;
                float2 border = min(screen, 1 - screen);
                push *= saturate(min(border.x, border.y) * 9); // 화면 끝의 색이 줄무늬로 늘어나지 않게
                float2 from = clamp(screen + push, 0.001, 0.999);
                float front = LinearEyeDepth(SampleSceneDepth(from), _ZBufferParams); // 앞에 있는 캐릭터가 끌려와 번지지 않게
                if (front < i.eye - 0.05) from = screen;
                return float4(SampleSceneColor(from), saturate(length(push) * 420));
            }
            ENDHLSL
        }
    }
}
