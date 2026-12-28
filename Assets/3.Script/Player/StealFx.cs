using System;
using System.Collections.Generic;
using UnityEngine;

// 전투 이펙트 모음: 몸체와 달아오른 가장자리가 타들어 가며 사라짐 (Resources/Fx/StealFx.shader). 강탈 기술에서 시작해 모든 전투 이펙트가 같이 씀
//  부품은 다섯 가지 메시(초승달 껍질 · 결 · 충격파 · 불길 벽 · 막)와 입자 둘(불티 · 연기). 텍스처 없이 셰이더가 그림
//  Blade 날아가는 검기 · Swing 휘두른 궤적 · Cut 적을 벤 자국 · Mark 남았다가 터지는 칼자국 · Clash 칼 부딪힘 · Shock 땅 충격파 · Path 돌진 길 · Spray 불꽃만
//  Shock · Path는 바닥에 자국(GroundScar)을 남기고, 큰 것들은 뒤 배경을 일렁이게 함(Haze)
//  색은 Palette로만 구분: 빼앗은 기술 = 먹 + 붉음, 적 = 더 밝은 붉음, 내 뇌전 = 푸름, 뇌신 = 금빛 + 푸름
// 하나가 오브젝트 하나. tick이 끝나면(life) 입자가 사라질 시간을 두고 스스로 지워짐
public class StealFx : MonoBehaviour
{
    static readonly int StateId = Shader.PropertyToID("_State"), ClockId = Shader.PropertyToID("_Clock"), TileId = Shader.PropertyToID("_Tile"),
        ShapeId = Shader.PropertyToID("_Shape"), ModeId = Shader.PropertyToID("_Mode"), RipplesId = Shader.PropertyToID("_Ripples"),
        HotId = Shader.PropertyToID("_Hot"), RimId = Shader.PropertyToID("_Rim"), InkId = Shader.PropertyToID("_Ink");
    const float ParticleTail = 1.2f;

    // 색 묶음: 앞날(HDR) · 타들어 가는 가장자리 · 몸(a = 진하기) · 주변을 비추는 빛
    public class Palette
    {
        public Vector4 hot, rim, ink;
        public Color light;
        public Palette(Vector3 hot, Vector3 rim, Vector4 ink, Color light) { this.hot = hot; this.rim = rim; this.ink = ink; this.light = light; }

        public void Write(MaterialPropertyBlock block)
        {
            block.SetVector(HotId, hot);
            block.SetVector(RimId, rim);
            block.SetVector(InkId, ink);
        }
    }

    public static readonly Palette
        Red = new Palette(new Vector3(5f, 1.5f, 0.55f), new Vector3(1.7f, 0.05f, 0.035f), new Vector4(0.012f, 0.002f, 0.005f, 1f), new Color(1f, 0.24f, 0.1f)),
        Foe = new Palette(new Vector3(6f, 0.95f, 0.3f), new Vector3(2.7f, 0.07f, 0.035f), new Vector4(0.03f, 0.002f, 0.004f, 0.95f), new Color(1f, 0.2f, 0.08f)), // 어두운 곳에서도 날아오는 게 보이게
        Blue = new Palette(new Vector3(2.6f, 3.8f, 6f), new Vector3(0.12f, 0.6f, 2.4f), new Vector4(0.01f, 0.05f, 0.2f, 0.6f), new Color(0.5f, 0.75f, 1f)),
        Gold = new Palette(new Vector3(6f, 3.7f, 1f), new Vector3(1.5f, 0.72f, 0.12f), new Vector4(0.02f, 0.04f, 0.13f, 0.6f), new Color(1f, 0.82f, 0.5f)),
        Steel = new Palette(new Vector3(5.5f, 4.2f, 3.2f), new Vector3(1.5f, 0.12f, 0.05f), new Vector4(0.02f, 0.004f, 0.004f, 0.2f), new Color(1f, 0.6f, 0.4f)); // 칼 부딪힘: 흰 불꽃 + 붉은 테

    // 강화할수록(heat 0 ~ 1) 붉은 앞날이 금빛으로 달아오름. 검은 몸은 그대로
    static readonly Palette[] heated = new Palette[4];
    public static Palette Heated(float heat)
    {
        int i = Mathf.RoundToInt(Mathf.Clamp01(heat) * 3f);
        float k = i / 3f;
        return heated[i] ??= new Palette(Vector3.Lerp(Red.hot, new Vector3(7f, 3.1f, 0.9f), k), Vector3.Lerp(Red.rim, new Vector3(1.9f, 0.075f, 0.035f), k), Red.ink, Color.Lerp(Red.light, new Color(1f, 0.34f, 0.13f), k));
    }

    // 메시 한 장. 매 프레임 값만 바꿔 그림
    public class Sheet
    {
        public Transform transform;
        public Renderer renderer;
        public float dissolve, alpha = 1f, head = 9f, wipe = -9f, clock, charge, near = 0.5f; // near: 카메라에서 이만큼 안쪽은 안 보임
        public Vector4[] ripples;
        public float seed;
        public Palette palette = Red;
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        public void Apply()
        {
            palette.Write(block);
            block.SetVector(StateId, new Vector4(dissolve, alpha, head, wipe));
            block.SetVector(ClockId, new Vector4(clock, seed, charge, near));
            if (ripples != null) block.SetVectorArray(RipplesId, ripples);
            renderer.SetPropertyBlock(block);
        }
    }

