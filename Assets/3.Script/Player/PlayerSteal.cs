using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// 기술 강탈: 본편(탐색 지역 · 시련의 터) 플레이어에 실행 중 자동으로 붙음. 연습장은 StealArena가 도전 중에만 켬
//  처형(F)한 적의 기술을 빼앗아 E로 씀. 본편은 한 번 빼앗으면 영구히 익히고, 무엇을 끼울지는 화톳불에서 고름 (Arts)
//  연습장 도전은 예전대로: 한 번에 하나만 → 다른 적을 처형하면 바뀜, 쓰러지면 잃음
//  돌진 베기: 앞의 무리를 꿰뚫으며 날려 버리고 끝에서 내려찍음 (돌격병과 같은 내려베기 동작)
//  검기: 넓은 검은 불꽃 참격이 무리를 뚫고 지나감 (StealWave)
//  이펙트는 StealFx (검은 몸 + 붉게 타들어 가는 가장자리). R 각성의 푸른 · 금빛 검기와 색으로 구분
//  강화(ArtUpgrades): 비급으로 키우면 기술의 모양이 바뀜. 많이 자란 기술일수록 앞날이 금빛으로 달아오름
//  철벽: 잠깐 버티며 맞는 공격을 피해 없이 받아 내고, 받아 낸 만큼 크게 터뜨림 (4번 받으면 바로 · E를 다시 누르면 일찍)
//  도둑까마귀(Gear)를 들면 두 칸: E · T
//  누구든 처형하면 바로 다시 쓸 수 있음 → 기술로 쓸고, 처형으로 되살려 또 쓸어 냄 (연습장 도전은 재사용이 짧고 적을 벨 때마다 더 빨라짐)
//  쫓는 화살 · 그림자 베기 · 낙뢰 부름은 PlayerSteal.Arts
public partial class PlayerSteal : MonoBehaviour
{
    static readonly int LocomotionHash = Animator.StringToHash("Locomotion");
    static readonly int RushHash = Animator.StringToHash("Skill_Release");
    static readonly int SmashHash = Animator.StringToHash("Charge_Release");
    static readonly int WaveHash = Animator.StringToHash("Wave_05_4");
    static readonly int BraceHash = Animator.StringToHash("Skill_Stance");
    static readonly int BlastHash = Animator.StringToHash("Kanpa_Smash");
    static readonly Color ArtColor = new Color(1f, 0.35f, 0.25f);
    static readonly Color GhostColor = new Color(0.85f, 0.06f, 0.05f, 0.26f); // 잔상도 붉게 (평소는 푸른빛)

    const float InputBuffer = 0.25f;
    const float CarriedCooldown = 2f; // 본편 재사용 시간 배율. 기술만으로 구역을 쓸지 않고, 처형해서 되살려 쓰게
    const float KillRefund = 0.5f;   // 적 하나를 벨 때 줄어드는 재사용 시간
    const float AimAngle = 40f, AimRange = 13f;

    // 돌진 베기
    const float RushDistance = 10f, RushTime = 0.32f, RushRadius = 1.6f, RushDamage = 62f, RushLaunch = 1.3f;
    const float SmashAt = 0.1f, SmashRadius = 3.6f, SmashDamage = 62f, SmashRecovery = 0.4f, RushCooldown = 4.5f;
    // 검기
    const float WaveAt = 0.1f, WaveRecovery = 0.42f, WaveRange = 20f, WaveWidth = 8.5f, WaveDamage = 62f, WaveCooldown = 3.5f;

    // 철벽: 하나도 못 받아 내면 약하고, 한 번만 받아 내도 검병이 쓰러짐
    const float BraceTime = 1.7f, GuardCooldown = 5f, BlastAt = 0.08f, BlastRecovery = 0.42f;
    const float BlastDamage = 45f, BlastPerHit = 18f, BlastRadius = 4.2f, RadiusPerHit = 0.4f, BlastLaunch = 1.2f; // 네 번 다 받아도 정예는 버팀
    const int MaxAbsorb = 4;

    enum Phase { None, Rush, Smash, Wave, Brace, Blast, Volley, Blink, Storm, Thunder }
    // 연속 돌진: 첫 돌진이 끝난 뒤 이 시간 안에 다시 누르면 이어짐
    const float ChainWindow = 1.2f, TrailDelay = 0.28f, TrailStep = 2.4f, TrailStagger = 0.05f;

