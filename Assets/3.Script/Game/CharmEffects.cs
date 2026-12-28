using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 부적 효과. 플레이어(PlayerSkill이 있는 오브젝트)에 실행 중 자동으로 붙음
// 기존 컴포넌트의 이벤트만 듣고, 피해는 IDamageable로 넣음 → 전투 코드는 그대로
// 부적 효과는 모두 금빛 번개 + 금빛 글자 + 왼쪽 목록 번쩍임으로 구분 (기존 푸른 번개와 섞이지 않게)
public class CharmEffects : MonoBehaviour
{
    // [변경] 단계마다 달라지는 수치는 Charms의 표에 있음 (설명 문구와 같은 값을 쓰게)
    [Header("뇌전 전이")]
    [SerializeField] float spreadRange = 8f;
    [SerializeField] float spreadPosture = 30f;
    [SerializeField] float spreadInterval = 0.07f;

    [Header("일점 필살")]
    [SerializeField] float singleMarkShake = 0.45f;

    [Header("반격 낙뢰")]
    [SerializeField] float parryBoltPosture = 60f;

    [Header("잔영 낙뢰")]
    [SerializeField] float dodgeRange = 10f;
    [SerializeField] float dodgeInterval = 0.07f;

    [Header("과부하")]
    [SerializeField] float overloadRefund = 1f;
    [SerializeField] float overloadRadius = 6f;

    [Header("공통 연출")]
    [SerializeField] float thunderVolume = 0.55f;

    static readonly Color LabelColor = new Color(1f, 0.85f, 0.4f);
    static AudioClip[] thunderClips;

    PlayerSkill skill;
    PlayerParry parry;
    PlayerKanpa kanpa;
    PlayerDodge dodge;
    PlayerEnchant enchant;
    PlayerThunder thunder;
    PlayerUltimate ultimate;
    PlayerStats stats;
    ThirdPersonCamera followCamera;
    float stored;
    int ultimateTier; // 지금 쓴 궁극기 칸 수 (과부하 환급 판단용)
    static float dodgedAt = -99f; // 마지막 저스트 회피 (조합 '잔영 일섬')

    // [변경] 일점 필살 피해 배율 (PlayerSkill이 읽음)
    public static float MarkDamageScale => Charms.MarkDamage * (MarkEmpowered ? Charms.EmpoweredMarkScale : 1f);
    static bool MarkEmpowered => Charms.HasDuo(DuoId.EmpoweredMark) && Time.unscaledTime - dodgedAt <= Charms.EmpoweredMarkTime;

    // ===== 자동 부착 =====
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Attach();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Attach();

    static void Attach()
    {
        PlayerSkill found = FindAnyObjectByType<PlayerSkill>();
        if (found != null && found.GetComponent<CharmEffects>() == null) found.gameObject.AddComponent<CharmEffects>();
    }

    void Awake()
    {
        dodgedAt = -99f;
        skill = GetComponent<PlayerSkill>();
        parry = GetComponentInChildren<PlayerParry>();
        kanpa = GetComponentInChildren<PlayerKanpa>();
        dodge = GetComponentInChildren<PlayerDodge>();
        enchant = GetComponentInChildren<PlayerEnchant>();
        thunder = GetComponentInChildren<PlayerThunder>();
        ultimate = GetComponentInChildren<PlayerUltimate>();
        stats = GetComponentInChildren<PlayerStats>();
        followCamera = FindAnyObjectByType<ThirdPersonCamera>();
        if (GetComponent<CharmHud>() == null) gameObject.AddComponent<CharmHud>();
        if (thunderClips == null)
            thunderClips = new[] { Resources.Load<AudioClip>("Audio/Weather/thunder_01"), Resources.Load<AudioClip>("Audio/Weather/thunder_02"), Resources.Load<AudioClip>("Audio/Weather/thunder_03") };
    }

    void OnEnable()
    {
        if (skill != null) { skill.TargetCut += OnTargetCut; skill.MarkCut += OnMarkCut; }
        if (parry != null) parry.Parried += OnCountered;
        if (kanpa != null) kanpa.Countered += OnCountered;
        if (dodge != null) dodge.JustDodged += OnJustDodged;
        if (enchant != null) { enchant.Started += OnEnchantStarted; enchant.Ended += OnEnchantEnded; }
        if (ultimate != null) { ultimate.Started += OnUltimateStarted; ultimate.Finished += OnUltimateFinished; }
        DamageEvents.Dealt += OnDealt;
        EnemySwordsman.AnyKilled += OnKilled;
    }

