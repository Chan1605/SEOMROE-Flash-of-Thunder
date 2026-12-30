using UnityEngine;

// 보스(EnemyKind.Boss) 흑뢰: 검병 상태 머신 위에 패턴을 얹음
// 맞아도 경직이 없고 체간(자세)만 쌓임 → 가득 차면 체간 붕괴(처형 기회). 처형은 즉사 대신 최대 체력 비율 피해 → 기상
// 가까이: 연속 베기(firstAttack 연쇄, 간파·패링 가능) 또는 잡기(붉은 예고, 회피로만 피함)
// 중거리: 도약 내려찍기(바닥에 범위 예고) · 검기(멀리 날아오는 참격, 1페이즈는 드물게 · 2페이즈는 세 갈래)
// 1페이즈 체력을 다 깎으면 쓰러졌다 일어나며 phase2Ratio까지 회복 → 포효(가까우면 밀쳐냄) 후 2페이즈: 동작이 빨라지고 쿨타임이 짧아짐 // (EnemySwordsman.BossPhase.cs)
public partial class EnemySwordsman
{
    static readonly int BossIntroHash = Animator.StringToHash("Boss_Intro");
    static readonly int BossRoarHash = Animator.StringToHash("Boss_Roar");
    static readonly int BossGrabHash = Animator.StringToHash("Boss_Grab"); // 예전 1종 (Boss_Grab_N이 없을 때)
    static readonly int[] BossGrabHashes = // 잡기 짝 모션 3종 (처형 1·2·3과 같은 클립)
    {
        Animator.StringToHash("Boss_Grab_1"), Animator.StringToHash("Boss_Grab_2"), Animator.StringToHash("Boss_Grab_3")
    };
    static readonly int BossLeapAirHash = Animator.StringToHash("Boss_LeapAir");
    static readonly int BossLeapSlamHash = Animator.StringToHash("Boss_LeapSlam");
    static readonly int BossStaggerHash = Animator.StringToHash("Boss_Stagger");
    static readonly int BossGetUpHash = Animator.StringToHash("Boss_GetUp");

    [Header("Boss Look")]
    [SerializeField] Color grabTellColor = new Color(2.2f, 0.12f, 0.08f);
    [SerializeField] Color phase2Tint = new Color(0.32f, 0.05f, 0.06f);
    [SerializeField] Color postureBreakColor = new Color(1.4f, 1.1f, 0.3f);
    [SerializeField] Material telegraphMaterial; // 도약 범위 표시 (비우면 실행 중에 만듦)

    public static EnemySwordsman ActiveBoss { get; private set; }
    public static event System.Action<EnemySwordsman> BossPhaseChanged;

    float posture;
    float lastPostureHit;
    bool postureBroken;
    bool phase2, pendingPhase2, introPlayed;
    float grabReadyTime, leapReadyTime, waveReadyTime;

    bool grabConnected, grabDodged, grabHitDone, grabCinematic;
    float grabKillTime = 0.55f, grabEndTime = 0.95f;
    int grabMotion;    // 이번 잡기의 모션 번호 (0~2)
    int grabStateHash;
    PlayerHealth grabbedPlayer;
    BossGrabTell grabTell; // 양손 붉은 빛 예고
    static readonly Color GrabLabelColor = new Color(1f, 0.25f, 0.18f);

    // 잡기 예고 세기 (0이면 꺼짐): 예고 동안 0→1, 달려드는 동안 1
    public float GrabTell01 =>
        state == State.BossGrabWindup ? Mathf.Clamp01(stateTime / Mathf.Max(data.GrabWindup, 0.01f)) :
        state == State.BossGrab && !grabConnected && stateTime <= data.GrabLungeTime + 0.1f ? 1f : 0f;

    bool comboStop;                       // 이번 타에서 연타를 끊음
    float pendingDelay, holdLeft, holdAt;  // 다음 타에 걸 지연 / 지금 타의 남은 멈춤 / 멈추는 지점(정규화)
    AttackData delayFor;                  // 지연을 걸 타 (거리 때문에 연타가 끊기면 다음 연타 첫 타에 잘못 걸리지 않게)
    // [변경] 재도전 때 등장 연출 짧게. 씬이 바뀔 때마다 비움 → 같은 씬 안에서 다시 싸울 때만 건너뜀
    //  (예전엔 게임을 끌 때까지 남아서 연습장 1:1 · 타이틀 복귀 뒤 본편 보스 컷씬이 빠졌음)
    static readonly System.Collections.Generic.HashSet<EnemyData> introSeen = new System.Collections.Generic.HashSet<EnemyData>();

    Vector3 leapFrom, leapTo;
    bool leapLooping;
    BossTelegraph telegraph;
    ThirdPersonCamera bossCamera;

    public bool IsBoss => data != null && data.Kind == EnemyKind.Boss;
    public string BossName => !string.IsNullOrEmpty(bossNameOverride) ? bossNameOverride : data != null ? data.DisplayName : name;
    string bossNameOverride;