    // 기술 칸: 평소엔 첫 칸(E)만, 도둑까마귀를 들면 둘째 칸(T)까지
    class Slot
    {
        public StolenArt art;
        public float readyAt, cooldown = 1f, takenAt;
    }
    readonly Slot[] slots = { new Slot(), new Slot(), new Slot() }; // 셋째 칸(X)은 흑뢰에게서 빼앗은 기술 전용 (BlackPower)
    public const int PowerSlot = 2;
    Slot cur, pressed; // 지금 쓰는 칸 · 마지막에 누른 칸

    Phase phase;
    int chainLeft; // 돌진 베기는 한 칸에만 있으므로 하나로 충분
    float chainUntil = -1f;
    StealFx.Palette look = StealFx.Red;
    float power = 1f, timer, lastPress = -9f;
    bool struck, releasePressed;
    Vector3 from, to, direction;
    int hitCount, absorbed;
    bool bolting; // 지금 때리는 것이 벼락인지 (낙뢰 부름)

    Animator animator;
    CharacterController controller;
    PlayerCombat combat;
    PlayerLocomotion locomotion;
    PlayerDodge dodge;
    PlayerParry parry;
    PlayerSkill skill;
    PlayerHealth health;
    PlayerExecution execution;
    PlayerChargeAttack charge;
    PlayerLockOn lockOn;
    PlayerStats stats;
    PlayerAfterimage afterimage;
    ThirdPersonCamera followCamera;
    StealDome dome;

    readonly Collider[] buffer = new Collider[64];
    readonly HashSet<IDamageable> hits = new HashSet<IDamageable>();

