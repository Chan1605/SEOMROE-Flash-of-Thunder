using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 낀 장비를 플레이어에게 적용 (연습장 · 산문 숲 · 마을에서 붙임): 모습 · 최대 체력 · 장비 고유 효과와 각성 효과
//  Q 환급은 PlayerSkill, 강림 연장은 PlayerEnchant, 기술 두 칸은 PlayerSteal, 부적 효과는 CharmEffects가 맡음
public class PlayerGear : MonoBehaviour
{
    const float BoltDelay = 0.26f, BoltPosture = 25f; // 흑뢰의 검은 낙뢰
    static readonly float[] BoltRadii = { 3f, 4f, 4f }, BoltDamages = { 40f, 65f, 65f };
    const int WaveCount = 3;
    const float WaveSpread = 26f, WaveRange = 14f, WaveWidth = 5.2f, WaveDamage = 45f, WavePosture = 30f, WaveSpeed = 21f, WaveGap = 0.09f; // 섬광 각성
    const float HawkBoltEvery = 0.8f, HawkBoltDamage = 55f;                 // 매 눈 갓 각성
    const float BurstEvery = 4f, BurstRadius = 4f, BurstDamage = 45f;       // 철갑 도포 각성
    const float HuntRadius = 5f;                                            // 사냥꾼 도포 각성
    const float ReturnEvery = 3f, ReturnDamage = 60f;                       // 벼락맞이 도포 각성
    const float SparkEvery = 1.1f;                                          // 각성한 검에 도는 잔번개

    const float EmberGap = 0.07f, EmberDelay = 0.12f;                       // 등불: 불씨가 차례로 터지는 간격
    const float ShadeEvery = 1.2f, ShadeRadius = 2.9f;                      // 그림자 도포
    static readonly Color ShadeColor = new Color(0.55f, 0.4f, 1f, 0.8f);
    static readonly StealFx.Palette Violet = new StealFx.Palette(new Vector3(3.6f, 2.4f, 6f), new Vector3(0.7f, 0.2f, 2.2f), new Vector4(0.03f, 0.01f, 0.08f, 0.85f), new Color(0.7f, 0.5f, 1f));

    PlayerAfterimage afterimage;
    float shadeAt;
    GearLook look;
    PlayerHealth health;
    PlayerThunder thunder;
    PlayerSkill skill;
    PlayerStats stats;
    PlayerExecution execution;
    PlayerDodge dodge;
    PlayerSteal steal;
    SwordTrail trail;
    PlayerCombat combat;
    PlayerEnchant enchant;
    ThirdPersonCamera followCamera;
    float hawkAt, burstAt, sparkAt, returnAt;
    float shownHealth; // 지금 체력에 이미 반영한 장비 체력

    void Awake()
    {
        health = GetComponent<PlayerHealth>();
        thunder = GetComponent<PlayerThunder>();
        skill = GetComponent<PlayerSkill>();
        stats = GetComponent<PlayerStats>();
        execution = GetComponent<PlayerExecution>();
        dodge = GetComponent<PlayerDodge>();
        steal = GetComponent<PlayerSteal>();
        combat = GetComponent<PlayerCombat>();
        enchant = GetComponent<PlayerEnchant>();
        trail = GetComponentInChildren<SwordTrail>();
        followCamera = FindAnyObjectByType<ThirdPersonCamera>();
        look = new GearLook(GetComponentInChildren<Animator>());
        afterimage = GetComponentInChildren<PlayerAfterimage>();
    }

    void OnEnable()
    {
        Gear.Changed += Apply;
        skill.TargetCut += OnCut;
        skill.CutsLanded += OnCutsLanded;
        dodge.JustDodged += OnJustDodged;
        dodge.Dodged += OnDodged;
        health.Damaged += OnHurt;
        combat.SwingStarted += OnSwing;
        if (steal != null) steal.Used += OnArtUsed;
        execution.Executed += OnExecuted;
        DamageEvents.Dealt += OnDealt;
        Apply(); // 전에 모은 장비를 낀 채로 다시 들어온 경우
    }

