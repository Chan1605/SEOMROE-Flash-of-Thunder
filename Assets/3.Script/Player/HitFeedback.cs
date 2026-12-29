using System.Collections.Generic;
using DigitalRuby.ThunderAndLightning;
using UnityEngine;

// P3 무게별 피드백: 피격 이벤트만 구독해서 히트스톱 · 카메라 흔들림 · 피격 이펙트를 낸다 (전투 로직과 분리)
public class HitFeedback : MonoBehaviour
{
    // 피격 이펙트 방식: 번개 스파크 / 팩 프리팹 / 둘 다 (A/B 비교용)
    public enum EffectMode { LightningSparks, PrefabEffect, Both }

    [System.Serializable]
    public class WeightSetting
    {
        public AttackWeight weight;
        public float hitStop;
        public float shake;
        public float shakeTime = 0.1f;
        public GameObject effect;
        public float effectScale = 1f;

        // 스파크: 맞은 지점에서 튀는 짧은 번개 수 · 길이, 강공격은 베는 방향으로 긴 한 줄 추가
        public int sparkCount = 3;
        public float sparkRadius = 0.45f;
        public float streakLength;
    }

    [SerializeField] WeaponHitbox weapon;
    [SerializeField] PlayerParry parry;
    [SerializeField] PlayerKanpa kanpa; // 간파도 패링과 같은 사방 스파크
    [SerializeField] PlayerHealth health;
    // 가드 제거로 guard 참조와 막기 스파크 삭제
    [SerializeField] PlayerSkill skill;
    [SerializeField] ThirdPersonCamera followCamera;

    [SerializeField] bool enableHitStop = true;
    [SerializeField] bool enableEffects = true;
    [SerializeField] EffectMode effectMode = EffectMode.LightningSparks;
    [SerializeField] float hitStopScale = 0.02f;
    [SerializeField] float effectLifetime = 3f;

    [SerializeField] List<WeightSetting> settings = new List<WeightSetting>
    {
        new WeightSetting { weight = AttackWeight.Light, hitStop = 0.04f, shake = 0.02f, effectScale = 0.7f, sparkCount = 3, sparkRadius = 0.45f }, // 스파크 값 추가
        new WeightSetting { weight = AttackWeight.Heavy, hitStop = 0.08f, shake = 0.08f, effectScale = 0.35f, sparkCount = 6, sparkRadius = 0.8f, streakLength = 1.4f },
        new WeightSetting { weight = AttackWeight.Parry, hitStop = 0f, shake = 0f, effectScale = 0.4f, sparkCount = 8, sparkRadius = 1f },
    };

    [Header("Player Hit")]
    [SerializeField] GameObject playerHitEffect;
    [SerializeField] float playerHitScale = 1f;
    [SerializeField] float playerHitStop = 0.05f;
    [SerializeField] int playerSparkCount = 4;
    [SerializeField] float playerSparkRadius = 0.6f;

    // 가드로 막았을 때: 칼끼리 부딪힌 짧은 스파크

    // ===== 번개 스파크 =====
    [Header("Lightning Sparks")]
    [SerializeField] GameObject boltPrefab;
    [SerializeField] float sparkSpread = 0.9f;
    [SerializeField] LightningBoltStyle sparkStyle = DefaultSparkStyle();

    [SerializeField] LightningBoltStyle playerSparkStyle = DefaultPlayerSparkStyle();

    PlayerCombat combat;
    LightningBoltPrefabScriptBase sparkBolt;

    LightningBoltPrefabScriptBase playerSparkBolt;

    float hitStopEnd;
    bool hitStopping;
    float savedTimeScale = 1f;

    bool UseSparks => effectMode != EffectMode.PrefabEffect;
    bool UsePrefab => effectMode != EffectMode.LightningSparks;

    void Awake()
    {
        if (weapon == null) weapon = GetComponentInChildren<WeaponHitbox>();
        if (parry == null) parry = GetComponent<PlayerParry>();
        if (kanpa == null) kanpa = GetComponent<PlayerKanpa>();
        if (health == null) health = GetComponent<PlayerHealth>();
        if (skill == null) skill = GetComponent<PlayerSkill>();
        combat = GetComponent<PlayerCombat>();
        if (followCamera == null) followCamera = FindAnyObjectByType<ThirdPersonCamera>();

        // 번개 오브젝트는 종류별로 하나씩 만들어 두고 Trigger만 반복 (UseGameTime=false라 히트스톱 중에도 정상 속도로 보임)
        sparkBolt = LightningFactory.Create(boltPrefab, "HitSparkLightning", sparkStyle);

        playerSparkBolt = LightningFactory.Create(boltPrefab, "PlayerHitSparkLightning", playerSparkStyle);
    }

