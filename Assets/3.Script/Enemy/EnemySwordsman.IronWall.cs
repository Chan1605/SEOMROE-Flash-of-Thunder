using UnityEngine;

// 철벽 강우 (EnemyData.ironWall을 켠 보스): 보스 흐름(체간 · 부활 · 도약) 위에 앞을 막는 철벽을 얹음
//  철벽: 서 있거나 다가올 때 정면의 칼질을 모두 막음. 휘두르는 동안 · 등 뒤 · 발도(Q)는 못 막음. 네 번 막으면 곧바로 반격
//  깨는 법: 벼락 · 뇌석 한 번이면 바로 붕괴 / 패링 · 2단계 차지는 금이 하나씩 (셋이면 붕괴) → 크게 휘청이며 피해를 그대로 받음
//  천둥 부름: 주기마다 하늘을 가리키고, 그 뒤 한동안 내 발밑으로 금빛 벼락이 이어 떨어짐. 벼락은 강우도 맞음 → 곁으로 끌어들이고 피하면 스스로 철벽을 깸
//  2페이즈: 벼락이 더 잦고 앞질러 떨어지며, 철벽을 앞세운 돌진이 붙음
public partial class EnemySwordsman
{
    const int WallCracks = 3, BlocksToCounter = 4;
    const float WallDownTime = 10f, WallDownTime2 = 8f, WallStun = 2.6f, WallPosture = 0.35f, FirstStorm = 6f, FoeStrike = 45f;
    static readonly Color StormColor = new Color(1f, 0.84f, 0.4f);

    int cracks, blocks, stormLeft;
    float wallBackAt, nextStrikeAt, stormReady;
    bool wallStunned, wallShown;
    IronWallFx wallFx;

    bool HasWall => IsBoss && data.IronWall;
    public bool WallUp => HasWall && cracks < WallCracks && localTime >= wallBackAt;
    bool WallStands => WallUp && !postureBroken && (state == State.Idle || state == State.Chase || state == State.BossRain || state == State.BossRoar);

    // 이 보스의 번개는 금빛, 흑뢰는 검붉은 번개
    void BossBolt(Vector3 sky, Vector3 ground, float thickness, int branches)
    {
        if (HasWall) ThunderBolt3D.StrikeGold(sky, ground, thickness, branches);
        else ThunderBolt3D.StrikeDark(sky, ground, thickness, branches);
    }

    void ResetWall()
    {
        cracks = blocks = stormLeft = 0;
        wallBackAt = 0f;
        wallStunned = false;
        stormReady = localTime + FirstStorm;
        if (wallFx != null) Destroy(wallFx.gameObject);
        wallFx = null;
        wallShown = false;
    }

    void UpdateWall()
    {
        if (!HasWall || state == State.Dead) return;
        if (wallStunned && state != State.Stun) wallStunned = false;
        if (cracks >= WallCracks && localTime >= wallBackAt) cracks = 0;

        bool show = WallUp && introPlayed && !reviving && !postureBroken;
        if (show && !wallShown && (state == State.Chase || state == State.BossRain || state == State.BossRoar))
        {
            wallShown = true;
            wallFx = IronWallFx.Create(transform);
            BossSound(BossSfx.Cue.DashTell);
            if (state == State.Chase) PlayMoveState(0.2f); // 방패를 앞세운 걸음
        }
        else if (!show && wallShown) DropWall(false);
        if (wallFx != null) wallFx.Set(cracks / (float)WallCracks, WallStands);

        if (stormLeft <= 0 || localTime < nextStrikeAt) return;
        if (reviving || postureBroken) { stormLeft = 0; return; }
        nextStrikeAt = localTime + data.RainInterval * (phase2 ? 0.75f : 1f);
        stormLeft--;
        Vector3 at = target.position;
        if (phase2 && stormLeft % 2 == 0 && playerController != null) at += Flat(playerController.velocity) * 0.45f; // 하나 걸러 앞지름
        SkyStrike.Drop(at, data.RainRadius, data.RainDelay, data.RainDamage * DamageMul, FoeStrike * levelScale, true);
    }

    void DropWall(bool shatter)
    {
        wallShown = false;
        if (wallFx != null) wallFx.Close(shatter);
        wallFx = null;
    }

