using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

public partial class PlayerCombat : MonoBehaviour // 공중 콤보 삭제 (띄우기 · 공중 3연격 · 내려찍기)
{
    static readonly int LocomotionHash = Animator.StringToHash("Locomotion");

    [FormerlySerializedAs("attackAction")]
    [SerializeField] InputActionReference lightAttackAction;
    // 우클릭(강공격·간파·차지)은 PlayerChargeAttack이 받아서 탭이면 PressHeavy()로 넘겨줌
    // 강공격 △는 콤보 분기(□□△ 등)로만 나감. 대기 중 우클릭 탭은 아무 공격도 안 함

    [SerializeField] AttackData lightStarter;
    [SerializeField] AttackData heavyStarter;
    [SerializeField] bool heavyStartsCombo = false; // 켜면 예전처럼 대기 중 우클릭 탭 = 강공격
    [SerializeField] AttackData heavyFallback; // △ 분기가 없는 공격(마무리 타 등) 중 △ → 이 공격으로 이어짐 (= 공격 중 우클릭은 항상 간파)
    [SerializeField] AttackData runStarter;      // 달리는 중 □ → 달리기 공격 (없으면 일반 □)
    [SerializeField] float runAttackSpeed = 7f;  // 이 속도 이상으로 달리고 있으면 달리기 공격

    // 저스트 회피 반격(□) 삭제 → 저스트 회피 직후 Q = 무료 발도 자세(PlayerSkill.Stance)로 대체

    [SerializeField] Animator animator;
    [SerializeField] WeaponHitbox weapon;
    [SerializeField] PlayerLocomotion locomotion;
    [SerializeField] PlayerTargeting targeting; // P2 소프트 타겟팅
    [SerializeField] PlayerStats stats;         // 공격 속도 (없으면 1배)

    [SerializeField] float attackCrossFade = 0.08f;
    [SerializeField] float swingStartCrossFade = 0.03f; // 판정이 크로스페이드 안에서 시작되는 공격은 짧게 섞음 (직전 자세와 섞여 칼이 덜 나가는 것 방지)
    [SerializeField] float returnCrossFade = 0.2f;
    const float MoveCancelFade = 0.17f; // 낮은 자세에서 달리기로 튀지 않게
    const float LeadPace = 0.12f;       // 자세가 맞지 않는 연결: 첫 자세로 옮겨 가는 동안 거의 멈춰 둠
    [SerializeField] float idleInputBuffer = 0.2f;
    [FormerlySerializedAs("rootMotionWeight")]
    [SerializeField] float stepWeight = 1f;
    [SerializeField] bool logComboRoute = true;
    [SerializeField] bool logMisses = true;        // 근처에 적이 있는데 빗나간 휘두르기를 콘솔에 남김
    [SerializeField] float missLogRange = 3f;
    [SerializeField] float swingFxTail = 0.06f; // 판정이 끝난 뒤 궤적·검기를 조금 더 유지하는 정규화 시간

    CharacterController controller;

    AttackData current;
    float elapsed;
    float attackStartTime;
    float lastPressTime = float.NegativeInfinity;
    AttackInput lastPressInput;
    bool swingActive;
    bool swingFxActive;
    float stepTraveled;
    float stepTotal; // 이번 공격에서 내딛을 총 거리 (타겟팅 시 끌어당김 포함)
    float damageMultiplier = 1f; // 차지 강타 단계별 배율 (일반 공격은 1)
    int chargeLevel;             // 0 = 일반 공격
    bool deflected;              // 이번 타가 방패에 막힘 → 다음 타로 이어지지 않음
    string route = "";
    bool paced;     // AttackData의 흐름(Pace)을 따르는지
    float leadLeft; // 첫 자세로 옮겨 가는 남은 시간

    // 칼이 박히는 느낌: 맞는 순간 몸짓이 잠깐 걸렸다가 다시 밀고 나감 (한 번 휘두를 때 한 번)
    const float BitePace = 0.3f;
    float biteLeft;
    bool bitten;

    public float LeadTime => leadLeft; // 휘두르는 소리 예약용 (PlayerSfx)
    public bool StrikeDone => current != null && elapsed / current.Duration > current.HitEnd; // 베기가 끝나고 거두는 중
    public bool IsAttacking => current != null;
    public bool CurrentIsBranch { get; private set; } // 콤보 분기로 이어진 공격인지 (간파 판정용)
    public AttackData CurrentAttack => current;
    public float AttackElapsed => current != null ? elapsed : 0f; // 회피가 공격을 끊을 수 있는 시점 판단용
    public bool InputLocked { get; set; }
    public bool CanCancel => current != null && elapsed / current.Duration >= current.ComboTransition;
    public bool HasBufferedPress => Time.time - lastPressTime <= idleInputBuffer; // 회피가 공격으로 끊어줄지 판단용
    public bool CanMoveCancel => current != null && elapsed / current.Duration >= current.MoveCancelStart; // 차지가 공격을 끊을 수 있는 시점
    public int CurrentChargeLevel => current != null ? chargeLevel : 0; // PlayerThunder가 차지 단계별 뇌인 계산에 사용

