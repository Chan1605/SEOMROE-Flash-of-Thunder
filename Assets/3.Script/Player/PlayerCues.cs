using UnityEngine;

// 플레이어의 나머지 소리: 맞음 · 구르기 · 점프와 착지 · 강림 · 납도 · 레벨업 · 강탈 · 막힌 칼 · 빈사 심장 소리
//  PlayerSfx(베기 · 차지 · 처형)가 실행 중에 붙임. 사건을 듣고 Sfx로 틀기만 함
public class PlayerCues : MonoBehaviour
{
    const float LowHealth = 0.28f, HeartGap = 1.05f;

    PlayerHealth health;
    PlayerDodge dodge;
    PlayerLocomotion locomotion;
    PlayerEnchant enchant;
    PlayerSkill skill;
    PlayerUltimate ultimate;
    PlayerStats stats;
    PlayerSteal steal;
    WeaponHitbox weapon;
    float nextHeart, bornAt;

    void Awake()
    {
        health = GetComponent<PlayerHealth>();
        dodge = GetComponent<PlayerDodge>();
        locomotion = GetComponent<PlayerLocomotion>();
        enchant = GetComponent<PlayerEnchant>();
        skill = GetComponent<PlayerSkill>();
        ultimate = GetComponent<PlayerUltimate>();
        stats = GetComponent<PlayerStats>();
        weapon = GetComponentInChildren<WeaponHitbox>(true);
        bornAt = Time.time;
    }

    void OnEnable()
    {
        if (health != null) health.Damaged += OnDamaged;
        if (dodge != null) dodge.Dodged += OnDodged;
        if (locomotion != null) { locomotion.Jumped += OnJumped; locomotion.Landed += OnLanded; }
        if (enchant != null) { enchant.Started += OnDescended; enchant.Ended += OnDescentEnded; }
        if (skill != null) { skill.CutsLanded += OnCuts; skill.Blocked += OnRefused; }
        if (ultimate != null) ultimate.Blocked += OnRefused;
        if (stats != null) stats.LeveledUp += OnLeveled;
        BindSteal();
        if (weapon != null) weapon.OnHit += OnWeaponHit;
    }

    void OnDisable()
    {
        if (health != null) health.Damaged -= OnDamaged;
        if (dodge != null) dodge.Dodged -= OnDodged;
        if (locomotion != null) { locomotion.Jumped -= OnJumped; locomotion.Landed -= OnLanded; }
        if (enchant != null) { enchant.Started -= OnDescended; enchant.Ended -= OnDescentEnded; }
        if (skill != null) { skill.CutsLanded -= OnCuts; skill.Blocked -= OnRefused; }
        if (ultimate != null) ultimate.Blocked -= OnRefused;
        if (stats != null) stats.LeveledUp -= OnLeveled;
        if (steal != null) { steal.Stolen -= OnStolen; steal.Learnt -= OnLearnt; }
        steal = null;
        if (weapon != null) weapon.OnHit -= OnWeaponHit;
    }

    // 강탈은 지역에 들어간 뒤에 붙으므로 생겼을 때 연결
    void BindSteal()
    {
        if (steal != null || !TryGetComponent(out steal)) return;
        steal.Stolen += OnStolen;
        steal.Learnt += OnLearnt;
    }

    void OnDamaged(DamageInfo info)
    {
        if (info.Weight != AttackWeight.Light || info.KnockDown) Sfx.Play("Body/hurt_heavy", 0.85f);
        else Sfx.Play("Body/hurt", 0.7f);
    }

    void OnDodged(Vector3 direction) => Sfx.Play("Body/dodge", 0.42f);
    void OnJumped() => Sfx.Play("Body/jump", 0.4f);

    void OnLanded(float speed)
    {
        if (speed > 3.5f && Time.time - bornAt > 1f) Sfx.Play("Body/land", Mathf.Lerp(0.3f, 0.75f, (speed - 3.5f) / 10f));
    }

    void OnDescended() => Sfx.Play("Body/descend", 0.8f);
    void OnDescentEnded() => Sfx.Play("Body/descend_end", 0.45f);
    void OnCuts(int kills) => Sfx.Play("Body/sheath", 0.6f);
    void OnRefused() => Sfx.Play("Ui/deny", 0.4f);
    void OnLeveled(int level) { if (Time.time - bornAt > 1f) Sfx.Play("Body/level_up", 0.7f, 1f, 0.25f); }
    void OnStolen(StolenArt art) => Sfx.Play("Steal/draw", 0.6f, 1f, 0.05f);
    void OnLearnt(StolenArt art) => Sfx.Play("Steal/learn", 0.75f, 1f, 0.2f);

    // 방패 · 철벽에 막힌 칼
    void OnWeaponHit(IDamageable target, DamageInfo info, HitResult result)
    {
        if (result == HitResult.Blocked) Sfx.At("Foe/block", info.HitPoint, 0.75f, info.Weight == AttackWeight.Light ? 1.05f : 0.92f);
    }

    void Update()
    {
        BindSteal();
        if (health == null || health.IsDead || Time.time < nextHeart) return;
        float left = health.Health / Mathf.Max(1f, health.MaxHealth);
        if (left > LowHealth) return;
        nextHeart = Time.time + Mathf.Lerp(0.72f, HeartGap, left / LowHealth); // 적게 남을수록 빨라짐
        Sfx.Play("Body/heart", 0.5f);
    }
}
