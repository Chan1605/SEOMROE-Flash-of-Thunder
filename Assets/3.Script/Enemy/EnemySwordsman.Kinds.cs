using UnityEngine;
using UnityEngine.AI;

// 싸우는 거리가 다른 적들(궁수 · 자객 · 주술사)이 함께 쓰는 부분
//  거리 두기: 다가오면 물러나고, 멀면 다가오고, 알맞으면 옆으로 돎. 벼랑이나 벽 쪽으로는 물러나지 않음
//  먼 공격은 화면 안에 있을 때만 · 서로 조금씩 엇갈리게 → 보이지 않는 곳에서 한꺼번에 날아오지 않게
// 종류별 행동은 EnemySwordsman.Archer · Shade · Shaman, 손에 든 물건은 EnemyKit
public partial class EnemySwordsman
{
    const float RangedGap = 0.9f, SightEvery = 0.2f, RetreatSpeed = 2.7f;
    static float nextRanged; // 먼 공격끼리의 간격 (모든 적이 함께 씀)

    EnemyKit kit;
    float sightAt;
    bool lineClear;

    public bool IsArcher => data != null && data.Kind == EnemyKind.Archer;
    public bool IsShade => data != null && data.Kind == EnemyKind.Shade;
    public bool IsShaman => data != null && data.Kind == EnemyKind.Shaman;
    bool KeepsAway => IsArcher || IsShaman;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetRanged() => nextRanged = 0f;

    void InitKind()
    {
        if (IsArcher || IsShade || IsShaman)
        {
            ReadDyes();
            kit = EnemyKit.Create(this, animator);
        }
        if (IsShade) InitShade();
        attackReadyTime = Mathf.Max(attackReadyTime, KeepsAway ? Random.Range(0.6f, 1.6f) : 0f);
    }

    // true면 이번 프레임 추적은 여기서 끝냄
    bool UpdateKindChase(float dist, float dt)
    {
        if (IsArcher) UpdateArcherChase(dist, dt);
        else if (IsShade)
        {
            if (!CanHide) return false; // 불빛 속에서는 숨지 못해 보통 검객처럼 달려듦
            UpdateShadeChase(dist, dt);
        }
        else if (IsShaman) UpdateShamanChase(dist, dt);
        else return false;
        return true;
    }

    // 상태가 바뀔 때마다 (SetState): 끊긴 동작의 뒷정리
    void OnKindStateChanged(State next)
    {
        if (kit == null) return;
        if (IsArcher && next != State.ArcherDraw) kit.Lower();
        if (IsShade && next != State.ShadeGone) Reveal();
        if (IsShaman)
        {
            if (next != State.ShamanCast) kit.Lower();
            if (next == State.Dead || next == State.Stun && stunHeavy) BreakLinks(true);
        }
    }

    // 자세를 얹어도 되는 상태인지: 맞거나 쓰러지는 동안은 원래 동작 그대로
    public bool PosesArms => state == State.Idle || state == State.Chase || state == State.ArcherDraw || state == State.ShamanCast || state == State.Evade;

    // 걸어서는 돌아가야 하는 곳(바위 위 · 물 건너)이라도 보이고 닿는 거리면 그 자리에서 싸움
    bool ReachesFromAfar() => kit != null && DistanceToTarget() <= data.KeepRange.y + 2f && HasLine();

    bool TooClose(float dist)
    {
        if (dist > data.KeepRange.x * 0.55f || localTime < evadeReady) return false;
        Vector3 away = Flat(transform.position - target.position);
        StartEvade(away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward);
        return true;
    }

    // 핵심: 알맞은 거리(KeepRange x ~ y)를 지키며 플레이어를 바라본 채 움직임
    void KeepRange(float dist, float dt)
    {
        Vector2 range = data.KeepRange;
        if (dist > range.y || !HasLine())
        {
            StopStrafe();
            moveSpeed = dist > range.y + 3f ? data.RunSpeed : data.WalkSpeed * 1.4f;
            return;
        }
        if (localTime >= strafeFlipAt)
        {
            strafeSign = Random.value < 0.5f ? -1f : 1f;
            strafeFlipAt = localTime + Random.Range(strafeFlipTime.x, strafeFlipTime.y);
        }
        Vector3 inward = Flat(target.position - transform.position).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, inward) * strafeSign;
        bool back = dist < range.x;
        Vector3 v = back ? side * strafeSpeed * 0.5f - inward * RetreatSpeed : side * strafeSpeed * 0.8f;
        v += Separation() * strafeSpeed;
        if (!CanStep(v)) // 막혔으면 옆으로, 그쪽도 막혔으면 제자리에서 맞섬
        {
            v = side * strafeSpeed;
            if (!CanStep(v))
            {
                strafeSign = -strafeSign;
                strafeFlipAt = localTime + 1.5f;
                v = CanStep(-v) ? -v : Vector3.zero;
            }
        }
        strafeVelocity = Vector3.ClampMagnitude(v, back ? RetreatSpeed : strafeSpeed * 1.3f);
        moveSpeed = 0f;
        PlayStrafe(dt);
    }

    bool CanStep(Vector3 v)
    {
        if (v.sqrMagnitude < 0.01f) return true;
        Vector3 to = transform.position + v.normalized * 1.2f;
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit from, 1.5f, NavMesh.AllAreas)) return !NavMesh.Raycast(from.position, to, out _, NavMesh.AllAreas);
        return !Blocked(v.normalized, 1.2f); // 길 데이터가 없는 연습장
    }

    // 플레이어 가슴까지 벽 · 나무에 가리지 않았는지
    bool HasLine()
    {
        if (localTime < sightAt) return lineClear;
        sightAt = localTime + SightEvery;
        lineClear = true;
        Vector3 eye = transform.position + Vector3.up * 1.5f, to = target.position + Vector3.up * 1.2f - eye;
        foreach (RaycastHit hit in Physics.RaycastAll(eye, to, to.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider.GetComponentInParent<IDamageable>() == null) lineClear = false;
        return lineClear;
    }

    bool OnScreen()
    {
        Camera cam = Camera.main;
        if (cam == null) return true;
        Vector3 v = cam.WorldToViewportPoint(transform.position + Vector3.up * 1.2f);
        return v.z > 0f && v.x > 0.02f && v.x < 0.98f && v.y > -0.1f && v.y < 1.05f;
    }

    bool CanShoot(float dist) =>
        localTime >= attackReadyTime && dist <= data.KeepRange.y + 4f && Time.time >= nextRanged && HasLine() && OnScreen();

    // 되돌아온 화살 · 깨진 연결처럼 크게 흐트러짐 → 처형 기회
    void Collapse(Vector3 direction, float seconds)
    {
        if (state == State.Dead || state == State.Executed) return;
        EnterStun(true, direction, seconds);
        OpenExecution(seconds);
    }

    // 낮은 소리로 재생 (보스 소리를 함께 씀)
    static void KindSound(string clip, Vector3 at, float volume)
    {
        AudioClip c = Resources.Load<AudioClip>("Audio/" + clip);
        if (c != null) AudioSource.PlayClipAtPoint(c, at, volume * AudioOptions.SfxVolume);
    }
}
