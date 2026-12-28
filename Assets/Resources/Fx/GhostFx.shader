// 잔상: 윤곽만 빛나고 속은 옅은 연기 → 나이가 들수록 노이즈로 흩어짐 (PlayerAfterimage · ParryFx의 적 잔상)
//  첫 패스가 깊이만 먼저 적어 몸 부위가 서로 비쳐 겹쳐 보이지 않게 함
Shader "SEOMROE/GhostFx"
{
    Properties
    {
        _BaseColor ("Tint rgb, Strength a", Color) = (0.45, 0.75, 1, 0.6)
        _Age ("Age 0-1, Seed", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #pragma target 3.0
        #pragma editor_sync_compilation // 에디터에서 처음 그릴 때 청록색 임시 셰이더가 안 보이게
        #pragma multi_compile_fog
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _Age;
        CBUFFER_END

        struct Attributes { float4 pos : POSITION; float3 normal : NORMAL; };
        struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float2 eyeFog : TEXCOORD2; };

        float Hash(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.zyx + 31.32);
            return frac((p.x + p.y) * p.z);
        }

        float Noise(float3 p)
        {
            float3 i = floor(p), f = frac(p);
            f = f * f * (3 - 2 * f);
            return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x), lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                        lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x), lerp(Hash(i + float3(0, 1, 1)), Hash(i + 1), f.x), f.y), f.z);
        }

        Varyings Vert(Attributes i)
        {
            Varyings o;
            o.world = TransformObjectToWorld(i.pos.xyz);
            o.normal = TransformObjectToWorldNormal(i.normal);
            // 흩어질수록 위로 피어오르며 일그러짐
            float3 sway = float3(Noise(o.world * 3.1 + _Age.y), Noise(o.world * 3.1 + 17 + _Age.y), Noise(o.world * 3.1 + 41 + _Age.y)) - 0.5;
            o.world += (sway * 0.34 + float3(0, 0.12, 0)) * _Age.x * _Age.x;
            o.pos = TransformWorldToHClip(o.world);
            o.eyeFog = float2(-TransformWorldToView(o.world).z, ComputeFogFactor(o.pos.z));
            return o;
        }

        // > 0인 곳만 남음. 세로로 긴 결이라 옷자락이 타 올라가듯 사라짐
        float Remain(float3 world)
        {
            float3 p = world * float3(7, 3.2, 7) + _Age.y * 13 - float3(0, _Age.x * 2.5, 0);
            return Noise(p) * 0.62 + Noise(p * 2.7 + 9.1) * 0.38 + 0.12 - _Age.x * 0.95;
        }
        ENDHLSL

        Pass // 깊이만
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ColorMask 0
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Varyings i) : SV_Target
            {
                clip(Remain(i.world));
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Varyings i) : SV_Target
            {
                float e = Remain(i.world);
                clip(e);
                float facing = saturate(dot(normalize(i.normal), normalize(_WorldSpaceCameraPos - i.world)));
                float rim = pow(1 - facing, 2.6);
                float wisp = Noise(i.world * float3(9, 4, 9) + _Age.y * 7);
                float burn = (1 - smoothstep(0, 0.1, e)) * saturate(_Age.x * 5); // 흩어지는 가장자리
                float gap = LinearEyeDepth(SampleSceneDepth(i.pos.xy / _ScaledScreenParams.xy), _ZBufferParams) - i.eyeFog.x;
                float a = _BaseColor.a * (1 - smoothstep(0.55, 1, _Age.x)) * saturate(gap * 7) * saturate((i.eyeFog.x - 0.6) * 1.2); // 본체와 겹친 곳 · 카메라 바로 앞은 옅게

                float3 light = _BaseColor.rgb * (rim * 2.6 + rim * rim * 2.4 + burn * 1.5 + wisp * 0.1);
                float ink = (0.16 + rim * 0.3 + wisp * 0.16) * a; // 속은 어둡고 옅은 연기
                float3 c = _BaseColor.rgb * 0.05 * ink + light * a;
                return float4(MixFogColor(c, unity_FogColor.rgb * ink, i.eyeFog.y), ink);
            }
            ENDHLSL
        }
    }
}
