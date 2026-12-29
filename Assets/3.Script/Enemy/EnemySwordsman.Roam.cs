using UnityEngine;
using UnityEngine.AI;

// 지역에 놓인 적 (EnemyPack에 든 적만. 구역 웨이브 · 연습장 적은 예전 그대로 곧장 걸어감)
//  평소: 제자리 둘레를 거닐다가 플레이어를 보거나(앞쪽) 가까이서 들으면 무리 전체를 부름
//  추적: 사이가 막혀 있으면 길 데이터(NavMesh)를 따라 모퉁이를 돌아옴, 트이면 평소처럼 맴돌고 공격
//  포기: 무리가 풀리면 제자리로 뛰어 돌아가 체력을 되찾음 (돌아가는 중에 맞으면 다시 싸움)
public partial class EnemySwordsman
{
    const float SightRange = 15f, SightAngle = 75f, HearRange = 5.5f, LookInterval = 0.2f;
    const float PathInterval = 0.3f, CornerReach = 0.7f, ReturnLimit = 14f, StrollLimit = 9f;

    EnemyPack pack;
    float strollRadius, nextLook, waitUntil, nextPath, walkSince;
    bool returning, strolling, straight = true;
    Vector3 strollTo;
    NavMeshPath path;
    Vector3[] corners;
    int corner;
    PlayerHealth targetHealth;

    // 생성 직후(Start 전)에 호출
    public void JoinPack(EnemyPack owner, float stroll)
    {
        pack = owner;
        strollRadius = stroll;
        owner.Members.Add(this);
        waitUntil = Random.Range(0f, 4f);
    }

    public void OnPackEngaged()
    {
        returning = strolling = false;
        nextPath = 0f;
        attackReadyTime = Mathf.Max(attackReadyTime, localTime + Random.Range(0.3f, 1f)); // 한꺼번에 휘두르지 않게
        Alert();
    }

    public void OnPackReleased()
    {
        alerted = false;
        returning = true;
        walkSince = localTime;
        nextPath = 0f;
    }

    void OnRoamHit()
    {
        if (pack != null) pack.Engage();
    }

    // true면 Idle 처리를 여기서 끝냄
    bool UpdateRoamIdle(float dt)
    {
        if (pack == null) return false;
        if (pack.Engaged)
        {
            SetState(State.Chase);
            return true;
        }
        if (returning)
        {
            bool late = localTime - walkSince > ReturnLimit;
            if (late) Teleport(homePosition);
            if (!late && !WalkTo(homePosition, data.RunSpeed, dt)) return true;
            returning = false;
            health = data.MaxHealth * healthScale;
            waitUntil = localTime + Random.Range(1f, 3f);
            return true;
        }
        if (Notices())
        {
            pack.Engage();
            return true;
        }
        if (!strolling)
        {
            if (localTime < waitUntil || strollRadius <= 0f) return true;
            Vector2 r = Random.insideUnitCircle * strollRadius;
            strollTo = homePosition + new Vector3(r.x, 0f, r.y);
            if (NavMesh.SamplePosition(strollTo, out NavMeshHit hit, 2f, NavMesh.AllAreas)) strollTo = hit.position;
            strolling = true;
            walkSince = localTime;
            nextPath = 0f;
        }
        if (!WalkTo(strollTo, data.WalkSpeed * 0.8f, dt) && localTime - walkSince < StrollLimit) return true;
        moveSpeed = 0f;
        strolling = false;
        waitUntil = localTime + Random.Range(2f, 6f);
        return true;
    }

    // true면 Chase 처리를 여기서 끝냄: 길이 막혀 있어 모퉁이를 돌아가는 중
    bool UpdateRoamChase(float dt)
    {
        if (pack == null) return false;
        if (!pack.Engaged)
        {
            StopStrafe();
            PlayMoveState(0.2f);
            SetState(State.Idle);
            return true;
        }
        Vector3 next = NextCorner(target.position);
        if (straight || ReachesFromAfar()) return false;
        StopStrafe();
        SteerTo(next, data.RunSpeed, dt);
        return true;
    }

    void StopStrafe()
    {
        strafeVelocity = Vector3.zero;
        if (!strafeAnim) return;
        strafeAnim = false;
        PlayMoveState(0.2f);
    }

    // 도착하면 true
    bool WalkTo(Vector3 goal, float speed, float dt)
    {
        if (Flat(goal - transform.position).magnitude < 0.6f)
        {
            moveSpeed = 0f;
            return true;
        }
        SteerTo(NextCorner(goal), speed, dt);
        return false;
    }

    void SteerTo(Vector3 point, float speed, float dt)
    {
        Vector3 to = Flat(point - transform.position);
        if (to.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), data.TurnSpeed * dt);
        moveSpeed = Vector3.Angle(transform.forward, to) < 60f ? speed : 0f;
    }

    // 핵심: 곧장 갈 수 있으면 목표 그대로(straight), 막혀 있으면 길 데이터의 다음 모퉁이
    Vector3 NextCorner(Vector3 goal)
    {
        if (localTime >= nextPath)
        {
            nextPath = localTime + PathInterval + Random.value * 0.1f;
            straight = true;
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit a, 2f, NavMesh.AllAreas)
                && NavMesh.SamplePosition(goal, out NavMeshHit b, 2.5f, NavMesh.AllAreas)
                && NavMesh.Raycast(a.position, b.position, out _, NavMesh.AllAreas))
            {
                if (path == null) path = new NavMeshPath();
                if (NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.corners.Length > 1)
                {
                    corners = path.corners;
                    corner = 1;
                    straight = false;
                }
            }
        }
        if (straight) return goal;
        while (corner < corners.Length - 1 && Flat(corners[corner] - transform.position).magnitude < CornerReach) corner++;
        return corners[corner];
    }

    // 앞쪽은 멀리까지 보고, 등 뒤는 가까워야 알아챔. 나무 · 바위 · 언덕에 가리면 못 봄
    bool Notices()
    {
        if (pack.Asleep || localTime < nextLook) return false;
        nextLook = localTime + LookInterval;
        if (targetHealth == null) targetHealth = target.GetComponent<PlayerHealth>();
        if (targetHealth != null && targetHealth.IsDead) return false;
        Vector3 to = Flat(target.position - transform.position);
        float dist = to.magnitude;
        if (dist > SightRange || dist > HearRange && Vector3.Angle(transform.forward, to) > SightAngle) return false;

        Vector3 eye = transform.position + Vector3.up * 1.6f, chest = target.position + Vector3.up * 1.2f;
        foreach (RaycastHit hit in Physics.RaycastAll(eye, chest - eye, (chest - eye).magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider.GetComponentInParent<IDamageable>() == null) return false;
        return true;
    }

    void Teleport(Vector3 to)
    {
        controller.enabled = false;
        transform.position = to;
        controller.enabled = true;
    }
}
