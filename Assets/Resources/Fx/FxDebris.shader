// 충격에 튀는 돌 · 흙덩이 (StealFx.Debris, 메시 입자). 주변광 + 햇빛만 받고, 갓 튀었을 때 아래쪽이 이펙트 색으로 달아오름
Shader "SEOMROE/FxDebris"
{
    Properties
    {
        _Color ("Rock", Color) = (0.3, 0.26, 0.22, 1)
        [HDR] _Rim ("Heat", Color) = (1.7, 0.05, 0.035, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-6" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma editor_sync_compilation // 에디터에서 처음 그릴 때 청록색 임시 셰이더가 안 보이게
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _Rim;
            CBUFFER_END

            struct Attributes { float4 pos : POSITION; float3 normal : NORMAL; float4 color : COLOR; float4 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float3 light : TEXCOORD0; float fog : TEXCOORD1; };

            Varyings Vert(Attributes i) // 면마다 한 색이라 정점에서 다 계산
            {
                Varyings o;
                float3 n = TransformObjectToWorldNormal(i.normal);
                o.pos = TransformWorldToHClip(TransformObjectToWorld(i.pos.xyz));
                Light sun = GetMainLight();
                float heat = pow(saturate(1 - i.uv.w * 2.2), 2);
                o.light = _Color.rgb * lerp(0.6, 1.3, i.uv.z) * (max(0, SampleSH(n)) + sun.color * saturate(dot(n, sun.direction)) * 0.35)
                        + _Rim.rgb * heat * (0.1 + 0.8 * saturate(-n.y));
                o.fog = ComputeFogFactor(o.pos.z);
                return o;
            }

            float4 Frag(Varyings i) : SV_Target { return float4(MixFog(i.light, i.fog), 1); }
            ENDHLSL
        }
    }
}
