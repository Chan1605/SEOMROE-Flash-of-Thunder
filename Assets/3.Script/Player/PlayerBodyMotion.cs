using UnityEngine;

// 몸놀림 보정: 재생 중인 모션 위에 몸의 무게를 얹음 (Animator IK 패스, PlayerLocomotion이 실행 중에 모델에 붙임)
//  - 발 디딤: 비탈 · 돌 위에서 발을 땅 높이와 기울기에 맞추고 골반을 낮춤
//  - 기울기: 달리기 시작하면 앞으로, 멈추면 뒤로, 휘어 달리면 안쪽으로 몸이 쏠림
//  - 착지: 떨어진 속도만큼 무릎이 접혔다 펴짐
//  - 시선: 락온한 적 → 가까운 적 → 말 거는 사람 → 화면이 보는 쪽으로 고개를 돌림
//  - 돌아서기: 공격 · 회피가 몸을 한 프레임에 돌려도 보이는 몸은 짧게 따라 돎 (판정과 이동은 그대로)
public class PlayerBodyMotion : MonoBehaviour
{
    static readonly int[] GroundStates =
    {
        Animator.StringToHash("Locomotion"), Animator.StringToHash("Move_Stop"), Animator.StringToHash("Sheathe"), Animator.StringToHash("Jump_Land"),
    };
    static readonly int QuickTurnHash = Animator.StringToHash("Quick_Turn");

    const float FootReach = 0.55f, FootLimit = 0.32f; // 발을 올리고 내릴 수 있는 한계
    const float SnapAngle = 24f;                      // 한 프레임에 이만큼 넘게 돌면 "휙 돌았다"로 보고 부드럽게 따라 돎
    const float SnapCatchUp = 0.045f;
    const float EnemyLook = 11f, PersonLook = 4.5f;

    Animator animator;
    PlayerLocomotion locomotion;
    PlayerLockOn lockOn;
    PlayerCombat combat;
    PlayerTargeting targeting;
    WeaponHitbox weapon;
    float kick, kickVelocity; // 벨 때 앞으로 실렸다 돌아오는 상체 (용수철)
    bool heavySwing;          // 묵직한 공격은 더 깊이 실리고 천천히 돌아옴
    Transform body, cam;
    int groundMask;

    readonly float[] footOffset = new float[2];
    readonly Vector3[] footNormal = { Vector3.up, Vector3.up };
    float pelvis, footWeight, pitch, bank, lastSpeed, lastYaw, yawLag, lookWeight, dipSize, dipTime = 10f;
    Vector3 lookPoint, lastPosition;
    bool started;
    Transform lookAt;
    float nextLookScan;

    public bool Turning => Mathf.Abs(yawLag) > 20f; // 몸이 아직 돌아서는 중 (칼 궤적을 잠깐 미룸)

    public void Init(PlayerLocomotion owner)
    {
        locomotion = owner;
        body = owner.transform;
        lockOn = owner.GetComponent<PlayerLockOn>();
        animator = GetComponent<Animator>();
        groundMask = Physics.DefaultRaycastLayers;
        owner.Landed += OnLanded;
        combat = owner.GetComponent<PlayerCombat>();
        targeting = owner.GetComponent<PlayerTargeting>();
        weapon = owner.GetComponentInChildren<WeaponHitbox>(true);
        if (combat != null) combat.SwingStarted += OnSwing;
        if (weapon != null) weapon.OnHit += OnHit;
    }

    // 휘두르는 순간 몸이 실리고, 맞는 순간 무릎이 살짝 눌림
    void OnSwing(AttackData attack)
    {
        heavySwing = attack.Bite > 0f;
        kickVelocity += heavySwing ? 160f : attack.Weight == AttackWeight.Light ? 70f : 115f;
    }

    void OnHit(IDamageable target, DamageInfo info, HitResult result)
    {
        if (combat == null || !combat.IsAttacking) return;
        if (result == HitResult.Blocked) { kickVelocity = -150f; return; } // 막히면 뒤로 튕김
        if (dipTime < 0.12f) return; // 여러 명을 함께 베어도 한 번만
        dipSize = heavySwing ? 0.095f : info.Weight == AttackWeight.Light ? 0.035f : 0.065f;
        dipTime = 0f;
    }

    void OnDestroy()
    {
        if (locomotion != null) locomotion.Landed -= OnLanded;
        if (combat != null) combat.SwingStarted -= OnSwing;
        if (weapon != null) weapon.OnHit -= OnHit;
    }

    void OnLanded(float fallSpeed)
    {
        dipSize = Mathf.Clamp((fallSpeed - 3f) * 0.018f, 0f, 0.17f);
        dipTime = 0f;
    }

    bool Grounded(int hash)
    {
        foreach (int h in GroundStates) if (h == hash) return true;
        return false;
    }