    readonly List<Sheet> sheets = new List<Sheet>();
    Sheet haze; // 공기 일렁임. charge = 세기. 순서로 찾는 sheets와 섞이지 않게 따로 둠
    Action<StealFx, float> tick;
    float age, life;
    bool over;
    ParticleSystem embers, smoke, rocks;
    Light glow;
    Palette palette = Red;
    bool unscaled; // 화면이 멈춘 동안에도 흐름 (패링 정지 · 섬뢰일도 · 궁극기)

    public float Age => age;
    public IReadOnlyList<Sheet> Sheets => sheets;

    // ===== 만들기 =====
    public static StealFx Create(string name, Vector3 position, Quaternion rotation, float life, Action<StealFx, float> tick, Palette palette = null, bool unscaled = false)
    {
        Ensure();
        var go = new GameObject(name);
        go.transform.SetPositionAndRotation(position, rotation);
        var fx = go.AddComponent<StealFx>();
        fx.life = life;
        fx.tick = tick;
        fx.palette = palette ?? Red;
        fx.unscaled = unscaled;
        return fx;
    }

    public Sheet Add(Mesh mesh, Material material, Vector3 scale, Vector3 offset = default, Quaternion? rotation = null)
    {
        Sheet sheet = NewSheet(mesh, material, scale, offset, rotation);
        sheets.Add(sheet);
        return sheet;
    }

    // 뒤 배경을 휘게 하는 막 하나. 화면 복사본이 꺼진 품질(Mobile)에서는 만들지 않음 → null
    public Sheet AddHaze(Mesh mesh, Material material, Vector3 scale, Quaternion? rotation = null)
    {
        if (!(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp) || !urp.supportsCameraOpaqueTexture) return null;
        return haze = NewSheet(mesh, material, scale, Vector3.zero, rotation);
    }

    Sheet NewSheet(Mesh mesh, Material material, Vector3 scale, Vector3 offset, Quaternion? rotation)
    {
        var go = new GameObject("Sheet");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = offset;
        go.transform.localRotation = rotation ?? Quaternion.identity;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return new Sheet { transform = go.transform, renderer = r, seed = UnityEngine.Random.Range(0, 50), palette = palette };
    }

    // 날아가던 것의 색을 바꿈 (되받아친 검기)
    public void Repaint(Palette to)
    {
        palette = to;
        foreach (Sheet s in sheets) s.palette = to;
        if (glow != null) glow.color = to.light;
        embers = smoke = null; // 이미 나온 입자는 원래 색으로 사라지고, 새 입자부터 새 색
    }

    public void Glow(float range, float intensity, Vector3 offset = default)
    {
        if (glow == null)
        {
            glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.type = LightType.Point;
            glow.color = palette.light;
            glow.shadows = LightShadows.None;
        }
        glow.transform.localPosition = offset;
        glow.range = range;
        glow.intensity = intensity;
    }

    void Start() => Step(0f);
    void Update() => Step(unscaled ? Time.unscaledDeltaTime : Time.deltaTime);

    void Step(float dt)
    {
        if (over) return;
        age += dt;
        tick?.Invoke(this, life > 0f ? Mathf.Clamp01(age / life) : 0f);
        foreach (Sheet s in sheets)
        {
            s.clock = age;
            s.Apply();
        }
        if (haze != null)
        {
            haze.clock = age;
            haze.Apply();
        }
        if (life > 0f && age >= life) Finish();
    }

    // 메시와 빛은 바로 끄고, 이미 나온 입자는 끝까지 보여 줌
    public void Finish()
    {
        if (over) return;
        over = true;
        foreach (Sheet s in sheets) s.renderer.enabled = false;
        if (haze != null) haze.renderer.enabled = false;
        if (glow != null) glow.enabled = false;
        Destroy(gameObject, ParticleTail);
    }

    // ===== 입자 =====
    public void Ember(Vector3 position, Vector3 velocity, float size = 0.07f, float seconds = 0.5f)
    {
        if (embers == null) embers = Particles("Embers", emberMat, true, 0.35f, 300);
        embers.Emit(new ParticleSystem.EmitParams { position = position, velocity = velocity, startSize = size * UnityEngine.Random.Range(0.5f, 1.3f), startLifetime = seconds * UnityEngine.Random.Range(0.5f, 1.2f) }, 1);
    }

    // heat: 갓 나왔을 때 붉게 달아오른 정도 · dust: 0 먹 연기 → 1 흙먼지
    public void Smoke(Vector3 position, Vector3 velocity, float size, float seconds, float alpha, float heat = 0.5f, float dust = 0f)
    {
        if (smoke == null) smoke = Particles("Smoke", smokeMat, false, -0.02f, 160);
        smoke.Emit(new ParticleSystem.EmitParams
        {
            position = position, velocity = velocity, startSize = size * UnityEngine.Random.Range(0.7f, 1.3f), startLifetime = seconds * UnityEngine.Random.Range(0.7f, 1.2f),
            rotation = UnityEngine.Random.Range(0f, 360f), startColor = new Color(heat, 0.5f, dust, alpha)
        }, 1);
    }

