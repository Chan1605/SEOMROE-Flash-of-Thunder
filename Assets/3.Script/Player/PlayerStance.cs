using UnityEngine;
using UnityEngine.InputSystem;

// 평상시 / 전투 자세: 로코모션 블렌드 트리의 Stance 파라미터(0 평상시, 1 전투)로 대기·걷기·달리기 클립을 바꿈
// 공격·패링·스킬·피격 등 로코모션이 아닌 상태가 재생되면 곧바로 전투 자세 (회피는 자세를 유지: 평상시면 검을 넣은 채 구름)
// 전투 자세로 멈춰 선 채 sheatheDelay초 동안 아무 키도 누르지 않으면 검을 집어넣는 모션(Sheathe) → 평상시 자세
// 다른 스크립트는 그대로 "Locomotion"으로 돌아가면 되고, 어느 자세로 보일지는 이 컴포넌트가 정함
public class PlayerStance : MonoBehaviour
{
    static readonly int StanceHash = Animator.StringToHash("Stance");
    static readonly int LocomotionHash = Animator.StringToHash("Locomotion");
    static readonly int SheatheHash = Animator.StringToHash("Sheathe");
    static readonly int[] NeutralStates = // 이 상태들은 자세를 바꾸지 않음
    {
        LocomotionHash, SheatheHash,
        Animator.StringToHash("Jump_Start"), Animator.StringToHash("Jump_Loop"), Animator.StringToHash("Jump_Land"),
        Animator.StringToHash("Double_Jump"), Animator.StringToHash("Double_Jump_F"), // 점프도 자세별 클립
        // 회피도 자세별 클립(Stance 블렌드)이라 자세를 바꾸지 않음 → 평상시 Shift 달리기가 평상시 달리기로 이어짐
        Animator.StringToHash("Dodge_F"), Animator.StringToHash("Dodge_B"), Animator.StringToHash("Dodge_L"), Animator.StringToHash("Dodge_R"),
        Animator.StringToHash("Roll_F"), Animator.StringToHash("Roll_B"), Animator.StringToHash("Roll_L"), Animator.StringToHash("Roll_R"),
        Animator.StringToHash("Move_Stop"), Animator.StringToHash("Quick_Turn")
    };

    // 상체 층(SwordArm, PlayerMotionSetup): 걷거나 겨누는 동안 팔만 칼을 뽑고 넣음
    public const float DrawArmSpeed = 1.9f, SheatheArmSpeed = 1.25f;
    const float DrawArmLength = 1.667f / DrawArmSpeed, SheatheArmLength = 1.333f / SheatheArmSpeed;
    const float DrawGrab = 0.36f, SheatheIn = 0.8f; // 칼이 손에 잡히는 지점 · 칼집에 다 들어간 지점
    static readonly int DrawArmHash = Animator.StringToHash("Draw_Arm"), SheatheArmHash = Animator.StringToHash("Sheathe_Arm");
    enum Arm { None, Draw, Sheathe }
    Arm arm;
    int armLayer = -1;
    float armTime, armWeight, calmTime, stanceBlend;

    [SerializeField] Animator animator;
    [SerializeField] PlayerLocomotion locomotion;
    [SerializeField] PlayerLockOn lockOn; // 락온 중에는 항상 전투 자세
    [SerializeField] float sheatheDelay = 5f;
    [SerializeField] float movingSheatheDelay = 3.5f; // 싸움이 끝나고 이만큼 걸어다니면 걸으면서 집어넣음
    [SerializeField] float calmRange = 14f;           // 이 안에 적이 있으면 넣지 않음
    [SerializeField] float sheatheCrossFade = 0.2f;
    [SerializeField] float returnCrossFade = 0.25f;
    [SerializeField, Range(0.5f, 1f)] float sheatheEnd = 0.92f; // 집어넣는 모션의 이 지점에서 대기 자세로 넘김
    [SerializeField, Range(0f, 0.5f)] float actionSheatheStart = 0.1f; // 스킬 직후 납도는 앞부분을 건너뛰고 이 지점부터
    [SerializeField] bool startRelaxed = true;
    [SerializeField] bool stayDrawnInZoneFight = true; // 구역 전투 중에는 집어넣지 않음
    [SerializeField] bool logStance;