    void OnDisable()
    {
        Gear.Changed -= Apply;
        skill.TargetCut -= OnCut;
        skill.CutsLanded -= OnCutsLanded;
        dodge.JustDodged -= OnJustDodged;
        dodge.Dodged -= OnDodged;
        health.Damaged -= OnHurt;
        combat.SwingStarted -= OnSwing;
        if (steal != null) steal.Used -= OnArtUsed;
        execution.Executed -= OnExecuted;
        DamageEvents.Dealt -= OnDealt;
    }

    void Apply()
    {
        look.Reset();
        for (int i = 0; i < Gear.SlotCount; i++)
        {
            Gear.Def d = Gear.Worn((GearSlot)i);
            if (d != null) look.Dress(d, Gear.Level(d.id));
        }
        float now = Gear.Health;
        if (!Mathf.Approximately(now, shownHealth)) health.MaxHealthMoved(now - shownHealth);
        shownHealth = now;
    }

    // ===== 흑뢰: Q로 벤 자리에 검은 낙뢰 =====
    void OnCut(Vector3 at)
    {
        if (Gear.Has(GearEffect.BlackBolt)) StartCoroutine(BlackBolt(at));
    }

    IEnumerator BlackBolt(Vector3 at)
    {
        int level = Gear.Level(GearId.BlackThunder);
        int strikes = level >= Gear.MaxLevel ? 3 : 1; // 각성: 이어서 가까운 다른 적에게 두 번 더
        var struck = new HashSet<EnemySwordsman>();
        yield return new WaitForSecondsRealtime(BoltDelay);
        for (int i = 0; i < strikes; i++)
        {
            while (GamePause.IsPaused) yield return null;
            if (i > 0)
            {
                EnemySwordsman next = Nearest(at, 9f, struck);
                if (next == null) yield break;
                at = next.transform.position;
            }
            ThunderBolt3D.StrikeDark(at + new Vector3(Random.Range(-2f, 2f), 16f, Random.Range(-2f, 2f)), at, 1.5f + 0.4f * level, 3);
            StealFx.Shock(at + Vector3.up * 0.5f, BoltRadii[level], 1f, StealFx.Foe);
            if (followCamera != null) followCamera.Shake(0.16f, 0.2f);
            Blast(at, BoltRadii[level], BoltDamages[level], BoltPosture, struck);
            yield return new WaitForSecondsRealtime(0.13f);
        }
    }

    static EnemySwordsman Nearest(Vector3 at, float range, HashSet<EnemySwordsman> skip)
    {
        EnemySwordsman best = null;
        float near = range * range;
        foreach (EnemySwordsman e in EnemySwordsman.Alive)
        {
            if (e == null || !e.CanBeTargeted || skip.Contains(e)) continue;
            float d = (e.transform.position - at).sqrMagnitude;
            if (d >= near) continue;
            near = d;
            best = e;
        }
        return best;
    }

    // 한 자리 둘레의 적 모두에게 (맞은 적은 struck에 남김)
    void Blast(Vector3 at, float radius, float damage, float posture, HashSet<EnemySwordsman> struck = null)
    {
        var targets = new List<EnemySwordsman>(EnemySwordsman.Alive); // 쓰러지면 목록이 바뀜
        foreach (EnemySwordsman e in targets)
        {
            if (e == null || !e.CanBeTargeted) continue;
            Vector3 gap = e.transform.position - at;
            gap.y = 0f;
            if (gap.sqrMagnitude > radius * radius) continue;
            struck?.Add(e);
            Hit(e, damage, posture, gap.sqrMagnitude > 0.01f ? gap.normalized : transform.forward);
        }
    }

    void Hit(EnemySwordsman e, float damage, float posture, Vector3 direction) => e.ReceiveDamage(stats.Modify(new DamageInfo
    {
        Attacker = gameObject,
        Damage = damage,
        PostureDamage = posture,
        BreakArmor = true,
        Weight = AttackWeight.Skill,
        HitPoint = e.transform.position + Vector3.up,
        Direction = direction,
    }));