    void OnDisable()
    {
        if (skill != null) { skill.TargetCut -= OnTargetCut; skill.MarkCut -= OnMarkCut; }
        if (parry != null) parry.Parried -= OnCountered;
        if (kanpa != null) kanpa.Countered -= OnCountered;
        if (dodge != null) dodge.JustDodged -= OnJustDodged;
        if (enchant != null) { enchant.Started -= OnEnchantStarted; enchant.Ended -= OnEnchantEnded; }
        if (ultimate != null) { ultimate.Started -= OnUltimateStarted; ultimate.Finished -= OnUltimateFinished; }
        DamageEvents.Dealt -= OnDealt;
        EnemySwordsman.AnyKilled -= OnKilled;
    }

    // ===== 섬뢰일도 =====
    void OnTargetCut(Vector3 cutPosition)
    {
        if (Charms.Has(CharmId.ChainSpread)) StartCoroutine(Spread(cutPosition, null, Charms.SpreadHops, CharmId.ChainSpread, "전이"));
    }

    void OnMarkCut(Vector3 cutPosition) // 표식한 그 한 명 (경로에서 스친 적은 제외)
    {
        if (!Charms.Has(CharmId.SingleMark)) return;
        Sky(cutPosition, 1.8f, 3);
        Shake(singleMarkShake);
        Thunder(cutPosition, 1f);
        DamageEvents.RaiseLabel(cutPosition + Vector3.up * 2.6f, MarkEmpowered ? "잔영 필살" : "필살", LabelColor);
        CharmHud.Pulse(CharmId.SingleMark);
        if (MarkEmpowered) CharmHud.PulseDuo(DuoId.EmpoweredMark);
    }

    // 핵심: 한 적에서 다음 적으로 번개가 차례로 튐 (이미 맞은 적은 건너뜀)
    IEnumerator Spread(Vector3 from, EnemySwordsman origin, int hops, CharmId source, string label)
    {
        var hit = new HashSet<EnemySwordsman>();
        if (origin != null) hit.Add(origin);
        bool pulsed = false;
        float damage = Charms.SpreadDamage;
        for (int i = 0; i < hops; i++)
        {
            EnemySwordsman next = Nearest(from, spreadRange, 0.8f, hit);
            if (next == null) yield break;
            hit.Add(next);
            Vector3 to = next.transform.position;
            ThunderBolt3D.StrikeGold(from + Vector3.up * 1.2f, to + Vector3.up * 1.1f, 1.1f, 2);
            Zap(next, damage, spreadPosture, true, false);
            Label(next, label);
            if (!pulsed) { CharmHud.Pulse(source); pulsed = true; }
            from = to;
            yield return new WaitForSecondsRealtime(spreadInterval);
        }
    }

    // ===== 방어 =====
    void OnCountered(GameObject attacker)
    {
        if (!Charms.Has(CharmId.ParryBolt) || attacker == null) return;
        EnemySwordsman enemy = attacker.GetComponentInParent<EnemySwordsman>(); // 보스 검기 패링이면 없음
        if (enemy == null || !enemy.CanBeTargeted) return;

        Vector3 p = enemy.transform.position;
        Sky(p, 1.6f, 3);
        float radius = Charms.BoltRadius, splash = Charms.BoltSplash;
        StealFx.Shock(p, radius, 1f, StealFx.Gold);
        Thunder(p, 1f);
        Shake(0.3f);
        Zap(enemy, Charms.BoltDamage, parryBoltPosture, true, false);
        Label(enemy, "반격 낙뢰");
        foreach (EnemySwordsman e in NearestList(p, radius, 99, enemy)) Zap(e, splash, splash, true, false);
        CharmHud.Pulse(CharmId.ParryBolt);

        // 반격 낙뢰 + 뇌전 전이 → 받아친 적에서 주변으로 이어짐
        if (Charms.HasDuo(DuoId.ParrySpread))
        {
            StartCoroutine(Spread(p, enemy, Charms.ParrySpreadHops, CharmId.ChainSpread, "연환 뇌격"));
            CharmHud.PulseDuo(DuoId.ParrySpread);
        }
        // [변경] 반격 낙뢰 + 천둥 공명 → 받아칠 때마다 궁극기 게이지
        if (Charms.HasDuo(DuoId.Judgement) && ultimate != null)
        {
            ultimate.AddGauge(Charms.JudgementGain);
            CharmHud.PulseDuo(DuoId.Judgement);
        }
    }