    // 이펙트(PlayerVfx)가 구독하는 이벤트 — 전투 코드는 이펙트를 직접 모름
    public event System.Action<AttackData, AttackInput> AttackStarted;
    public event System.Action AttackSwingFinished;
    public event System.Action<AttackData> SwingStarted; // 판정이 켜지는 순간 (뇌락 착지 효과용)

    PlayerEnchant enchant;
    bool Enchanted => enchant != null && enchant.IsActive;

    void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (weapon == null) weapon = GetComponentInChildren<WeaponHitbox>();
        if (locomotion == null) locomotion = GetComponent<PlayerLocomotion>();
        controller = GetComponent<CharacterController>();
        if (targeting == null) targeting = GetComponent<PlayerTargeting>();
        if (stats == null) stats = GetComponent<PlayerStats>();
        if (enchant == null) enchant = GetComponent<PlayerEnchant>();
    }

    void OnEnable()
    {
        Subscribe(lightAttackAction, OnLightPressed);
        if (weapon != null) weapon.OnHit += OnWeaponHit;
    }

    void OnDisable()
    {
        Unsubscribe(lightAttackAction, OnLightPressed);
        if (weapon != null) weapon.OnHit -= OnWeaponHit;
        if (IsAttacking) EndCombo(returnCrossFade);
    }

    // □가 방패에 막히면 콤보가 끊김 → 방패병은 △·간파·뒤치기로 상대해야 함
    void OnWeaponHit(IDamageable target, DamageInfo info, HitResult result)
    {
        if (result == HitResult.Blocked && current != null && current.Weight == AttackWeight.Light) deflected = true;
        if (result == HitResult.Hit && paced && !bitten && swingActive)
        {
            bitten = true;
            biteLeft = current.Bite;
        }
    }


    void OnLightPressed(InputAction.CallbackContext ctx) => RegisterPress(AttackInput.Light); // 처형은 F키(PlayerExecution)로 옮김
    public void PressHeavy() => RegisterPress(AttackInput.Heavy); // 우클릭을 짧게 눌렀다 뗐을 때 (PlayerChargeAttack이 호출)

    // 차지 강타: 콤보와 같은 흐름(내딛기·판정·캔슬)으로 재생하되 피해만 단계 배율을 곱함
    public void StartChargedAttack(AttackData attack, float multiplier, int level)
    {
        if (attack == null) return;
        if (IsAttacking) CancelAttack();
        lastPressInput = AttackInput.Heavy;
        StartAttack(attack, true);
        damageMultiplier = multiplier;
        chargeLevel = level;
        if (level == 0) paced = false; // 뇌신참은 자기 박자로 재생
    }

    // 버퍼는 마지막 입력 하나만 기억: □ 누르고 바로 △ 누르면 △가 우선
    // 잠겨 있을 때(회피·피격·간파 중)도 기록 → 풀리는 순간 버퍼 안의 입력이 바로 나감
    void RegisterPress(AttackInput input)
    {
        if (GamePause.IsPaused) return; // [변경] 멈춘 동안엔 Time.time도 멈춰 메뉴 클릭이 버퍼에 남았다가 재개 순간 공격으로 나갔음
        lastPressTime = Time.time;
        lastPressInput = input;
    }

    void Update()
    {
        if (GamePause.IsPaused) return; // 일시정지 중엔 입력·진행을 멈춤
        if (InputLocked && !IsAttacking) return;

        if (!IsAttacking)
        {
            if (HasBufferedPress && IsGrounded()) // 공중에서는 공격하지 않음
            {
                AttackData starter = lastPressInput == AttackInput.Light ? LightStarter() : heavyStartsCombo ? heavyStarter : null;
                if (starter != null) StartAttack(starter, true);
            }
            return;
        }

        // 공속 배율만큼 공격 시간이 빨리 흐름. 애니메이션은 같은 배율의 AttackSpeed 파라미터로 맞춤
        float pace = leadLeft > 0f ? LeadPace : paced ? current.Pace(elapsed / current.Duration) : 1f;
        if (biteLeft > 0f) pace *= BitePace;
        biteLeft -= Time.deltaTime;
        leadLeft -= Time.deltaTime;
        if (stats != null) stats.MotionPace = pace;
        elapsed += Time.deltaTime * AttackSpeed * pace;
        float t = elapsed / current.Duration;

        ApplyStep(t);

        // 판정 구간 진입/이탈 시에만 히트박스를 켜고 끔
        bool inHitWindow = t >= current.HitStart && t <= current.HitEnd && leadLeft <= 0f;
        if (inHitWindow && !swingActive) BeginSwing(current);
        else if (!inHitWindow && swingActive) EndSwing();

        if (swingFxActive && t >= current.HitEnd + swingFxTail) FinishSwingFx();

        // inputOpen 이후 눌린 입력만 인정하고, 그 입력에 연결된 다음 공격이 있으면 comboTransition에 분기
        bool buffered = lastPressTime >= attackStartTime + current.InputOpen * current.Duration / AttackSpeed; // 실제 시간으로 환산
        if (buffered && !deflected && t >= current.ChainAt(lastPressInput))
        {
            AttackData next = NextAttack(current, lastPressInput); // 분기가 없으면 heavyFallback
            if (next != null)
            {
                bool linked = next == current.GetNext(lastPressInput);
                if (!linked) fallbackUsed = true; // 대체 △는 콤보당 한 번 (△ 무한 반복 방지)
                StartAttack(next, false, linked ? current.BlendInto(lastPressInput) : 0f);
                return;
            }
        }

        // 판정이 끝난 뒤에는 이동 입력이 들어오는 즉시 공격을 끊고 이동으로 넘어감
        if (t >= current.MoveCancelStart && HasMoveInput())
        {
            EndCombo(MoveCancelFade);
            return;
        }

        if (t >= current.RecoveryEnd) EndCombo(returnCrossFade);
    }

    void StartAttack(AttackData attack, bool isStarter, float lead = 0f)
    {
        if (swingActive) EndSwing();

        AttackInput input = lastPressInput;
        if (isStarter) fallbackUsed = false;
        current = attack;
        CurrentIsBranch = !isStarter; // AttackStarted 구독자가 읽을 수 있게 이벤트 전에 설정
        damageMultiplier = 1f;
        chargeLevel = 0;
        deflected = false;
        paced = true;
        bitten = false;
        biteLeft = 0f;
        leadLeft = lead;
        if (stats != null) stats.MotionPace = lead > 0f ? LeadPace : attack.StrikePace;
        elapsed = 0f;
        stepTraveled = 0f;
        attackStartTime = Time.time;
        lastPressTime = float.NegativeInfinity;

        float baseStep = attack.StepDistance * stepWeight;
        stepTotal = baseStep;

        if (locomotion != null)
        {
            Vector3 dir = locomotion.GetInputDirection();

            // 대상이 있으면 그쪽으로 돌고, 멈출 거리(stopDistance)까지 최대 maxPull만큼 더 내딛음
            // 이미 가까우면 기본 내딛기도 줄여서 적을 파고들지 않게 함
            if (targeting != null && targeting.TryFindTarget(dir, out Transform target, out float distance))
            {
                Vector3 to = target.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
                stepTotal = Mathf.Clamp(distance - targeting.StopDistance, 0f, baseStep + targeting.MaxPull);
            }
            else if (targeting != null && targeting.LockTarget != null) // [변경] 락온 대상이 멀어도(lockAttackRange 밖) 입력 방향 대신 대상 쪽으로 벰. 내딛기는 기본만
            {
                Vector3 to = targeting.LockTarget.position - transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
            }
            else if (dir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            }

            locomotion.MovementLocked = true;
        }

        // 휘두르기가 클립 첫머리에 있으면(hitStart가 크로스페이드보다 이름) 짧게 섞어 칼 궤적을 살림
        float fade = attack.HitStart * attack.Duration / AttackSpeed < attackCrossFade ? swingStartCrossFade : attackCrossFade;
        if (lead > 0f) fade = lead;
        animator.CrossFadeInFixedTime(attack.StateHash, fade, 0, 0f);

        swingFxActive = true;
        AttackStarted?.Invoke(attack, input);

        if (logComboRoute)
        {
            route = (isStarter ? "" : route) + (input == AttackInput.Light ? "□" : "△");
            Debug.Log($"[Combo] {route}  ({attack.name})");
        }
    }

    // 스킬 등 다른 행동이 이어받을 때 사용 → 애니메이션 전환은 호출한 쪽이 담당
    public void CancelAttack()
    {
        if (swingActive) EndSwing();
        FinishSwingFx();
        current = null;
        if (stats != null) stats.MotionPace = 1f;
        lastPressTime = float.NegativeInfinity;
    }

    void EndCombo(float crossFade)
    {
        if (swingActive) EndSwing();
        FinishSwingFx();
        current = null;
        if (stats != null) stats.MotionPace = 1f;
        if (locomotion != null) locomotion.MovementLocked = false;
        if (!IsGrounded() && locomotion != null) locomotion.EnterFall(crossFade); // 공중에서 끝나면 낙하 모션
        else animator.CrossFadeInFixedTime(LocomotionHash, crossFade, 0, 0f);
    }

    // 궤적·검기 종료 알림 (한 번만)
    void FinishSwingFx()
    {
        if (!swingFxActive) return;
        swingFxActive = false;
        AttackSwingFinished?.Invoke();
    }

    // 달리기 속도가 남아 있을 때 □를 누르면 달리기 공격으로 시작 (잠금 전 속도 기준)
    AttackData LightStarter()
    {
        bool running = runStarter != null && locomotion != null && locomotion.CurrentSpeed >= runAttackSpeed;
        return running ? runStarter : lightStarter;
    }

    float AttackSpeed => stats != null ? stats.AttackSpeed : 1f;

    // 다음 공격: 콤보 분기 → 없으면 △만 heavyFallback (땅 위 · 콤보당 한 번). PlayerKanpa도 이 값으로 간파 여부를 판단
    bool fallbackUsed;

    public AttackData NextAttack(AttackData from, AttackInput input)
    {
        if (from == null) return null;
        AttackData next = from.GetNext(input);
        if (next == null && input == AttackInput.Heavy && !fallbackUsed && IsGrounded()) next = heavyFallback;
        return next;
    }

    bool IsGrounded() => locomotion == null || locomotion.IsGrounded;

    bool HasMoveInput() => locomotion != null && locomotion.GetInputDirection().sqrMagnitude > 0.0001f;

    // 정면으로 내딛음. 클립에서 몸이 나아가는 박자(StepProgress)를 따라 발과 몸이 따로 놀지 않게
    // 루트 모션 대신 코드로 처리 → Humanoid 몸 높이(bodyPosition)를 건드리지 않음
    void ApplyStep(float t)
    {
        if (controller == null || !controller.enabled) return;
        if (current.StepEnd <= 0f || stepTotal <= 0f) return;

        float target = stepTotal * current.StepProgress(t);

        float delta = target - stepTraveled;
        if (delta <= 0f) return;

        stepTraveled = target;
        controller.Move(transform.forward * delta);
    }

    void BeginSwing(AttackData attack)
    {
        swingActive = true;
        SwingStarted?.Invoke(attack);
        if (weapon == null) return;

        weapon.BeginSwing(new DamageInfo
        {
            Attacker = gameObject,
            Damage = attack.Damage * damageMultiplier, // 반격 배율 삭제
            PostureDamage = attack.PostureDamage * damageMultiplier * (Enchanted ? enchant.PostureScale : 1f), // 각성 체간 배율 // 반격 배율 삭제
            Parryable = attack.Parryable,
            Weight = attack.Weight,
            BreakArmor = Enchanted, // 각성은 휘두르는 적도 경직시킴 // 반격 삭제
            BreakGuard = chargeLevel >= 2 // 차지 강타 2단계 이상은 방패를 한 번에 깸
        });
    }

    void EndSwing()
    {
        swingActive = false;
        if (weapon == null) return;
        if (logMisses) LogMiss();
        weapon.EndSwing();
    }

    // 빗나감 확인용: 이번 휘두르기에 아무도 못 맞혔고 직전 대상이 가까이 있으면 거리·공격 이름을 남김
    void LogMiss()
    {
        if (weapon.HitCount > 0 || current == null || targeting == null) return;
        Transform target = targeting.LastTarget;
        if (target == null || !target.TryGetComponent(out IDamageable alive) || !alive.CanBeTargeted) return;
        Vector3 to = target.position - transform.position;
        to.y = 0f;
        float distance = to.magnitude;
        if (distance > missLogRange) return;
        float angle = Vector3.Angle(transform.forward, to);
        Debug.Log($"[Combo] 빗나감 {current.name}  거리 {distance:F2}m · 정면과 {angle:F0}°");
    }

    static void Subscribe(InputActionReference reference, System.Action<InputAction.CallbackContext> handler)
    {
        if (reference == null) return;
        reference.action.Enable();
        reference.action.performed += handler;
    }

    static void Unsubscribe(InputActionReference reference, System.Action<InputAction.CallbackContext> handler)
    {
        if (reference != null) reference.action.performed -= handler;
    }
}
