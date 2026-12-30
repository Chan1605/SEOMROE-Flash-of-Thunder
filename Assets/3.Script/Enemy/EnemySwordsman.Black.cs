using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// 최종 보스 흑뢰 (EnemyData.threeActs를 켠 보스): 보스 흐름(체간 · 잡기 · 도약 · 부활) 위에 세 막을 얹음. 막마다 앞 지역에서 배운 것으로 풂
//  1막 칼: 숲에서 배운 패링 · 회피 · 처형
//  2막 벼락: 내 발밑으로 검은 벼락이 이어 떨어짐. 흑뢰도 맞음 → 곁으로 끌어들이고 피하면 제 벼락에 맞아 크게 휘청임. 마당의 뇌석도 같은 벼락 (협곡)
//  3막 어둠: 하늘을 덮고 석등을 모두 끔. 어둠에서 눈빛만 떠올랐다가 꿰뚫고 지나가기를 되풀이(칠흑 연참)
//   → 번개나 칼로 석등을 켜면 어둠에서 끌려 나와 무너짐. 등불 곁의 나에게는 숨어들지 못하지만, 그 불을 노리고 거둠 (절)
//  막의 끝: 체력이 다하면 무릎을 꿇음 → 처형(F)하면 그의 힘을 빼앗고(BlackPower), 그는 다음 막으로 일어섬. 놓치면 조금 회복해 다시 싸움
//  하늘 · 석등 · 이어 하기는 BlackAltar가 ActBegan · ActEnded를 듣고 맡음
public partial class EnemySwordsman
{
    const int LastAct = 3, RushCount = 4, RushLamps = 2;
    const float KneelTime = 9f, KneelBack = 0.2f;
    const float SelfStrikeStun = 2.8f, SelfStrikePosture = 0.35f, SelfStrikeEvery = 6f;
    const float RushEvery = 17f, RushGone = 1.1f, RushNextGone = 0.3f, RushTell = 0.95f, RushNextTell = 0.72f, RushRadius = 8.5f, RushView = 65f;
    const float DragStun = 3.4f, DragPosture = 0.42f, BlindStun = 1.6f, BlindPosture = 0.2f;
    const float BlackSmotherEvery = 10f, BlackSmotherTime = 3.4f;
    static readonly Color BlackLabel = new Color(1f, 0.36f, 0.3f);

    public static event Action<EnemySwordsman, int> ActBegan; // n막이 시작되는 포효
    public static event Action<EnemySwordsman, int> ActEnded; // n막을 끝내는 처형의 칼이 꽂힌 순간

    int act = 1, startAct = 1;
    bool kneeling, blackBegun, rushing, dragOut;
    float rushAt, struckAt;

    public bool IsBlack => IsBoss && data.ThreeActs;
    public bool IsKneeling => kneeling;
    public string PhaseLabel => IsBlack ? act == 1 ? "1막  칼" : act == 2 ? "2막  벼락" : "3막  어둠" : phase2 ? "분노" : "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetBlackStatics() => ActBegan = ActEnded = null;

    // 이 막부터 (쓰러진 뒤 다시 도전할 때)
    public void BeginAtAct(int n) => act = startAct = Mathf.Clamp(n, 1, LastAct);

    void ResetBlack(bool restart = true)
    {
        if (!IsBlack) return;
        if (restart) act = startAct;
        foreach (DarkLamp l in yard) if (l != null) l.Lighted -= OnBlackLamp;
        yard.Clear();
        kneeling = blackBegun = rushing = dragOut = false;
        stormLeft = 0;
        KeeperShow();
    }

    // 매 프레임 (UpdateBoss)
    void UpdateBlack()
    {
        if (!IsBlack || state == State.Dead) return;
        if (wallStunned && state != State.Stun) wallStunned = false;
        if (kneeling && state != State.Stun && state != State.Executed)
        {
            kneeling = false;
            health = BossMaxHealth * KneelBack;
            DamageEvents.RaiseLabel(LabelSpot, "숨을 돌렸다", BlackLabel);
        }
        if (!introPlayed || state == State.BossIntro) return;
        if (!blackBegun) BeginBlack();
        if (rushing && state != State.ShadeGone && state != State.BossDashWindup && state != State.BossDash) EndRush();
        if (reviving || kneeling) return;

        if (stormLeft > 0 && localTime >= nextStrikeAt)
        {
            nextStrikeAt = localTime + data.RainInterval;
            stormLeft--;
            Vector3 at = target.position;
            if (stormLeft % 3 == 1 && playerController != null) at += Flat(playerController.velocity) * 0.45f; // 셋에 하나는 앞지름
            SkyStrike.Drop(at, data.RainRadius, data.RainDelay, data.RainDamage * DamageMul, FoeStrike * levelScale, false, true);
        }
        if (act == LastAct && localTime >= smotherAt && !rushing && !vanished && state != State.Stun && state != State.Executed && state != State.BossRoar) SmotherNear();
    }

