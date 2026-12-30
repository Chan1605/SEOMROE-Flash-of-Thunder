using System.Collections.Generic;
using UnityEngine;

// 궁수가 쏜 화살: 곧게 날아가 처음 닿은 것에 꽂힘. 플레이어가 피하면 지나가고, 사이에 낀 다른 적은 대신 맞음
//  닿기 직전 패링하면 금빛으로 바뀌어 쏜 궁수에게 되돌아감 (궁수가 이미 쓰러졌으면 온 쪽으로 날아가 누구든 맞힘)
public class FoeArrow : MonoBehaviour, IAttackThreat
{
    public static readonly List<FoeArrow> Active = new List<FoeArrow>(); // PlayerParry가 검색
    const float Range = 34f, Radius = 0.24f, Tail = 2.7f, ReturnSpeed = 1.5f, ReturnDamage = 34f, StrayShare = 1.1f, Turn = 5f;

    static readonly RaycastHit[] hits = new RaycastHit[24];

    EnemySwordsman shooter;
    DamageInfo info;
    float speed, traveled;
    bool returned, passed, done;
    GameObject parriedBy;
    Vector3 lastQuery;
    StealFx fx;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => Active.Clear();

    public static FoeArrow Fire(EnemySwordsman shooter, Vector3 from, Vector3 direction, float speed, DamageInfo info)
    {
        var go = new GameObject("FoeArrow");
        go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(direction));
        var a = go.AddComponent<FoeArrow>();
        a.shooter = shooter;
        a.speed = speed;
        a.info = info;
        a.info.Attacker = go; // 간파(△)가 화살에게 물어보게
        a.info.Parryable = true;
        a.fx = StealFx.Create("Trail", from, go.transform.rotation, 0f, null, StealFx.Foe);
        a.fx.transform.SetParent(go.transform, true);
        for (int i = 0; i < 3; i++) // 어느 쪽에서 봐도 보이는 꼬리
        {
            StealFx.Sheet s = a.fx.Add(StealFx.streakMesh, StealFx.pathMat, new Vector3(i == 0 ? 0.34f : 0.2f, 1f, Tail), Vector3.back * Tail * 0.38f, Quaternion.Euler(0f, 0f, 60f * i));
            s.near = 1f;
        }
        a.fx.Glow(6f, 5f);
        StealFx.Spray(from, direction, 14, 7f, StealFx.Foe);
        return a;
    }

    void OnEnable() => Active.Add(this);
    void OnDisable() => Active.Remove(this);

    // ===== IAttackThreat =====
    public bool IsParryable => !returned && !done; // 패링은 누른 뒤 부딪히는 순간에 다시 물어봄 → 그새 몸을 스쳐 지났어도 되돌림

    float SecondsUntil(Vector3 p)
    {
        Vector3 to = p + Vector3.up * 1.1f - transform.position;
        float along = Vector3.Dot(to, transform.forward);
        if (along < -0.6f || (to - transform.forward * along).magnitude > 1.25f) return -1f;
        return Mathf.Max(0f, along - 0.5f) / Mathf.Max(0.01f, speed * CombatTime.EnemyScale);
    }

    public bool IsAboutToHit(Vector3 targetPosition, float earlyWindow, float lateWindow)
    {
        lastQuery = targetPosition;
        float t = SecondsUntil(targetPosition);
        return t >= 0f && t <= Mathf.Max(earlyWindow, 0.28f); // 칼보다 빨라 창을 조금 넉넉히
    }

    public float SecondsUntilHit() => SecondsUntil(lastQuery);

    public HitResult ReceiveParry(GameObject parrier)
    {
        if (!IsParryable) return HitResult.Ignored;
        returned = true;
        parriedBy = parrier;
        traveled = 0f;
        speed *= ReturnSpeed;
        Vector3 dir = shooter != null && shooter.IsAlive ? shooter.transform.position + Vector3.up * 1.2f - transform.position : -transform.forward;
        transform.rotation = Quaternion.LookRotation(dir.sqrMagnitude > 0.01f ? dir : -transform.forward);
        transform.position = parrier.transform.position + Vector3.up * 1.25f + transform.forward * 0.7f; // 칼에서 튕겨 나감
        fx.Repaint(StealFx.Gold);
        return HitResult.Countered;
    }

    void Update()
    {
        if (done) return;
        float dt = returned ? Time.deltaTime : CombatTime.EnemyDeltaTime; // 되돌린 화살은 내 것 → 적 슬로와 무관
        if (returned && shooter != null && shooter.IsAlive)
        {
            Vector3 to = shooter.transform.position + Vector3.up * 1.2f - transform.position;
            transform.rotation = Quaternion.LookRotation(Vector3.RotateTowards(transform.forward, to.normalized, Turn * dt, 0f));
        }
        float step = speed * dt;
        if (Sweep(step)) return;
        transform.position += transform.forward * step;
        traveled += step;
        for (int i = 0; i < 2; i++) fx.Ember(transform.position - transform.forward * Random.Range(0f, 1.2f), Random.insideUnitSphere * 1.4f, 0.055f, 0.4f);
        if (traveled >= Range) Finish();
    }

    // 이번 프레임에 지나갈 길에서 가까운 것부터. true = 꽂힘
    bool Sweep(float step)
    {
        int n = Physics.SphereCastNonAlloc(transform.position - transform.forward * 0.3f, Radius, transform.forward, hits, step + 0.5f, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, 0, n, ByDistance.Instance);
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = hits[i];
            Vector3 point = h.distance > 0f ? h.point : transform.position;
            IDamageable target = h.collider.GetComponentInParent<IDamageable>();
            if (target == null)
            {
                if (traveled < 0.6f) continue; // 쏘자마자 발밑 · 곁의 나무에 걸리지 않게
                StealFx.Spray(point, h.normal, 12, 5f, returned ? StealFx.Gold : StealFx.Steel);
                Sfx.At("Foe/arrow_hit", point, 0.5f);
                Finish();
                return true;
            }
            if (target is PlayerHealth player)
            {
                if (returned || passed) continue;
                DamageInfo hit = Info(point, info.Damage);
                HitResult result = player.ReceiveDamage(hit);
                if (returned) return false; // 맞는 순간 간파로 되돌아감
                if (result == HitResult.Ignored) { passed = true; continue; }
                StealFx.Cut(point, transform.forward, 1.8f, StealFx.Foe);
                Sfx.At("Foe/arrow_hit", point, 0.6f);
                Finish();
                return true;
            }
            if (!target.CanBeTargeted) continue;
            var foe = target as EnemySwordsman;
            if (!returned && foe == shooter) continue;
            StrikeFoe(target, foe, point);
            Finish();
            return true;
        }
        return false;
    }

    void StrikeFoe(IDamageable target, EnemySwordsman foe, Vector3 point)
    {
        float scale = foe != null ? foe.HealthScale : 1f; // 단단해진 적에게도 같은 무게로
        DamageInfo hit = Info(point, returned ? ReturnDamage * scale : info.Damage * StrayShare);
        hit.Attacker = returned ? parriedBy : gameObject;
        hit.Weight = returned ? AttackWeight.Heavy : AttackWeight.Light;
        hit.PostureDamage = 25f;
        hit.BreakArmor = true;
        target.ReceiveDamage(hit);
        Sfx.At("Foe/arrow_hit", point, 0.6f);
        StealFx.Cut(point, transform.forward, returned ? 3.2f : 1.8f, returned ? StealFx.Gold : StealFx.Foe);
        if (!returned) return;
        ThunderBolt3D.StrikeGold(point + Vector3.up * 12f, point, 0.8f, 2);
        if (foe != null && foe == shooter) foe.ArrowReturned(transform.forward);
    }

    DamageInfo Info(Vector3 point, float damage)
    {
        DamageInfo d = info;
        d.Damage = damage;
        d.HitPoint = point;
        Vector3 flat = transform.forward;
        flat.y = 0f;
        d.Direction = flat.normalized;
        return d;
    }

    class ByDistance : IComparer<RaycastHit>
    {
        public static readonly ByDistance Instance = new ByDistance();
        public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
    }

    void Finish()
    {
        if (done) return;
        done = true;
        fx.transform.SetParent(null, true); // 튄 불꽃은 끝까지
        fx.Finish();
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (!done && fx != null) Destroy(fx.gameObject);
    }
}