    // ===== 섬광 각성: Q가 들어가는 순간 앞으로 검기 세 갈래 =====
    void OnCutsLanded(int kills)
    {
        if (Gear.Has(GearEffect.Embers) && LampEmber.All.Count > 0) StartCoroutine(Detonate());
        if (!Gear.Awake(GearId.FlashBlade)) return;
        Vector3 forward = transform.forward;
        EnemySwordsman target = Nearest(transform.position, WaveRange, new HashSet<EnemySwordsman>());
        if (target != null) forward = Vector3.ProjectOnPlane(target.transform.position - transform.position, Vector3.up).normalized; // 남은 적 쪽으로
        if (forward.sqrMagnitude < 0.01f) forward = transform.forward;
        StartCoroutine(Waves(forward));
    }

    // 베인 섬광이 걷힌 뒤 왼쪽 · 오른쪽 · 가운데 순으로. 번갈아 기울어 X자로 겹쳐 보임
    System.Collections.IEnumerator Waves(Vector3 forward)
    {
        yield return new WaitForSeconds(WaveGap);
        for (int i = 0; i < WaveCount; i++)
        {
            float turn = i == 2 ? 0f : i == 0 ? -WaveSpread : WaveSpread;
            Vector3 way = Quaternion.Euler(0f, turn, 0f) * forward;
            SlashWave.Fire(gameObject, transform.position + Vector3.up * 1.2f + way * 0.8f, way, new Vector2(i % 2 == 0 ? 1f : -1f, i == 2 ? 0.06f : 0.45f), WaveRange, i == 2 ? WaveWidth * 1.25f : WaveWidth, WaveDamage, WavePosture, WaveSpeed, 1f);
            yield return new WaitForSeconds(WaveGap);
        }
    }

    // ===== 등불: 칼로 벤 적에게 불씨, Q에 모두 터짐 =====
    void StickEmber(Vector3 at)
    {
        EnemySwordsman hit = null;
        float near = 1.4f;
        foreach (EnemySwordsman e in EnemySwordsman.Alive) // 피해 숫자가 뜬 자리의 적
        {
            if (e == null || !e.IsAlive || e.IsEcho) continue;
            float d = Vector3.ProjectOnPlane(e.transform.position - at, Vector3.up).magnitude;
            if (d < near) { near = d; hit = e; }
        }
        if (hit != null) LampEmber.Stick(hit, 1, Gear.MaxEmbers);
    }

    IEnumerator Detonate()
    {
        yield return new WaitForSeconds(EmberDelay);
        var all = new List<(Vector3 at, int count)>();
        foreach (LampEmber e in new List<LampEmber>(LampEmber.All))
        {
            all.Add((e.transform.position, e.Count));
            Destroy(e.gameObject);
        }
        all.Sort((a, b) => (a.at - transform.position).sqrMagnitude.CompareTo((b.at - transform.position).sqrMagnitude));
        bool spread = Gear.Awake(GearId.LampBlade);
        foreach ((Vector3 at, int count) in all)
        {
            float radius = 1.7f + 0.22f * count;
            Vector3 mid = at + Vector3.up * 1.1f;
            StealFx.Clash(mid, 0.9f + 0.2f * count, 0.35f, StealFx.Gold);
            StealFx.Shock(at + Vector3.up * 0.5f, radius, 0.6f + 0.08f * count, StealFx.Gold);
            StealFx.Spray(mid, Vector3.up, 10 + 5 * count, 6f, StealFx.Gold, 0.08f, 0.7f);
            Darkness.Flash(at, 0.9f);
            AudioClip clip = Resources.Load<AudioClip>("Audio/Boss/boss_thunder_0" + Random.Range(1, 4));
            if (clip != null) AudioSource.PlayClipAtPoint(clip, at, 0.35f * AudioOptions.SfxVolume);
            if (followCamera != null) followCamera.Shake(0.05f + 0.02f * count, 0.16f);
            var burnt = new HashSet<EnemySwordsman>();
            Blast(at, radius, Gear.EmberDamage * count, 8f * count, burnt);
            if (spread) foreach (EnemySwordsman e in burnt) if (e != null && e.IsAlive && !e.IsEcho) LampEmber.Stick(e, 2, Gear.MaxEmbers);
            yield return new WaitForSeconds(EmberGap);
        }
    }