    // ===== 자동 부착 =====
    static readonly string[] Scenes = { SceneTransition.TrialScene, ForestMap.SceneName, GorgeMap.SceneName, TempleMap.SceneName, AltarMap.SceneName };
    static PlayerSteal current;
    static int keyHeldFrame = -9;
    bool carried;      // 본편: 익힌 기술(Arts)을 끼우고 씀
    bool trialSwapped; // 시련에서 다른 기술의 카드를 골라 바꿔 듦 → 시련이 끝나면 원래대로

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Attach(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Attach(scene);

    static void Attach(Scene scene)
    {
        if (Array.IndexOf(Scenes, scene.name) < 0) return;
        PlayerSkill found = FindAnyObjectByType<PlayerSkill>();
        if (found == null || found.GetComponent<PlayerSteal>() != null) return;
        var steal = found.gameObject.AddComponent<PlayerSteal>();
        steal.carried = true;
        steal.Sync();
    }

    // 화톳불에서 끼운 대로 칸을 맞춤
    void Sync()
    {
        if (!carried || trialSwapped) return;
        Fit(slots[0], Arts.First);
        Fit(slots[1], SlotCount > 1 ? Arts.Second : StolenArt.None);
    }

    void Fit(Slot slot, StolenArt art)
    {
        if (slot.art == art) return;
        if (IsActive && cur == slot) End(true);
        slot.art = art;
        slot.readyAt = 0f;
        chainLeft = 0;
    }

    void OnUpgradesChanged()
    {
        if (!trialSwapped || ArtUpgrades.InTrial) return;
        trialSwapped = false;
        Sync();
    }

    public bool Carried => carried;
    public static bool Holds(StolenArt art) => current != null && art != StolenArt.None && (current.Art == art || current.SlotCount > 1 && current.slots[1].art == art);
    public static bool TwoSlots => Gear.Has(GearEffect.TwoArts);

    // 화톳불 · 뇌문처럼 E를 쓰는 것 가까이에서 매 프레임 호출 → 그동안 기술은 나가지 않음
    public static void HoldKey() => keyHeldFrame = Time.frameCount;
    public static bool HasArt => current != null && current.enabled && current.Art != StolenArt.None;

    // 강화 카드를 고른 직후 (ArtPicker): 바로 써 볼 수 있게 되살리고, 들지 않은 기술이면 E로 바꿔 듦
    public static void Grown(StolenArt art)
    {
        if (current == null || !current.enabled) return;
        if (!Holds(art))
        {
            current.trialSwapped = current.carried;
            current.chainLeft = 0;
            current.Art = art;
        }
        foreach (Slot s in current.slots) if (s.art == art) s.readyAt = 0f;
        current.look = StealFx.Heated(ArtUpgrades.Heat(art));
        StealFx.Shock(current.transform.position, 3f, 0.8f, current.look);
        current.Stolen?.Invoke(art); // 화면의 기술 칸이 한 번 튐
    }

    public const int MaxSlots = 3;
    public int SlotCount => Gear.Has(GearEffect.TwoArts) ? 2 : 1; // 처형으로 채우는 칸
    public StolenArt Art { get => slots[0].art; private set => slots[0].art = value; }
    public StolenArt ArtIn(int slot) => slots[slot].art;
    public bool IsActive => phase != Phase.None;
    public float Cooldown01(int slot) => Mathf.Clamp01((slots[slot].readyAt - Time.time) / slots[slot].cooldown);
    public int Absorbed => absorbed;
    public bool ChainReady(int slot) => ChainReady(slots[slot]);
    bool ChainReady(Slot s) => s.art == StolenArt.Charge && chainLeft > 0 && Time.time < chainUntil; // 연속 돌진을 이어 쓸 수 있음
    public int Steals { get; private set; }
    public event Action<StolenArt> Stolen;
    public event Action<StolenArt> Used; // 기술을 새로 씀 (이어지는 돌진은 빼고)

    public static string Name(StolenArt art) => art == StolenArt.Charge ? "돌진 베기" : art == StolenArt.Wave ? "검기" : art == StolenArt.Guard ? "철벽"
        : art == StolenArt.Arrow ? "쫓는 화살" : art == StolenArt.Blink ? "그림자 베기" : art == StolenArt.Storm ? "낙뢰 부름" : art == StolenArt.Thunder ? "뇌광 연참" : "";
    public static float StoryCooldown(StolenArt art) => BaseCooldown(art) * CarriedCooldown * Gear.ArtCooldown; // 화톳불 화면
    static float BaseCooldown(StolenArt art) => art == StolenArt.Charge ? RushCooldown : art == StolenArt.Wave ? WaveCooldown : art == StolenArt.Guard ? GuardCooldown
        : art == StolenArt.Arrow ? VolleyCooldown : art == StolenArt.Blink ? BlinkCooldown : art == StolenArt.Thunder ? ThunderCooldown : StormCooldown;

    void Awake()
    {
        cur = pressed = slots[0];
        animator = GetComponentInChildren<Animator>();
        controller = GetComponent<CharacterController>();
        combat = GetComponent<PlayerCombat>();
        locomotion = GetComponent<PlayerLocomotion>();
        dodge = GetComponent<PlayerDodge>();
        parry = GetComponent<PlayerParry>();
        skill = GetComponent<PlayerSkill>();
        health = GetComponent<PlayerHealth>();
        execution = GetComponent<PlayerExecution>();
        charge = GetComponent<PlayerChargeAttack>();
        lockOn = GetComponent<PlayerLockOn>();
        stats = GetComponent<PlayerStats>();
        afterimage = GetComponent<PlayerAfterimage>();
        followCamera = FindAnyObjectByType<ThirdPersonCamera>();
        if (GetComponent<StealHud>() == null) gameObject.AddComponent<StealHud>();
        StealFx.Ensure(); // 처음 쓸 때 끊기지 않게 미리 만듦
    }

    void OnEnable()
    {
        current = this;
        PlayerHealth.AnyDied += OnDied;
        health.Absorb = OnAbsorb;
        execution.Executed += OnExecuted;
        EnemySwordsman.AnyKilled += OnKilled;
        Gear.Changed += OnGearChanged;
        Arts.Changed += Sync;
        ArtUpgrades.Changed += OnUpgradesChanged;
        Sync();
    }

    void OnDisable()
    {
        if (current == this) current = null;
        PlayerHealth.AnyDied -= OnDied;
        health.Absorb = null;
        execution.Executed -= OnExecuted;
        EnemySwordsman.AnyKilled -= OnKilled;
        Gear.Changed -= OnGearChanged;
        Arts.Changed -= Sync;
        ArtUpgrades.Changed -= OnUpgradesChanged;
        trialSwapped = false;
        if (IsActive) End(true);
        Drop();
    }

    // 두 칸짜리 검을 내려놓으면 둘째 칸의 기술은 잃음 (첫 칸이 비어 있으면 그리로 옮김)
    void OnGearChanged()
    {
        if (carried)
        {
            Sync();
            if (trialSwapped && SlotCount == 1) Fit(slots[1], StolenArt.None);
            return;
        }
        if (SlotCount > 1 || slots[1].art == StolenArt.None) return;
        if (IsActive) End(true);
        if (slots[0].art == StolenArt.None) (slots[0], slots[1]) = (slots[1], slots[0]);
        slots[1].art = StolenArt.None;
        slots[1].readyAt = 0f;
        cur = pressed = slots[0];
    }

    void Drop()
    {
        foreach (Slot s in slots)
        {
            s.art = StolenArt.None;
            s.readyAt = 0f;
        }
    }

    public void ResetRun()
    {
        if (IsActive) End(true);
        Drop();
        Steals = 0;
        chainLeft = 0;
    }

    void OnDied(PlayerHealth who)
    {
        if (who != health) return;
        if (!carried) Drop(); // 연습장 도전: 쓰러지면 잃음
        else foreach (Slot s in slots) s.readyAt = 0f;
    }

    // ===== 빼앗기 =====
    void OnExecuted(EnemySwordsman victim)
    {
        foreach (Slot s in slots) s.readyAt = 0f; // 기술이 없는 적이라도 처형하면 바로 다시 쓸 수 있음
        if (victim == null || victim.Art == StolenArt.None) return;
        if (!carried) Take(victim.Art, victim.transform.position);
        else if (Arts.Learned(victim.Art)) Draw(victim.transform.position, slots[0].art);
        else Learn(victim.Art, victim.transform.position);
    }

    // 본편에서 처음 빼앗은 기술: 익히고 바로 끼움
    void Learn(StolenArt art, Vector3 source)
    {
        trialSwapped = false;
        Arts.Learn(art, SlotCount > 1); // Sync가 칸을 맞춤
        Steals++;
        Draw(source, art);
        StealFx.Shock(transform.position, 3.4f, 0.9f, look);
        DamageEvents.RaiseLabel(transform.position + Vector3.up * 2.5f, Name(art) + " 강탈", ArtColor);
        Learnt?.Invoke(art);
    }
    public event Action<StolenArt> Learnt; // 처음 익힘 (화면 안내)

    // 쓰러진 적에게서 검붉은 번개가 내 칼로 옮겨 붙음. 이미 익힌 기술이면 이것만 (기술 칸이 되살아남)
    void Draw(Vector3 source, StolenArt art)
    {
        look = StealFx.Heated(ArtUpgrades.Heat(art));
        Vector3 chest = transform.position + Vector3.up * 1.2f;
        StealFx.Bolt(source + Vector3.up * 0.4f, chest, 0.4f, 3, 0.34f, look);
        StealFx.Bolt(chest + Vector3.up * 12f, transform.position, 0.5f, 2, 0.3f, look);
        if (afterimage != null) afterimage.Spawn(GhostColor);
        Stolen?.Invoke(art);
    }

    void Take(StolenArt art, Vector3 source)
    {
        Slot slot = SlotFor(art);
        slot.art = art;
        slot.readyAt = 0f;
        slot.takenAt = Time.time;
        chainLeft = 0;
        Steals++;
        Draw(source, art);
        DamageEvents.RaiseLabel(transform.position + Vector3.up * 2.5f, Name(art) + " 강탈", ArtColor);
    }

    // 이미 가진 기술이면 그 칸 → 빈 칸 → 먼저 빼앗은 칸
    Slot SlotFor(StolenArt art)
    {
        if (SlotCount == 1 || slots[0].art == art) return slots[0];
        if (slots[1].art == art) return slots[1];
        if (slots[0].art == StolenArt.None) return slots[0];
        if (slots[1].art == StolenArt.None) return slots[1];
        return slots[0].takenAt <= slots[1].takenAt ? slots[0] : slots[1];
    }

    void OnKilled(EnemySwordsman enemy)
    {
        if (carried) return; // 본편은 처형해야만 바로 되살아남
        foreach (Slot s in slots) s.readyAt -= KillRefund;
    }

    // ===== 쓰기 =====
    void Update()
    {
        if (GamePause.IsPaused) return;
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame && Time.frameCount - keyHeldFrame > 1) Press(slots[0]); // 상호작용이 먼저
        if (kb != null && SlotCount > 1 && kb.tKey.wasPressedThisFrame) Press(slots[1]);
        slots[PowerSlot].art = BlackPower.Level >= 2 ? StolenArt.Thunder : StolenArt.None;
        if (kb != null && kb.xKey.wasPressedThisFrame) Press(slots[PowerSlot]);

        if (phase == Phase.None)
        {
            if (Time.time - lastPress <= InputBuffer) TryUse();
            return;
        }
        if (Interrupted())
        {
            End(false); // 잠금과 동작은 끼어든 쪽이 이어받음
            return;
        }
        timer += Time.deltaTime;
        if (phase == Phase.Rush) UpdateRush();
        else if (phase == Phase.Smash) UpdateSmash();
        else if (phase == Phase.Brace) UpdateBrace();
        else if (phase == Phase.Blast) UpdateBlast();
        else if (phase == Phase.Volley) UpdateVolley();
        else if (phase == Phase.Blink) UpdateBlink();
        else if (phase == Phase.Storm) UpdateStorm();
        else if (phase == Phase.Thunder) UpdateThunder();
        else UpdateWave();
    }

