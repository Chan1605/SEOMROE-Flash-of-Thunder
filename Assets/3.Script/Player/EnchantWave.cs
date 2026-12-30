using System.Collections.Generic;
using UnityEngine;

// 뇌신참(강림 중 R) 검기: 앞으로 날아가는 푸른 번개 초승달. 휘두를 때마다 나가는 검기는 SlashWave. PlayerEnchant가 Fire로 만들고, 다 날아가면 스스로 사라짐
// [변경] 모습은 StealFx(공용 이펙트)가 그림: 푸르게 비치는 몸 + 흰 앞날이 타들어 가며 사라짐 + 뒤처지는 잔상 · 불꽃 · 날을 타는 번개
//  빼앗은 검기(StealWave)는 검은 몸 + 붉은 앞날이라 색으로 구분됨. 바닥에는 선을 남기지 않음
public class EnchantWave : MonoBehaviour
{
    // 뇌신참 임팩트 설정 (PlayerEnchant 인스펙터에서 조절, 평소 검기는 null = 없음)
    [System.Serializable]
    public class Impact
    {
        public float launchBoost = 2.5f;     // 발사 직후 속도 배율 → launchTime 동안 원래 속도로 (튀어 나가는 느낌)
        public float launchTime = 0.18f;
        public float launchPop = 1.35f;      // 발사 순간 크기 → 곧바로 원래 크기로
        public float shockRadius = 7f;       // 발사 자리 · 끝 자리 땅 충격파 (0 = 없음)
        public float skyBoltSpacing = 3.5f;  // 날아가는 길에 이 간격마다 하늘에서 낙뢰 (0 = 없음)
        public float skyBoltThickness = 1f;
        public float enemyHitStop = 0.08f;   // 적을 벨 때 그 적들 잠깐 멈춤
        public bool endBurst = true;         // 끝에서 흐려지지 않고 번개와 함께 터지며 사라짐
        public Palette palette = Palette.Gold; // 뇌신참 배색 (Gold = 금빛 앞날 + 푸른 몸 + 파랑 · 금빛 번개)
        public int screenCutHits = 3;        // [변경] 이만큼 베는 순간 작은 천뢰일섬 (0 = 끔). 못 채워도 1명 이상 베었으면 끝에서 터질 때
        public float screenCutHold = 0.12f;
        public float screenCutAngle = -9f;
    }

    public enum Palette { Blue, Gold, Dark } // Dark = 흑뢰 배색 (보스와 겹쳐서 기본은 Gold)

    const float BaseSpeed = 26f, BoltInterval = 0.09f;
    const float MaxDepth = 3.2f; // 아주 넓은 검기도 앞뒤 · 위아래로는 이만큼까지만

    GameObject owner;
    Vector3 direction;
    float range, width, damage, posture, traveled, boltTimer, scale = 1f, speed = BaseSpeed, age, nextSkyBolt;
    bool heavy, screenCut;
    Palette palette;
    Impact impact;
    StealFx fx;
    readonly HashSet<IDamageable> hit = new HashSet<IDamageable>();
    readonly Collider[] buffer = new Collider[16];

    StealFx.Palette Look => palette == Palette.Dark ? StealFx.Red : palette == Palette.Gold ? StealFx.Gold : StealFx.Blue;

    // scale: 낙뢰 · 빛 · 불꽃을 키움 / heavy: 강경직 · 아머 무시 (뇌신참)
    // speed: 초당 이동 거리 (0 이하면 예전처럼 BaseSpeed ÷ √scale)
    public static void Fire(GameObject owner, Vector3 origin, Vector3 direction, float range, float width, float damage, float posture, Color color,
        float scale = 1f, bool heavy = false, float speed = 0f, Impact impact = null)
    {
        float half = width * 0.5f, depth = Mathf.Min(half, MaxDepth);
        Palette palette = impact != null ? impact.palette : Palette.Blue;
        StealFx.Palette look = palette == Palette.Dark ? StealFx.Red : palette == Palette.Gold ? StealFx.Gold : StealFx.Blue;
        Quaternion rotation = Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Euler(0f, 0f, Random.Range(-18f, 18f)); // 매번 조금씩 기울여 단조롭지 않게
        StealFx fx = StealFx.Blade("EnchantWave", origin, rotation, new Vector3(half, depth, depth), impact != null ? 2 : 1, 0.7f, look);

        var wave = fx.gameObject.AddComponent<EnchantWave>();
        wave.fx = fx;
        wave.owner = owner;
        wave.direction = direction;
        wave.range = range;
        wave.width = width;
        wave.damage = damage;
        wave.posture = posture;
        wave.scale = Mathf.Max(0.1f, scale);
        wave.speed = speed > 0f ? speed : BaseSpeed / Mathf.Sqrt(wave.scale);
        wave.heavy = heavy;
        wave.impact = impact;
        wave.palette = palette;
        fx.BladeLook(0f, 0f, 6f, 0f);
        if (impact != null) wave.Launch();
    }

    // 핵심: 한 프레임에 나아간 만큼 앞쪽 상자 범위를 검사 → 빠르게 날아도 사이 적을 놓치지 않음
    void Update()
    {
        age += Time.deltaTime;
        float boost = impact != null ? 1f + (impact.launchBoost - 1f) * Mathf.Clamp01(1f - age / Mathf.Max(0.01f, impact.launchTime)) : 1f;
        float step = speed * boost * Time.deltaTime;
        traveled += step;
        transform.position += direction * step;
        Darkness.Flash(transform.position);
        float k = Mathf.Clamp01(traveled / range);
        float pop = impact != null ? Mathf.Lerp(impact.launchPop, 1f, Mathf.Clamp01(age / 0.12f)) : 1f;
        transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.3f, k) * pop; // 날아가며 커짐
        if (impact != null && impact.skyBoltSpacing > 0f && traveled >= nextSkyBolt) SkyBolt();