    void OnEnable()
    {
        if (weapon != null) weapon.OnHit += OnWeaponHit;
        if (parry != null) parry.Parried += OnParried;
        if (kanpa != null) kanpa.Countered += OnParried;
        if (health != null) health.Damaged += OnPlayerDamaged;
    }

    void OnDisable()
    {
        if (weapon != null) weapon.OnHit -= OnWeaponHit;
        if (parry != null) parry.Parried -= OnParried;
        if (kanpa != null) kanpa.Countered -= OnParried;
        if (health != null) health.Damaged -= OnPlayerDamaged;
        EndHitStop();
    }

    void Update()
    {
        if (hitStopping && Time.unscaledTime >= hitStopEnd) EndHitStop();
    }

    void OnWeaponHit(IDamageable target, DamageInfo info, HitResult result)
    {
        if (result == HitResult.Blocked)
        {
            OnBlocked(info); // [변경]
            return;
        }
        if (result != HitResult.Hit) return;

        WeightSetting s = Find(info.Weight);
        if (s == null) return;

        Vector3 dir = info.Direction.sqrMagnitude > 0.0001f ? info.Direction : transform.forward;
        if (UsePrefab) Spawn(s.effect, info.HitPoint, Quaternion.LookRotation(-dir, Vector3.up), s.effectScale);
        // 맞은 면에서 공격자 쪽(카메라 쪽)으로 튀어야 잘 보임 → -dir 방향으로 분사
        if (UseSparks) Sparks(sparkBolt, info.HitPoint, -dir, s.sparkCount, s.sparkRadius, s.streakLength, dir);
        // 묵직한 공격(△ · 마무리 타)은 멈춤과 흔들림을 더함
        bool heavy = combat != null && combat.CurrentAttack != null && combat.CurrentAttack.Bite > 0f;
        Shake(heavy ? s.shake + 0.03f : s.shake, heavy ? s.shakeTime + 0.04f : s.shakeTime);
        HitStop(heavy ? s.hitStop + 0.03f : s.hitStop);
    }

    // [변경] 방패에 막힘: 약공격 설정의 불꽃을 공격자 쪽으로 튀기고, 히트스톱은 조금 길게 (딱 막히는 느낌)
    void OnBlocked(DamageInfo info)
    {
        WeightSetting s = Find(AttackWeight.Light);
        if (s == null) return;

        Vector3 dir = info.Direction.sqrMagnitude > 0.0001f ? info.Direction : transform.forward;
        if (UseSparks) Sparks(sparkBolt, info.HitPoint, -dir, s.sparkCount * 2, s.sparkRadius, s.streakLength, dir);
        Shake(s.shake * 0.6f, s.shakeTime);
        HitStop(s.hitStop * 1.5f);
    }

    // 간파는 PlayerParry가 이미 적 정지·흔들림을 내므로 여기서는 이펙트만
    void OnParried(GameObject enemy)
    {
        WeightSetting s = Find(AttackWeight.Parry);
        if (s == null) return;

        Vector3 point = Vector3.Lerp(transform.position, enemy.transform.position, 0.5f) + Vector3.up * 1.2f;
        Vector3 dir = enemy.transform.position - transform.position;
        dir.y = 0f;
        if (UsePrefab) Spawn(s.effect, point, dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : Quaternion.identity, s.effectScale);
        if (UseSparks) Sparks(sparkBolt, point, Vector3.zero, s.sparkCount, s.sparkRadius, s.streakLength, dir); // 칼끼리 부딪힌 지점에서 사방으로
        Shake(s.shake, s.shakeTime);
        HitStop(s.hitStop);
    }

    void OnPlayerDamaged(DamageInfo info)
    {
        Vector3 point = transform.position + Vector3.up * 1.2f;
        if (UsePrefab) Spawn(playerHitEffect, point, Quaternion.identity, playerHitScale);
        if (UseSparks) Sparks(playerSparkBolt, point, -info.Direction, playerSparkCount, playerSparkRadius, 0f, info.Direction);
        HitStop(playerHitStop);
    }

    WeightSetting Find(AttackWeight weight)
    {
        foreach (WeightSetting s in settings)
            if (s.weight == weight) return s;
        return null;
    }