    void BeginBlack()
    {
        blackBegun = true;
        foreach (DarkLamp l in Darkness.Lamps)
        {
            if (Darkness.Gap(l.transform.position, transform.position) > YardReach) continue;
            yard.Add(l);
            l.Lighted += OnBlackLamp;
        }
        if (startAct > 1) pendingPhase2 = true; // 이어서 도전하면 바로 그 막의 포효로
    }

    // 포효가 시작됨 (StartRoar)
    void BlackActBegins()
    {
        if (!IsBlack) return;
        stormReady = localTime + data.RoarTime + 1.2f;
        rushAt = localTime + data.RoarTime + 1f;
        stepAt = localTime + data.RoarTime + 9f;
        smotherAt = localTime + data.RoarTime + 9f;
        struckAt = 0f;
        ActBegan?.Invoke(this, act);
    }

    // ===== 막의 끝 =====
    // 체력이 다함. true면 여기서 처리 끝 (무릎을 꿇음). 처형이 끝낸 것이면 false → 부활하거나 쓰러짐
    bool BlackFalls()
    {
        if (!IsBlack) return false;
        if (state == State.Executed)
        {
            kneeling = false;
            stormLeft = 0;
            ActEnded?.Invoke(this, act);
            return false;
        }
        health = 1f;
        stormLeft = 0;
        EndRush();
        ReleaseGrabbedPlayer();
        ClearPerilous();
        ClearRain();
        kneeling = true;
        posture = MaxPosture;
        KillSlowMo.Play(0.3f, 0.7f);
        BreakPosture(-transform.forward, KneelTime, "무릎을 꿇었다");
        return true;
    }

    // ===== 2막: 벼락 =====
    bool TryBlackMove(float dist)
    {
        if (!IsBlack || localTime < attackReadyTime) return false;
        if (act == 2 && localTime >= stormReady)
        {
            stormReady = localTime + data.RainCooldown * CooldownScale;
            moveSpeed = 0f;
            if (animator.HasState(0, BossRoarHash)) animator.CrossFadeInFixedTime(BossRoarHash, 0.15f, 0, 0f);
            DamageEvents.RaiseLabel(LabelSpot, "흑뢰를 부른다!", BlackLabel);
            BossSound(BossSfx.Cue.RainCast);
            SetState(State.BossRain);
            return true;
        }
        if (act != LastAct) return false;
        if (localTime >= rushAt && LitLamps <= RushLamps && CanHide)
        {
            StartRush();
            return true;
        }
        if (localTime >= stepAt && dist <= StepReach && CanHide)
        {
            KeeperVanish(false);
            return true;
        }
        return false;
    }

    // 칼을 치켜들어 벼락을 끌어내린 뒤, 싸우는 동안 이어서 떨어짐 (UpdateBossRain)
    void UpdateBlackCall(float dt)
    {
        moveSpeed = 0f;
        FaceTarget(dt, 1f);
        if (stateTime < data.RainCastTime) return;
        Vector3 tip = transform.position + Vector3.up * 2.3f * transform.lossyScale.y;
        ThunderBolt3D.StrikeDark(tip + Vector3.up * 24f, tip, 1.3f, 3);
        BossSound(BossSfx.Cue.Thunder);
        stormLeft = data.RainCount;
        nextStrikeAt = localTime + 0.2f;
        attackReadyTime = localTime + 0.4f;
        PlayMoveState(0.25f);
        SetState(State.Chase);
    }

    // 벼락에 맞음 (BossReceiveDamage): 2막은 크게 휘청이고, 3막은 어둠에서 드러남
    void BlackStruck(ref DamageInfo info)
    {
        if (!IsBlack || !info.Lightning) return;
        if (act == LastAct && rushing)
        {
            DragOut(transform.position - info.Direction * 3f);
            return;
        }
        if (act != 2 || localTime < struckAt || postureBroken || !CanBreakNow()) return;
        struckAt = localTime + SelfStrikeEvery;
        stormLeft = 0;
        info.PostureDamage = 0f; // 체간은 아래에서 쌓음
        DamageEvents.RaiseLabel(LabelSpot, "제 벼락에 맞았다!", LampLabel);
        KeeperStagger(info.Direction, SelfStrikeStun, SelfStrikePosture);
    }

    // ===== 3막: 어둠 =====
    // 나에게 가까운 불부터 노림. 넷 넘게 켜져 있으면 둘씩
    void SmotherNear()
    {
        smotherAt = localTime + BlackSmotherEvery;
        for (int n = LitLamps >= 4 ? 2 : 1; n > 0; n--)
        {
            DarkLamp near = null;
            float best = float.MaxValue;
            foreach (DarkLamp l in yard)
            {
                if (l == null || !l.Lit || l.Smothering) continue;
                float d = Darkness.Gap(l.transform.position, target.position);
                if (d < best) { best = d; near = l; }
            }
            if (near == null) return;
            near.Smother(transform, BlackSmotherTime + 0.8f * (n - 1));
            DamageEvents.RaiseLabel(LabelSpot, "불을 삼킨다", BlackLabel);
        }
    }