        HitAlongPath(step);

        float burnFrom = impact != null && impact.endBurst ? 0.85f : 0.6f; // 뇌신참은 끝까지 진하게 → 터지며 사라짐
        float burn = Mathf.Clamp01((k - burnFrom) / (1f - burnFrom));
        fx.BladeLook(Mathf.Clamp01(k / 0.06f), burn, 7f * scale, 5f * Mathf.Sqrt(scale));
        Trail(burn);

        if (traveled < range) return;
        if (impact != null && impact.endBurst) EndBurst();
        if (hit.Count > 0) ScreenCut(); // [변경] 여러 명을 못 채웠어도 벤 적이 있으면 터지는 순간
        fx.Finish();
        Destroy(this);
    }

    // 날에서 떨어져 나와 뒤로 흩날리는 불꽃 + 날을 타는 짧은 번개
    void Trail(float burn)
    {
        int count = Mathf.RoundToInt(2 * scale);
        for (int i = 0; i < count; i++)
            fx.Ember(fx.BladeEdge(Random.Range(-0.95f, 0.95f)) - direction * Random.Range(0f, 0.8f), -direction * Random.Range(0f, 4f) + Random.insideUnitSphere * 2f + Vector3.up * Random.Range(0f, 1.5f), 0.034f, 0.4f);
        boltTimer -= Time.deltaTime;
        if (boltTimer > 0f || burn > 0.3f) return;
        boltTimer = BoltInterval / scale;
        float a = Random.Range(-0.8f, 0.3f);
        Bolt(fx.BladeEdge(a), fx.BladeEdge(a + Random.Range(0.25f, 0.5f)), 0.25f * scale, 0);
    }

    // ===== 뇌신참 임팩트 =====
    Vector3 Below => StealFx.Ground(transform.position, out _);

    // 발사 자리: 앞으로 뿜는 불꽃 · 땅 충격파 · 앞쪽에 굵은 낙뢰 두 줄기
    void Launch()
    {
        for (int i = 0; i < 40; i++) fx.Ember(transform.position, direction * Random.Range(4f, 14f) + Random.insideUnitSphere * 6f, 0.06f, 0.5f);
        if (impact.shockRadius > 0f) StealFx.Shock(transform.position, impact.shockRadius, 1f, Look);
        Vector3 ground = Below, side = Vector3.Cross(Vector3.up, direction).normalized;
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 at = ground + direction * 2f + side * s * width * 0.2f;
            Bolt(at + Vector3.up * 14f, at, impact.skyBoltThickness * 1.3f, 2);
        }
        nextSkyBolt = impact.skyBoltSpacing;
    }

    void SkyBolt()
    {
        nextSkyBolt += impact.skyBoltSpacing;
        Vector3 at = Below + Vector3.Cross(Vector3.up, direction).normalized * Random.Range(-0.3f, 0.3f) * width;
        Bolt(at + Vector3.up * 14f + Random.insideUnitSphere * 2f, at, impact.skyBoltThickness, 1);
    }

    // 끝: 번개가 사방으로 터지며 사라짐
    void EndBurst()
    {
        for (int i = 0; i < 50; i++) fx.Ember(fx.BladeEdge(Random.Range(-0.9f, 0.9f)), Random.onUnitSphere * Random.Range(4f, 10f) + direction * 3f, 0.06f, 0.6f);
        Vector3 ground = Below;
        Bolt(ground + Vector3.up * 16f, ground, impact.skyBoltThickness * 1.5f, 3);
        if (impact.shockRadius > 0f) StealFx.Shock(transform.position, impact.shockRadius * 0.7f, 1f, Look);
    }

    void HitAlongPath(float step)
    {
        Vector3 half = new Vector3(width * 0.5f * transform.localScale.x, 1.1f * scale, step * 0.5f + 0.5f);
        int count = Physics.OverlapBoxNonAlloc(transform.position - direction * step * 0.5f, half, buffer, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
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
                Weight = heavy ? AttackWeight.Heavy : AttackWeight.Light,
                BreakArmor = heavy,
                HitPoint = c.ClosestPoint(transform.position),
                Direction = direction
            });
            StealFx.Cut(PlayerSteal.Chest(c), direction, heavy ? 3.2f : 1.9f, Look);
            if (impact != null && impact.enemyHitStop > 0f) CombatTime.SlowEnemies(0.02f, impact.enemyHitStop, 0.05f); // 벨 때 묵직하게
        }
        if (impact != null && impact.screenCutHits > 0 && hit.Count >= impact.screenCutHits) ScreenCut(); // [변경] 여러 명 벤 순간
    }

    // [변경] 뇌신참 결과 연출: 발사 순간이 아니라 여러 명을 벤 순간 · 끝에서 터지는 순간에 작은 천뢰일섬 (검기도 그 자리에 멈춘 채 갈라짐)
    void ScreenCut()
    {
        if (screenCut || impact == null || impact.screenCutHits <= 0 || UltimateFx.Current == null) return;
        screenCut = true;
        UltimateFx.Current.CutLight(impact.screenCutAngle, Look.light, impact.screenCutHold);
    }

    void Bolt(Vector3 from, Vector3 to, float thickness, int branches)
    {
        if (palette == Palette.Dark) ThunderBolt3D.StrikeDark(from, to, thickness, branches);
        else if (palette == Palette.Gold) ThunderBolt3D.StrikeGold(from, to, thickness, branches);
        else ThunderBolt3D.Strike(from, to, thickness, branches);
    }
}
