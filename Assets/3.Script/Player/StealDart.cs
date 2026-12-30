using UnityEngine;

// 쫓는 화살 한 대: 떠올랐다가 노린 적에게 휘어 날아가 꽂힘. 그 적이 먼저 쓰러지면 가까운 다른 적으로 바꿈
public class StealDart : MonoBehaviour
{
    const float Speed = 26f, Hang = 0.1f, Life = 2.2f, Tail = 2.2f, Radius = 0.35f, Reach = 16f;

    GameObject owner;
    EnemySwordsman target;
    StealFx fx;
    StealFx.Palette look;
    float damage, age;
    int skewers; // 꿰뚫고 더 쫓아갈 수 있는 수 (강화)
    readonly System.Collections.Generic.HashSet<IDamageable> pierced = new System.Collections.Generic.HashSet<IDamageable>();
    readonly Collider[] buffer = new Collider[12];

    public static void Fire(GameObject owner, Vector3 from, Vector3 direction, EnemySwordsman target, float damage, StealFx.Palette look)
    {
        StealFx fx = StealFx.Create("StealDart", from, Quaternion.LookRotation(direction), 0f, null, look);
        for (int i = 0; i < 3; i++)
            fx.Add(StealFx.streakMesh, StealFx.pathMat, new Vector3(i == 0 ? 0.32f : 0.2f, 1f, Tail), Vector3.back * Tail * 0.35f, Quaternion.Euler(0f, 0f, 60f * i)).near = 1f;
        fx.Glow(5f, 4f);
        StealFx.Spray(from, direction, 8, 5f, look);
        var d = fx.gameObject.AddComponent<StealDart>();
        d.fx = fx;
        d.owner = owner;
        d.target = target;
        d.damage = damage;
        d.skewers = ArtUpgrades.SkewerTargets;
        d.look = look;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (age > Life) { End(); return; }
        if (target == null || !target.CanBeTargeted) target = Nearest();
        if (target != null && age > Hang)
        {
            Vector3 to = target.transform.position + Vector3.up * 1.15f - transform.position;
            float turn = Mathf.Lerp(4f, 26f, Mathf.Clamp01((age - Hang) / 0.45f)); // 갈수록 세게 꺾여 맴돌지 않음
            transform.rotation = Quaternion.LookRotation(Vector3.RotateTowards(transform.forward, to.normalized, turn * dt, 0f));
        }
        float step = Speed * Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(age / 0.22f)) * dt;
        int n = Physics.OverlapCapsuleNonAlloc(transform.position, transform.position + transform.forward * step, Radius, buffer, ~0, QueryTriggerInteraction.Ignore);
        bool wall = false;
        for (int i = 0; i < n; i++)
        {
            if (owner != null && buffer[i].transform.IsChildOf(owner.transform)) continue;
            IDamageable hit = buffer[i].GetComponentInParent<IDamageable>();
            if (hit == null) { wall |= age > 0.3f; continue; }
            if (!hit.CanBeTargeted || pierced.Contains(hit)) continue;
            Strike(hit, buffer[i]);
            return;
        }
        if (wall && (target == null || age > 0.9f)) { End(); return; } // 나무 사이로는 쫓아감
        transform.position += transform.forward * step;
        fx.Ember(transform.position - transform.forward * Random.Range(0f, 1f), Random.insideUnitSphere * 1.5f, 0.055f, 0.4f);
    }

    void Strike(IDamageable hit, Collider body)
    {
        Vector3 dir = transform.forward;
        dir.y = 0f;
        hit.ReceiveDamage(new DamageInfo
        {
            Attacker = owner, Damage = damage, PostureDamage = 9f, Weight = AttackWeight.Heavy, BreakArmor = true,
            HitPoint = body.ClosestPoint(transform.position), Direction = dir.normalized
        });
        StealFx.Cut(PlayerSteal.Chest(body), transform.forward, 2.2f, look);
        Sfx.At("Steal/dart_hit", transform.position, 0.55f);
        if (ArtUpgrades.BlastRadius > 0f) Burst(hit, dir);
        pierced.Add(hit);
        if (skewers-- > 0 && (target = Nearest()) != null) { age = Mathf.Min(age, 0.3f); damage *= 0.6f; return; } // 꿰뚫을 때마다 약해짐
        End();
    }

    // 터지는 화살
    void Burst(IDamageable first, Vector3 dir)
    {
        float radius = ArtUpgrades.BlastRadius;
        StealFx.Shock(transform.position, radius, 0.7f, look);
        Sfx.At("Steal/smash", transform.position, 0.35f, 1.25f);
        StealFx.Clash(transform.position, 0.9f, 0.25f, look);
        foreach (EnemySwordsman e in new System.Collections.Generic.List<EnemySwordsman>(EnemySwordsman.Alive))
        {
            if (e == null || !e.CanBeTargeted || (IDamageable)e == first) continue;
            Vector3 gap = e.transform.position - transform.position;
            gap.y = 0f;
            if (gap.magnitude > radius) continue;
            e.ReceiveDamage(new DamageInfo
            {
                Attacker = owner, Damage = damage * ArtUpgrades.BlastDamage, PostureDamage = 6f, Weight = AttackWeight.Heavy,
                HitPoint = e.transform.position + Vector3.up, Direction = gap.sqrMagnitude > 0.01f ? gap.normalized : dir.normalized
            });
        }
    }

    EnemySwordsman Nearest()
    {
        EnemySwordsman best = null;
        float near = Reach;
        foreach (EnemySwordsman e in EnemySwordsman.Alive)
        {
            if (e == null || !e.CanBeTargeted || pierced.Contains(e)) continue;
            float d = Vector3.Distance(e.transform.position, transform.position);
            if (d < near) { near = d; best = e; }
        }
        return best;
    }

    void End()
    {
        fx.Finish();
        Destroy(this);
    }
}
