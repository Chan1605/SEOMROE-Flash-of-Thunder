using UnityEngine;

// 궁수(EnemyKind.Archer): 멀리서 시위를 당겼다가 곧게 쏨. 가까이 붙으면 뒤로 뛰어 거리를 벌림
//  대응: 화살을 패링하면 되돌아가 궁수를 쓰러뜨림 · 다른 적을 사이에 두면 그 적이 대신 맞음 · 붙어서 벰
public partial class EnemySwordsman
{
    const float AimLock = 0.2f, LooseTime = 0.45f, ArrowSpeed = 25f, Lead = 0.6f, ReflectStun = 2.4f;

    bool loosed;
    Vector3 aimPoint, lastTargetAt;
    Vector3 targetVelocity;

    void UpdateArcherChase(float dist, float dt)
    {
        TrackTarget(dt);
        if (TooClose(dist)) return;
        if (CanShoot(dist))
        {
            nextRanged = Time.time + RangedGap;
            StopStrafe();
            moveSpeed = 0f;
            loosed = false;
            SetState(State.ArcherDraw);
            kit.Raise(data.SkillWindup);
            KindSound("Boss/boss_dash_tell", transform.position, 0.28f);
            return;
        }
        KeepRange(dist, dt);
    }

    void TrackTarget(float dt)
    {
        if (dt <= 0.0001f) return;
        Vector3 v = Flat(target.position - lastTargetAt) / dt;
        lastTargetAt = target.position;
        targetVelocity = Vector3.Lerp(targetVelocity, Vector3.ClampMagnitude(v, 7f), 1f - Mathf.Exp(-8f * dt));
    }

    // 당기는 동안 플레이어가 움직이는 앞쪽을 노리다가, 놓기 직전에는 겨눈 곳이 굳음 → 그때 방향을 바꾸면 빗나감
    void UpdateArcherDraw(float dt)
    {
        moveSpeed = 0f;
        TrackTarget(dt);
        if (!loosed)
        {
            if (stateTime < data.SkillWindup - AimLock)
            {
                float flight = Vector3.Distance(transform.position, target.position) / ArrowSpeed;
                aimPoint = target.position + Vector3.up * 1.15f + targetVelocity * flight * Lead;
                Vector3 to = Flat(aimPoint - transform.position);
                if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), data.TurnSpeed * dt);
            }
            kit.Aim(aimPoint, Mathf.Clamp01(stateTime / data.SkillWindup));
            if (stateTime < data.SkillWindup) return;
            loosed = true;
            Loose();
            return;
        }
        if (stateTime < data.SkillWindup + LooseTime) return;
        attackReadyTime = localTime + data.AttackCooldown * Random.Range(0.85f, 1.2f);
        SetState(State.Chase);
        PlayMoveState(0.2f);
    }

    void Loose()
    {
        Vector3 from = kit.ArrowTip;
        Vector3 dir = aimPoint - from;
        dir = dir.sqrMagnitude > 0.5f ? dir.normalized : transform.forward;
        kit.Loose();
        KindSound("Boss/boss_swing_01", transform.position, 0.6f);
        FoeArrow.Fire(this, from, dir, ArrowSpeed, new DamageInfo
        {
            Attacker = gameObject,
            Damage = data.SkillDamage * DamageMul,
            PostureDamage = 12f,
            Weight = AttackWeight.Light
        });
    }

    // 패링으로 되돌아온 화살에 맞음 (FoeArrow)
    public void ArrowReturned(Vector3 direction) => Collapse(direction, ReflectStun);
}
