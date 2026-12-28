using UnityEngine;

// 보스 · 정예 검기: 일직선으로 날아가며 닿은 플레이어에게 한 번 피해 (회피 무적이면 통과)
// [변경] 검기 패링: 닿기 직전 우클릭(PlayerParry가 IAttackThreat로 찾음) → 패링 연출 · 소리와 함께 검기를 되받아쳐 보스에게 날림
//  되받은 검기는 금빛 · 푸른색으로 바뀌고 보스를 살짝 따라가 맞으면 피해 + 체간. reflect를 끄면 그 자리에서 사라지기만 함. 땅 검기(팔방)는 패링 불가
// 적 시간(CombatTime)을 따라 느려짐 → 저스트 회피 슬로 중에도 맞춰 느려짐
// ground: 땅에 붙어 기어가는 검기 (2페이즈 팔방) — 땅에서 솟은 세로 날 · 지형 높이를 따라감 · 밑동에서 흙먼지와 불티
// [변경] 모습은 공용 이펙트 StealFx: 빼앗은 검기와 같은 모양에 더 밝은 붉은색 (빼앗으면 바로 이 기술임을 알아보게). 바닥 선 자국은 없앰
public class BossSwordWave : MonoBehaviour, IAttackThreat
{
    public static readonly System.Collections.Generic.List<BossSwordWave> Active = new System.Collections.Generic.List<BossSwordWave>(); // [변경] PlayerParry가 검색
    const float ReflectSpeedScale = 1.35f;
    const float ReflectTurnSpeed = 2.5f; // 라디안/초 — 보스가 옆으로 움직여도 살짝 따라감
    const float GroundHalfWidth = 0.55f;  // 세로 날 판정 반폭
    const float GroundBladeSize = 1.35f;  // 세로 날 반높이
    const float GroundBladeLift = 0.95f;  // 세로 날 가운데 높이 (아래 끝이 바닥)

    readonly Collider[] buffer = new Collider[16];
    Transform owner;
    DamageInfo info;
    float speed, range, halfWidth, traveled, age, puffAt, boltAt;
    bool touched, done, ground;
    StealFx fx;
    // [변경] 패링 · 되받아치기
    bool parryable, reflect, reflected;
    float reflectDamage, reflectPosture;
    GameObject reflectedBy;
    Vector3 lastQuery;