    void OnJustDodged()
    {
        dodgedAt = Time.unscaledTime;
        if (Charms.Has(CharmId.DodgeStorm)) StartCoroutine(DodgeStorm());
    }

    IEnumerator DodgeStorm()
    {
        float dodgeDamage = Charms.StormDamage;
        List<EnemySwordsman> targets = NearestList(transform.position, dodgeRange, Charms.StormCount, null);
        if (targets.Count == 0) yield break;
        CharmHud.Pulse(CharmId.DodgeStorm);
        Thunder(transform.position, 0.8f);
        foreach (EnemySwordsman e in targets)
        {
            if (e == null || !e.CanBeTargeted) continue;
            Sky(e.transform.position, 1.2f, 2);
            Zap(e, dodgeDamage, dodgeDamage * 0.6f, true, false);
            Label(e, "잔영");
            yield return new WaitForSecondsRealtime(dodgeInterval); // 회피 슬로 중에도 일정한 박자
        }
    }

    // ===== 강림 =====
    void OnEnchantStarted() => stored = 0f;

    void OnDealt(Vector3 position, DamageInfo info)
    {
        if (!Charms.Has(CharmId.StoredCharge) || enchant == null || !enchant.IsActive) return;
        if (info.Attacker == gameObject) stored += info.Damage;
    }

    void OnEnchantEnded()
    {
        if (!Charms.Has(CharmId.StoredCharge) || stored <= 0f) return;
        float damage = Mathf.Round(Mathf.Min(stored * Charms.StoredRatio, Charms.StoredCap));
        float storedRadius = Charms.StoredRadius;
        stored = 0f;

        // 모아 둔 피해를 둘레 낙뢰 + 금빛 중심으로 한 번에
        Vector3 center = transform.position;
        StealFx.Shock(center, storedRadius, 1.3f, StealFx.Gold);
        Sky(center, 2.2f, 4);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            Sky(center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * storedRadius * 0.85f, 1f, 1);
        }
        Thunder(center, 1f);
        Shake(0.55f);
        DamageEvents.RaiseLabel(center + Vector3.up * 2.8f, "뇌정 방출 " + Mathf.RoundToInt(damage), LabelColor);
        List<EnemySwordsman> targets = NearestList(center, storedRadius, 99, null);
        foreach (EnemySwordsman e in targets) Zap(e, damage, damage * 0.4f, true, true, true); // [변경] 모은 값은 이미 실제로 들어간 피해
        CharmHud.Pulse(CharmId.StoredCharge);