    // 보스가 아닌 적(이름 있는 강적)을 보스 체력 막대에 띄움. 행동은 그대로
    // [변경] executionRatio > 0이면 처형에 즉사하지 않고 최대 체력의 이 비율만큼 깎인 뒤 일어남 (보스와 같은 방식)
    //  skillRatio > 0이면 비틀거릴 때 맞는 섬뢰일도(Q)도 최대 체력의 이 비율로 정해짐 (종류별 즉사 저항 · 공격력 · 치명타와 상관없이). 궁극기는 그대로 즉사
    public void ShowAsBoss(string displayName, float executionRatio = 0f, float skillRatio = 0f)
    {
        bossNameOverride = displayName;
        executionDamage = executionRatio;
        skillKillDamage = skillRatio;
        ActiveBoss = this;
    }
    float executionDamage, skillKillDamage;

    // 싸움이 풀리면(지역 강적이 제자리로 돌아감) 체력 막대를 내림
    public void LeaveBossBar()
    {
        if (ActiveBoss == this) ActiveBoss = null;
    }
    bool SurvivesExecution => IsBoss || executionDamage > 0f;

    DamageInfo SoftenExecution(DamageInfo info)
    {
        if (IsBoss || executionDamage <= 0f || info.Weight != AttackWeight.Execution) return info;
        info.InstantKill = false;
        info.Damage = data.MaxHealth * healthScale * executionDamage;
        info.Weight = AttackWeight.Heavy; // 처형 피해도 숫자로 보여 줌
        return info;
    }
    public float Health01 => data != null ? Mathf.Clamp01(health / Mathf.Max(1f, data.MaxHealth * healthScale)) : 0f;
    public float Posture01 => IsBoss && MaxPosture > 0f ? Mathf.Clamp01(posture / MaxPosture) : 0f; // 레벨 보정 반영

    // 레벨 보정: 연습장(레벨 1)에서 맞춘 전투가 본편(레벨 10~15)에서도 비슷한 길이가 되도록
    // 플레이어 공격력이 체력 · 체간 피해를 모두 키우므로, 보스 체력과 최대 체간을 (공격력 ^ BossLevelScaling)배
    float levelScale = 1f;
    float MaxPosture => data.MaxPosture * levelScale;

    void ApplyLevelScaling(GameObject player)
    {
        levelScale = 1f;
        PlayerStats stats = player != null ? player.GetComponent<PlayerStats>() : null;
        if (stats == null || data.BossLevelScaling <= 0f) return;
        levelScale = Mathf.Pow(Mathf.Max(1f, stats.BasePower), data.BossLevelScaling);
        healthScale *= levelScale;
        Log($"레벨 보정 · 공격력 {stats.BasePower:P0} → 체력 · 체간 ×{levelScale:0.00}");
    }
    public bool IsPostureBroken => postureBroken;
    public bool IsPhase2 => phase2;
    public float Phase2Ratio => IsBoss && data != null ? data.Phase2Ratio : 0f; // 2페이즈 없는 적은 0 (눈금 없음)

    float BossSpeed => IsBoss && phase2 ? data.Phase2Speed : 1f;
    float CooldownScale => IsBoss && phase2 ? data.Phase2CooldownScale : 1f;
    float LeapAirTime => data.LeapAirTime * (phase2 ? data.Phase2LeapAirScale : 1f); // 2페이즈 도약은 더 높고 길게
    float LeapHeight => data.LeapHeight * (phase2 ? data.Phase2LeapHeightScale : 1f);
    bool IsBossRanged => state == State.BossLeapWindup || state == State.BossLeapAir;
    Color BaseTint => IsBoss && phase2 ? phase2Tint : bodyTint;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetBossStatics()
    {
        ActiveBoss = null;
        BossPhaseChanged = null;
        introSeen.Clear();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= ClearIntroSeen; // [변경] 두 번 걸리지 않게 뺐다가 다시
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += ClearIntroSeen;
    }