    void Press(Slot slot)
    {
        if (phase == Phase.Brace && slot == cur)
        {
            releasePressed = true; // 버티는 중 다시 누름 = 일찍 터뜨리기
            return;
        }
        pressed = slot;
        lastPress = Time.time;
    }

    bool Interrupted() => health.IsDead || health.IsStunned || dodge.IsDodging || skill.IsActive || parry.IsActive || execution.IsActive;

    bool CanUse()
    {
        if (pressed.art == StolenArt.None || Time.time < pressed.readyAt && !ChainReady(pressed) || PlayerUltimate.AnyActive || SceneTransition.Busy) return false;
        if (health.IsDead || health.IsStunned || skill.IsActive || parry.IsActive || execution.IsActive || charge.IsDashing) return false;
        if (dodge.IsDodging && !dodge.CanCancel) return false;
        return locomotion == null || locomotion.IsGrounded;
    }

    public bool TryUse()
    {
        if (phase != Phase.None || !CanUse()) return false;
        lastPress = -9f;
        cur = pressed;
        if (dodge.IsDodging) dodge.Interrupt();
        charge.Cancel();
        combat.CancelAttack();
        combat.InputLocked = true;
        locomotion.MovementLocked = true;

        direction = Aim();
        transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        hits.Clear();
        hitCount = absorbed = 0;
        struck = false;
        timer = 0f;
        look = StealFx.Heated(ArtUpgrades.Heat(cur.art));
        if (ChainReady(cur)) chainLeft--; // 이어지는 돌진은 재사용 시간을 새로 쓰지 않음
        else
        {
            cur.cooldown = BaseCooldown(cur.art);
            if (carried) cur.cooldown *= CarriedCooldown;
            cur.cooldown *= Gear.ArtCooldown;
            Used?.Invoke(cur.art);
            cur.readyAt = Time.time + cur.cooldown;
            chainLeft = cur.art == StolenArt.Charge ? ArtUpgrades.ChainRushes : 0;
        }
        chainUntil = -1f;
        power = Power();
        if (cur.art == StolenArt.Charge) StartRush();
        else if (cur.art == StolenArt.Wave) StartWave();
        else if (cur.art == StolenArt.Arrow) StartVolley();
        else if (cur.art == StolenArt.Blink) StartBlink();
        else if (cur.art == StolenArt.Storm) StartStorm();
        else if (cur.art == StolenArt.Thunder) StartThunder();
        else StartBrace();
        return true;
    }

