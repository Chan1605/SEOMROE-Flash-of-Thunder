using System;
using UnityEngine;

// 어둠(Darkness) 속의 석등. 꺼져 있을 땐 푸른 도깨비불만 떠 있음
//  번개가 곁에서 튀면(Struck) 바로 켜지고, 칼로는 세 번 쳐야 켜짐. 켜지는 순간 둘레의 적은 눈이 부셔 크게 휘청임
//  켜진 석등 둘레(Reach)에서는 적이 더 아프게 맞고, 자객이 숨지 못함
//  등지기가 끄려고 하면(Smother) 불이 떨다가 꺼짐. 그 전에 번개나 칼로 치면 되살아남
public class DarkLamp : MonoBehaviour, IDamageable
{
    public static float Reach { get; private set; } = 7f; // 넓은 지역은 석등이 드문드문 있어 빛도 규칙도 더 멀리 닿음
    bool wide;
    const int Slashes = 3;
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), PaperId = Shader.PropertyToID("_BaseColor");
    static readonly Color Warm = new Color(1f, 0.66f, 0.3f), Wisp = new Color(0.7f, 1.6f, 3.4f);

    [SerializeField] Renderer[] windows;
    [SerializeField] Light glow;
    [SerializeField] Vector3 flameAt = new Vector3(0f, 1.62f, 0f);

    Renderer[] stones;
    bool clear;
    MaterialPropertyBlock block;
    GlowDot halo, wisp;
    StealFx smoke;
    float heat, burst, rekindle, smotherStart, smotherEnd = -1f, nextSmoke;
    int sparks;
    Transform thief;

    public bool Lit { get; private set; }
    public bool Smothering => smotherEnd > 0f;
    public event Action<DarkLamp> Lighted; // 켜졌거나, 꺼지려던 것을 되살림
    public event Action<DarkLamp> Doused;

    public bool CanBeTargeted => false; // 락온 · 일섬의 대상은 아님
    Vector3 Flame => transform.TransformPoint(flameAt);

    void Awake()
    {
        block = new MaterialPropertyBlock();
        wide = RenderSettings.ambientMode == UnityEngine.Rendering.AmbientMode.Trilight; // 간접광을 굽지 않은 지역 (Darkness.threeColors와 같은 구분)
        Reach = wide ? 10f : 7f;
        stones = GetComponentsInChildren<Renderer>();
        halo = GlowDot.Create(transform, flameAt, 3f, Color.clear);
        wisp = GlowDot.Create(transform, flameAt + Vector3.up * 1.15f, 0.5f, Color.clear); // 지붕 위에 떠 있음
        glow.shadows = LightShadows.None;
        if (wide) glow.transform.position += Vector3.up * 1.8f; // 높이 띄워야 바닥이 멀리까지 밝음
        Paint();
    }

    void OnEnable() => Darkness.Lamps.Add(this);
    void OnDisable() => Darkness.Lamps.Remove(this);

    public void Struck()
    {
        if (!Lit) Ignite();
        else if (Smothering) Rescue();
    }

    public HitResult ReceiveDamage(DamageInfo info)
    {
        if (info.Attacker == null || info.Attacker.GetComponent<PlayerHealth>() == null || Lit && !Smothering) return HitResult.Ignored; // 켜진 석등은 칼이 그냥 지나감
        StealFx.Clash(Flame, 0.7f, 0.25f, StealFx.Blue);
        if (Lit || info.Lightning || info.InstantKill || ++sparks >= Slashes) Struck();
        else rekindle = 1f;
        return HitResult.Hit;
    }

    // quiet: 처음부터 켜 두거나 끝날 때 한꺼번에
    public void Ignite(bool quiet = false)
    {
        if (Lit) return;
        Lit = true;
        sparks = 0;
        burst = 1f;
        StealFx.Spray(Flame, Vector3.up, 26, 4.5f, StealFx.Gold, 0.07f, 0.9f);
        if (quiet) return;
        StealFx.Clash(Flame, 1.7f, 0.35f, StealFx.Gold);
        Sound("Tutorial/tutorial_step", 0.75f);
        Sound("Boss/boss_thunder_03", 0.3f);
        foreach (EnemySwordsman e in new System.Collections.Generic.List<EnemySwordsman>(EnemySwordsman.Alive))
            if (e != null && Darkness.Gap(e.transform.position, transform.position) <= Reach) e.Dazzle(transform.position, true);
        Lighted?.Invoke(this);
    }

    public void Smother(Transform by, float seconds)
    {
        if (!Lit || Smothering) return;
        thief = by;
        smotherStart = Time.time;
        smotherEnd = Time.time + seconds;
        Sound("Boss/boss_rain_cast", 0.4f);
        if (smoke != null) smoke.Finish();
        smoke = StealFx.Create("LampSmother", Flame, Quaternion.identity, 0f, null, StealFx.Foe);
    }

    void Rescue()
    {
        smotherEnd = -1f;
        burst = 1f;
        EndSmoke();
        StealFx.Clash(Flame, 1.4f, 0.3f, StealFx.Gold);
        Sound("Tutorial/tutorial_step", 0.75f);
        Lighted?.Invoke(this);
    }

    // 소리 없이 켜진 모습으로 (지역 보스에게 다시 도전할 때 · 날이 밝을 때)
    public void Restore()
    {
        smotherEnd = -1f;
        EndSmoke();
        Ignite(true);
    }

    public void Douse()
    {
        if (!Lit) return;
        Lit = false;
        smotherEnd = -1f;
        sparks = 0;
        EndSmoke();
        StealFx fx = StealFx.Create("LampOut", Flame, Quaternion.identity, 0.6f, null, StealFx.Foe);
        for (int i = 0; i < 16; i++) fx.Smoke(Flame + UnityEngine.Random.insideUnitSphere * 0.25f, UnityEngine.Random.insideUnitSphere * 0.9f + Vector3.up * 0.8f, 0.9f, 1.1f, 0.7f, 0.2f);
        Sound("Boss/boss_leap_jump", 0.35f);
        Doused?.Invoke(this);
    }

    void EndSmoke()
    {
        if (smoke != null) smoke.Finish();
        smoke = null;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        heat = Mathf.MoveTowards(heat, Lit ? 1f : 0f, dt * (Lit ? 4f : 2.2f));
        burst = Mathf.MoveTowards(burst, 0f, dt * 1.4f);
        rekindle = Mathf.MoveTowards(rekindle, 0f, dt * 2f);
        if (Smothering)
        {
            if (Time.time >= smotherEnd) Douse();
            else DrawOut();
        }
        MakeWay();
        Paint();
    }

    // 카메라가 석등에 바싹 붙어 화면을 가리면 그림자만 남기고 비켜 줌
    void MakeWay()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 to = transform.position - cam.transform.position;
        to.y = 0f;
        float gap = to.magnitude;
        bool near = gap < 1.2f || gap < (clear ? 3.3f : 2.9f) && Vector3.Dot(to / gap, Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized) > 0.75f;
        if (near == clear) return;
        clear = near;
        foreach (Renderer r in stones) r.shadowCastingMode = clear ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
    }

    // 불길이 등지기 쪽으로 빨려 나감
    void DrawOut()
    {
        if (Time.time < nextSmoke || smoke == null) return;
        nextSmoke = Time.time + 0.05f;
        Vector3 to = thief != null ? thief.position + Vector3.up * 1.3f - Flame : Vector3.up;
        Vector3 v = Vector3.ClampMagnitude(to / 0.7f, 16f);
        smoke.Smoke(Flame + UnityEngine.Random.insideUnitSphere * 0.2f, v * 0.8f, 0.7f, 0.7f, 0.75f, 0.5f);
        smoke.Ember(Flame + UnityEngine.Random.insideUnitSphere * 0.2f, v, 0.08f, 0.7f);
    }

    void Paint()
    {
        float t = Time.time, seed = transform.position.x * 1.7f;
        float breath = 0.93f + 0.07f * Mathf.PerlinNoise(t * 3f, seed);
        float power = heat * breath;
        if (Smothering) // 갈수록 크게 떨며 사그라짐
        {
            float k = Mathf.InverseLerp(smotherStart, smotherEnd, t);
            power *= Mathf.Lerp(1f, 0.15f + 0.75f * Mathf.PerlinNoise(t * 9f, seed), Mathf.Lerp(0.45f, 1f, k));
        }
        glow.enabled = power > 0.01f;
        glow.color = Warm;
        glow.range = Reach + (wide ? 14f : 6f) + 5f * burst;
        glow.intensity = power * ((wide ? 130f : 34f) + 45f * burst);
        block.SetColor(EmissionId, Warm * (power * (2.2f + 3f * burst)));
        block.SetColor(PaperId, Color.Lerp(new Color(0.16f, 0.17f, 0.2f), Color.white, power)); // 꺼진 창호지는 어둡게
        foreach (Renderer r in windows) r.SetPropertyBlock(block);

        halo.color = new Color(1.6f, 0.86f, 0.34f, clear ? 0f : power * (0.24f + 0.3f * burst));
        halo.size = Vector2.one * (4.2f + 3f * burst);
        float cold = Darkness.Active ? 1f - heat : 0f;
        float beat = 0.75f + 0.25f * Mathf.Sin(t * 2.3f + seed);
        float grown = sparks * 0.22f + rekindle * 0.35f;
        wisp.color = new Color(Wisp.r, Wisp.g, Wisp.b, (clear ? 0.25f : 1f) * cold * Mathf.Min(1f, 0.8f * beat + grown));
        wisp.size = Vector2.one * (0.62f + 0.12f * beat + 0.5f * grown);
        wisp.transform.localPosition = flameAt + Vector3.up * (1.15f + 0.07f * Mathf.Sin(t * 1.3f + seed));
    }

    void Sound(string clip, float volume)
    {
        AudioClip c = Resources.Load<AudioClip>("Audio/" + clip);
        if (c != null) AudioSource.PlayClipAtPoint(c, Flame, volume * AudioOptions.SfxVolume);
    }

    void OnDestroy() => EndSmoke();
}
