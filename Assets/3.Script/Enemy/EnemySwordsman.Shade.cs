using UnityEngine;
using UnityEngine.AI;

// 자객(EnemyKind.Shade): 연기로 사라졌다가 등 뒤에 나타나 크게 한 번 벰
//  나타날 자리에 먼저 붉은 기운이 모이고(Omen) → 모습을 드러내며 칼날이 번쩍 → 벰. 사라진 동안은 맞지도 겨눠지지도 않음
//  대응: 기운이 모이는 쪽을 보고 패링하거나 피함. 빗나가거나 막히면 숨을 고르는 동안 무방비 = 처형 기회
public partial class EnemySwordsman
{
    const float OmenTime = 0.42f, BackDistance = 1.95f;

    float goneTime, vanishReady;
    bool vanished, omenShown, strikeLanded;
    Vector3 appearAt;

    void InitShade()
    {
        vanishReady = Random.Range(0.5f, 2f);
        if (weapon != null) weapon.OnHit += (_, __, result) => { if (result == HitResult.Hit) strikeLanded = true; };
    }

    void UpdateShadeChase(float dist, float dt)
    {
        if (localTime >= attackReadyTime && localTime >= vanishReady && dist <= 14f && CanHide && TryTakeToken())
        {
            Vanish();
            return;
        }
        KeepRange(dist, dt);
    }

    void Vanish()
    {
        StopStrafe();
        moveSpeed = 0f;
        goneTime = Random.Range(0.85f, 1.25f);
        omenShown = false;
        vanishReady = localTime + VanishCooldown;
        SetState(State.ShadeGone);
        vanished = true;
        controller.enabled = false;
        kit.Show(false);
        ShadeFx.Puff(transform.position, 1f);
        KindSound("Boss/boss_leap_jump", transform.position, 0.4f);
        Log("사라짐");
    }

    void Reveal()
    {
        if (!vanished) return;
        vanished = false;
        controller.enabled = true;
        kit.Show(true);
    }

    void UpdateShadeGone()
    {
        if (IsKeeper) { UpdateKeeperGone(); return; }
        if (IsBlack) { UpdateBlackGone(); return; }
        if (!omenShown && stateTime >= goneTime - OmenTime)
        {
            omenShown = true;
            appearAt = BehindTarget();
            ShadeFx.Omen(appearAt, OmenTime);
            KindSound("Enemy/parry_tell", appearAt, 0.35f);
        }
        if (stateTime < goneTime) return;

        Vector3 to = Flat(target.position - appearAt);
        transform.SetPositionAndRotation(appearAt, to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to) : transform.rotation);
        ShadeFx.Puff(appearAt, 0.7f);
        verticalVelocity = 0f;
        strikeLanded = false;
        StartQuickWindup(1f); // 상태가 바뀌며 모습이 드러남 (Reveal). 예고 · 패링 · 저스트 회피는 보통 공격과 같은 길
        animator.CrossFadeInFixedTime(ChargeWindupHash, 0.05f, 0, 0f);
    }

    // 플레이어가 보는 반대쪽부터 차례로, 길에서 벗어나거나 벽에 막히지 않은 자리
    Vector3 BehindTarget()
    {
        Vector3 back = -Flat(target.forward).normalized;
        foreach (float angle in new[] { 0f, 40f, -40f, 85f, -85f, 135f, -135f })
        {
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * back;
            Vector3 want = target.position + dir * BackDistance;
            if (NavMesh.SamplePosition(target.position, out NavMeshHit from, 1.5f, NavMesh.AllAreas))
            {
                if (NavMesh.Raycast(from.position, want, out _, NavMesh.AllAreas) || !NavMesh.SamplePosition(want, out NavMeshHit hit, 1f, NavMesh.AllAreas)) continue;
                return StealFx.Ground(hit.position, out _);
            }
            if (!WallBetween(target.position, want)) return StealFx.Ground(want, out _);
        }
        return transform.position;
    }

    static bool WallBetween(Vector3 a, Vector3 b)
    {
        Vector3 from = a + Vector3.up, d = b - a;
        foreach (RaycastHit h in Physics.RaycastAll(from, d, d.magnitude + 0.4f, ~0, QueryTriggerInteraction.Ignore))
            if (h.collider.GetComponentInParent<IDamageable>() == null) return true;
        return false;
    }
}