    // 구역이 깊어지며 적 체력이 느는 만큼 기술도 세짐 → 어디서나 검병은 한 번에 베임
    // 내 공격력이 이미 따라잡은 몫은 빼고, 가장 약한 적 기준 (수문장 체력에 끌려가지 않게). 시련은 한계를 낮춰 뒤로 갈수록 버티게
    const float MaxPower = 1.7f, MaxTrialPower = 1.2f;

    float Power()
    {
        float scale = float.MaxValue;
        foreach (EnemySwordsman e in EnemySwordsman.Alive)
            if (e != null && e.CanBeTargeted && !e.IsBoss && !e.WearsGear) scale = Mathf.Min(scale, e.HealthScale);
        if (scale == float.MaxValue) return 1f;
        bool trial = ZoneArena.Fighting != null && ZoneArena.Fighting.Endless;
        return Mathf.Clamp(scale / (stats != null ? stats.BasePower : 1f), 1f, trial ? MaxTrialPower : MaxPower);
    }

    // 락온 대상 → 이동 입력 방향 → 정면. 그 방향 가까이에 적이 있으면 그쪽으로 맞춰 줌
    Vector3 Aim()
    {
        if (lockOn != null && lockOn.IsLocked)
        {
            Vector3 locked = Flat(lockOn.Target.position - transform.position);
            if (locked.sqrMagnitude > 0.01f) return locked.normalized;
        }
        Vector3 input = locomotion.GetInputDirection();
        Vector3 want = Flat(input.sqrMagnitude > 0.0001f ? input : transform.forward).normalized;
        Vector3 best = want;
        float bestAngle = AimAngle;
        foreach (EnemySwordsman e in EnemySwordsman.Alive)
        {
            if (e == null || !e.CanBeTargeted) continue;
            Vector3 d = Flat(e.transform.position - transform.position);
            float angle = Vector3.Angle(want, d);
            if (d.magnitude > AimRange || angle >= bestAngle) continue;
            bestAngle = angle;
            best = d.normalized;
        }
        return best;
    }

    // 이동 기술(돌진 베기 · 그림자 베기 · 뇌광 연참)이 갈 길: from에서 땅을 따라감
    readonly GroundPath path = new GroundPath();
    void SetPath(Vector3 goal)
    {
        path.Set(from, goal, charge.ClampByObstacles, false);
        to = path.To;
    }

