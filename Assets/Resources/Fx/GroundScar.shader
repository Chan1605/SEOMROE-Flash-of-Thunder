// 바닥 자국 (GroundScar.cs). 상자를 깔고 그 안에 들어온 땅의 깊이로 자리를 되찾아 그림 → 비탈 · 돌바닥에도 달라붙음
//  _Mode 0 충격 자리(그을음 + 갈라진 금) · 1 돌진이 긁고 간 길. 금은 달아올랐다가 식고, 끝에는 옅어져 사라짐
Shader "SEOMROE/GroundScar"
{
    Properties
    {
        [HDR] _Hot ("Hot", Color) = (5, 1.5, 0.55, 1)
        [HDR] _Rim ("Rim", Color) = (1.7, 0.05, 0.035, 1)
        _Mode ("Mode", Float) = 0
        _Size ("Width, Length", Vector) = (1, 1, 0, 0)
        _Scar ("Heat, Alpha, Head, Seed", Vector) = (0, 1, 9, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-8" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always // 카메라가 상자 안에 있어도 그려지게 뒷면을 늘 그림
            Cull Front

            HLSLPROGRAM
            #pragma target 3.0
            #pragma editor_sync_compilation // 에디터에서 처음 그릴 때 청록색 임시 셰이더가 안 보이게
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Hot, _Rim, _Size, _Scar;
                float _Mode;
            CBUFFER_END

            float4 Vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }

            float2 Hash2(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.xx + q.yz) * q.zy);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash2(i).x, Hash2(i + float2(1, 0)).x, f.x), lerp(Hash2(i + float2(0, 1)).x, Hash2(i + 1).x, f.x), f.y);
            }

            float Fbm(float2 p) { return Noise(p) * 0.55 + Noise(p * 2.1 + 7.7) * 0.29 + Noise(p * 4.3 + 21.4) * 0.16; }

            // 조각난 땅: 가장 가까운 두 조각 사이의 경계까지 거리
            float Cracks(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                float a = 9, b = 9;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 o = float2(x, y);
                        float d = length(o + Hash2(cell + o) - f);
                        if (d < a) { b = a; a = d; }
                        else b = min(b, d);
                    }
                return b - a;
            }

            float4 Frag(float4 pos : SV_POSITION) : SV_Target
            {
                float2 screen = pos.xy / _ScaledScreenParams.xy;
                float raw = SampleSceneDepth(screen);
                #if !UNITY_REVERSED_Z
                    raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                #endif
                float3 world = ComputeWorldSpacePosition(screen, raw, UNITY_MATRIX_I_VP);
                float3 face = normalize(cross(ddy(world), ddx(world)) + 1e-6);
                float3 local = TransformWorldToObject(world);
                clip(0.5 - max(abs(local.x), max(abs(local.y), abs(local.z))));

                float lies = abs(dot(face, normalize(TransformObjectToWorldDir(float3(0, 1, 0), false))));
                float on = smoothstep(0.45, 0.75, lies) * smoothstep(0.5, 0.24, abs(local.y)); // 서 있는 몸 · 벽에는 안 묻음
                float2 p = local.xz * 2;           // -1 ~ 1
                float2 q = p * _Size.xy * 0.5 + _Scar.w; // 미터 → 자국이 커도 금의 굵기는 같음
                float grain = Fbm(q * 1.7), fine = Fbm(q * 6.3 + 3.1);
                float soot, crack, reach;

                if (_Mode < 0.5)
                {
                    float r = length(p) + (grain - 0.5) * 0.55;
                    reach = saturate(1 - r);
                    soot = smoothstep(0, 0.55, reach) * (0.55 + 0.45 * fine);
                    float gap = Cracks(q * 1.35 + (float2(grain, fine) - 0.5) * 0.7);
                    crack = (1 - smoothstep(0, 0.03 + 0.065 * reach, gap)) * smoothstep(0.02, 0.4, reach);
                    float open = smoothstep(0, 0.2, _Scar.z * 1.2 - length(p)); // 번지는 고리를 따라 가운데부터 갈라짐
                    soot *= open;
                    crack *= open;
                }
                else
                {
                    float side = abs(p.x + (Fbm(float2(q.y * 0.8, 4.2)) - 0.5) * 0.5) + (fine - 0.5) * 0.3;
                    float ends = saturate((1 - abs(p.y)) * _Size.y * 0.6) * saturate((_Scar.z - (p.y * 0.5 + 0.5)) * 12);
                    reach = saturate(1 - side) * ends;
                    soot = smoothstep(0, 0.6, reach) * (0.4 + 0.6 * grain);
                    float lines = Noise(float2(q.x * 10, q.y * 0.7)) * lerp(0.62, 1.05, smoothstep(0.3, 0.6, Noise(float2(q.x * 3 + 9, q.y * 1.4)))); // 길을 따라 긁힌 줄
                    crack = smoothstep(0.64, 0.86, lines) * 0.75 * smoothstep(0.1, 0.5, reach);
                }

                float heat = _Scar.x;
                float ember = saturate(heat * 1.5 - (1 - reach) * 0.55 - fine * 0.35); // 바깥 · 성긴 곳부터 식음
                float3 rim = _Rim.rgb / max(0.01, max(_Rim.r, max(_Rim.g, _Rim.b))), hot = _Hot.rgb / max(0.01, max(_Hot.r, max(_Hot.g, _Hot.b))); // 색마다 밝기가 달라 맞춤
                float3 light = (rim * ember * 1.1 + hot * ember * ember * ember * 1.1) * crack * (_Mode < 0.5 ? 1 : 0.6) + rim * soot * heat * heat * 0.07;
                float lip = soot * (1 - crack) * smoothstep(0.5, 0.75, fine); // 부서져 드러난 흙: 어두운 땅에서도 자국이 읽히게
                float3 dust = float3(0.2, 0.17, 0.145) * max(0, SampleSH(float3(0, 1, 0))) * lip * 0.42;
                float ink = saturate(soot * 0.7 + crack * 0.85) * on * _Scar.y;
                float3 c = (light + dust) * on * _Scar.y;

                float fog = ComputeFogFactor(TransformWorldToHClip(world).z);
                return float4(MixFogColor(c, unity_FogColor.rgb * ink, fog), ink);
            }
            ENDHLSL
        }
    }
}