    // 핵심: 한 지점에서 짧은 번개 여러 줄 + 불꽃을 방사.
    // sprayDir이 0이면 사방, 아니면 그 방향 반구 쪽으로 퍼짐. streak > 0이면 몸을 가로지르는 벤 자국(StealFx.Cut)을 더해 베인 느낌을 줌
    void Sparks(LightningBoltPrefabScriptBase bolt, Vector3 point, Vector3 sprayDir, int count, float radius, float streak, Vector3 attackDir)
    {
        if (!enableEffects || bolt == null) return;

        bool omni = sprayDir.sqrMagnitude < 0.0001f;
        Vector3 baseDir = omni ? Vector3.zero : sprayDir.normalized;

        for (int i = 0; i < count; i++)
        {
            Vector3 d = omni ? Random.onUnitSphere : (baseDir + Random.insideUnitSphere * sparkSpread).normalized;
            bolt.Trigger(point, point + d * Random.Range(radius * 0.5f, radius));
        }

        StealFx.Palette palette = bolt == playerSparkBolt ? StealFx.Foe : StealFx.Blue;
        StealFx.Spray(point, baseDir, count * 4, omni ? 9f : 6.5f, palette);
        if (streak > 0f && attackDir.sqrMagnitude > 0.0001f) StealFx.Cut(point, attackDir.normalized, streak * 1.4f, palette, true);
    }

    void Spawn(GameObject prefab, Vector3 position, Quaternion rotation, float scale)
    {
        if (!enableEffects || prefab == null) return;

        GameObject fx = Instantiate(prefab, position, rotation);

        // 팩 파티클은 Local 스케일 모드라 루트 크기를 바꿔도 안 줄어듦 → 계층 스케일로 바꾼 뒤 크기 조절
        if (!Mathf.Approximately(scale, 1f))
        {
            foreach (ParticleSystem ps in fx.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            fx.transform.localScale *= scale;
        }

        Destroy(fx, effectLifetime);
    }

    void Shake(float strength, float time)
    {
        if (followCamera != null && strength > 0f) followCamera.Shake(strength, time);
    }

    // 스킬이 timeScale을 쓰는 중(차지 슬로·일섬 히트스톱)에는 건드리지 않음
    void HitStop(float duration)
    {
        if (!enableHitStop || duration <= 0f) return;
        if (skill != null && skill.IsActive) return;

        if (!hitStopping)
        {
            if (!Mathf.Approximately(Time.timeScale, 1f)) return;
            savedTimeScale = Time.timeScale;
            hitStopping = true;
            Time.timeScale = hitStopScale;
        }

        hitStopEnd = Mathf.Max(hitStopEnd, Time.unscaledTime + duration);
    }

    void EndHitStop()
    {
        if (!hitStopping) return;
        hitStopping = false;
        Time.timeScale = savedTimeScale;
    }

    // ===== 스파크 프리셋 ===== 짧고 가늘게, 대신 조명 섬광으로 맞은 순간을 강조
    static LightningBoltStyle DefaultSparkStyle() => new LightningBoltStyle
    {
        width = new Vector2(0.015f, 0.03f), duration = new Vector2(0.05f, 0.09f), generations = 4,
        chaos = 0.3f, forkedness = 0.2f, intensity = 3f, glowIntensity = 1.2f, glowWidth = 4f,
        lightRange = 2.5f, lightIntensity = 1.2f, lightPercent = 0.06f
    };


    static LightningBoltStyle DefaultPlayerSparkStyle() => new LightningBoltStyle
    {
        width = new Vector2(0.015f, 0.03f), duration = new Vector2(0.06f, 0.1f), generations = 4,
        chaos = 0.3f, forkedness = 0.2f, intensity = 2.5f, glowIntensity = 1.4f, glowWidth = 4f,
        trunkColor = new Color(1f, 0.85f, 0.9f), glowColor = new Color(0.9f, 0.15f, 0.45f),
        lightRange = 2.5f, lightIntensity = 1f, lightPercent = 0.06f, lightColor = new Color(1f, 0.3f, 0.5f)
    };

    [ContextMenu("Reset Spark Styles To Default")]
    void ResetSparkStyles()
    {
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "Reset Spark Styles");
#endif
        sparkStyle = DefaultSparkStyle();

        playerSparkStyle = DefaultPlayerSparkStyle();
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }
}