    // --- 돌진 베기 ---
    void StartRush()
    {
        phase = Phase.Rush;
        from = transform.position;
        SetPath(from + direction * RushDistance);
        health.SetInvulnerable(RushTime + 0.35f);
        controller.enabled = false; // 적을 통과
        animator.CrossFadeInFixedTime(RushHash, 0.03f, 0, 0f);
        if (afterimage != null) afterimage.Emit(RushTime, GhostColor);
        if (followCamera != null) followCamera.HoldFollow(0.08f);
        StealFx.Path(from + Vector3.up * 1.05f, to + Vector3.up * 1.05f, RushTime, 0.45f, look);
        Sfx.Play("Steal/rush", 0.7f);
        StealFx.Bolt(from + Vector3.up * 1.1f, to + Vector3.up * 1.1f, 0.3f, 2, 0.3f, look);
    }

    void UpdateRush()
    {
        float t = Mathf.Clamp01(timer / RushTime);
        Vector3 before = transform.position;
        transform.position = path.At(1f - (1f - t) * (1f - t));
        int count = Physics.OverlapCapsuleNonAlloc(before + Vector3.up, transform.position + Vector3.up + direction * 0.6f, RushRadius, buffer, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Vector3 side = Vector3.Project(Flat(buffer[i].transform.position - transform.position), Vector3.Cross(Vector3.up, direction));
            if (Hit(buffer[i], RushDamage, 0f, (direction + side.normalized * 0.9f).normalized, RushLaunch)) // 양옆으로 튕겨 나감
                StealFx.Cut(Chest(buffer[i]), direction, 2.8f, look);
        }
        if (t < 1f) return;

        controller.enabled = true;
        phase = Phase.Smash;
        timer = 0f;
        hits.Clear(); // 끝의 내려찍기는 다시 맞음
        animator.CrossFadeInFixedTime(SmashHash, 0.05f, 0, 0f);
        StealFx.Swing(transform.position + Vector3.up * 0.9f, direction, 78f, 2.7f + 0.3f * ArtUpgrades.QuakeRadius, 0.36f, look);
        chainUntil = Time.time + ChainWindow;
        if (ArtUpgrades.TrailDamage > 0f) StartCoroutine(BlastTrail(from, to, look));
    }