    public static BossSwordWave Fire(GameObject owner, Vector3 position, Vector3 direction, float speed, float range, float width, DamageInfo info, bool ground = false) // [변경] 만든 검기를 돌려줌 (패링 설정용)
    {
        var go = new GameObject("BossSwordWave");
        go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction, Vector3.up));
        var wave = go.AddComponent<BossSwordWave>();
        wave.owner = owner != null ? owner.transform : null;
        wave.info = info;
        wave.speed = speed;
        wave.range = range;
        wave.halfWidth = ground ? Mathf.Min(width * 0.5f, GroundHalfWidth) : width * 0.5f; // 세로 날은 판정 폭도 좁게
        wave.ground = ground;
        if (ground) wave.SnapToGround();

        // 모습은 자식으로: 가로 초승달 / 90도 세워 바닥에서 솟은 세로 날
        float half = ground ? GroundBladeSize : wave.halfWidth * 1.1f;
        var size = new Vector3(half, half * (ground ? 0.8f : 1.1f), half);
        wave.fx = StealFx.Blade("Blade", go.transform.position, go.transform.rotation, size, 2, ground ? 0.55f : 0.6f, StealFx.Foe);
        wave.fx.transform.SetParent(go.transform, true);
        wave.fx.transform.localPosition = ground ? Vector3.up * GroundBladeLift : Vector3.zero;
        wave.fx.transform.localRotation = Quaternion.Euler(0f, 0f, ground ? 90f : Random.Range(-14f, 14f));
        wave.Look(0f);
        return wave;
    }

    // [변경] 패링 설정 (보스가 Fire 직후 호출). 땅 검기는 무시
    public BossSwordWave Parry(bool canParry, bool reflectBack, float damage, float posture)
    {
        parryable = canParry && !ground;
        reflect = reflectBack;
        reflectDamage = damage;
        reflectPosture = posture;
        return this;
    }

    void OnEnable() => Active.Add(this);
    void OnDisable() => Active.Remove(this);

    // ===== [변경] IAttackThreat: 플레이어 쪽으로 오는 검기가 닿기까지 남은 실제 시간 =====
    public bool IsParryable => parryable && !reflected && !done;

    float SecondsUntil(Vector3 p)
    {
        Vector3 to = p - transform.position;
        to.y = 0f;
        Vector3 fwd = transform.forward;
        fwd.y = 0f;
        fwd.Normalize();
        float along = Vector3.Dot(to, fwd);
        float lateral = (to - fwd * along).magnitude;
        if (lateral > halfWidth + 0.8f || along < -0.8f) return -1f; // 옆으로 비껴가거나 이미 지나감
        return Mathf.Max(0f, along - 0.6f) / Mathf.Max(0.01f, speed * CombatTime.EnemyScale);
    }

    public bool IsAboutToHit(Vector3 targetPosition, float earlyWindow, float lateWindow)
    {
        lastQuery = targetPosition;
        float t = SecondsUntil(targetPosition);
        return t >= 0f && t <= Mathf.Max(earlyWindow, 0.25f); // 검기는 칼보다 빨라 창을 조금 넉넉히
    }

    public float SecondsUntilHit() => SecondsUntil(lastQuery);

    public HitResult ReceiveParry(GameObject parrier)
    {
        if (!IsParryable) return HitResult.Ignored;
        if (reflect && owner != null) Reflect(parrier);
        else Finish();
        return HitResult.Countered;
    }

    // 핵심: 방향을 보스 쪽으로 뒤집고, 피해 대상을 보스로 바꿈 (플레이어는 더 이상 안 맞음)
    void Reflect(GameObject parrier)
    {
        reflected = true;
        reflectedBy = parrier;
        touched = false;
        Vector3 to = owner.position + Vector3.up * 1.1f - transform.position;
        to.y = 0f;
        transform.rotation = Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to.normalized : -transform.forward, Vector3.up);
        traveled = 0f;
        range = to.magnitude + 8f;
        speed *= ReflectSpeedScale;
        fx.Repaint(StealFx.Gold);
    }

    void Update()
    {
        if (done) return;

        float step = speed * Time.deltaTime * (reflected ? 1f : CombatTime.EnemyScale); // [변경] 되받은 검기는 플레이어 것 → 적 슬로와 무관
        if (reflected) Steer();
        if (!touched) { if (reflected) CheckReflectHit(step); else CheckHit(step); }

        transform.position += transform.forward * step;
        if (ground) SnapToGround();
        traveled += step;
        age += Time.deltaTime;
        Look(Mathf.Clamp01((traveled / range - 0.85f) / 0.15f));
        Trail(step);
        if (traveled >= range) Finish();
    }

    // [변경] 되받은 검기: 보스 쪽으로 살짝 꺾으며 날아감
    void Steer()
    {
        if (owner == null) return;
        Vector3 to = owner.position - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.01f) return;
        Vector3 dir = Vector3.RotateTowards(transform.forward, to.normalized, ReflectTurnSpeed * Time.deltaTime, 0f);
        transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
    }

    void CheckReflectHit(float step)
    {
        Vector3 center = transform.position + transform.forward * (step * 0.5f);
        Vector3 half = new Vector3(halfWidth, 1.2f, step * 0.5f + 0.5f);
        int count = Physics.OverlapBoxNonAlloc(center, half, buffer, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider col = buffer[i];
            if (owner == null || !col.transform.IsChildOf(owner)) continue;
            var target = col.GetComponentInParent<IDamageable>();
            if (target == null || !target.CanBeTargeted) continue;

            touched = true;
            Vector3 point = col.ClosestPoint(center);
            target.ReceiveDamage(new DamageInfo
            {
                Attacker = reflectedBy,
                Damage = reflectDamage,
                PostureDamage = reflectPosture,
                Parryable = false,
                Weight = AttackWeight.Heavy,
                HitPoint = point,
                Direction = transform.forward
            });
            if (owner.TryGetComponent(out EnemySwordsman shooter)) shooter.WaveReflected(transform.forward); // [변경] 정예만 반응
            ThunderBolt3D.StrikeGold(point + Vector3.up * 12f, point, 0.9f, 2);
            StealFx.Cut(owner.position + Vector3.up * 1.2f, transform.forward, 3.4f, StealFx.Gold);
            Finish();
            return;
        }
    }

    // 이번 프레임에 지나갈 구간 전체를 상자로 검사 (빠른 속도에도 건너뛰지 않게)
    void CheckHit(float step)
    {
        Vector3 center = transform.position + transform.forward * (step * 0.5f) + (ground ? Vector3.up * GroundBladeLift : Vector3.zero); // 세로 날 높이에 맞춤
        Vector3 half = new Vector3(halfWidth, 1f, step * 0.5f + 0.4f);
        int count = Physics.OverlapBoxNonAlloc(center, half, buffer, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider col = buffer[i];
            if (owner != null && col.transform.IsChildOf(owner)) continue;
            var player = col.GetComponentInParent<PlayerHealth>();
            if (player == null) continue;

            touched = true; // 피했든 맞았든 한 번만
            DamageInfo hit = info;
            hit.HitPoint = col.ClosestPoint(center);
            hit.Direction = transform.forward;
            if (player.ReceiveDamage(hit) == HitResult.Hit)
            {
                StealFx.Cut(player.transform.position + Vector3.up * 1.15f, transform.forward, 2.6f, StealFx.Foe);
                Finish();
            }
            return;
        }
    }

    // ===== 모습 =====
    void Look(float burn) => fx.BladeLook(Mathf.Clamp01(age / 0.08f), burn, ground ? 4.5f : 7f, ground ? 3f : 7f);

    // 날에서 흩날리는 불티 · 먹 연기 · 날을 타는 번개. 땅 검기는 밑동에서 흙먼지가 튐
    void Trail(float step)
    {
        Vector3 forward = transform.forward;
        for (int i = 0; i < 2; i++)
            fx.Ember(fx.BladeEdge(Random.Range(-0.95f, 0.95f)) - forward * Random.Range(0.1f, 0.8f), forward * Random.Range(-3f, 1f) + Random.insideUnitSphere * 2f + Vector3.up * Random.Range(0f, 1.5f), 0.065f, 0.5f);
        if (traveled > puffAt)
        {
            puffAt = traveled + (ground ? 0.7f : 0.55f);
            if (ground)
            {
                fx.Smoke(transform.position + Vector3.up * 0.1f, forward * 1.5f + Vector3.up * 0.9f + Random.insideUnitSphere, 0.9f, 0.7f, 0.3f, 0.2f, 0.8f);
                for (int i = 0; i < 3; i++) fx.Ember(transform.position, -forward * Random.Range(0f, 3f) + Vector3.up * Random.Range(1.5f, 5f) + Random.insideUnitSphere, 0.075f, 0.6f);
            }
            else fx.Smoke(fx.BladeEdge(Random.Range(-0.7f, 0.7f)) - forward * 0.8f, forward * speed * 0.12f + Random.insideUnitSphere * 0.5f, 0.8f, 0.55f, 0.55f, 0.9f);
        }
        if (ground || age < boltAt) return;
        boltAt = age + 0.12f;
        float a = Random.Range(-0.8f, 0.3f);
        StealFx.Bolt(fx.BladeEdge(a), fx.BladeEdge(a + 0.5f), 0.14f, 0, 0.16f, reflected ? StealFx.Gold : StealFx.Foe);
    }

    // 지형(플레이어 · 적이 아닌 것) 바로 위로
    void SnapToGround()
    {
        Vector3 p = transform.position;
        foreach (RaycastHit hit in Physics.RaycastAll(p + Vector3.up * 2f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<IDamageable>() != null) continue;
            transform.position = new Vector3(p.x, hit.point.y + 0.12f, p.z);
            return;
        }
    }

    // 이미 나온 입자는 끝까지 보여 줌
    void Finish()
    {
        if (done) return;
        done = true;
        fx.transform.SetParent(null, true);
        fx.Finish();
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (!done && fx != null) Destroy(fx.gameObject);
    }
}
