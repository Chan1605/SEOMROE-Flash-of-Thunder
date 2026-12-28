using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// 빼앗은 검기: 검은 불꽃 초승달이 무리를 뚫고 날아감 (PlayerSteal이 Fire로 만듦)
//  R 각성의 푸른 검기(EnchantWave)와 구분되게 검은 몸 + 붉게 달아오른 앞날. 뒤로 잔상 두 겹, 먹 연기와 불티가 흩날림
//  바닥에는 선을 남기지 않음 → 붉은 빛이 땅을 훑고 낮은 먼지만 살짝 일어남
// 강화(ArtUpgrades): 갈래 = 여러 발이 맞은 적 목록을 나눠 씀(겹쳐 맞지 않음) · 회귀 = 끝에서 돌아서 주인에게 돌아오며 다시 벰 · 되갚기 = 작은 검기
public class StealWave : MonoBehaviour
{
    const float LaunchBoost = 2.5f, LaunchTime = 0.18f, HitStop = 0.05f, BoltEvery = 0.1f, EdgeHeight = 1.9f;
    const float TurnAt = 0.8f, CatchDistance = 1.4f, MaxAge = 6f;

    public class Shot
    {
        public GameObject owner;
        public Vector3 origin, direction;
        public float roll, groundY, range, width, damage, posture, speed;
        public float back;    // 돌아오며 벨 때의 피해 비율 (0 = 돌아오지 않음)
        public Action caught; // 돌아온 검기를 받음
        public StealFx.Palette look = StealFx.Red;
        public HashSet<IDamageable> hit = new HashSet<IDamageable>(); // 같이 쏜 검기끼리 나눠 씀
    }

    Shot shot;
    Vector3 direction;
    float traveled, age, boltTimer, puffAt;
    bool returning;
    StealFx fx;
    HashSet<IDamageable> hit;
    readonly Collider[] buffer = new Collider[32];

    public static void Fire(Shot shot)
    {
        float half = shot.width * 0.5f, depth = half * 0.65f; // 길어져도 두께는 예전만큼
        StealFx fx = StealFx.Blade("StealWave", shot.origin, Quaternion.LookRotation(shot.direction) * Quaternion.Euler(0f, 0f, shot.roll), new Vector3(half, depth, depth), 2, 0.75f, shot.look);
        var wave = fx.gameObject.AddComponent<StealWave>();
        wave.fx = fx;
        wave.shot = shot;
        wave.hit = shot.hit;
        wave.direction = shot.direction;
        for (int i = 0; i < 26; i++)
            fx.Ember(shot.origin, shot.direction * Random.Range(5f, 15f) + Random.insideUnitSphere * 5f, 0.08f, 0.45f);
        wave.Look(0f);
    }

    // 핵심: 한 프레임에 나아간 만큼을 상자로 검사 → 빠르게 날아도 사이 적을 놓치지 않음
    void Update()
    {
        age += Time.deltaTime;
        float k = Mathf.Clamp01(traveled / shot.range);
        float pace = 1f + (LaunchBoost - 1f) * Mathf.Clamp01(1f - age / LaunchTime);
        if (shot.back > 0f) pace *= returning ? Mathf.Lerp(0.35f, 1.5f, Mathf.Clamp01(traveled / 4f)) : Mathf.Lerp(1f, 0.35f, Mathf.Clamp01((k - TurnAt) / (1f - TurnAt))); // 끝에서 느려졌다가 되돌아오며 빨라짐
        float step = shot.speed * pace * Time.deltaTime;
        if (returning && Home(step)) return;

        traveled += step;
        transform.position += direction * step;
        transform.localScale = Vector3.one * (returning ? 1.3f : Mathf.Lerp(0.85f, 1.3f, k) * Mathf.Lerp(1.35f, 1f, Mathf.Clamp01(age / 0.12f)));
        HitAlongPath(step);
        Look(returning || shot.back > 0f ? 0f : k);
        Trail(returning ? 0f : k, step);

        if (returning ? age < MaxAge : traveled < shot.range) return;
        if (shot.back > 0f && !returning) TurnBack();
        else End();
    }

    void End()
    {
        fx.Finish();
        Destroy(this);
    }

