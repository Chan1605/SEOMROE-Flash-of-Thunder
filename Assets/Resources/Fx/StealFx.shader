// 전투 이펙트 공용 셰이더 (StealFx.cs가 재질을 만들어 씀). 텍스처 없이 노이즈로 그림
//  핵심: 미리 곱한 알파 합성(One, OneMinusSrcAlpha) → 검은 먹 몸체와 빛나는 가장자리를 한 번에 그림
//  _Mode 0 날(앞날 v=0 → 꼬리 v=1) · 1 길게 뻗는 결 · 2 둥근 막 · 3 연기 입자 · 4 불티 입자
Shader "SEOMROE/StealFx"
{
    Properties
    {
        [HDR] _Hot ("Hot Edge", Color) = (5, 1.5, 0.55, 1)
        [HDR] _Rim ("Rim", Color) = (1.7, 0.05, 0.035, 1)
        _Ink ("Ink rgb, Body a", Color) = (0.012, 0.002, 0.005, 1)
        _Mode ("Mode", Float) = 0
        _Tile ("Tile xy, Flow zw", Vector) = (14, 1.6, 0, 1.4)
        _Shape ("Tips, Lead Sharpness, Ink Alpha, Rag", Vector) = (1, 20, 0.92, 1)
        _State ("Dissolve, Alpha, Head, Wipe", Vector) = (0, 1, 9, -9)
        _Clock ("Clock, Seed, Charge, Near Fade", Vector) = (0, 0, 0, 0.5)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Hot, _Rim, _Ink, _Tile, _Shape, _State, _Clock;
                float _Mode;
            CBUFFER_END
            float4 _Ripples[4]; // 막에 맞은 방향 xyz · 지난 시간 w (음수 = 없음)

            struct Attributes { float4 pos : POSITION; float3 normal : NORMAL; float4 color : COLOR; float4 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 pos : SV_POSITION; float4 uv : TEXCOORD0; float4 color : COLOR;
                float3 world : TEXCOORD1; float3 normal : TEXCOORD2; float3 local : TEXCOORD3; float2 eyeFog : TEXCOORD4;
            };

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            // x는 period마다 되풀이 (고리 · 막 이음매가 안 보이게)
            float Noise(float2 p, float period)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * f * (f * (f * 6 - 15) + 10);
                float x0 = i.x - period * floor(i.x / period), x1 = i.x + 1 - period * floor((i.x + 1) / period);
                return lerp(lerp(Hash(float2(x0, i.y)), Hash(float2(x1, i.y)), f.x),
                            lerp(Hash(float2(x0, i.y + 1)), Hash(float2(x1, i.y + 1)), f.x), f.y);
            }

            float Fbm(float2 p, float period)
            {
                float v = Noise(p, period) * 0.54;
                v += Noise(p * 2 + 17.3, period * 2) * 0.29; // 이음매는 정수 주기만 맞으면 됨
                v += Noise(p * 4 + 41.7, period * 4) * 0.17;
                return v;
            }

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.world = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.local = i.pos.xyz;
                o.uv = i.uv;
                o.color = i.color;
                o.eyeFog = float2(-TransformWorldToView(o.world).z, ComputeFogFactor(o.pos.z));
                return o;
            }

            // 날 · 결: e > 0인 곳만 남고, 0 근처가 타들어 가듯 빛남
            float4 Sheet(float u, float v, float2 p, float tips, float keep)
            {
                float t = _Clock.x;
                float2 flow = float2(_Tile.z, -_Tile.w) * t + _Clock.y;
                float warp = Fbm(p * float2(1, 0.7) * _Tile.xy + flow * 0.6 + 5.1, _Tile.x) - 0.5;
                float n = Fbm(p * _Tile.xy + flow + float2(0, warp * 1.6), _Tile.x);
                float fine = Fbm(p * _Tile.xy * float2(3, 1.4) + flow * 1.7 + 9.2, _Tile.x * 3);
                float s = saturate(1 - tips * pow(abs(u * 2 - 1), 3.5));

                float e = n * 0.95 * _Shape.w + (1 - v) * 1.15 * s - 0.78 - (1 - s) * 0.5 - _State.x * 1.75;
                e -= saturate((u - _State.z) * 7) * 2.2 + saturate((_State.w - u) * 3.5) * 2.2 + (1 - keep) * 1.9; // keep: 정점마다 남은 수명 (칼 궤적)
                float cover = smoothstep(0, 0.07, e);
                float burn = cover * (1 - smoothstep(0.02, 0.26, e));
                float lead = exp(-v * _Shape.y) * s;
                float warm = exp(-v * _Shape.y * 0.28) * s;
                float vein = pow(saturate(1 - abs(fine * 2 - 1.02)), 9) * (1 - v) * 0.8;

                float3 light = _Hot.rgb * lead * lead + _Rim.rgb * (lead * 0.8 + warm * 0.14 + burn * 0.9 + vein * 0.4);
                float ink = cover * _Shape.z * _Ink.a * lerp(1, 0.55, v);
                return float4(_Ink.rgb * ink + light * cover, ink);
            }

            float4 Dome(Varyings i, float depthGap)
            {
                float3 view = normalize(_WorldSpaceCameraPos - i.world);
                float facing = dot(normalize(i.normal), view);
                float rim = pow(1 - abs(facing), 3.4);
                float side = facing > 0 ? 1 : 0.4; // 뒤쪽 면은 옅게 (안에 있는 캐릭터가 보이도록)
                float t = _Clock.x, charge = _Clock.z;
                float2 p = i.uv.xy * _Tile.xy;
                float n = Fbm(p + float2(0.35, -0.5) * t, _Tile.x);
                float ridge = 1 - abs(Fbm(p * float2(2, 2) + float2(-0.4, 0.7) * t + n * 1.3, _Tile.x * 2) * 2 - 1);
                float vein = pow(saturate(ridge), 24) * (0.16 + charge * 0.75);
                float wave = 0;
                float3 dir = normalize(i.local);
                for (int k = 0; k < 4; k++)
                {
                    if (_Ripples[k].w < 0) continue;
                    float a = acos(clamp(dot(dir, _Ripples[k].xyz), -1, 1)) - _Ripples[k].w * 7;
                    float fade = saturate(1 - _Ripples[k].w * 2.6);
                    wave += (exp(-a * a * 45) + exp(-max(0, a + _Ripples[k].w * 7) * 3.2) * 0.7 * fade) * fade;
                }
                float touch = exp(-depthGap * 5); // 바닥 · 적과 닿는 선
                float e = 1 - n * 0.75 - _State.x * 1.3;
                float cover = smoothstep(0, 0.12, e);
                float burn = cover * (1 - smoothstep(0.02, 0.25, e)) * saturate(_State.x * 6);
                float grow = saturate((_State.z - i.uv.y) * 6); // 아래에서 위로 닫힘
                float3 light = _Rim.rgb * (rim * (0.4 + 0.6 * n) * (0.7 + charge * 0.6) + vein + touch * 0.3 + burn + wave * 0.45) + _Hot.rgb * (wave * wave * 0.1 + pow(rim, 5) * 0.25 * charge);
                float ink = saturate(rim * 0.8 + 0.05 + n * n * 0.3 + wave * 0.2) * _Shape.z * _Ink.a;
                return float4(_Ink.rgb * ink + light, ink) * cover * grow * side;
            }

            float4 Smoke(Varyings i)
            {
                float2 c = i.uv.xy * 2 - 1;
                float age = i.uv.w, seed = i.uv.z;
                float n = Fbm(i.uv.xy * 2.6 + seed * 37 + age * 0.5, 512);
                float e = (1 - length(c)) * 1.25 + n * 1.5 - 1.15 - age * 0.5; // 노이즈가 모양을 정함 → 동그란 점으로 안 보임
                float cover = smoothstep(0, 0.4, e) * saturate((1 - length(c)) * 2.2);
                float heat = pow(saturate(1 - age * 2.2), 2) * i.color.r;
                float a = saturate(cover) * i.color.a * smoothstep(0, 0.12, age) * lerp(_Ink.a, 1, i.color.b);
                return float4(lerp(_Ink.rgb, float3(0.075, 0.058, 0.045), i.color.b) * a + _Rim.rgb * heat * a * a * 0.3, a * _Shape.z);
            }

            float4 Ember(Varyings i)
            {
                float2 c = abs(i.uv.xy * 2 - 1);
                float g = saturate(1 - c.x) * exp(-c.y * c.y * 7) * saturate(1 - length(c * float2(0.8, 1)));
                float age = i.uv.w;
                float3 col = lerp(_Hot.rgb, _Rim.rgb, saturate(age * 1.8)) * g * i.color.a * (1 - age);
                return float4(col, 0);
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float raw = SampleSceneDepth(i.pos.xy / _ScaledScreenParams.xy);
                float gap = max(0, LinearEyeDepth(raw, _ZBufferParams) - i.eyeFog.x);
                float4 c;
                if (_Mode < 0.5) c = Sheet(i.uv.x, i.uv.y, i.uv.xy, _Shape.x, i.color.a);
                else if (_Mode < 1.5) c = Sheet(i.uv.x, abs(i.uv.y * 2 - 1), i.uv.xy, _Shape.x, 1);
                else if (_Mode < 2.5) c = Dome(i, gap);
                else if (_Mode < 3.5) c = Smoke(i);
                else c = Ember(i);

                float soft = _Mode > 1.5 && _Mode < 2.5 ? 1 : saturate(gap * (_Mode > 2.5 ? 2.2 : 7)); // 땅 · 벽에 잘린 선이 안 보이게
                c *= _State.y * soft * saturate((i.eyeFog.x - _Clock.w) / (_Clock.w + 0.3)); // 카메라 바로 앞은 흐리게 (화면을 덮지 않음)
                c.rgb = MixFogColor(c.rgb, unity_FogColor.rgb * c.a, i.eyeFog.y);
                return c;
            }
            ENDHLSL
        }
    }
}
