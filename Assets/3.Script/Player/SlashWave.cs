using System.Collections.Generic;
using UnityEngine;

// 뇌신 강림(R) 중 휘두를 때마다 나가는 검기: 칼이 몸 앞을 지나는 순간, 그 칼이 그은 각도 그대로 뻗는 푸른 번개 줄기 (PlayerEnchant가 Fire로 만듦)
//  모습: 굵은 줄기 + 가는 줄기가 계속 꺾이며 지지직거림 · 옅은 날 한 장 · 뒤로 튀는 잔가지
//  판정은 기울이지 않고 수평으로 봄 → 들린 쪽 끝에 선 적도 맞음. 뇌신참은 EnchantWave가 그림
public class SlashWave : MonoBehaviour
{
    const float MaxTilt = 22f; // 더 가파르게 베어도 여기까지만 (끝이 땅에 묻히지 않게)
    const float OpenTime = 0.1f, FadeFrom = 0.62f, HitHeight = 1.1f, JaggedEvery = 0.045f, ForkEvery = 0.06f;
    const int BoltPoints = 34;

    // 번개 띠를 다시 꺾을 때마다 돌려 씀
    static readonly Vector3[] line = new Vector3[BoltPoints], verts = new Vector3[BoltPoints * 2];

    StealFx fx;
    GameObject owner;
    Vector3 direction;
    float range, width, damage, posture, speed, mirror, traveled, age, jaggedAt, forkAt, body;
    Mesh thick, thin;
    readonly HashSet<IDamageable> hit = new HashSet<IDamageable>();
    readonly Collider[] buffer = new Collider[16];

    // swing: 뒤에서 볼 때 칼끝이 지나간 방향 (x 오른쪽 · y 위). 0이면 수평
    public static void Fire(GameObject owner, Vector3 origin, Vector3 direction, Vector2 swing, float range, float width, float damage, float posture, float speed, float body = 0.45f) // body: 날 한 장의 진하기
    {
        float roll = swing.sqrMagnitude < 0.0001f ? 0f : Mathf.Atan2(swing.y, swing.x) * Mathf.Rad2Deg;
        if (roll > 90f) roll -= 180f; // 기울기만. 어느 쪽에서 그었는지는 mirror가 맡음
        else if (roll < -90f) roll += 180f;
        roll = Mathf.Clamp(roll, -MaxTilt, MaxTilt);

        StealFx fx = StealFx.Create("SlashWave", origin, Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Euler(0f, 0f, roll), 0f, null, Gear.Thunder);
        var wave = fx.gameObject.AddComponent<SlashWave>();
        wave.fx = fx;
        wave.owner = owner;
        wave.direction = direction;
        wave.range = range;
        wave.width = width;
        wave.damage = damage;
        wave.posture = posture;
        wave.speed = speed;
        wave.body = body;
        wave.mirror = swing.x < 0f ? -1f : 1f;
        Vector3 size = Vector3.one * width * 0.5f;
        fx.Add(wave.thick = Ribbon(), StealFx.boltMat, size);
        fx.Add(wave.thin = Ribbon(), StealFx.boltMat, size);
        fx.Add(StealFx.slashMesh, StealFx.slashMat, size);
        wave.Draw(0f);
    }

    void OnDestroy()
    {
        Destroy(thick);
        Destroy(thin);
    }

    // 핵심: 한 프레임에 나아간 만큼을 상자로 검사 → 빠르게 날아도 사이 적을 놓치지 않음
    void Update()
    {
        age += Time.deltaTime;
        float step = speed * Time.deltaTime;
        traveled += step;
        transform.position += direction * step;
        Darkness.Flash(transform.position, 0.5f);
        float k = Mathf.Clamp01(traveled / range);
        Draw(k);
        HitAlongPath(step, k);
        if (traveled < range) return;
        fx.Finish();
        Destroy(this);
    }

    static float Grow(float k) => Mathf.Lerp(0.85f, 1.3f, k); // 날아가며 커짐

    void Draw(float k)
    {
        float open = Mathf.Clamp01(age / OpenTime), fade = Mathf.Clamp01((k - FadeFrom) / (1f - FadeFrom));
        float wide = Mathf.Lerp(0.4f, 1f, 1f - (1f - open) * (1f - open)); // 칼 궤적만 한 크기에서 펼쳐짐
        transform.localScale = new Vector3(Grow(k) * wide * mirror, Grow(k), Grow(k));

        float flicker = Random.Range(0.75f, 1f), head = Mathf.Lerp(0.25f, 1.3f, open); // head: 그은 방향으로 이어서 그어짐
        IReadOnlyList<StealFx.Sheet> sheets = fx.Sheets; // 굵은 줄기 · 가는 줄기 · 옅은 날
        foreach (StealFx.Sheet s in sheets) s.head = head;
        sheets[0].alpha = sheets[1].alpha = flicker * (1f - fade);
        sheets[2].dissolve = 0.28f + fade * 0.6f;
        sheets[2].alpha = body * (1f - fade);
        fx.Glow(7f, 5f * flicker * (1f - fade), Vector3.back * 0.4f);

        if (age >= jaggedAt)
        {
            jaggedAt = age + JaggedEvery;
            Bend(thick, 0.055f, 0.034f);
            Bend(thin, 0.11f, 0.016f);
        }
        if (age < forkAt || fade > 0.4f) return;
        forkAt = age + ForkEvery;
        float a = Random.Range(-0.85f, 0.85f);
        StealFx.Bolt(Edge(a), Edge(a + Random.Range(-0.25f, 0.25f)) - direction * Random.Range(0.5f, 1.4f) + Vector3.up * Random.Range(-0.7f, 0.5f), 0.1f, 0, 0.12f, Gear.Thunder);
    }