    // ===== 천둥 부름 =====
    bool TryStormCall()
    {
        if (!HasWall || data.RainCount <= 0 || localTime < stormReady || localTime < attackReadyTime) return false;
        stormReady = localTime + data.RainCooldown * CooldownScale;
        moveSpeed = 0f;
        if (animator.HasState(0, BossRoarHash)) animator.CrossFadeInFixedTime(BossRoarHash, 0.15f, 0, 0f);
        DamageEvents.RaiseLabel(transform.position + Vector3.up * 2.6f * transform.lossyScale.y, "천둥 부름!", StormColor);
        BossSound(BossSfx.Cue.RainCast);
        SetState(State.BossRain);
        return true;
    }

    void UpdateStormCall(float dt)
    {
        moveSpeed = 0f;
        FaceTarget(dt, 1f);
        if (stateTime < data.RainCastTime) return;
        Vector3 tip = transform.position + Vector3.up * 2.3f * transform.lossyScale.y;
        ThunderBolt3D.StrikeGold(tip + Vector3.up * 24f, tip, 1.2f, 3);
        BossSound(BossSfx.Cue.Thunder);
        stormLeft = Mathf.RoundToInt(data.RainCount * (phase2 ? 1.5f : 1f));
        nextStrikeAt = localTime + 0.2f;
        attackReadyTime = localTime + 0.5f;
        PlayMoveState(0.25f);
        SetState(State.Chase);
    }

    // ===== 막기 · 깨짐 =====
    // true = 피해 없이 막음
    bool WallBlocks(ref DamageInfo info)
    {
        if (!WallUp || postureBroken || executed) return false;
        if (info.Lightning)
        {
            BreakWall(info.Direction);
            info.PostureDamage = 0f; // 체간은 BreakWall이 이미 쌓음
            return false;
        }
        if (!WallStands || info.InstantKill || info.ForceKill || info.Weight == AttackWeight.Skill || info.Weight == AttackWeight.Execution || !IsFrontal(info.Direction)) return false;
        if (info.BreakGuard)
        {
            CrackWall(info.Direction);
            if (!WallUp) return false;
        }

        if (wallFx != null) wallFx.Ripple(info.HitPoint);
        DamageEvents.RaiseLabel(transform.position + Vector3.up * 2.5f, "막음", DamageEvents.BlockColor);
        if (state == State.Chase)
        {
            moveSpeed = 0f;
            animator.CrossFadeInFixedTime(GuardHitHash, 0.04f, 0, 0f);
            Push(info.Direction, guardPushback);
            if (++blocks >= BlocksToCounter) // 정면만 두드리면 곧바로 되받아침
            {
                blocks = 0;
                attackReadyTime = localTime;
                windupScale = data.CounterWindupScale;
            }
        }
        return true;
    }

    void CrackWall(Vector3 direction)
    {
        if (!WallUp) return;
        if (++cracks >= WallCracks)
        {
            cracks = 0; // BreakWall이 다시 셈
            BreakWall(direction);
            return;
        }
        BossSound(BossSfx.Cue.LeapLand);
        if (wallFx != null) wallFx.Crack();
        DamageEvents.RaiseLabel(transform.position + Vector3.up * 2.9f, $"철벽에 금이 갔다  {cracks} / {WallCracks}", StormColor);
    }

    void BreakWall(Vector3 direction)
    {
        cracks = WallCracks;
        blocks = 0;
        stormLeft = 0;
        wallBackAt = localTime + (phase2 ? WallDownTime2 : WallDownTime);
        DropWall(true);
        BossSound(BossSfx.Cue.LeapLand);
        KindSound("Foe/shatter", transform.position, 0.8f);
        DamageEvents.RaiseLabel(transform.position + Vector3.up * 2.9f, "철벽 붕괴!", DamageEvents.BreakColor);
        if (bossCamera != null) bossCamera.Shake(0.25f, 0.3f);
        if (!CanBreakNow()) return; // 도약 · 돌진 중이면 벽만 깨짐

        if (swingActive) EndSwing();
        currentAttack = null;
        ClearPerilous();
        DestroyTelegraph();
        if (!controller.enabled) controller.enabled = true;
        moveSpeed = 0f;
        wallStunned = true;
        stunDuration = WallStun;
        attackReadyTime = Mathf.Max(attackReadyTime, localTime + WallStun + 0.3f);
        animator.CrossFadeInFixedTime(GuardBreakHash, 0.05f, 0, 0f);
        animLockUntil = localTime + 0.8f;
        Push(direction, data.HeavyKnockback);
        SetState(State.Stun);
        Flash(guardBreakColor);
        AddPosture(MaxPosture * WallPosture, direction); // 가득 차면 이어서 체간 붕괴
    }
}