    // ===== 그림자 도포: 피한 자리에 남은 그림자가 벰 =====
    void OnDodged(Vector3 direction)
    {
        if (!Gear.Has(GearEffect.ShadeStep) || Time.time < shadeAt) return;
        shadeAt = Time.time + ShadeEvery;
        StartCoroutine(ShadeCut(transform.position, transform.forward, 0f));
    }

    IEnumerator ShadeCut(Vector3 at, Vector3 forward, float wait)
    {
        if (afterimage != null) afterimage.Spawn(ShadeColor);
        ShadeFx.Puff(at, 0.35f);
        yield return new WaitForSeconds(Gear.ShadeDelay + wait);
        StealFx.Swing(at + Vector3.up * 1.05f, forward, Random.Range(-18f, 18f), ShadeRadius, 0.32f, Violet);
        StealFx.Swing(at + Vector3.up * 1.05f, -forward, Random.Range(-18f, 18f), ShadeRadius, 0.32f, Violet);
        AudioClip clip = Resources.Load<AudioClip>("Audio/Boss/boss_leap_jump");
        if (clip != null) AudioSource.PlayClipAtPoint(clip, at, 0.4f * AudioOptions.SfxVolume);
        var cut = new HashSet<EnemySwordsman>();
        Blast(at, ShadeRadius, Gear.ShadeDamage, 14f, cut);
        foreach (EnemySwordsman e in cut) if (e != null) StealFx.Cut(e.transform.position + Vector3.up * 1.2f, Vector3.Cross(Vector3.up, e.transform.position - at), 2.4f, Violet);
    }

    // ===== 뇌운갓 · 도둑까마귀 각성: 뇌기 한 칸 =====
    void OnJustDodged()
    {
        if (Gear.Awake(GearId.StormHat)) Charge(1f, GearId.StormHat);
        if (!Gear.Awake(GearId.ShadeRobe)) return;
        for (int i = 0; i < 3; i++) // 둘레 세 곳으로 흩어짐
        {
            Vector3 way = Quaternion.Euler(0f, 120f * i + 60f, 0f) * transform.forward;
            StartCoroutine(ShadeCut(transform.position + way * 2.3f, way, 0.09f * (i + 1)));
        }
    }
    void OnArtUsed(StolenArt art) { if (Gear.Awake(GearId.Raven)) Charge(1f, GearId.Raven); }

    void Charge(float bars, GearId from)
    {
        thunder.Add(bars);
        DamageEvents.RaiseLabel(transform.position + Vector3.up * 2.4f, $"뇌기 +{bars:0.#}", Gear.Get(from).color);
    }

    // ===== 섬전 부적: 묵직한 타마다 번개 검기 =====
    void OnSwing(AttackData attack)
    {
        if (attack == null || attack.Bite <= 0f || !Gear.Has(GearEffect.SlashWave)) return;
        enchant.QueueWave(Gear.WaveRange, Gear.WaveDamage, Gear.Awake(GearId.WaveCharm) ? 3 : 1);
    }

    // ===== 벼락맞이 도포: 맞을 때마다 뇌기, 각성하면 되돌아가는 벼락 =====
    void Ward(DamageInfo info)
    {
        if (!Gear.Has(GearEffect.StormWard) || health.IsDead) return;
        Charge(Gear.HurtGauge(info.Lightning), GearId.StormRobe);
        if (!Gear.Awake(GearId.StormRobe) || Time.time < returnAt) return;
        EnemySwordsman e = info.Attacker != null ? info.Attacker.GetComponentInParent<EnemySwordsman>() : null;
        if (e == null) e = Nearest(transform.position, 9f, new HashSet<EnemySwordsman>()); // 벼락에 맞았으면 가까운 적에게
        if (e == null || !e.CanBeTargeted) return;
        returnAt = Time.time + ReturnEvery;
        Vector3 p = e.transform.position;
        ThunderBolt3D.Strike(p + Vector3.up * 16f, p, 1.2f, 3);
        StealFx.Shock(p + Vector3.up * 0.4f, 2.4f, 0.7f, Gear.Thunder);
        Hit(e, ReturnDamage, 35f, -transform.forward);
    }