    // 앞날 위의 자리 (t -1 ~ 1)
    static Vector3 EdgeLocal(float t)
    {
        const float half = StealFx.SlashAngle * 0.5f * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(t * half), 0f, Mathf.Cos(t * half) - 1f) / Mathf.Sin(half);
    }

    Vector3 Edge(float t) => transform.TransformPoint(EdgeLocal(t) * width * 0.5f);

    // ===== 번개 띠 =====
    static Mesh Ribbon()
    {
        var uvs = new Vector2[BoltPoints * 2];
        var colors = new Color32[BoltPoints * 2]; // a = 남은 수명 (셰이더가 읽음)
        var tris = new int[(BoltPoints - 1) * 6];
        for (int i = 0; i < BoltPoints * 2; i++)
        {
            uvs[i] = new Vector2(i / 2 / (BoltPoints - 1f), i % 2);
            colors[i] = new Color32(255, 255, 255, 255);
        }
        for (int i = 0; i < BoltPoints - 1; i++)
        {
            int t = i * 6, v = i * 2;
            tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
            tris[t + 3] = v + 2; tris[t + 4] = v + 1; tris[t + 5] = v + 3;
        }
        var mesh = new Mesh { name = "SlashBolt" };
        mesh.MarkDynamic();
        mesh.vertices = verts; // 자리는 Bend가 바로 채움
        mesh.uv = uvs;
        mesh.colors32 = colors;
        mesh.triangles = tris;
        return mesh;
    }

    // 앞날을 따라 들쭉날쭉하게 다시 꺾음. 띠는 카메라를 봄
    void Bend(Mesh mesh, float swing, float half)
    {
        Camera cam = Camera.main;
        Vector3 eye = cam != null ? transform.InverseTransformPoint(cam.transform.position) / (width * 0.5f) : Vector3.up;
        Vector3 from = Vector3.zero, to = Kink(swing);
        for (int i = 0; i < BoltPoints; i++)
        {
            float u = i / (BoltPoints - 1f);
            if (i % 5 == 0) { from = to; to = Kink(swing); } // 크게 꺾이고
            line[i] = EdgeLocal(u * 2f - 1f) + (Vector3.Lerp(from, to, i % 5 / 5f) + Kink(swing * 0.3f)) * Mathf.Sin(u * Mathf.PI); // 잘게 떨림
        }
        for (int i = 0; i < BoltPoints; i++)
        {
            Vector3 along = line[Mathf.Min(i + 1, BoltPoints - 1)] - line[Mathf.Max(i - 1, 0)];
            float taper = Mathf.Pow(Mathf.Clamp01(Mathf.Sin(i / (BoltPoints - 1f) * Mathf.PI)), 0.6f); // 양 끝은 뾰족하게
            Vector3 side = Vector3.Cross(along, eye - line[i]).normalized * half * taper;
            verts[i * 2] = line[i] - side;
            verts[i * 2 + 1] = line[i] + side;
        }
        mesh.vertices = verts;
        mesh.RecalculateBounds();
    }

    static Vector3 Kink(float size) => new Vector3(0f, Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * size;

    void HitAlongPath(float step, float k)
    {
        var half = new Vector3(width * 0.5f * Grow(k), HitHeight, step * 0.5f + 0.5f);
        int count = Physics.OverlapBoxNonAlloc(transform.position - direction * step * 0.5f, half, buffer, Quaternion.LookRotation(direction), ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider c = buffer[i];
            if (owner != null && c.transform.IsChildOf(owner.transform)) continue;
            IDamageable target = c.GetComponentInParent<IDamageable>();
            if (target == null || !target.CanBeTargeted || !hit.Add(target)) continue;
            target.ReceiveDamage(new DamageInfo
            {
                Attacker = owner,
                Damage = damage,
                PostureDamage = posture,
                Parryable = false,
                Weight = AttackWeight.Light,
                HitPoint = c.ClosestPoint(transform.position),
                Direction = direction
            });
            StealFx.Cut(PlayerSteal.Chest(c), direction, 1.9f, Gear.Thunder);
        }
    }
}