    // ===== 회귀 =====
    void TurnBack()
    {
        returning = true;
        traveled = 0f;
        hit = new HashSet<IDamageable>(); // 돌아오며 다시 벰
        for (int i = 0; i < 24; i++) fx.Ember(fx.BladeEdge(Random.Range(-0.9f, 0.9f)), Random.onUnitSphere * Random.Range(3f, 9f), 0.08f, 0.5f);
    }

    // 주인을 따라감. 닿으면 받아 냄
    bool Home(float step)
    {
        if (shot.owner == null)
        {
            End();
            return true;
        }
        Vector3 to = shot.owner.transform.position + Vector3.up * 1.15f - transform.position;
        if (to.magnitude <= CatchDistance + step)
        {
            StealFx.Spray(shot.owner.transform.position + Vector3.up * 1.2f, Vector3.up * 0.3f, 16, 6f, shot.look);
            shot.caught?.Invoke();
            End();
            return true;
        }
        direction = to.normalized;
        transform.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 0f, -shot.roll);
        return false;
    }

    // 끝에서는 흐려지는 대신 꼬리부터 타들어 가며 사라짐
    void Look(float k) => fx.BladeLook(Mathf.Clamp01(age / 0.05f), Mathf.Clamp01((k - 0.68f) / 0.32f), 4f + shot.width * 0.58f, 9f);

    void Trail(float k, float step)
    {
        int embers = Mathf.Max(1, Mathf.RoundToInt(shot.width * 0.45f));
        for (int i = 0; i < embers; i++)
        {
            Vector3 p = fx.BladeEdge(Random.Range(-0.95f, 0.95f)) - direction * Random.Range(0.2f, 1.2f);
            fx.Ember(p, -direction * Random.Range(0f, 4f) + Random.insideUnitSphere * 2.2f + Vector3.up * Random.Range(0.3f, 1.8f), 0.065f, 0.6f);
        }
        if (Random.value < step * 0.19f * shot.width)
            fx.Smoke(fx.BladeEdge(Random.Range(-0.8f, 0.8f)) - direction * 1.3f, direction * shot.speed * 0.12f + Random.insideUnitSphere * 0.6f, 1.1f, 0.6f, 0.5f, 0.9f);
        if (traveled > puffAt || returning && puffAt - traveled > 1f) // 땅에는 낮게 깔리는 먼지만
        {
            puffAt = traveled + 0.9f;
            Vector3 p = transform.position + Vector3.Cross(Vector3.up, direction) * Random.Range(-0.35f, 0.35f) * shot.width;
            fx.Smoke(new Vector3(p.x, shot.groundY + 0.25f, p.z), direction * 2.2f + Vector3.up * 0.3f, 1.3f, 0.8f, 0.16f, 0f, 0.8f);
        }
        boltTimer -= Time.deltaTime;
        if (boltTimer > 0f || k > 0.75f) return;
        boltTimer = BoltEvery;
        float a = Random.Range(-0.8f, 0.4f);
        StealFx.Bolt(fx.BladeEdge(a), fx.BladeEdge(a + Random.Range(0.3f, 0.5f)) - direction * Random.Range(0f, 0.8f), 0.16f, 0, 0.16f, shot.look);
    }

    void HitAlongPath(float step)
    {
        var half = new Vector3(shot.width * 0.5f * transform.localScale.x, EdgeHeight, step * 0.5f + 0.5f);
        int count = Physics.OverlapBoxNonAlloc(transform.position - direction * step * 0.5f, half, buffer, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider c = buffer[i];
            if (shot.owner != null && c.transform.IsChildOf(shot.owner.transform)) continue;
            IDamageable target = c.GetComponentInParent<IDamageable>();
            if (target == null || !target.CanBeTargeted || !hit.Add(target)) continue;
            target.ReceiveDamage(new DamageInfo
            {
                Attacker = shot.owner,
                Damage = shot.damage * (returning ? shot.back : 1f),
                PostureDamage = shot.posture,
                Parryable = false,
                Weight = AttackWeight.Heavy,
                BreakArmor = true,
                HitPoint = c.ClosestPoint(transform.position),
                Direction = direction
            });
            StealFx.Cut(PlayerSteal.Chest(c), direction, 3f, shot.look);
            CombatTime.SlowEnemies(0.02f, HitStop, 0.05f);
        }
    }
}