    // ===== 철갑 도포 각성: 맞는 순간 터지는 번개 =====
    void OnHurt(DamageInfo info)
    {
        Ward(info);
        if (!Gear.Awake(GearId.IronRobe) || Time.time < burstAt || health.IsDead) return;
        burstAt = Time.time + BurstEvery;
        StealFx.Shock(transform.position + Vector3.up * 0.5f, BurstRadius, 1f, Gear.Thunder);
        StealFx.Clash(transform.position + Vector3.up * 1.1f, 1.4f, 0.35f, Gear.Thunder);
        Blast(transform.position, BurstRadius, BurstDamage, 40f);
    }

    // 각성한 검은 가만히 있어도 칼을 따라 잔번개가 돎
    void LateUpdate()
    {
        Gear.Def sword = Gear.Worn(GearSlot.Sword);
        if (sword == null || trail == null || Time.time < sparkAt || Gear.Level(sword.id) < Gear.MaxLevel || GamePause.IsPaused) return;
        sparkAt = Time.time + SparkEvery * Random.Range(0.4f, 1.4f);
        Vector3 along = (trail.Tip - trail.Hilt) * Random.Range(0.35f, 0.6f);
        Vector3 from = trail.Hilt + (trail.Tip - trail.Hilt) * Random.Range(0f, 0.4f);
        StealFx.Bolt(from, from + along + Random.insideUnitSphere * 0.12f, 0.05f, 1, 0.16f, Gear.Thunder);
    }

    // ===== 매 눈 갓: 칼로 낸 치명타마다 뇌기 =====
    void OnDealt(Vector3 at, DamageInfo info)
    {
        if (info.Attacker == gameObject && Gear.Has(GearEffect.Embers) && (info.Weight == AttackWeight.Light || info.Weight == AttackWeight.Heavy)) StickEmber(at);
        if (!info.Critical || info.Attacker != gameObject || info.Weight != AttackWeight.Light && info.Weight != AttackWeight.Heavy) return;
        if (!Gear.Has(GearEffect.CritThunder)) return;
        thunder.Add(Gear.CritGauge);
        if (!Gear.Awake(GearId.HawkHat) || Time.time < hawkAt) return;
        EnemySwordsman e = Nearest(at, 3f, new HashSet<EnemySwordsman>());
        if (e == null) return;
        hawkAt = Time.time + HawkBoltEvery;
        StartCoroutine(HawkBolt(e));
    }

    IEnumerator HawkBolt(EnemySwordsman e)
    {
        yield return new WaitForSeconds(0.12f);
        if (e == null || !e.CanBeTargeted) yield break;
        Vector3 p = e.transform.position;
        ThunderBolt3D.Strike(p + Vector3.up * 14f, p, 0.9f, 2);
        Hit(e, HawkBoltDamage, 25f, transform.forward);
    }

    // ===== 사냥꾼 도포: 처형하면 회복 =====
    void OnExecuted(EnemySwordsman victim)
    {
        if (!Gear.Has(GearEffect.ExecuteHeal)) return;
        float heal = health.MaxHealth * Gear.ExecuteHealRatio;
        health.Heal(heal);
        DamageEvents.RaiseLabel(transform.position + Vector3.up * 2.4f, $"체력 +{heal:0}", Gear.Get(GearId.HunterRobe).color);
        if (!Gear.Awake(GearId.HunterRobe)) return;
        thunder.Add(2f);
        StealFx.Shock(transform.position + Vector3.up * 0.5f, HuntRadius, 0.9f, Gear.Thunder);
        Blast(transform.position, HuntRadius, 20f, 35f);
    }
}