    // [변경] 새 씬의 보스 Start(HideUntilIntro)보다 먼저 불림
    static void ClearIntroSeen(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => introSeen.Clear();

    void InitBoss()
    {
        posture = 0f;
        postureBroken = false;
        phase2 = pendingPhase2 = introPlayed = false;
        grabReadyTime = leapReadyTime = waveReadyTime = 0f;
        ReleaseGrabbedPlayer();
        DestroyTelegraph();
        ResetWall();
        ResetKeeper();
        ResetBlack();
        InitBossAI(); // 개편 상태(간파 쿨타임 · 패링 적응 · 위험 공격) 초기화
        ResetBossSkills(); // 새 패턴 쿨타임 · 2페이즈 분위기 되돌림 (연습장 재시작)
    }

    void OnDisable()
    {
        TokensOnDisable();
        BreakLinks(false); // 주술사가 멀어져 꺼질 때
        if (ActiveBoss == this) ActiveBoss = null; // 중간보스도 정리
        if (!IsBoss) return;
        ReleaseGrabbedPlayer();
        DestroyTelegraph();
        ResetWall();
        ResetKeeper();
        ResetBlack();
        BossSkillsOnDisable(); // 낙뢰 원 · 분위기 · 연출 카메라 정리
    }

    // 매 프레임: 체간 자연 회복, 붕괴 경직이 끝나면 체간 초기화
    void UpdateBoss(float dt)
    {
        if (!IsBoss) return;
        UpdateWall();
        UpdateKeeper();
        UpdateBlack();
        UpdateRadialWaves(); // 팔방 검기 두 번째 고리
        if (postureBroken && state != State.Stun && state != State.Executed)
        {
            postureBroken = false;
            posture = 0f;
        }
        float sinceHit = localTime - lastPostureHit;
        if (!postureBroken && posture > 0f && sinceHit >= data.PostureRegenDelay)
            posture = Mathf.Max(0f, posture - data.PostureRegenRate * PostureRegenScale(sinceHit) * dt); // 오래 쉬게 둘수록 빨리 회복
    }

    // 추적 중 보스 전용 판단. true면 이번 프레임은 보스가 행동을 정함
    bool UpdateBossChase(float dist)
    {
        if (!IsBoss) return false;

        if (!introPlayed)
        {
            introPlayed = true;
            ActiveBoss = this;
            bossCamera = FindAnyObjectByType<ThirdPersonCamera>();
            moveSpeed = 0f;
            bool retry = !introSeen.Add(data); // 재도전이면 칼 뽑는 등장을 건너뛰고 바로 싸움
            if (retry && awaitingIntro) // 숨겨 둔 보스가 등장 연출 없이 싸우게 되면 바로 보이게
            {
                awaitingIntro = false;
                SetBodyVisible(true);
            }
            if (!retry && data.IntroPortal)
            {
                StartBossIntro(); // 레터박스 + 포탈에서 걸어 나와 칼을 뽑음
                return true;
            }
            if (!retry && animator.HasState(0, BossIntroHash)) animator.CrossFadeInFixedTime(BossIntroHash, 0.15f, 0, 0f);
            stunDuration = retry ? 0.3f : data.IntroTime;
            attackReadyTime = localTime + stunDuration + 0.3f;
            SetState(State.Stun);
            Log("등장");
            return true;
        }
        if (posture >= MaxPosture && !postureBroken)
        {
            BreakPosture(-transform.forward);
            return true;
        }
        if (pendingPhase2)
        {
            StartRoar();
            return true;
        }
        if (TryStormCall() || TryKeeperMove(dist) || TryBlackMove(dist)) return true;
        if (localTime < attackReadyTime || dist <= data.AttackRange + 1f) return false;

        bool canLeap = data.LeapAttack != null && localTime >= leapReadyTime && dist >= data.LeapMinDistance && dist <= data.LeapMaxDistance;
        bool canWave = (phase2 || data.WavePhase1) && data.WaveAttack != null && localTime >= waveReadyTime && dist >= data.WaveMinDistance; // 1페이즈에도
        bool canDash = CanBossDash(dist); // 2페이즈 새 패턴 둘도 같은 후보에서 무작위
        bool canRain = CanBossRain(dist);
        int count = (canLeap ? 1 : 0) + (canWave ? 1 : 0) + (canDash ? 1 : 0) + (canRain ? 1 : 0);
        if (count == 0) return false;
        int pick = Random.Range(0, count);
        if (canLeap && pick-- == 0)
        {
            StartLeapWindup();
            return true;
        }
        if (canDash && pick-- == 0)
        {
            StartBossDash();
            return true;
        }
        if (canRain && pick-- == 0)
        {
            StartBossRain();
            return true;
        }
        if (canWave)
        {
            waveReadyTime = localTime + data.WaveCooldown * (phase2 ? CooldownScale : data.WavePhase1CooldownScale); // 1페이즈는 더 드물게
            StartAttack(data.WaveAttack);
            Log("검기");
            return true;
        }
        return false;
    }

    // 가까이서 공격을 고르는 순간 한 번만 굴림 → 잡기 / 아니면 평소 연속 베기
    bool TryStartGrab()
    {
        if (!IsBoss || data.GrabAttack == null || localTime < grabReadyTime || Random.value >= data.GrabChance) return false;
        moveSpeed = 0f;
        grabReadyTime = localTime + data.GrabCooldown * CooldownScale;
        SetState(State.BossGrabWindup);
        BossSound(BossSfx.Cue.GrabTell);
        if (grabTell == null) grabTell = BossGrabTell.Create(this, animator); // 손 빛 + 머리 위 글자
        DamageEvents.RaiseLabel(transform.position + Vector3.up * 2.4f * transform.lossyScale.y, "잡기!", GrabLabelColor);
        Log("잡기 예고");
        return true;
    }

    // ===== 연타 끊기 · 지연 베기 =====
    // 핵심: 타가 시작될 때 이번 타에서 끊을지, 다음(마지막) 타 직전에 멈칫할지를 미리 정함
    // → 간파·저스트 회피 판정(TimeUntilHit)이 같은 값을 읽어 "읽을 수 있는" 변칙이 됨
    void OnBossAttackStarted(AttackData attack)
    {
        holdLeft = 0f;
        comboStop = false;
        if (!UsesDelay || IsWaveAttack(attack) || attack == data.GrabAttack) // 정예도 지연 베기
        {
            pendingDelay = 0f;
            return;
        }

        holdLeft = attack == delayFor ? pendingDelay : 0f; // 앞 타에서 정해 둔 지연을 이번 타에 적용
        holdAt = attack.HitStart * 0.85f;
        pendingDelay = 0f;
        delayFor = null;

        AttackData next = attack.GetNext(AttackInput.Light);
        if (next == null) return;
        if (attack != data.FirstAttack) ClearPerilous(); // 위험 공격은 첫 타만
        comboStop = ComboIndex(attack) >= 1 && Random.value < ComboStopChance; // 2페이즈는 덜 끊음
        if (!comboStop && next.GetNext(AttackInput.Light) == null && Random.value < data.DelayChance)
        {
            pendingDelay = Random.Range(data.DelayTime.x, data.DelayTime.y);
            delayFor = next;
        }
    }

    int ComboIndex(AttackData attack)
    {
        AttackData a = data.FirstAttack;
        for (int i = 0; a != null && i < 8; i++, a = a.GetNext(AttackInput.Light))
            if (a == attack) return i;
        return -1;
    }

    // 판정 직전(holdAt)에 닿으면 멈춘 채 대상을 바라봄. 애니메이터도 거의 멈춤 (칼을 든 자세 유지)
    bool UpdateBossHold(float dt)
    {
        if (holdLeft <= 0f || currentAttack == null || stateTime / currentAttack.Duration < holdAt) return false;
        holdLeft -= dt;
        stateTime -= dt;
        animator.speed *= 0.04f;
        FaceTarget(dt, 0.6f);
        return true;
    }

    // 지연 베기를 쓰는 적: 보스 + useDelaySlash(정예)
    bool UsesDelay => IsBoss || (data != null && data.UseDelaySlash);
    float BossHoldLeft() => UsesDelay ? Mathf.Max(0f, holdLeft) : 0f;
    float BossPendingDelay() => UsesDelay ? pendingDelay : 0f;
    bool BossStopsCombo() => UsesDelay && comboStop;

    // 보스가 아닌 지연 베기 적: 첫 타에도 멈칫을 걸 수 있게 예고 시작 때 미리 정함
    void PlanFeint()
    {
        if (IsBoss || !UsesDelay || data.FirstAttack == null) return;
        pendingDelay = 0f;
        delayFor = null;
        if (Random.value >= data.DelayChance) return;
        pendingDelay = Random.Range(data.DelayTime.x, data.DelayTime.y);
        delayFor = data.FirstAttack;
    }

    float FirstHitDelay() => UsesDelay && delayFor == data.FirstAttack ? pendingDelay : 0f;

    // ===== 잡기 =====
    void UpdateBossGrabWindup(float dt)
    {
        moveSpeed = 0f;
        FaceTarget(dt, 1.2f);
        if (stateTime < data.GrabWindup) return;

        grabConnected = grabDodged = grabHitDone = false;
        PickGrabMotion();
        var exec = target.GetComponent<PlayerExecution>();
        PlayerExecution.MotionSetup m = exec != null ? exec.GetMotion(grabMotion) : null;
        if (m != null)
        {
            grabKillTime = m.killTime;
            grabEndTime = m.endTime;
        }
        animator.CrossFadeInFixedTime(grabStateHash, 0.05f, 0, 0f);
        SetState(State.BossGrab);
    }

    // 보스·플레이어 둘 다 짝 상태가 있는 번호 중 무작위. 하나도 없으면 예전 Boss_Grab / Grabbed
    void PickGrabMotion()
    {
        var player = target.GetComponent<PlayerHealth>();
        int start = Random.Range(0, BossGrabHashes.Length);
        for (int k = 0; k < BossGrabHashes.Length; k++)
        {
            int i = (start + k) % BossGrabHashes.Length;
            if (!animator.HasState(0, BossGrabHashes[i]) || player == null || !player.HasGrabbedMotion(i)) continue;
            grabMotion = i;
            grabStateHash = BossGrabHashes[i];
            return;
        }
        grabMotion = 0;
        grabStateHash = BossGrabHash;
    }

    // 잡기 모션 진행도: 실제 애니메이터 상태에서 읽음 (클립마다 길이가 달라서)
    float GrabNormalized()
    {
        AnimatorStateInfo now = animator.GetCurrentAnimatorStateInfo(0);
        if (now.shortNameHash == grabStateHash) return now.normalizedTime;
        AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
        if (next.shortNameHash == grabStateHash) return next.normalizedTime;
        return stateTime / Mathf.Max(0.01f, data.GrabAttack.Duration);
    }

    // 핵심: 짧게 돌진하며 손이 닿는 거리면 잡음 → 플레이어를 처형 짝 자리로 옮겨 같은 시점부터 짝 모션
    // 닿지 않거나 회피로 흘리면 헛잡음 → 무방비
    void UpdateBossGrab(float dt)
    {
        float k = GrabNormalized();
        if (!grabConnected)
        {
            moveSpeed = stateTime < data.GrabLungeTime ? data.GrabLungeSpeed : 0f;
            if (stateTime <= data.GrabLungeTime + 0.1f)
            {
                if (!grabDodged && InGrabReach()) TryConnectGrab(stateTime); // 보스가 모션을 시작한 뒤 흐른 시간
                return;
            }

            moveSpeed = 0f;
            stunDuration = data.GrabMissStun;
            attackReadyTime = localTime + data.GrabMissStun + 0.3f;
            animator.CrossFadeInFixedTime(LocomotionHash, 0.2f, 0, 0f);
            SetState(State.Stun);
            Log("헛잡음");
            return;
        }

        moveSpeed = 0f;
        if (!grabHitDone && k >= grabKillTime) GrabHit();
        if (k >= grabEndTime || stateTime > 8f) FinishGrab();
    }

    bool InGrabReach()
    {
        Vector3 to = target.position - transform.position;
        if (Mathf.Abs(to.y) > 1.2f) return false;
        to.y = 0f;
        return to.magnitude <= data.GrabRange * transform.lossyScale.x && Vector3.Angle(transform.forward, to) <= 60f;
    }

    void TryConnectGrab(float elapsed)
    {
        var player = target.GetComponent<PlayerHealth>();
        if (player == null) return;

        GrabVictimPose(out Vector3 pos, out Quaternion rot);
        if (!player.TryBeginGrab(gameObject, pos, rot, elapsed, animator.speed, grabMotion)) // 같은 번호의 당하는 쪽 모션
        {
            grabDodged = true; // 회피 무적 등으로 흘림 → 이번 잡기는 더 시도하지 않음
            return;
        }

        grabConnected = true;
        grabbedPlayer = player;
        if (bossCamera != null)
        {
            grabCinematic = true;
            bossCamera.BeginCinematic(Vector3.Lerp(transform.position, pos, 0.5f) + Vector3.up * 1.3f, transform.eulerAngles.y + 70f, 10f, 4.8f);
        }
        Log($"잡기 성공 · 모션 {grabMotion + 1}");
    }

    // 플레이어 처형 짝 자리를 그대로 씀 (보스가 처형하는 쪽). 덩치만큼 거리를 늘림
    void GrabVictimPose(out Vector3 pos, out Quaternion rot)
    {
        float s = transform.lossyScale.x;
        var exec = target.GetComponent<PlayerExecution>();
        if (exec != null)
        {
            exec.GetVictimPose(transform.position, transform.rotation, grabMotion, out pos, out rot);
            pos = transform.position + (pos - transform.position) * s;
        }
        else
        {
            pos = transform.position + transform.forward * 1.2f * s;
            rot = Quaternion.LookRotation(-transform.forward, Vector3.up);
        }
        pos.y = target.position.y;
    }

    void GrabHit()
    {
        grabHitDone = true;
        if (grabbedPlayer == null) return;
        grabbedPlayer.GrabHit(new DamageInfo
        {
            Attacker = gameObject,
            Damage = data.GrabDamage * DamageMul, // 공격력 배율
            Weight = AttackWeight.Heavy,
            KnockDown = true,
            HitPoint = target.position + Vector3.up * 1.2f,
            Direction = transform.forward
        });
        if (bossCamera != null) bossCamera.Shake(0.22f, 0.25f);
    }

    void FinishGrab()
    {
        ReleaseGrabbedPlayer();
        attackReadyTime = localTime + data.AttackCooldown * CooldownScale;
        PlayMoveState(0.3f);
        SetState(State.Chase);
    }

    void ReleaseGrabbedPlayer()
    {
        if (grabCinematic && bossCamera != null) bossCamera.EndCinematic();
        grabCinematic = false;
        if (grabbedPlayer != null) grabbedPlayer.ReleaseGrab();
        grabbedPlayer = null;
        grabConnected = false;
    }

    // ===== 도약 내려찍기 =====
    void StartLeapWindup()
    {
        moveSpeed = 0f;
        leapReadyTime = localTime + data.LeapCooldown * CooldownScale;
        leapTo = target.position;
        DestroyTelegraph();
        telegraph = BossTelegraph.Create(telegraphMaterial, data.LeapRadius, leapTo);
        if (animator.HasState(0, ChargeWindupHash)) animator.CrossFadeInFixedTime(ChargeWindupHash, 0.1f, 0, 0f);
        SetState(State.BossLeapWindup);
        Log("도약 예고");
    }

    // 예고 동안 범위가 플레이어를 따라다니다가 뛰는 순간 고정
    void UpdateBossLeapWindup(float dt)
    {
        moveSpeed = 0f;
        FaceTarget(dt, 1.5f);
        leapTo = target.position;
        float total = data.LeapWindup + LeapAirTime;
        if (telegraph != null)
        {
            telegraph.SetPosition(leapTo);
            telegraph.SetProgress(stateTime / total);
        }
        if (stateTime < data.LeapWindup) return;

        leapFrom = transform.position;
        Vector3 flat = Flat(leapTo - leapFrom);
        if (flat.magnitude > data.LeapMaxDistance + 2f) leapTo = leapFrom + flat.normalized * (data.LeapMaxDistance + 2f);
        if (telegraph != null)
        {
            telegraph.SetPosition(leapTo);
            leapTo.y = telegraph.transform.position.y - 0.05f; // 플레이어가 점프 중이어도 바닥에 착지
        }
        controller.enabled = false;
        leapLooping = false;
        BossSound(BossSfx.Cue.LeapJump);
        animator.CrossFadeInFixedTime(BossLeapAirHash, 0.08f, 0, 0f);
        SetState(State.BossLeapAir);
    }

    void UpdateBossLeapAir(float dt)
    {
        moveSpeed = 0f;
        float k = Mathf.Clamp01(stateTime / Mathf.Max(0.05f, LeapAirTime));
        Vector3 pos = Vector3.Lerp(leapFrom, leapTo, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * LeapHeight);
        transform.position = pos;
        Vector3 dir = Flat(leapTo - leapFrom);
        if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        if (telegraph != null) telegraph.SetProgress((data.LeapWindup + stateTime) / (data.LeapWindup + LeapAirTime));
        if (!leapLooping && k >= 0.5f)
        {
            leapLooping = true;
            animator.CrossFadeInFixedTime(BossLeapSlamHash, 0.1f, 0, 0f); // 떨어지며 내려찍는 동작
        }
        if (k >= 1f) LeapLand();
    }

    void LeapLand()
    {
        transform.position = leapTo;
        controller.enabled = true;
        DestroyTelegraph();

        Vector3 to = target.position - leapTo;
        if (Mathf.Abs(to.y) < 2f && Flat(to).magnitude <= data.LeapRadius)
        {
            var damageable = target.GetComponentInParent<IDamageable>();
            damageable?.ReceiveDamage(new DamageInfo
            {
                Attacker = gameObject,
                Damage = data.LeapDamage * DamageMul,
                Weight = AttackWeight.Heavy,
                KnockDown = true,
                HitPoint = target.position + Vector3.up,
                Direction = Flat(to).sqrMagnitude > 0.01f ? Flat(to).normalized : transform.forward
            });
        }
        if (bossCamera != null) bossCamera.Shake(0.3f, 0.3f);
        if (phase2) FireRadialWaves(true); // 2페이즈 착지 = 팔방 검기 2연속
        BossSound(BossSfx.Cue.LeapLand);
        attackReadyTime = localTime + data.LeapRecovery + 0.3f;
        SetState(State.BossLeapLand);
    }

    void UpdateBossLeapLand()
    {
        moveSpeed = 0f;
        if (stateTime < data.LeapRecovery) return;
        PlayMoveState(0.25f);
        SetState(State.Chase);
    }

    void DestroyTelegraph()
    {
        if (telegraph != null) Destroy(telegraph.gameObject);
        telegraph = null;
        CancelBossSkills(); // 뇌광 연참 선 예고 · 끊긴 돌진 정리 (낙뢰 원은 이미 떨어지는 중이면 그대로)
    }

    // ===== 검기 =====
    bool IsWaveAttack(AttackData attack)
    {
        if (attack == null || (!IsBoss && waverSource == null)) return false; // [변경] 정예의 검기도
        AttackData a = WaveData.WaveAttack;
        for (int i = 0; a != null && i < 6; i++, a = a.GetNext(AttackInput.Light))
            if (a == attack) return true;
        return false;
    }

    void FireWave()
    {
        Vector3 dir = Flat(target.position - transform.position);
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
        float s = transform.lossyScale.x;
        Vector3 origin = transform.position + Vector3.up * 1.1f * s + dir * 0.8f * s;
        BossSound(BossSfx.Cue.Wave);
        // 2페이즈는 가운데 + 좌우로 세 갈래 → 옆으로 비켜서는 것만으론 못 피함 (회피 · 점프)
        int count = phase2 && data.Phase2WaveSpread > 0f ? 3 : 1;
        for (int i = 0; i < count; i++)
        {
            float angle = count == 1 ? 0f : (i - 1) * data.Phase2WaveSpread;
            Vector3 d = Quaternion.Euler(0f, angle, 0f) * dir;
            EnemyData w = WaveData; // [변경] 보스는 자기 데이터 그대로
            BossSwordWave.Fire(gameObject, origin, d, w.WaveSpeed, w.WaveRange, w.WaveWidth, new DamageInfo
            {
                Attacker = gameObject,
                Damage = w.WaveDamage * DamageMul,
                Weight = AttackWeight.Heavy
            })
                .Parry(w.WaveParryable, w.WaveReflect, w.WaveReflectDamage, w.WaveReflectPosture); // 검기 패링 · 되받아치기
        }
    }

    // ===== 2페이즈 포효 =====
    void StartRoar()
    {
        pendingPhase2 = false;
        phase2 = true;
        if (IsBlack && act >= LastAct && phaseFx != null) phaseFx.Exit(true); // 붉은 하늘을 걷고 어둠이 덮음 (BlackAltar)
        if (swingActive) EndSwing();
        currentAttack = null;
        moveSpeed = 0f;
        if (animator.HasState(0, BossRoarHash)) animator.CrossFadeInFixedTime(BossRoarHash, 0.15f, 0, 0f);
        waveReadyTime = localTime + data.RoarTime + 1f;
        SetState(State.BossRoar);

        if (!IsBlack) DamageEvents.RaiseLabel(transform.position + Vector3.up * 3f, "분노", new Color(1f, 0.25f, 0.2f));
        BlackActBegins();
        if (bossCamera != null)
        {
            bossCamera.Shake(0.25f, 0.6f);
            bossCamera.Punch(0.12f, 0.15f, 0.4f, 0.5f, 0f);
        }
        BeginPhase2Show(); // 정면 컷 · 주변 낙뢰 · 하늘 어두워짐 · 칼에 번개

        // 가까이 있으면 밀쳐 넘어뜨림 (피해는 작게)
        Vector3 to = target.position - transform.position;
        if (Flat(to).magnitude <= data.RoarPushRadius)
        {
            var damageable = target.GetComponentInParent<IDamageable>();
            damageable?.ReceiveDamage(new DamageInfo
            {
                Attacker = gameObject,
                Damage = 5f * DamageMul,
                Weight = AttackWeight.Heavy,
                KnockDown = true,
                HitPoint = target.position + Vector3.up,
                Direction = Flat(to).normalized
            });
        }
        BossPhaseChanged?.Invoke(this);
        Log("2페이즈");
    }

    void UpdateBossRoar()
    {
        moveSpeed = 0f;
        UpdatePhase2Show();
        if (stateTime < data.RoarTime) return;
        EndPhase2Show();
        attackReadyTime = localTime + 0.4f;
        PlayMoveState(0.25f);
        SetState(State.Chase);
    }

    // ===== 피해 · 체간 =====
    HitResult BossReceiveDamage(DamageInfo info)
    {
        if (reviving || state == State.BossIntro || awaitingIntro) return HitResult.Ignored; // 부활 · 등장 연출 중 · 등장 전엔 무적
        if (kneeling && info.Weight != AttackWeight.Execution) return HitResult.Ignored; // 막의 끝은 처형으로만
        if (WallBlocks(ref info)) return HitResult.Blocked; // 강우의 철벽
        KeeperFound(info); // 헛것 사이의 진짜를 벰
        BlackStruck(ref info); // 제 벼락에 맞은 흑뢰
        info = Lighten(info);
        if (TryDeflectSkill(info)) return HitResult.Blocked; // 섬뢰일도를 쿨타임마다 튕겨내고 반격
        float max = data.MaxHealth * healthScale;
        float damage = info.Damage;
        if (info.Weight == AttackWeight.Execution) damage = max * data.ExecutionDamageRatio;
        else
        {
            if (info.InstantKill) damage = max * data.InstantKillDamageRatio;
            if (!info.FinalDamage) damage *= postureBroken ? data.BrokenDamageScale : wallStunned ? 1f : data.NormalDamageScale; // 평소엔 조금, 그로기(체간 붕괴) 때 몰아서
        }

        DamageInfo shown = info;
        shown.Damage = damage;
        shown.InstantKill = false;
        if (shown.Weight == AttackWeight.Execution) shown.Weight = AttackWeight.Heavy; // 처형 피해도 숫자로 보여 줌
        DamageEvents.Raise(transform.position + Vector3.up * 2.6f, shown);

        health -= damage;
        Bleed(info, health <= 0f); // 출혈 이펙트
        Flash(hitColor);
        if (state != State.Executed) Flinch(info.Direction, info.Weight != AttackWeight.Light); // 보스도 맞으면 움찔
        if (health <= 0f)
        {
            if (BlackFalls()) return HitResult.Hit; // 흑뢰는 무릎을 꿇고 처형을 기다림
            if (CanRevive) BeginRevive(); // 1페이즈는 쓰러졌다가 2페이즈로 일어남
            else Die();
            return HitResult.Hit;
        }
        if (state == State.Executed) return HitResult.Hit;

        AddPosture(info.PostureDamage * data.PostureTakenScale, info.Direction); // 일섬 한 방(체간 100)에 바로 붕괴하던 것 → 배율로 낮춤
        return HitResult.Hit;
    }

    // 간파·패링: 체간이 크게 쌓이고 잠깐 휘청 (붕괴면 처형 기회)
    HitResult BossReceiveParry(GameObject parrier)
    {
        Vector3 dir = Flat(transform.position - parrier.transform.position).normalized;
        Flash(parryColor);
        CrackWall(dir); // 강우의 철벽에 금
        AddPosture(data.ParryPosture, dir);
        CountParried(); // 연달아 패링당하면 다음 연타에 위험 공격
        if (!postureBroken && !wallStunned) EnterStun(true, dir, data.ParryStunTime); // 철벽이 깨졌으면 그 큰 휘청임 그대로
        Log($"간파당함 · 체간 {posture:0}/{MaxPosture:0}");
        return HitResult.Countered;
    }

    void AddPosture(float amount, Vector3 direction)
    {
        if (amount <= 0f || postureBroken) return;
        posture = Mathf.Min(MaxPosture, posture + amount);
        lastPostureHit = localTime;
        if (posture >= MaxPosture && CanBreakNow()) BreakPosture(direction); // 지금 못 끊는 동작이면 추적으로 돌아올 때 붕괴
    }

    bool CanBreakNow() =>
        state != State.BossRoar && state != State.BossLeapAir && state != State.BossDash && state != State.Executed && state != State.Dead // 돌진 중엔 끝난 뒤 붕괴
        && state != State.BossRevive && state != State.BossIntro
        && !(state == State.BossGrab && grabConnected);

    void BreakPosture(Vector3 hitDirection, float seconds = 0f, string label = "체간 붕괴!")
    {
        if (swingActive) EndSwing();
        currentAttack = null;
        DestroyTelegraph();
        if (!controller.enabled) controller.enabled = true;

        postureBroken = true;
        posture = MaxPosture;
        moveSpeed = 0f;
        stunDuration = seconds > 0f ? seconds : data.PostureBreakStun;
        attackReadyTime = Mathf.Max(attackReadyTime, localTime + stunDuration);
        if (animator.HasState(0, BossStaggerHash)) animator.CrossFadeInFixedTime(BossStaggerHash, 0.05f, 0, 0f);
        animLockUntil = localTime + stunDuration;
        Push(hitDirection, data.HeavyKnockback);
        SetState(State.Stun);
        OpenExecution(stunDuration);

        Flash(postureBreakColor);
        DamageEvents.RaiseLabel(transform.position + Vector3.up * 2.8f, label, DamageEvents.BreakColor);
        if (bossCamera != null) bossCamera.Shake(0.18f, 0.25f);
        Log($"체간 붕괴 · {stunDuration:F1}초");
    }

    // ===== 처형 뒤 기상 =====
    bool BossExecutedFinished()
    {
        if (!SurvivesExecution || (health <= 0f && !reviving) || stateTime < 0.5f) return false; // 처형으로 1페이즈를 끝냈으면 짝 모션 뒤 부활
        if (stateTime > 10f) return true;
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        foreach (int hash in ExecutedHashes)
            if (info.shortNameHash == hash) return info.normalizedTime >= 0.95f && !animator.IsInTransition(0);
        return false;
    }

    void BossGetUp()
    {
        executed = false;
        executableUntil = -1f;
        controller.enabled = true;
        postureBroken = false;
        posture = 0f;
        if (reviving) // 처형 짝 모션이 끝난 자리(누운 채)에서 바로 일어나며 부활
        {
            SetState(State.BossRevive);
            stateTime = data.ReviveFallTime;
            return;
        }
        if (animator.HasState(0, BossGetUpHash)) animator.CrossFadeInFixedTime(BossGetUpHash, 0.15f, 0, 0f);
        stunDuration = 1.6f;
        if (!IsBoss) // [변경] 수문장: 일어나는 동작이 맞아도 끊기지 않게
        {
            stunHeavy = false;
            animLockUntil = localTime + stunDuration;
        }
        attackReadyTime = localTime + 2f;
        SetState(State.Stun);
        Log("기상");
    }

    void BossOnDie()
    {
        if (!IsBoss) return;
        ReleaseGrabbedPlayer();
        DestroyTelegraph();
        BossDeathShow(); // 슬로 · 낙뢰 · 분위기 복구 · 쓰러지는 소리
    }

    // ===== 간파·저스트 회피 판정용 =====
    float BossTimeUntilHit()
    {
        if (!IsBoss) return -1f;
        switch (state)
        {
            case State.BossGrabWindup: return Mathf.Max(0f, data.GrabWindup - stateTime);
            case State.BossGrab: return grabConnected || grabDodged ? -1f : 0f;
            case State.BossLeapWindup: return Mathf.Max(0f, data.LeapWindup - stateTime) + LeapAirTime;
            case State.BossLeapAir: return Mathf.Max(0f, LeapAirTime - stateTime);
            case State.BossDashWindup: return Mathf.Max(0f, dashWindupTime - stateTime);
            case State.BossDash: return dashHitDone ? -1f : 0f;
        }
        return -1f;
    }

    AttackData BossUpcomingAttack()
    {
        if (!IsBoss) return null;
        if (state == State.BossGrabWindup || state == State.BossGrab) return data.GrabAttack;
        if (IsBossRanged) return data.LeapAttack;
        if (IsBossDashing) return data.GrabAttack; // 패링 불가 데이터 재사용 (회피 · 점프만)
        return null;
    }

    bool BossColor(out Color color)
    {
        color = BaseTint;
        if (!IsBoss) return false;
        if (PerilousColor(out color)) return true; // 위험 공격 예고 (빠르게 붉게 깜빡임)
        color = BaseTint;
        float pulse = 0.5f + 0.5f * Mathf.Sin(localTime * 18f);
        switch (state)
        {
            case State.BossGrabWindup:
                float k = Mathf.Clamp01(stateTime / Mathf.Max(data.GrabWindup, 0.01f));
                color = Color.Lerp(BaseTint, grabTellColor, (0.4f + 0.6f * k) * (0.7f + 0.3f * pulse)); // 예고 첫 순간부터 붉게 (k²는 앞 절반이 거의 안 보였음)
                return true;
            case State.BossGrab:
                if (grabConnected) return false;
                color = grabTellColor;
                return true;
            case State.BossLeapWindup:
                color = Color.Lerp(BaseTint, windupColor, Mathf.Clamp01(stateTime / Mathf.Max(data.LeapWindup, 0.01f)));
                return true;
            case State.BossRoar:
                color = Color.Lerp(phase2Tint, grabTellColor, pulse);
                return true;
            case State.BossDashWindup: // 뇌광 연참 예고 = 푸른 번개빛
            case State.BossDash:
                color = Color.Lerp(BaseTint, dashTellColor, state == State.BossDash ? 1f : 0.45f + 0.55f * pulse);
                return true;
            case State.BossRain:
                color = Color.Lerp(BaseTint, dashTellColor, 0.35f + 0.35f * pulse);
                return true;
        }
        if (state == State.Attack && holdLeft > 0f && currentAttack != null && stateTime / currentAttack.Duration >= holdAt) // 지연 베기 멈칫 = 주황 예고
        {
            color = Color.Lerp(BaseTint, windupColor, 0.5f + 0.5f * pulse);
            return true;
        }
        if (postureBroken && state == State.Stun)
        {
            color = Color.Lerp(BaseTint, postureBreakColor, 0.35f + 0.35f * pulse);
            return true;
        }
        return false;
    }
}