    bool combat;
    bool sheathing;
    float sheatheRequestedAt = -1f; // CrossFade는 그 프레임 애니메이터 갱신 때 반영되므로 잠깐 기다려 줌
    float lastSheatheEnd = -10f;
    float idleTimer;
    bool hasSheatheState;
    bool lockedRelaxed; // 락온 중 기술 납도 → 다음 행동·이동 전까지 평상시 자세 유지 (넣은 칼을 바로 다시 뽑지 않게)

    public bool InCombatStance => combat;
    // 손에 칼을 들고 있어 보여야 하는지 (SheathedSwordVisual)
    public bool SwordInHand => arm == Arm.Draw ? armTime >= DrawGrab * DrawArmLength : combat;
    // 칼 표시(SheathedSwordVisual)용: 납도 모션 진행도 (납도 중이 아니면 -1)
    public float SheatheProgress
    {
        get
        {
            if (!sheathing || animator == null) return -1f;
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            if (info.shortNameHash == SheatheHash) return info.normalizedTime;
            if (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).shortNameHash == SheatheHash)
                return animator.GetNextAnimatorStateInfo(0).normalizedTime;
            return 0f;
        }
    }

    void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (locomotion == null) locomotion = GetComponent<PlayerLocomotion>();
        if (lockOn == null) lockOn = GetComponent<PlayerLockOn>();
        if (GetComponent<SheathedSwordVisual>() == null) gameObject.AddComponent<SheathedSwordVisual>(); // 평상시엔 칼집 속 칼을 보여줌 (실행 중 자동 부착)
    }

    void Start()
    {
        if (animator == null) return;
        hasSheatheState = animator.HasState(0, SheatheHash);
        armLayer = animator.GetLayerIndex("SwordArm");
        SetStance(!startRelaxed);
        SnapStance();
    }

    // ===== 상체 =====
    void StartArm(Arm kind)
    {
        if (armLayer < 0) return;
        arm = kind;
        armTime = 0f;
        animator.CrossFadeInFixedTime(kind == Arm.Draw ? DrawArmHash : SheatheArmHash, armWeight > 0.1f ? 0.1f : 0f, armLayer, 0f);
    }

    void UpdateArm(bool acting)
    {
        if (armLayer < 0) return;
        if (arm != Arm.None)
        {
            armTime += Time.deltaTime;
            if (acting) arm = Arm.None; // 공격 · 피격이 몸을 가져감
            else if (arm == Arm.Draw && armTime >= DrawArmLength * 0.8f) arm = Arm.None;
            else if (arm == Arm.Sheathe && armTime >= SheatheArmLength * SheatheIn)
            {
                arm = Arm.None;
                lastSheatheEnd = Time.time;
                SetStance(false);
            }
        }
        float want = arm != Arm.None ? 1f : 0f;
        armWeight = Mathf.MoveTowards(armWeight, want, Time.deltaTime * (want > 0f ? 8f : acting ? 16f : 5f));
        animator.SetLayerWeight(armLayer, armWeight);
    }

    // 자세가 한 프레임에 튀지 않게 섞음
    void UpdateStanceBlend()
    {
        float want = combat ? 1f : 0f;
        if (Mathf.Approximately(stanceBlend, want)) return;
        stanceBlend = Mathf.MoveTowards(stanceBlend, want, Time.deltaTime / 0.18f);
        animator.SetFloat(StanceHash, stanceBlend);
    }

    void SnapStance()
    {
        stanceBlend = combat ? 1f : 0f;
        animator.SetFloat(StanceHash, stanceBlend);
    }

    bool EnemyNear()
    {
        foreach (EnemySwordsman e in EnemySwordsman.Alive)
            if (e != null && e.IsAlive && (e.transform.position - transform.position).sqrMagnitude < calmRange * calmRange) return true;
        return false;
    }

    void Update()
    {
        if (GamePause.IsPaused) return; // [변경] 일시정지 중엔 입력·진행을 멈춤
        if (animator == null) return;

        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        int current = info.shortNameHash;
        int next = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0).shortNameHash : 0;
        bool acting = next != 0 ? IsAction(next) : IsAction(current);
        UpdateArm(acting || sheathing);
        UpdateStanceBlend();

        if (sheathing)
        {
            calmTime = 0f;
            UpdateSheathe(info, current, next);
            if (sheathing) return;
        }
        else if (current == SheatheHash && next == 0 && info.normalizedTime >= sheatheEnd)
        {
            animator.CrossFadeInFixedTime(LocomotionHash, returnCrossFade, 0, 0f); // 안전장치: 납도 모션에 멈춰 있지 않게
            return;
        }

        // 핵심: 로코모션·점프·집어넣기 외의 상태 = 무언가 행동 중 → 전투 자세 유지, 대기 시간 초기화
        bool moveInput = locomotion != null && locomotion.GetInputDirection().sqrMagnitude > 0.0001f;
        if (lockedRelaxed && (IsAction(current) || IsAction(next) || moveInput || lockOn == null || !lockOn.IsLocked)) lockedRelaxed = false;
        if (IsAction(current) || IsAction(next) || (lockOn != null && lockOn.IsLocked && !lockedRelaxed))
        {
            bool drawing = !combat && !acting && armLayer >= 0; // 겨누기만 했으면 걸으면서 뽑음 (공격은 칼을 든 채 바로)
            SetStance(true);
            if (drawing) StartArm(Arm.Draw);
            else if (arm == Arm.Sheathe) arm = Arm.None;
            idleTimer = calmTime = 0f;
            return;
        }

        bool standing = current == LocomotionHash && next == 0 && (locomotion == null || locomotion.CurrentSpeed < 0.1f);
        bool hold = stayDrawnInZoneFight && (ZoneArena.Fighting != null || EnemyPack.InCombat);
        bool walking = current == LocomotionHash && locomotion != null && locomotion.CurrentSpeed > 0.5f;
        calmTime = combat && !hold ? calmTime + Time.deltaTime : 0f;
        if (arm == Arm.Sheathe && hold) arm = Arm.None;
        if (armLayer >= 0 && arm == Arm.None && combat && walking && calmTime >= movingSheatheDelay && !EnemyNear()) StartArm(Arm.Sheathe);
        if (!combat || !standing || hold || arm != Arm.None || AnyInput())
        {
            idleTimer = 0f;
            return;
        }

        idleTimer += Time.deltaTime;
        if (idleTimer >= sheatheDelay) StartSheathe();
    }

    // 기술이 끝난 뒤 바로 납도 (벽력일섬 등). 평상시 자세로 바꿔 두므로 넣은 칼을 다시 뽑지 않음
    // 락온 중(ignoreLockOn 아니면)이거나 Sheathe 상태가 없으면 false → 호출한 쪽이 평소처럼 로코모션으로 돌아감
    // ignoreLockOn: 락온 중에도 납도 (섬격)
    public bool SheatheNow(float crossFade = 0.12f, bool ignoreLockOn = false)
    {
        bool locked = lockOn != null && lockOn.IsLocked;
        if (animator == null || !hasSheatheState || (locked && !ignoreLockOn)) return false;
        StartSheathe(crossFade, actionSheatheStart);
        lockedRelaxed = locked;
        return true;
    }

    void StartSheathe() => StartSheathe(sheatheCrossFade, 0f);

    void StartSheathe(float crossFade, float startOffset)
    {
        idleTimer = 0f;
        if (!hasSheatheState)
        {
            SetStance(false);
            return;
        }
        // 여기서 Stance를 0으로 바꾸지 않음: 로코모션(대기 블렌드)에서 넘어가는 동안 원본 자세가 한 프레임에 평상시 대기로 튀던 원인
        //        (칼이 손에서 사라지고 허리로 순간이동 → 납도 모션이 묻힘). 평상시 자세는 납도가 끝나거나 이동으로 끊길 때 바꿈

        // 이미 납도 중이거나 방금 끝났으면 다시 틀지 않음 (두 번 재생 방지)
        int current = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
        int next = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0).shortNameHash : 0;
        if (sheathing || current == SheatheHash || next == SheatheHash || Time.time - lastSheatheEnd < 0.5f)
        {
            if (logStance) Debug.Log("[Stance] 납도 중복 요청 무시");
            return;
        }

        sheathing = true;
        sheatheRequestedAt = Time.time;
        animator.CrossFadeInFixedTime(SheatheHash, crossFade, 0, startOffset * SheatheLength()); // 초 단위 전환 (normalized는 이전 상태 길이 기준이라 대기 클립에선 길어짐)
        if (logStance) Debug.Log($"[Stance] 검 집어넣기 (현재 상태 {current}, 시작 {startOffset:0.00})");
    }

    void UpdateSheathe(AnimatorStateInfo info, int current, int next)
    {
        bool inSheathe = current == SheatheHash || next == SheatheHash;
        if (!inSheathe && Time.time - sheatheRequestedAt < 0.1f) return; // 핵심: 요청 직후엔 아직 이전 상태 → 끊긴 걸로 오판하던 문제 (그 뒤 납도 모션에 멈춤)
        if (!inSheathe)
        {
            sheathing = false; // 공격 등 다른 상태가 가져감 → 아래에서 전투 자세로 돌아감
            if (logStance) Debug.Log("[Stance] 납도 끊김 (다른 상태)");
            return;
        }

        // 이동 입력이 들어오면 바로 평상시 걷기로 (공격 입력은 PlayerCombat이 상태를 가져가므로 따로 처리 안 함)
        bool moving = locomotion != null && !locomotion.MovementLocked && locomotion.GetInputDirection().sqrMagnitude > 0.0001f;
        bool finished = current == SheatheHash && next == 0 && info.normalizedTime >= sheatheEnd;
        if (moving || finished)
        {
            sheathing = false;
            lastSheatheEnd = Time.time;
            SetStance(false);
            SnapStance(); // 납도가 끝난 시점에 평상시 자세로 (로코모션으로 돌아가면 평상시 대기·걷기)
            if (logStance) Debug.Log($"[Stance] 납도 {(moving ? "이동으로 끊김" : "완료")} ({info.normalizedTime:0.00})");
            animator.CrossFadeInFixedTime(LocomotionHash, moving ? 0.15f : returnCrossFade, 0, 0f);
        }
    }

    // Sheathe 상태 클립 길이 (시작 지점을 초로 바꾸는 데 씀)
    float SheatheLength()
    {
        if (animator.runtimeAnimatorController == null) return 1.333f;
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            if (clip != null && clip.name == "Idle_Combat_To_Idle") return clip.length;
        return 1.333f;
    }

    void SetStance(bool toCombat)
    {
        if (combat == toCombat) return;
        combat = toCombat; // Stance 값은 UpdateStanceBlend가 짧게 섞음
        if (logStance) Debug.Log($"[Stance] {(toCombat ? "전투" : "평상시")} 자세");
    }

    static bool IsAction(int hash)
    {
        if (hash == 0) return false;
        foreach (int neutral in NeutralStates)
            if (hash == neutral) return false;
        return true;
    }

    // 키보드 아무 키 · 마우스 버튼 · 이동 입력 (마우스로 화면만 돌리는 건 입력으로 치지 않음)
    bool AnyInput()
    {
        if (Keyboard.current != null && Keyboard.current.anyKey.isPressed) return true;
        Mouse mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed)) return true;
        return locomotion != null && locomotion.GetInputDirection().sqrMagnitude > 0.0001f;
    }
}