    // 튀어 오르는 돌 · 흙덩이. 이 오브젝트의 위쪽 면(= Shock의 땅)에 한두 번 튕기고 작아지며 사라짐
    public void Debris(Vector3 position, Vector3 velocity, float size, float seconds)
    {
        if (rocks == null)
        {
            rocks = Particles("Debris", debrisMat, false, 1.9f, 60);
            ParticleSystem.LimitVelocityOverLifetimeModule drag = rocks.limitVelocityOverLifetime;
            drag.enabled = false;
            ParticleSystem.SizeOverLifetimeModule shrink = rocks.sizeOverLifetime;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0f)));
            ParticleSystem.CollisionModule bounce = rocks.collision;
            bounce.enabled = true;
            bounce.type = ParticleSystemCollisionType.Planes;
            bounce.AddPlane(transform);
            bounce.bounce = 0.32f;
            bounce.dampen = 0.35f;
            bounce.radiusScale = 0.3f;
            var r = rocks.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = rockMesh;
        }
        rocks.Emit(new ParticleSystem.EmitParams
        {
            position = position, velocity = velocity, startSize = size, startLifetime = seconds,
            rotation3D = UnityEngine.Random.insideUnitSphere * 180f, angularVelocity3D = UnityEngine.Random.insideUnitSphere * 620f
        }, 1);
    }

    ParticleSystem Particles(string name, Material material, bool stretch, float gravity, int max)
    {
        var ps = new GameObject(name).AddComponent<ParticleSystem>();
        ps.transform.SetParent(transform, false);
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = unscaled;
        main.gravityModifier = gravity;
        main.maxParticles = max;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false; // 직접 Emit
        ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = 0.4f;
        drag.dampen = stretch ? 0.06f : 0.12f;
        if (stretch)
        {
            ParticleSystem.NoiseModule noise = ps.noise; // 불티가 흔들리며 떠오름
            noise.enabled = true;
            noise.strength = 1.1f;
            noise.frequency = 0.9f;
        }
        else
        {
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.7f));
        }
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        var block = new MaterialPropertyBlock();
        palette.Write(block);
        r.SetPropertyBlock(block);
        r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        r.velocityScale = 0.045f;
        r.lengthScale = 1.4f;
        r.maxParticleSize = 1.5f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.StableRandomX, ParticleSystemVertexStream.AgePercent // uv.xy · z 무작위 · w 나이
        });
        ps.Play();
        return ps;
    }

    // ===== 완성품 =====
    // 날아가는 검기: 본체 + 뒤처지는 잔상(echoes) + 앞날의 심. 부르는 쪽이 옮기고 매 프레임 BladeLook으로 모습을 바꿈
    // size = 반너비 · 두께 · 앞뒤 길이. 아주 넓은 검기도 앞뒤로 비대해지지 않게 따로 받음
    public static StealFx Blade(string name, Vector3 position, Quaternion rotation, Vector3 size, int echoes, float gap, Palette palette)
    {
        StealFx fx = Create(name, position, rotation, 0f, null, palette);
        for (int i = 0; i <= echoes; i++)
            fx.Add(shellMesh, bladeMat, size * (1f - 0.1f * i), Vector3.back * gap * i, Quaternion.Euler(0f, 0f, 4f * i));
        fx.Add(coreMesh, coreMat, size);
        fx.AddHaze(shellMesh, hazeFlowMat, Vector3.Scale(size, new Vector3(1.15f, 1.6f, 1.9f)));
        return fx;
    }

    // show: 나타난 정도(0 ~ 1) · burn: 끝에서 꼬리부터 타들어 간 정도(0 ~ 1)
    public void BladeLook(float show, float burn, float range, float intensity)
    {
        int core = sheets.Count - 1;
        for (int i = 0; i <= core; i++)
        {
            Sheet s = sheets[i];
            s.dissolve = (i == core ? 0f : 0.2f * i) + burn * (i == core ? 0.85f : 0.8f);
            s.alpha = show * (i == core || i == 0 ? 1f : i == 1 ? 0.55f : 0.3f);
        }
        if (haze != null) haze.alpha = show * (1f - burn);
        Glow(range, intensity * (1f - burn) * show, Vector3.back * 0.4f);
    }

    // 앞날 위의 자리 (t -1 ~ 1)
    public Vector3 BladeEdge(float t)
    {
        const float half = 75f * Mathf.Deg2Rad;
        float radius = 1f / Mathf.Sin(half);
        return sheets[0].transform.TransformPoint(new Vector3(Mathf.Sin(t * half) * radius, 0f, Mathf.Cos(t * half) * radius - radius));
    }

    // 휘두른 궤적: 칼이 지나간 큰 초승달이 한쪽 끝에서 그어지고 뒤따라 타 없어짐. roll 0 = 가로, 90 = 세로
    public static void Swing(Vector3 center, Vector3 direction, float roll, float radius, float seconds = 0.32f, Palette palette = null)
    {
        StealFx fx = Create("StealSwing", center, Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 0f, roll), seconds, (f, k) =>
        {
            Sheet s = f.sheets[0];
            s.head = Mathf.Lerp(0f, 1.3f, Mathf.Clamp01(k / 0.32f));
            s.wipe = Mathf.Lerp(-0.5f, 1.1f, Mathf.Clamp01((k - 0.25f) / 0.75f));
            s.dissolve = k * k * 0.45f;
            f.Glow(radius * 3f, 5f * (1f - k), Vector3.forward * radius * 0.6f);
        }, palette);
        fx.Add(arcMesh, arcMat, Vector3.one * radius);
    }

    // 적을 벤 자국: 몸을 가로지르는 짧고 날카로운 결 하나 + 불티
    public static void Cut(Vector3 point, Vector3 direction, float length = 2.6f, Palette palette = null, bool unscaled = false)
    {
        Vector3 side = Quaternion.AngleAxis(UnityEngine.Random.Range(-38f, 38f), direction) * Vector3.Cross(Vector3.up, direction).normalized;
        StealFx fx = Create("StealCut", point, Quaternion.LookRotation(side, Vector3.up), 0.3f, (f, k) =>
        {
            float open = Mathf.Clamp01(k / 0.2f);
            foreach (Sheet s in f.sheets)
            {
                s.transform.localScale = new Vector3(0.3f * Mathf.Lerp(1.3f, 0.3f, k), 1f, length * Mathf.Lerp(0.5f, 1.15f, open));
                s.dissolve = Mathf.Clamp01((k - 0.35f) / 0.65f) * 0.8f;
            }
            f.Glow(2f * length, 2.3f * length * (1f - k));
        }, palette, unscaled);
        fx.AddCross(cutMat);
        int embers = Mathf.RoundToInt(5.4f * length);
        for (int i = 0; i < embers; i++) fx.Ember(point, (direction * 0.8f + UnityEngine.Random.onUnitSphere).normalized * UnityEngine.Random.Range(3f, 11f), 0.08f, 0.45f);
        if (length < 2f) return;
        for (int i = 0; i < 2; i++) fx.Smoke(point, direction * 2f + UnityEngine.Random.insideUnitSphere, 0.9f, 0.5f, 0.6f, 1f);
    }

    void AddCross(Material material) // 어느 각도에서도 납작하지 않게 두 장을 엇갈림
    {
        for (int i = 0; i < 2; i++) Add(streakMesh, material, Vector3.one, Vector3.zero, Quaternion.Euler(0f, 0f, 45f + 90f * i));
    }

    // 남는 칼자국: 순식간에 그어져 공중에 떠 있다가 Pop을 부르면 굵게 터지며 사라짐 (섬뢰일도 · 뇌신강림). 못 터뜨리면 timeout 뒤 조용히 사라짐
    public class Slash
    {
        public StealFx fx;
        public float popAt = float.MaxValue; // fx 나이 기준
        public void Pop(float delay = 0f) { if (fx != null && popAt == float.MaxValue) popAt = fx.age + delay; }
    }

    public static Slash Mark(Vector3 center, Vector3 axis, float length, float timeout, Palette palette)
    {
        const float Draw = 0.06f, Settle = 0.14f, Burst = 0.32f;
        var slash = new Slash();
        bool popped = false;
        slash.fx = Create("StealMark", center, Quaternion.LookRotation(axis), 0f, (f, _) =>
        {
            float drawn = Mathf.Clamp01(f.age / Draw), settle = Mathf.Clamp01((f.age - Draw) / Settle);
            bool lost = slash.popAt == float.MaxValue && f.age > timeout;
            if (lost) slash.popAt = f.age;
            float b = Mathf.Clamp01((f.age - slash.popAt) / Burst);
            if (!popped && f.age >= slash.popAt)
            {
                popped = true;
                if (timeout > f.age)
                    for (int i = 0; i < 18; i++)
                    {
                        float u = UnityEngine.Random.Range(-0.4f, 0.4f);
                        f.Ember(center + axis * u * length, axis * u * 14f + UnityEngine.Random.insideUnitSphere * 5f, 0.08f, 0.5f);
                    }
            }
            float width = Mathf.Lerp(0.38f, 0.15f, settle);
            if (popped) width = b < 0.2f ? Mathf.Lerp(0.15f, 0.5f, b / 0.2f) : Mathf.Lerp(0.5f, 0.12f, (b - 0.2f) / 0.8f);
            foreach (Sheet s in f.sheets)
            {
                s.transform.localScale = new Vector3(width, 1f, length * (popped ? 1f + 0.35f * b : 1f));
                s.head = drawn < 1f ? drawn : 9f;
                s.dissolve = Mathf.Clamp01((b - 0.3f) / 0.7f) * 0.8f;
            }
            f.Glow(length * 1.6f, popped ? 7f * (1f - b) : 1.2f + 3f * (1f - settle));
            if (b >= 1f) f.Finish();
        }, palette, true);
        slash.fx.AddCross(cutMat);
        for (int i = 0; i < 6; i++) slash.fx.Ember(center, axis * UnityEngine.Random.Range(-6f, 6f) + UnityEngine.Random.insideUnitSphere * 2f, 0.07f, 0.4f);
        return slash;
    }

    // 칼과 칼이 부딪힌 자리: 화면을 보고 퍼지는 찢긴 고리 + 엇갈려 뻗는 결 + 사방으로 튀는 불꽃. 시간이 멈춘 동안에도 흐름
    public static void Clash(Vector3 point, float size, float seconds, Palette palette)
    {
        Camera cam = Camera.main;
        Vector3 view = cam != null ? (cam.transform.position - point).normalized : Vector3.back;
        float turn = UnityEngine.Random.Range(0f, 180f);
        StealFx fx = Create("StealClash", point + view * 0.3f, Quaternion.LookRotation(view), seconds, (f, k) =>
        {
            float open = 1f - Mathf.Pow(1f - k, 3f), shut = Mathf.Clamp01(k / 0.6f);
            f.sheets[0].transform.localScale = new Vector3(open, 1f, open) * size;
            f.sheets[0].dissolve = 0.05f + k * 0.75f;
            f.sheets[0].alpha = Mathf.Clamp01((1f - k) * 1.5f - 0.15f); // 조각이 또렷하게 남기 전에 흐려짐
            for (int i = 1; i < f.sheets.Count; i++)
            {
                f.sheets[i].transform.localScale = new Vector3(0.34f * (1f - shut * 0.8f), 1f, size * (i == 1 ? 2.1f : 1.3f) * Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(k / 0.12f)));
                f.sheets[i].dissolve = Mathf.Clamp01((shut - 0.3f) / 0.7f) * 0.85f;
            }
            f.Ripple(open * size * 1.5f, 0.8f, 1.2f * (1f - k));
            f.Glow(size * 3f, 10f * (1f - k) * (1f - k), Vector3.forward * 0.3f);
        }, palette, true);
        fx.AddHaze(domeMesh, hazeDomeMat, Vector3.zero, Quaternion.Euler(90f, 0f, 0f));
        fx.Add(ringMesh, clashMat, Vector3.one, Vector3.zero, Quaternion.Euler(90f, 0f, 0f));
        for (int i = 0; i < 3; i++) // 화면과 나란한 면에 놓은 결 셋
            fx.Add(streakMesh, cutMat, Vector3.one, Vector3.forward * 0.02f * i, Quaternion.Euler(0f, 0f, turn + 63f * i) * Quaternion.LookRotation(Vector3.up, Vector3.forward));
        for (int i = 0; i < 26; i++) fx.Ember(point, (UnityEngine.Random.onUnitSphere + view * 0.3f) * UnityEngine.Random.Range(3f, 13f) * Mathf.Sqrt(size * 0.4f), 0.075f, 0.5f);
    }

    // 불꽃만 튐. 자주 부르므로 색마다 오브젝트 하나를 계속 씀
    static readonly Dictionary<Palette, StealFx> sprays = new Dictionary<Palette, StealFx>();
    public static void Spray(Vector3 point, Vector3 direction, int count, float speed, Palette palette, float size = 0.07f, float seconds = 0.4f)
    {
        if (!sprays.TryGetValue(palette, out StealFx fx) || fx == null)
        {
            sprays[palette] = fx = Create("StealSpray", Vector3.zero, Quaternion.identity, 0f, null, palette, true);
            DontDestroyOnLoad(fx.gameObject);
        }
        for (int i = 0; i < count; i++)
            fx.Ember(point, (direction + UnityEngine.Random.insideUnitSphere * 1.1f) * speed * UnityEngine.Random.Range(0.3f, 1.2f), size, seconds);
    }

    // 바로 아래 땅 (플레이어 · 적 · 맞는 것 제외)
    public static Vector3 Ground(Vector3 p, out Vector3 normal)
    {
        float best = float.MaxValue;
        Vector3 ground = p;
        normal = Vector3.up;
        foreach (RaycastHit h in Physics.RaycastAll(p + Vector3.up * 2f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= best || h.collider.GetComponentInParent<IDamageable>() != null) continue;
            best = h.distance;
            ground = h.point;
            normal = h.normal;
        }
        return ground;
    }

    public static void Shock(Vector3 above, float radius, float strength, Palette palette, bool unscaled = false) =>
        Shock(Ground(above, out Vector3 normal), normal, radius, strength, palette, unscaled);

    // 충격으로 밀려나는 공기: 부푸는 막의 가장자리에서 배경이 꺾임 (AddHaze 막이 있을 때만)
    void Ripple(float radius, float tall, float strength)
    {
        if (haze == null) return;
        haze.transform.localScale = new Vector3(radius, radius * tall, radius);
        haze.charge = strength;
        haze.near = 1.2f;
    }

    // 땅 충격파: 바닥에 깔려 퍼지는 고리 + 바깥으로 눕는 낮은 불길. 땅 기울기에 맞춤
    public static void Shock(Vector3 ground, Vector3 normal, float radius, float strength = 1f, Palette palette = null, bool unscaled = false)
    {
        Quaternion tilt = Quaternion.FromToRotation(Vector3.up, normal);
        StealFx fx = Create("StealShock", ground + normal * 0.07f, tilt, 0.6f, (f, k) =>
        {
            float open = 1f - Mathf.Pow(1f - k, 3.2f);
            f.sheets[0].transform.localScale = new Vector3(open, 1f, open) * radius;
            f.sheets[0].dissolve = k * 0.85f;
            f.sheets[0].alpha = f.sheets[1].alpha = Mathf.Clamp01((1f - k) * 1.7f - 0.15f); // 조각이 또렷하게 남기 전에 흐려짐
            f.sheets[1].transform.localScale = new Vector3(open * radius * 0.86f, Mathf.Lerp(1.25f, 0.5f, k) * strength, open * radius * 0.86f);
            f.sheets[1].dissolve = Mathf.Clamp01(k * 1.35f) * 0.85f;
            f.Ripple(open * radius * 1.25f, 0.62f, strength * (1f - k));
            f.Glow(radius * 2.4f, 9f * strength * (1f - k) * (1f - k), Vector3.up);
        }, palette, unscaled);
        fx.AddHaze(domeMesh, hazeDomeMat, Vector3.zero);
        GroundScar.Impact(ground, normal, radius * 0.72f, 0.55f + 0.4f * strength, fx.palette, unscaled);
        fx.Add(discMesh, discMat, Vector3.one);
        fx.Add(wallMesh, wallMat, Vector3.one);
        int n = Mathf.RoundToInt(26 * strength);
        for (int i = 0; i < n; i++)
        {
            Vector3 d = tilt * Quaternion.Euler(0f, 360f * i / n + UnityEngine.Random.Range(-6f, 6f), 0f) * Vector3.forward;
            if (i % 2 == 0) fx.Smoke(ground + d * radius * 0.55f + normal * 0.2f, d * UnityEngine.Random.Range(3f, 7f) * radius / 4f + normal * 0.5f, 1.1f, 0.8f, 0.24f, 0.15f, 0.75f); // 흙먼지
            fx.Ember(ground + d * UnityEngine.Random.Range(0.2f, 0.6f) * radius + normal * 0.1f, d * UnityEngine.Random.Range(1f, 6f) + normal * UnityEngine.Random.Range(3f, 9f), 0.08f, 0.8f);
            if (i % 2 == 1) fx.Debris(ground + d * UnityEngine.Random.Range(0.15f, 0.5f) * radius + normal * 0.15f, d * UnityEngine.Random.Range(0.8f, 3.4f) + normal * UnityEngine.Random.Range(2.5f, 7f) * Mathf.Sqrt(strength), Mathf.Lerp(0.09f, 0.3f, Mathf.Pow(UnityEngine.Random.value, 2f)), UnityEngine.Random.Range(0.9f, 1.5f));
        }
    }

    // 흑뢰 줄기: 카메라를 보는 꺾인 띠에 같은 결을 입힘 (검은 테 + 붉은 심). 한 번 모양을 바꾸며 깜빡이고 사라짐
    public static void Bolt(Vector3 from, Vector3 to, float width, int forks = 1, float seconds = 0.24f, Palette palette = null)
    {
        bool jumped = false;
        StealFx fx = Create("StealBolt", from, Quaternion.identity, seconds, null, palette);
        for (int i = 0; i <= forks; i++)
        {
            Sheet s = BoltLine(fx.transform, i == 0);
            ((LineRenderer)s.renderer).widthMultiplier = width * (i == 0 ? 0.7f : 0.36f);
            s.palette = fx.palette;
            fx.sheets.Add(s);
        }
        Shape();
        fx.tick = (f, k) =>
        {
            if (!jumped && k > 0.35f)
            {
                jumped = true;
                Shape();
            }
            foreach (Sheet s in f.sheets)
            {
                s.alpha = k > 0.28f && k < 0.36f ? 0.35f : 1f;
                s.dissolve = Mathf.Clamp01((k - 0.4f) / 0.6f) * 0.75f;
            }
        };

        void Shape() => BoltShape(fx.sheets, fx.sheets.Count, from, to);
    }

    // 번개 한 줄. 줄기 하나 + 갈래 여럿을 BoltShape로 한꺼번에 꺾음 (ThunderBolt3D도 같이 씀)
    public static Sheet BoltLine(Transform parent, bool trunk)
    {
        var line = new GameObject("Bolt").AddComponent<LineRenderer>();
        line.transform.SetParent(parent, false);
        line.sharedMaterial = boltMat;
        line.useWorldSpace = true;
        line.positionCount = BoltPoints;
        line.numCornerVertices = 1;
        line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.5f, 1f), new Keyframe(1f, trunk ? 0.75f : 0.1f));
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return new Sheet { transform = line.transform, renderer = line, seed = UnityEngine.Random.Range(0, 50), near = 2f };
    }

    public static void BoltShape(IReadOnlyList<Sheet> lines, int count, Vector3 from, Vector3 to)
    {
        Vector3[] main = Jag(from, to);
        for (int i = 0; i < count; i++)
        {
            var line = (LineRenderer)lines[i].renderer;
            if (i == 0) { line.SetPositions(main); continue; }
            Vector3 start = main[UnityEngine.Random.Range(BoltPoints / 4, BoltPoints * 3 / 4)];
            line.SetPositions(Jag(start, Vector3.Lerp(start, to, 0.55f) + UnityEngine.Random.insideUnitSphere * Vector3.Distance(from, to) * 0.22f));
        }
    }

    // 가운데를 거듭 밀어 꺾은 길
    const int BoltPoints = 33;
    static Vector3[] Jag(Vector3 a, Vector3 b)
    {
        const int last = BoltPoints - 1;
        var p = new Vector3[BoltPoints];
        p[0] = a;
        p[last] = b;
        float push = Vector3.Distance(a, b) * 0.11f;
        for (int step = last / 2; step > 0; step /= 2, push *= 0.6f)
            for (int i = step; i < last; i += step * 2)
                p[i] = (p[i - step] + p[i + step]) * 0.5f + Vector3.ProjectOnPlane(UnityEngine.Random.insideUnitSphere, b - a) * push;
        return p;
    }

    // 돌진 길: 몸 높이에 길게 남는 검은 결. head가 플레이어를 따라가고, 다 가면 출발한 쪽부터 타 없어짐
    public static void Path(Vector3 from, Vector3 to, float rushTime, float fade = 0.45f, Palette palette = null, bool unscaled = false)
    {
        float length = Vector3.Distance(from, to);
        if (length < 0.5f) return;
        float total = rushTime + fade;
        StealFx fx = Create("StealPath", (from + to) * 0.5f, Quaternion.LookRotation(to - from), total, (f, k) =>
        {
            float run = Mathf.Clamp01(f.age / rushTime), gone = Mathf.Clamp01((f.age - rushTime * 0.7f) / (total - rushTime * 0.7f));
            foreach (Sheet s in f.sheets)
            {
                s.head = 1f - (1f - run) * (1f - run);
                s.wipe = Mathf.Lerp(-0.4f, 1.1f, gone);
                s.dissolve = gone * gone * 0.5f;
            }
            if (f.haze != null)
            {
                Camera cam = Camera.main;
                if (cam != null) f.haze.transform.rotation = Quaternion.LookRotation(to - from, cam.transform.position - f.transform.position); // 납작한 한 장이라 늘 카메라를 봄
                f.haze.head = f.sheets[0].head;
                f.haze.wipe = f.sheets[0].wipe;
                f.haze.alpha = 1f - gone * gone;
            }
            if (run >= 1f) return;
            Vector3 dir = (to - from) / length, head = Vector3.Lerp(from, to, 1f - (1f - run) * (1f - run));
            for (int i = 0; i < 3; i++) f.Ember(head + UnityEngine.Random.insideUnitSphere * 0.6f, -dir * UnityEngine.Random.Range(0f, 3f) + UnityEngine.Random.insideUnitSphere * 2.5f, 0.07f, 0.6f);
            f.Smoke(head + Vector3.down * 0.85f - dir * 0.5f, dir * 2f + UnityEngine.Random.insideUnitSphere + Vector3.up * 0.6f, 1.3f, 0.8f, 0.4f, 0f, 0.8f); // 발밑 흙먼지
            f.Smoke(head - dir * 0.6f + UnityEngine.Random.insideUnitSphere * 0.3f, dir * 1.5f, 0.9f, 0.55f, 0.6f, 1f);
        }, palette, unscaled);
        for (int i = 0; i < 3; i++) // 어느 각도에서도 납작하지 않게 세 장을 엇갈림
            fx.Add(streakMesh, pathMat, new Vector3(i == 0 ? 1.15f : 0.75f, 1f, length * 1.08f), Vector3.zero, Quaternion.Euler(0f, 0f, i * 60f + 12f)).near = 2.4f;
        Sheet air = fx.AddHaze(streakMesh, hazeFlowMat, new Vector3(2.6f, 1f, length * 1.1f));
        if (air != null) { air.near = 2f; air.charge = 1.1f; }
        Vector3 a = Ground(from, out _), b = Ground(to, out _);
        if (from.y - a.y < 1.8f && to.y - b.y < 1.8f) GroundScar.Skid(a, b, 1.5f, rushTime, fx.palette, unscaled); // 공중을 가를 때는 안 남음
    }

    // ===== 재질 · 메시 =====
    public static Material bladeMat, coreMat, arcMat, trailMat, cutMat, pathMat, boltMat, discMat, clashMat, wallMat, domeMat, emberMat, smokeMat, slashMat, debrisMat, hazeDomeMat, hazeFlowMat;
    public static Mesh shellMesh, coreMesh, arcMesh, streakMesh, discMesh, ringMesh, wallMesh, domeMesh, rockMesh, slashMesh;
    public const float SlashAngle = 110f; // 강림 검기(SlashWave)의 휘어진 정도

    public static void Ensure()
    {
        if (bladeMat != null) return;
        Shader shader = Resources.Load<Shader>("Fx/StealFx");
        //                    종류  무늬(가로 · 세로) 흐름        끝을 좁힘 · 앞날 날카로움 · 먹 진하기 · 거칠기
        bladeMat = Make(shader, 0, new Vector4(11, 1.5f, 0f, 2.4f), new Vector4(1f, 20f, 0.95f, 1.05f));
        coreMat = Make(shader, 1, new Vector4(7, 0.8f, 1.5f, 0f), new Vector4(1f, 7f, 0f, 0.4f));
        arcMat = Make(shader, 0, new Vector4(12, 1.6f, 1.2f, 1.2f), new Vector4(0.9f, 22f, 0.85f, 1.05f));
        trailMat = Make(shader, 0, new Vector4(9, 1.8f, 0f, 1f), new Vector4(0f, 14f, 0.8f, 0.8f)); // 칼 궤적: 끝 좁힘은 수명으로
        slashMat = Make(shader, 0, new Vector4(9, 1.8f, 0f, 1.6f), new Vector4(1f, 16f, 0.6f, 0.62f)); // 칼 궤적과 같은 결, 가장자리는 더 깨끗하게
        cutMat = Make(shader, 1, new Vector4(4, 1.2f, 2f, 0f), new Vector4(1f, 9f, 0.8f, 0.8f));
        pathMat = Make(shader, 1, new Vector4(4, 5f, -3f, 0f), new Vector4(0.8f, 17f, 0.9f, 1.1f));
        boltMat = Make(shader, 1, new Vector4(5, 1f, -4f, 0f), new Vector4(0.25f, 10f, 0.8f, 0.9f));
        discMat = Make(shader, 0, new Vector4(26, 1.3f, 0f, 1.6f), new Vector4(0f, 48f, 0.75f, 1.05f));
        clashMat = Make(shader, 0, new Vector4(22, 1.2f, 0f, 1.6f), new Vector4(0f, 34f, 0.5f, 1.15f));
        wallMat = Make(shader, 0, new Vector4(24, 1.1f, 0.3f, 1.8f), new Vector4(0f, 24f, 0.85f, 1f));
        domeMat = Make(shader, 2, new Vector4(9, 3.5f, 0f, 0f), new Vector4(0f, 0f, 0.8f, 1f));
        smokeMat = Make(shader, 3, Vector4.one, new Vector4(0f, 0f, 0.9f, 1f));
        emberMat = Make(shader, 4, Vector4.one, Vector4.one);
        debrisMat = new Material(Resources.Load<Shader>("Fx/FxDebris")) { name = "FxDebris" };
        Shader air = Resources.Load<Shader>("Fx/FxHaze");
        hazeDomeMat = new Material(air) { name = "FxHazeDome" };
        hazeFlowMat = new Material(air) { name = "FxHazeFlow" };
        hazeFlowMat.SetFloat(ModeId, 1f);

        shellMesh = Crescent(150f, 0.68f, 0.3f);
        coreMesh = Core(150f, 0.05f);
        slashMesh = SlashSheet(SlashAngle, 0.19f, 0.11f);
        arcMesh = Crescent(210f, 0.5f, 0.06f);
        streakMesh = Grid(24, 4, false, (u, v) => new Vector3((v - 0.5f) * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp(u, 0.001f, 0.999f)), 0.6f), 0f, u - 0.5f));
        discMesh = Grid(72, 6, false, (u, v) => Turn(u) * Mathf.Lerp(1f, 0.25f, v));
        ringMesh = Grid(72, 6, false, (u, v) => Turn(u) * Mathf.Lerp(1f, 0.66f, v));
        wallMesh = Grid(72, 6, false, (u, v) => Turn(u) * (0.82f + 0.28f * v) + Vector3.up * v);
        domeMesh = Grid(48, 16, true, (u, v) => Turn(u) * Mathf.Cos(v * Mathf.PI * 0.5f) + Vector3.up * Mathf.Sin(v * Mathf.PI * 0.5f));
        rockMesh = Rock();
    }

    static Material Make(Shader shader, float mode, Vector4 tile, Vector4 shape)
    {
        var m = new Material(shader) { name = "StealFx" };
        m.SetFloat(ModeId, mode);
        m.SetVector(TileId, tile);
        m.SetVector(ShapeId, shape);
        return m;
    }

    static Vector3 Turn(float u) => new Vector3(Mathf.Sin(u * Mathf.PI * 2f), 0f, Mathf.Cos(u * Mathf.PI * 2f));

    // 초승달 껍질: 앞날(v 0)에서 위아래 두 장이 갈라지며 뒤로 벌어짐 → 뒤에서 보면 안쪽이 들여다보임. 반너비 1
    static Mesh Crescent(float angle, float depth, float flare)
    {
        float half = angle * 0.5f * Mathf.Deg2Rad, radius = angle < 180f ? 1f / Mathf.Sin(half) : 1f;
        Mesh one = Grid(48, 10, false, (u, v) => Point(u, v, 1f)), two = Grid(48, 10, false, (u, v) => Point(u, v, -1f));
        var mesh = new Mesh { name = "StealCrescent" };
        mesh.CombineMeshes(new[] { new CombineInstance { mesh = one }, new CombineInstance { mesh = two } }, true, false);
        Destroy(one);
        Destroy(two);
        return mesh;

        Vector3 Point(float u, float v, float side)
        {
            float s = u * 2f - 1f, taper = Mathf.Pow(Mathf.Max(0f, 1f - s * s), 0.65f);
            var dir = new Vector3(Mathf.Sin(s * half), 0f, Mathf.Cos(s * half));
            Vector3 origin = angle < 180f ? Vector3.back * radius : Vector3.zero;
            return origin + dir * (radius - depth * v * taper) + Vector3.up * side * flare * Mathf.Pow(v, 1.25f) * taper;
        }
    }

    // 칼 궤적처럼 얇은 한 장: 앞날이 위, 꼬리가 아래로 살짝 누워 뒤에 있는 카메라에서도 면이 보임. 반너비 1
    static Mesh SlashSheet(float angle, float depth, float lean)
    {
        float half = angle * 0.5f * Mathf.Deg2Rad, radius = 1f / Mathf.Sin(half);
        return Grid(48, 8, false, (u, v) =>
        {
            float s = u * 2f - 1f, taper = Mathf.Pow(Mathf.Max(0f, 1f - s * s), 0.7f);
            return new Vector3(Mathf.Sin(s * half), 0f, Mathf.Cos(s * half)) * (radius - depth * v * taper) + new Vector3(0f, -lean * v * taper, -radius);
        });
    }

    // 앞날을 따라 세운 가는 띠: 뒤에서도 달아오른 선이 또렷하게
    static Mesh Core(float angle, float height)
    {
        float half = angle * 0.5f * Mathf.Deg2Rad, radius = 1f / Mathf.Sin(half);
        return Grid(48, 4, false, (u, v) =>
        {
            float s = u * 2f - 1f;
            return new Vector3(Mathf.Sin(s * half) * radius, (v - 0.5f) * 2f * height * Mathf.Pow(Mathf.Max(0f, 1f - s * s), 0.8f), Mathf.Cos(s * half) * radius - radius);
        });
    }

    // 각진 돌멩이 하나 (찌그러뜨린 팔면체, 면마다 따로 빛을 받게 정점을 나눔). 크기 · 회전만 달라도 서로 달라 보임
    static Mesh Rock()
    {
        Vector3[] p = { new Vector3(0.1f, 0.42f, -0.05f), new Vector3(-0.08f, -0.36f, 0.1f), new Vector3(0.55f, 0.06f, 0.12f), new Vector3(-0.5f, -0.05f, -0.1f), new Vector3(0.12f, 0.1f, 0.46f), new Vector3(-0.1f, -0.08f, -0.52f) };
        int[] faces = { 0, 4, 2, 0, 3, 4, 0, 5, 3, 0, 2, 5, 1, 2, 4, 1, 4, 3, 1, 3, 5, 1, 5, 2 };
        var verts = new Vector3[faces.Length];
        var order = new int[faces.Length];
        for (int i = 0; i < faces.Length; i++) { verts[i] = p[faces[i]]; order[i] = i; }
        var mesh = new Mesh { name = "FxRock", vertices = verts, triangles = order, uv = new Vector2[faces.Length] };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh Grid(int columns, int rows, bool sphere, Func<float, float, Vector3> point)
    {
        var verts = new List<Vector3>();
        var colors = new List<Color32>(); // 정점 색 a = 남은 수명 (칼 궤적만 바꿈)
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int c = 0; c <= columns; c++)
            for (int r = 0; r <= rows; r++)
            {
                float u = c / (float)columns, v = r / (float)rows;
                verts.Add(point(u, v));
                uvs.Add(new Vector2(u, v));
                colors.Add(new Color32(255, 255, 255, 255));
                if (c == columns || r == rows) continue;
                int a = c * (rows + 1) + r, b = a + rows + 1;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(b); tris.Add(a + 1); tris.Add(b + 1);
            }
        var mesh = new Mesh { name = "StealFx" };
        mesh.SetVertices(verts);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        if (sphere) mesh.SetNormals(verts);
        else mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