        // [변경] 뇌정 축적 + 과부하 → 맞은 적만큼 궁극기 게이지
        if (Charms.HasDuo(DuoId.ChargeCycle) && ultimate != null && targets.Count > 0)
        {
            ultimate.AddGauge(Mathf.Min(targets.Count * Charms.ChargeCycleGain, Charms.ChargeCycleMax));
            CharmHud.PulseDuo(DuoId.ChargeCycle);
        }
    }

    void OnKilled(EnemySwordsman enemy)
    {
        if (Charms.Has(CharmId.Recharge) && enchant != null && enchant.IsActive && thunder != null)
        {
            thunder.Add(Charms.RechargeAmount);
            if (enemy != null) DamageEvents.RaiseLabel(enemy.transform.position + Vector3.up * 2.4f, $"뇌기 +{Charms.RechargeAmount:0.#}", LabelColor);
            CharmHud.Pulse(CharmId.Recharge);

            // [변경] 환뢰 + 뇌전 전이 → 쓰러진 적에게서 번개가 번짐 (그 번개로 쓰러뜨려도 또 번짐)
            if (enemy != null && Charms.HasDuo(DuoId.AvatarChain))
            {
                StartCoroutine(Spread(enemy.transform.position, enemy, Charms.AvatarChainHops, CharmId.ChainSpread, "번짐"));
                CharmHud.PulseDuo(DuoId.AvatarChain);
            }
        }
        if (Charms.Has(CharmId.Resonance) && ultimate != null)
        {
            ultimate.AddGauge(Charms.ResonanceGain);
            CharmHud.Pulse(CharmId.Resonance);
        }
    }

    // ===== 궁극기 =====
    void OnUltimateStarted(int tier) => ultimateTier = tier;

    void OnUltimateFinished()
    {
        if (!Charms.Has(CharmId.Overload)) return;
        if (thunder != null) thunder.Add(99f);
        if (ultimate != null && ultimateTier > overloadRefund) ultimate.AddGauge(overloadRefund); // 쓴 칸이 환급보다 많을 때만 → 1칸 궁극기 무한 반복 방지
        Sky(transform.position, 1.4f, 2);
        DamageEvents.RaiseLabel(transform.position + Vector3.up * 2.4f, "과부하", LabelColor);
        CharmHud.Pulse(CharmId.Overload);

        // [변경] Ⅱ단계부터: 끝나는 순간 주변 낙뢰
        float burst = Charms.OverloadBurst;
        if (burst <= 0f) return;
        StealFx.Shock(transform.position, overloadRadius, 1f, StealFx.Gold);
        Thunder(transform.position, 0.9f);
        Shake(0.35f);
        foreach (EnemySwordsman e in NearestList(transform.position, overloadRadius, 99, null))
        {
            Sky(e.transform.position, 1.2f, 2);
            Zap(e, burst, burst * 0.4f, true, false);
        }
    }

    // ===== 도우미 =====
    // final: 이미 배율이 반영된 피해라 공격력 · 치명타를 다시 곱하지 않음
    void Zap(EnemySwordsman target, float damage, float posture, bool breakArmor, bool knockDown, bool final = false)
    {
        if (target == null || !target.CanBeTargeted) return;
        Vector3 p = target.transform.position;
        var info = new DamageInfo
        {
            Attacker = gameObject,
            Damage = damage,
            PostureDamage = posture,
            Parryable = false,
            BreakArmor = breakArmor,
            KnockDown = knockDown,
            FinalDamage = final,
            Weight = AttackWeight.Skill,
            HitPoint = p + Vector3.up,
            Direction = (p - transform.position).normalized,
        };
        if (stats != null && !final) info = stats.Modify(info);
        target.ReceiveDamage(info);
    }

    static void Sky(Vector3 ground, float thickness, int branches)
    {
        Vector3 sky = ground + new Vector3(Random.Range(-2.5f, 2.5f), 16f, Random.Range(-2.5f, 2.5f));
        ThunderBolt3D.StrikeGold(sky, ground, thickness, branches);
    }

    void Thunder(Vector3 position, float scale)
    {
        if (thunderClips == null || thunderClips.Length == 0) return;
        AudioClip clip = thunderClips[Random.Range(0, thunderClips.Length)];
        if (clip != null) AudioSource.PlayClipAtPoint(clip, position, thunderVolume * scale * AudioOptions.SfxVolume);
    }

    void Shake(float amount)
    {
        if (followCamera != null) followCamera.Shake(amount, 0.22f);
    }

    static void Label(EnemySwordsman target, string text)
    {
        DamageEvents.RaiseLabel(target.transform.position + Vector3.up * 2.3f, text, LabelColor);
    }

    static EnemySwordsman Nearest(Vector3 from, float range, float minDistance, HashSet<EnemySwordsman> skip)
    {
        EnemySwordsman best = null;
        float bestSqr = range * range;
        float minSqr = minDistance * minDistance;
        foreach (EnemySwordsman e in EnemySwordsman.Alive)
        {
            if (e == null || !e.CanBeTargeted || (skip != null && skip.Contains(e))) continue;
            float sqr = (e.transform.position - from).sqrMagnitude;
            if (sqr < minSqr || sqr > bestSqr) continue; // 방금 벤 적 자신은 제외
            best = e;
            bestSqr = sqr;
        }
        return best;
    }

    static List<EnemySwordsman> NearestList(Vector3 from, float range, int count, EnemySwordsman exclude)
    {
        var list = new List<EnemySwordsman>();
        foreach (EnemySwordsman e in EnemySwordsman.Alive)
            if (e != null && e != exclude && e.CanBeTargeted && (e.transform.position - from).sqrMagnitude <= range * range) list.Add(e);
        list.Sort((a, b) => (a.transform.position - from).sqrMagnitude.CompareTo((b.transform.position - from).sqrMagnitude));
        if (list.Count > count) list.RemoveRange(count, list.Count - count);
        return list;
    }
}