    // 폭연 궤적: 꿰뚫고 지나온 길이 출발한 쪽부터 차례로 터짐
    IEnumerator BlastTrail(Vector3 start, Vector3 end, StealFx.Palette color)
    {
        yield return new WaitForSeconds(TrailDelay);
        var blasted = new HashSet<IDamageable>(); // 길 하나에 한 번만 맞음
        int steps = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(start, end) / TrailStep));
        for (int s = 0; s < steps; s++)
        {
            Vector3 ground = StealFx.Ground(Vector3.Lerp(start, end, (s + 0.5f) / steps), out Vector3 normal);
            StealFx.Shock(ground, normal, ArtUpgrades.TrailRadius, 0.9f, color);
            if (s % 2 == 0) Sfx.At("Steal/smash", ground, 0.35f, 1.2f);
            if (s % 2 == 0) StealFx.Bolt(ground + Vector3.up * 5f + UnityEngine.Random.insideUnitSphere, ground, 0.3f, 1, 0.22f, color);
            int count = Physics.OverlapSphereNonAlloc(ground + Vector3.up * 0.8f, ArtUpgrades.TrailRadius, buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) Hit(buffer[i], ArtUpgrades.TrailDamage, 10f, Flat(buffer[i].transform.position - ground).normalized, 0f, blasted);
            if (followCamera != null) followCamera.Shake(0.08f, 0.1f);
            yield return new WaitForSeconds(TrailStagger);
        }
    }

    void UpdateSmash()
    {
        if (!struck && timer >= SmashAt)
        {
            struck = true;
            Vector3 center = transform.position + direction * 1.4f;
            float radius = SmashRadius + ArtUpgrades.QuakeRadius;
            int count = Physics.OverlapSphereNonAlloc(center + Vector3.up * 0.8f, radius, buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) Hit(buffer[i], SmashDamage * ArtUpgrades.QuakeDamage, 20f, Flat(buffer[i].transform.position - transform.position).normalized, ArtUpgrades.QuakeLaunch);
            Vector3 ground = StealFx.Ground(center, out Vector3 normal);
            StealFx.Shock(ground, normal, radius + 1f, 1.2f, look);
            Sfx.Play("Steal/smash", 0.65f + 0.1f * ArtUpgrades.QuakeRadius);
            if (radius > SmashRadius) StealFx.Shock(ground, normal, radius * 0.6f, 1.9f, look); // 지진 베기: 안쪽에 높은 불길을 한 겹 더
            StealFx.Bolt(ground + Vector3.up * 14f, ground, 0.6f, 3, 0.3f, look);
            if (followCamera != null) followCamera.Shake(0.22f + 0.05f * ArtUpgrades.QuakeRadius, 0.25f);
            if (hitCount > 0) CombatTime.SlowEnemies(0.03f, 0.1f, 0.08f);
        }
        if (struck && pressed == cur && ChainReady(cur) && Time.time - lastPress <= InputBuffer) // 내려찍은 뒤 남은 동작을 끊고 바로 이어서 돌진
        {
            End(true);
            TryUse();
            return;
        }
        if (timer >= SmashAt + SmashRecovery) End(true);
    }

    // --- 검기 ---
    void StartWave()
    {
        phase = Phase.Wave;
        animator.CrossFadeInFixedTime(WaveHash, 0.04f, 0, 0f);
    }

    void UpdateWave()
    {
        if (!struck && timer >= WaveAt)
        {
            struck = true;
            float damage = WaveDamage * ArtUpgrades.GreatDamage * power * (stats != null ? stats.AttackPower : 1f);
            Vector3 origin = transform.position + Vector3.up * 1.15f;
            float roll = UnityEngine.Random.Range(12f, 20f) / ArtUpgrades.GreatWidth * (UnityEngine.Random.value < 0.5f ? 1f : -1f); // 칼 궤적과 검기를 같은 기울기로. 넓을수록 덜 기울임 (들린 쪽 끝이 적 머리 위로 지나가지 않게)
            StealFx.Swing(origin, direction, roll, 2.1f, 0.24f, look);
            Sfx.Play("Steal/wave", 0.8f, 1f / Mathf.Sqrt(ArtUpgrades.GreatWidth)); // 거대 검기는 더 낮게
            int waves = ArtUpgrades.SplitWaves;
            Slot slot = cur; // 돌아올 때쯤 다른 칸을 쓰고 있을 수 있음
            var shared = new HashSet<IDamageable>(); // 갈래끼리는 한 적을 한 번만 벰
            for (int i = 0; i < waves; i++)
            {
                bool middle = i == waves / 2;
                Vector3 dir = Quaternion.Euler(0f, (i - waves / 2) * ArtUpgrades.SplitAngle, 0f) * direction;
                StealWave.Fire(new StealWave.Shot
                {
                    owner = gameObject, origin = origin + dir * 0.8f, direction = dir, roll = middle ? roll : -roll, groundY = transform.position.y,
                    range = WaveRange, width = WaveWidth * ArtUpgrades.GreatWidth * (middle ? 1f : 0.75f), damage = damage, posture = 25f, speed = 24f,
                    back = middle ? ArtUpgrades.ReturnDamage : 0f, caught = () => OnCaught(slot), look = look, hit = shared
                });
            }
            if (followCamera != null) followCamera.Shake(0.16f, 0.2f);
        }
        if (timer >= WaveAt + WaveRecovery) End(true);
    }

    void OnCaught(Slot slot) // 회귀 검기: 돌아온 검기를 받으면 다음 검기가 빨라짐
    {
        slot.readyAt -= slot.cooldown * ArtUpgrades.ReturnRefund;
        Sfx.Play("Steal/guard_up", 0.35f, 1.35f);
        if (followCamera != null) followCamera.Shake(0.08f, 0.1f);
    }

    // --- 철벽 ---
    int AbsorbLimit => MaxAbsorb + ArtUpgrades.RampartHits;

    void StartBrace()
    {
        releasePressed = false;
        phase = Phase.Brace;
        animator.CrossFadeInFixedTime(BraceHash, 0.05f, 0, 0f);
        dome = StealDome.Create(transform, AbsorbLimit, look);
        Sfx.Play("Steal/guard_up", 0.6f);
    }

    // PlayerHealth가 맞는 순간 물어봄. 버티는 동안은 어느 쪽에서 와도 받아 냄 (보스 잡기는 못 막음)
    bool OnAbsorb(DamageInfo info)
    {
        if (phase == Phase.Blast) return true; // 터뜨리는 짧은 순간엔 끊기지 않음
        if (phase != Phase.Brace) return false;
        absorbed++;
        Vector3 side = info.Direction.sqrMagnitude > 0.01f ? -Flat(info.Direction).normalized : transform.forward;
        if (dome != null) dome.Absorb(side);
        Sfx.Play("Steal/guard_hit", 0.7f, 0.94f + 0.05f * absorbed); // 쌓일수록 높아짐
        if (ArtUpgrades.DrainRatio > 0f) health.Heal(health.MaxHealth * ArtUpgrades.DrainRatio);
        if (ArtUpgrades.ReflectDamage > 0f) // 되갚기: 때린 쪽으로 작은 검기
            StealWave.Fire(new StealWave.Shot
            {
                owner = gameObject, origin = transform.position + Vector3.up * 1.1f + side * 1.2f, direction = side, roll = UnityEngine.Random.Range(-25f, 25f), groundY = transform.position.y,
                range = 12f, width = ArtUpgrades.ReflectWidth, damage = ArtUpgrades.ReflectDamage * power * (stats != null ? stats.AttackPower : 1f), posture = 15f, speed = 26f, look = look
            });
        if (followCamera != null) followCamera.Shake(0.08f + 0.03f * absorbed, 0.12f);
        CombatTime.SlowEnemies(0.05f, 0.05f, 0.05f);
        return true;
    }

    void UpdateBrace()
    {
        if (absorbed < AbsorbLimit && timer < BraceTime && !(releasePressed && timer > 0.15f)) return;
        lastPress = -9f;
        phase = Phase.Blast;
        timer = 0f;
        animator.CrossFadeInFixedTime(BlastHash, 0.04f, 0, 0f);
    }

    void UpdateBlast()
    {
        if (!struck && timer >= BlastAt)
        {
            struck = true;
            float radius = BlastRadius + ArtUpgrades.RampartRadius + RadiusPerHit * absorbed;
            Vector3 center = transform.position;
            int count = Physics.OverlapSphereNonAlloc(center + Vector3.up * 0.8f, radius, buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                Hit(buffer[i], BlastDamage + BlastPerHit * absorbed, 15f + 10f * absorbed, Flat(buffer[i].transform.position - center).normalized, absorbed > 0 ? BlastLaunch : 0f);
            if (dome != null) dome.Burst(radius);
            Sfx.Play("Steal/guard_burst", 0.5f + 0.1f * absorbed);
            StealFx.Shock(center, radius + 0.6f, 0.7f + 0.2f * absorbed, look);
            for (int i = 0; i < absorbed; i++) // 받아 낸 만큼 둘레에 흑뢰
            {
                Vector3 p = center + Quaternion.Euler(0f, 360f * i / absorbed + 30f, 0f) * direction * radius * 0.7f;
                StealFx.Bolt(p + Vector3.up * 12f, p, 0.35f + 0.05f * absorbed, 2, 0.3f, look);
            }
            if (followCamera != null) followCamera.Shake(0.14f + 0.05f * absorbed, 0.3f);
            if (hitCount > 0) CombatTime.SlowEnemies(0.03f, 0.04f + 0.03f * absorbed, 0.08f);
        }
        if (timer >= BlastAt + BlastRecovery) End(true);
    }

    bool Hit(Collider col, float damage, float posture, Vector3 dir, float launch, HashSet<IDamageable> already = null)
    {
        if (col.transform.IsChildOf(transform)) return false;
        IDamageable target = col.GetComponentInParent<IDamageable>();
        if (target == null || !target.CanBeTargeted || !(already ?? hits).Add(target)) return false;
        var info = new DamageInfo
        {
            Attacker = gameObject,
            Damage = damage * power,
            PostureDamage = posture,
            Weight = AttackWeight.Heavy,
            BreakArmor = true,
            BreakGuard = true,
            Lightning = bolting,
            Launch = launch,
            HitPoint = col.bounds.center,
            Direction = dir.sqrMagnitude > 0.01f ? dir : direction
        };
        if (stats != null) info = stats.Modify(info);
        target.ReceiveDamage(info);
        hitCount++;
        if (followCamera != null) followCamera.Shake(0.1f, 0.1f);
        return true;
    }

    void End(bool restoreControl)
    {
        phase = Phase.None;
        if (dome != null) dome.Close();
        dome = null;
        if (!controller.enabled && !health.IsGrabbed) controller.enabled = true;
        if (!restoreControl) return;
        combat.InputLocked = false;
        locomotion.MovementLocked = false;
        if (!health.IsDead) animator.CrossFadeInFixedTime(LocomotionHash, 0.2f, 0, 0f);
    }

    // 벤 자국을 그을 가슴 높이
    public static Vector3 Chest(Collider hit)
    {
        EnemySwordsman e = hit.GetComponentInParent<EnemySwordsman>();
        return e != null ? e.transform.position + Vector3.up * 1.15f : hit.bounds.center;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