    void OnAnimatorIK(int layer)
    {
        if (layer != 0 || locomotion == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) dt = 0.0001f;
        AnimatorStateInfo now = animator.GetCurrentAnimatorStateInfo(0);
        int state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0).shortNameHash : now.shortNameHash;
        bool calm = locomotion.IsGrounded && Grounded(state);
        // 공격도 땅에 붙어 있는 동안은 비탈에 발을 맞춤 (뛰어오르는 베기는 몸이 뜬 만큼 뺌)
        bool striking = combat != null && combat.IsAttacking && locomotion.IsGrounded && animator.bodyPosition.y - body.position.y < 1.15f;

        FollowSnap(dt);
        Lean(dt, calm, striking);
        Feet(dt, calm || striking);
        Look(dt, calm, striking && combat.StrikeDone);
        lastPosition = body.position;
        started = true;
    }

    // ===== 돌아서기 =====
    void FollowSnap(float dt)
    {
        float yaw = body.eulerAngles.y;
        if (started)
        {
            float jump = Mathf.DeltaAngle(lastYaw, yaw);
            bool teleport = (body.position - lastPosition).sqrMagnitude > 2.2f * 2.2f; // 순간이동 · 연출 자리 잡기는 그대로
            if (teleport) yawLag = 0f;
            else if (Mathf.Abs(jump) > SnapAngle && Mathf.Abs(jump) / dt > 900f) yawLag = Mathf.Clamp(yawLag - jump, -170f, 170f);
        }
        lastYaw = yaw;
        yawLag *= Mathf.Exp(-dt / SnapCatchUp);
        if (Mathf.Abs(yawLag) < 0.5f) { yawLag = 0f; return; }
        Turn(Quaternion.AngleAxis(yawLag, Vector3.up));
    }

    // 발밑을 축으로 몸 전체를 돌림
    void Turn(Quaternion by)
    {
        animator.bodyPosition = body.position + by * (animator.bodyPosition - body.position);
        animator.bodyRotation = by * animator.bodyRotation;
        for (int i = 0; i < 2; i++) // 발 목표도 함께 (발 디딤이 이 값을 읽음)
        {
            AvatarIKGoal goal = i == 0 ? AvatarIKGoal.LeftFoot : AvatarIKGoal.RightFoot;
            animator.SetIKPosition(goal, body.position + by * (animator.GetIKPosition(goal) - body.position));
            animator.SetIKRotation(goal, by * animator.GetIKRotation(goal));
        }
    }

    // ===== 기울기 · 착지 =====
    void Lean(float dt, bool calm, bool striking)
    {
        float step = Mathf.Min(dt, 0.033f);
        kickVelocity += (-kick * (heavySwing ? 200f : 260f) - kickVelocity * (heavySwing ? 20f : 22f)) * step;
        kick += kickVelocity * step;
        float speed = locomotion.CurrentSpeed;
        float accel = (speed - lastSpeed) / dt;
        lastSpeed = speed;
        float wantPitch = calm ? Mathf.Clamp(accel / 25f, -1f, 1f) * (accel > 0f ? 9f : 6f) : 0f;
        pitch = Mathf.Lerp(pitch, wantPitch, 1f - Mathf.Exp(-dt / (Mathf.Abs(wantPitch) > Mathf.Abs(pitch) ? 0.06f : 0.16f)));
        float wantBank = calm && locomotion.StrafeTarget == null ? Mathf.Clamp(locomotion.TurnRate / 320f, -1f, 1f) * Mathf.InverseLerp(1.5f, 5f, speed) * 8f : 0f;
        bank = Mathf.Lerp(bank, wantBank, 1f - Mathf.Exp(-dt / 0.1f));
        float forward = pitch + (striking ? kick : 0f);
        if (Mathf.Abs(forward) > 0.1f || Mathf.Abs(bank) > 0.1f)
        {
            Quaternion lean = Quaternion.AngleAxis(forward, body.right) * Quaternion.AngleAxis(-bank, body.forward);
            animator.bodyPosition = body.position + lean * (animator.bodyPosition - body.position);
            animator.bodyRotation = lean * animator.bodyRotation;
        }

        dipTime += dt;
        if (dipTime < 0.42f && dipSize > 0f)
        {
            float t = dipTime / 0.42f; // 빠르게 접히고 천천히 펴짐
            float dip = t < 0.25f ? Mathf.Sin(t / 0.25f * Mathf.PI * 0.5f) : 0.5f + 0.5f * Mathf.Cos((t - 0.25f) / 0.75f * Mathf.PI);
            if (calm || striking) animator.bodyPosition -= Vector3.up * dip * dipSize;
        }
    }

    // ===== 발 디딤 =====
    void Feet(float dt, bool calm)
    {
        bool dipping = dipTime < 0.42f && dipSize > 0f;
        footWeight = Mathf.MoveTowards(footWeight, calm ? 1f : 0f, dt * (calm ? 6f : 14f));
        if (footWeight <= 0f)
        {
            footOffset[0] = footOffset[1] = pelvis = 0f;
            return;
        }

        float lowest = 0f;
        for (int i = 0; i < 2; i++)
        {
            Vector3 foot = animator.GetIKPosition(i == 0 ? AvatarIKGoal.LeftFoot : AvatarIKGoal.RightFoot);
            float want = 0f;
            Vector3 normal = Vector3.up;
            if (Ground(foot, out RaycastHit hit))
            {
                want = Mathf.Clamp(hit.point.y - body.position.y, -FootLimit, FootLimit);
                normal = hit.normal;
            }
            float k = 1f - Mathf.Exp(-dt * 16f);
            footOffset[i] = Mathf.Lerp(footOffset[i], want, k);
            footNormal[i] = Vector3.Slerp(footNormal[i], normal, k);
            lowest = Mathf.Min(lowest, footOffset[i]);
        }
        pelvis = Mathf.Lerp(pelvis, lowest, 1f - Mathf.Exp(-dt * 12f));
        animator.bodyPosition += Vector3.up * pelvis * footWeight;

        bool needed = dipping || Mathf.Abs(footOffset[0]) > 0.005f || Mathf.Abs(footOffset[1]) > 0.005f;
        if (!needed) return; // 평평한 땅에서는 모션 그대로
        for (int i = 0; i < 2; i++)
        {
            AvatarIKGoal goal = i == 0 ? AvatarIKGoal.LeftFoot : AvatarIKGoal.RightFoot;
            Vector3 at = animator.GetIKPosition(goal);
            float planted = 1f - Mathf.Clamp01((at.y - body.position.y - 0.12f) / 0.2f); // 들고 있는 발은 땅 기울기를 따르지 않음
            animator.SetIKPositionWeight(goal, footWeight);
            animator.SetIKPosition(goal, at + Vector3.up * footOffset[i]);
            animator.SetIKRotationWeight(goal, footWeight * planted);
            animator.SetIKRotation(goal, Quaternion.FromToRotation(Vector3.up, footNormal[i]) * animator.GetIKRotation(goal));
        }
    }

    readonly RaycastHit[] hits = new RaycastHit[8];

    bool Ground(Vector3 foot, out RaycastHit best)
    {
        best = default;
        float bestDistance = float.MaxValue;
        var from = new Vector3(foot.x, body.position.y + FootReach, foot.z);
        int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, FootReach * 2f, groundMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            if (hits[i].distance >= bestDistance || hits[i].normal.y < 0.6f) continue;
            if (hits[i].collider.transform.IsChildOf(body) || hits[i].collider.attachedRigidbody != null || hits[i].collider is CharacterController || hits[i].collider is CapsuleCollider) continue;
            best = hits[i];
            bestDistance = hits[i].distance;
        }
        return bestDistance < float.MaxValue;
    }

    // ===== 시선 =====
    void Look(float dt, bool calm, bool settling)
    {
        if (Time.time >= nextLookScan)
        {
            nextLookScan = Time.time + 0.2f;
            lookAt = FindLook();
        }
        Vector3 eyes = body.position + Vector3.up * 1.55f;
        float want = 0f;
        Vector3 target = eyes + body.forward * 4f;
        if (settling && targeting != null && targeting.LastTarget != null) // 벤 뒤에도 상대를 놓치지 않음
        {
            target = targeting.LastTarget.position + Vector3.up * 1.3f;
            want = 0.55f;
        }
        else if (calm && lookAt != null)
        {
            target = lookAt.position + Vector3.up * 1.45f;
            want = 0.85f;
        }
        else if (calm && locomotion.CurrentSpeed < 0.2f)
        {
            if (cam == null && Camera.main != null) cam = Camera.main.transform;
            if (cam != null && Vector3.Angle(Flat(cam.forward), body.forward) < 75f)
            {
                target = eyes + cam.forward * 6f;
                want = 0.45f;
            }
        }
        if (lookPoint == Vector3.zero) lookPoint = body.forward;
        Vector3 dir = Vector3.Slerp(lookPoint, (target - eyes).normalized, 1f - Mathf.Exp(-dt * 7f));
        lookPoint = dir;
        lookWeight = Mathf.MoveTowards(lookWeight, want, dt * (want > lookWeight ? 2.5f : 5f));
        animator.SetLookAtWeight(lookWeight, 0.18f, 0.75f, 0f, 0.55f);
        animator.SetLookAtPosition(eyes + dir * 6f);
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z).normalized;

    Transform FindLook()
    {
        if (lockOn != null && lockOn.IsLocked && locomotion.StrafeTarget != null) return locomotion.StrafeTarget;
        Transform best = null;
        float bestScore = EnemyLook;
        foreach (EnemySwordsman e in EnemySwordsman.Alive)
            if (e != null && e.IsAlive) Consider(e.transform, EnemyLook, ref best, ref bestScore);
        if (best != null) return best;
        bestScore = PersonLook;
        foreach (Villager v in Villager.All) Consider(v.transform, PersonLook, ref best, ref bestScore);
        return best;
    }

    void Consider(Transform t, float range, ref Transform best, ref float bestDistance)
    {
        Vector3 to = t.position - body.position;
        if (to.magnitude > range || Mathf.Abs(to.y) > 4f || Vector3.Angle(Flat(to), body.forward) > 95f) return;
        if (to.magnitude >= bestDistance) return;
        bestDistance = to.magnitude;
        best = t;
    }
}