    // 석등이 켜졌거나, 꺼지려던 것을 되살림
    void OnBlackLamp(DarkLamp lamp)
    {
        if (act != LastAct || !IsAlive || reviving || kneeling || state == State.BossRoar || targetHealth != null && targetHealth.IsDead) return;
        smotherAt = Mathf.Max(smotherAt, localTime + 5f);
        Vector3 from = lamp.transform.position;
        if (rushing || vanished) { DragOut(from); return; }
        if (wallStunned || Darkness.Gap(from, transform.position) > DarkLamp.Reach) return;
        Vector3 dir = Flat(transform.position - from);
        DamageEvents.RaiseLabel(LabelSpot, "빛에 눈이 멀었다", LampLabel);
        KeeperStagger(dir.sqrMagnitude > 0.01f ? dir.normalized : -transform.forward, BlindStun, BlindPosture);
    }

    // 번개가 곁에서 번쩍임 (Dazzle)
    void BlackDazzled(Vector3 from)
    {
        if (act == LastAct && rushing && state == State.BossDashWindup) DragOut(from);
    }

    // 칠흑 연참: 사라짐 → 눈빛 → 꿰뚫음을 되풀이
    void StartRush()
    {
        rushAt = localTime + RushEvery;
        KeeperVanish(false);
        rushing = true;
        dragOut = false;
        dashLeft = RushCount;
        goneTime = RushGone;
        DamageEvents.RaiseLabel(LabelSpot, "칠흑 연참!", BlackLabel);
    }

    void UpdateBlackGone()
    {
        if (!rushing) { UpdateKeeperGone(); return; }
        if (stateTime < goneTime) return;
        AppearAt(RushSpot());
        SetBodyVisible(!CanHide); // 어둠 속에서는 눈빛만. 등불 곁에서는 모습이 보임
        KindSound("Enemy/parry_tell", transform.position, 0.45f);
        BeginDashWindup(dashLeft == RushCount ? RushTell : RushNextTell);
    }

    // 화면에 보이는 쪽 어둠에서 (등 뒤에서 오면 읽을 수 없음)
    Vector3 RushSpot()
    {
        Vector3 view = bossCamera != null ? Flat(bossCamera.transform.forward) : Flat(target.forward);
        float yaw = Mathf.Atan2(view.x, view.z) * Mathf.Rad2Deg;
        for (int i = 0; i < 12; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, yaw + UnityEngine.Random.Range(-RushView, RushView) * (1f + i * 0.12f), 0f) * Vector3.forward;
            Vector3 want = target.position + dir * (RushRadius - i * 0.25f);
            if (NavMesh.SamplePosition(want, out NavMeshHit hit, 0.8f, NavMesh.AllAreas) && !WallBetween(target.position, hit.position)) return StealFx.Ground(hit.position, out _);
        }
        return RingSpot(yaw);
    }

    // 한 번 꿰뚫고 지나간 뒤 (EndDashLeg)
    void RushLegDone()
    {
        if (dragOut)
        {
            SetState(State.Chase); // 돌진 상태로 두면 DragOut이 다시 미룸
            DragOut(target.position);
            return;
        }
        if (dashLeft > 0)
        {
            ShadeFx.Puff(transform.position, 0.8f);
            goneTime = RushNextGone;
            SetState(State.ShadeGone);
            vanished = true;
            controller.enabled = false;
            SetBodyVisible(false);
            return;
        }
        EndRush();
        stunHeavy = false;
        stunDuration = data.DashRecovery;
        attackReadyTime = localTime + data.DashRecovery + 0.3f;
        PlayMoveState(0.2f);
        SetState(State.Stun); // 숨 고름 = 반격 기회
    }

    void EndRush()
    {
        if (!rushing && !vanished) return;
        rushing = dragOut = false;
        dashLeft = 0;
        IgnorePlayer(false);
        KeeperShow();
        SetBodyVisible(true);
    }

    // 어둠에서 끌려 나옴: 내 앞에 떨어져 크게 무너짐
    void DragOut(Vector3 light)
    {
        if (state == State.BossDash) // 꿰뚫는 중이면 멈춘 자리에서
        {
            dragOut = true;
            return;
        }
        bool hidden = vanished;
        EndRush();
        if (hidden)
        {
            Vector3 way = Flat(light - target.position);
            way = way.sqrMagnitude > 0.5f ? way.normalized : Flat(target.forward).normalized;
            Vector3 want = target.position + way * 3.6f;
            AppearAt(NavMesh.SamplePosition(want, out NavMeshHit hit, 2f, NavMesh.AllAreas) ? StealFx.Ground(hit.position, out _) : BehindTarget());
        }
        ThunderBolt3D.StrikeGold(transform.position + new Vector3(1.5f, 22f, -1f), transform.position, 1.4f, 3);
        DamageEvents.RaiseLabel(LabelSpot, "어둠에서 끌려 나왔다!", LampLabel);
        rushAt = Mathf.Max(rushAt, localTime + RushEvery * 0.8f);
        SetState(State.Chase); // 돌진 준비 · 사라짐에서 벗어난 뒤 휘청임
        Vector3 dir = Flat(transform.position - target.position);
        KeeperStagger(dir.sqrMagnitude > 0.01f ? dir.normalized : -transform.forward, DragStun, DragPosture);
    }
}
