using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 주술사(EnemyKind.Shaman): 뒤에 서서 동료에게 번개 옷을 입힘. 혼자 남으면 플레이어 발밑에 벼락을 부름
//  번개 옷: 받는 피해가 크게 줄고 휘청이지 않음. 주술사와 번개 줄로 이어져 있어 누가 입혔는지 보임
//  대응: 주술사를 베거나 크게 휘청이게 하면 이어진 적이 모두 무너짐(처형 기회) · 패링과 벼락은 그 적의 옷만 벗김
//  처형: 받아칠 칼도 화살도 없으므로 크게 휘청이거나(강공격 · 마무리 타 · 제가 부른 벼락) 주문을 외다 맞으면 무너져 처형 기회가 열림
public partial class EnemySwordsman
{
    const float VeilReach = 18f, VeilHold = 24f, VeilDamage = 0.25f, VeilCollapse = 2.2f, VeilRest = 9f;
    const float BoltRadius = 2f, BoltDelay = 1f, BoltGap = 0.42f, BoltFoeDamage = 16f; // 끌어들여 맞히면 휘청이되, 주술사가 제 편을 다 쓰러뜨리지는 않게
    const int MaxVeils = 3, Bolts = 3;
    const float ShamanFall = 2.2f; // 무너져 있는 시간 = 처형 기회

    readonly List<EnemySwordsman> links = new List<EnemySwordsman>(); // 내가 옷을 입힌 동료
    EnemySwordsman veiler;                                           // 나에게 옷을 입힌 주술사
    float veilReady;
    bool castingVeil, castDone;

    public bool IsVeiled => veiler != null && veiler.isActiveAndEnabled && veiler.state != State.Dead;
    public Vector3 StaffTip => kit != null ? kit.StaffTip : transform.position + Vector3.up * 2f;

    void UpdateShamanChase(float dist, float dt)
    {
        links.RemoveAll(e => e == null || e.veiler != this);
        if (TooClose(dist)) return;
        if (localTime >= attackReadyTime)
        {
            bool veil = localTime >= veilReady && FindBare().Count > 0;
            if (veil || CanShoot(dist))
            {
                if (!veil) nextRanged = Time.time + RangedGap;
                StopStrafe();
                moveSpeed = 0f;
                castingVeil = veil;
                castDone = false;
                SetState(State.ShamanCast);
                kit.Raise(data.SkillWindup);
                KindSound("Foe/chant", transform.position, 0.55f);
                return;
            }
        }
        KeepRange(dist, dt);
    }

    // 아직 옷을 입지 않은 가까운 동료부터
    List<EnemySwordsman> FindBare()
    {
        var bare = new List<EnemySwordsman>();
        foreach (EnemySwordsman e in alive)
        {
            if (e == null || e == this || e.pack != pack || e.IsShaman || e.IsBoss || e.trainer || e.passive || e.IsVeiled || !e.isActiveAndEnabled) continue;
            if (e.state == State.Dead || e.state == State.Stun || e.state == State.Executed || e.state == State.Airborne || e.state == State.Downed) continue;
            if (Flat(e.transform.position - transform.position).magnitude <= VeilReach) bare.Add(e);
        }
        bare.Sort((a, b) => (a.transform.position - transform.position).sqrMagnitude.CompareTo((b.transform.position - transform.position).sqrMagnitude));
        int room = Mathf.Max(0, MaxVeils - links.Count);
        if (bare.Count > room) bare.RemoveRange(room, bare.Count - room);
        return bare;
    }

    void UpdateShamanCast(float dt)
    {
        moveSpeed = 0f;
        FaceTarget(dt, 0.6f);
        kit.Aim(target.position, Mathf.Clamp01(stateTime / data.SkillWindup));
        if (!castDone && stateTime >= data.SkillWindup)
        {
            castDone = true;
            if (castingVeil) CastVeil();
            else StartCoroutine(CallBolts());
        }
        if (stateTime < data.SkillWindup + 0.5f) return;
        attackReadyTime = localTime + (castingVeil ? 1.5f : data.AttackCooldown);
        SetState(State.Chase);
        PlayMoveState(0.2f);
    }

    void CastVeil()
    {
        veilReady = localTime + VeilRest;
        foreach (EnemySwordsman e in FindBare())
        {
            links.Add(e);
            e.veiler = this;
            VeilFx.Create(this, e);
            StealFx.Bolt(StaffTip, e.transform.position + Vector3.up * 1.2f, 0.4f, 2, 0.35f, StealFx.Blue);
        }
        StealFx.Clash(StaffTip, 1.6f, 0.4f, StealFx.Blue);
        KindSound("Boss/boss_thunder_02", transform.position, 0.28f);
    }

    IEnumerator CallBolts()
    {
        for (int i = 0; i < Bolts; i++)
        {
            if (state == State.Dead || state == State.Executed || target == null) yield break;
            Vector3 at = StealFx.Ground(target.position + (i == 0 ? Vector3.zero : targetVelocity * 0.5f), out _);
            SkyStrike.Drop(at, BoltRadius, BoltDelay, data.SkillDamage * DamageMul, BoltFoeDamage * healthScale);
            for (float t = 0f; t < BoltGap; t += CombatTime.EnemyDeltaTime)
            {
                TrackTarget(CombatTime.EnemyDeltaTime);
                yield return null;
            }
        }
    }

    // 맞고 무너지는지 (EnterStun). 가벼운 한 대는 주문을 외는 중일 때만
    bool ShamanFalls(bool heavy) => IsShaman && (heavy || state == State.ShamanCast);

    // 칼에 쓰러질 일격은 한 번 버티고 무너짐: 몸이 약해 한두 번에 죽어도 처형할 틈이 꼭 한 번은 오게
    //  이어지던 연타에 바로 죽지 않게 SpareTime 동안은 계속 버팀. 일섬 · 빼앗은 기술 · 벼락에는 그대로 쓰러짐
    const float SpareTime = 0.45f;
    float spareUntil = -1f;
    bool spared;

    bool ShamanEndures(DamageInfo info)
    {
        if (!IsShaman || info.InstantKill || info.ForceKill || info.Lightning || info.Launch > 0f || info.Slam) return false;
        if (info.Weight != AttackWeight.Light && info.Weight != AttackWeight.Heavy || health - info.Damage > 0f) return false;
        if (state == State.Airborne || state == State.Downed || state == State.Executed) return false;
        if (spared) return localTime < spareUntil;
        spared = true;
        spareUntil = localTime + SpareTime;
        return true;
    }

    // ===== 이어진 줄이 끊어짐 =====
    void BreakLinks(bool collapse)
    {
        if (links.Count == 0) return;
        var cut = new List<EnemySwordsman>(links);
        links.Clear();
        veilReady = localTime + VeilRest;
        foreach (EnemySwordsman e in cut)
        {
            if (e == null || e.veiler != this) continue;
            e.veiler = null;
            if (!collapse || e.state == State.Dead) continue;
            StealFx.Bolt(StaffTip, e.transform.position + Vector3.up * 1.2f, 0.5f, 3, 0.35f, StealFx.Blue);
            StealFx.Clash(e.transform.position + Vector3.up * 1.2f, 1.7f, 0.4f, StealFx.Blue);
            Vector3 away = Flat(e.transform.position - transform.position);
            e.Collapse(away.sqrMagnitude > 0.01f ? away.normalized : -e.transform.forward, VeilCollapse);
        }
        if (collapse) KindSound("Foe/shatter", transform.position, 0.7f);
    }

    // 이 적의 옷만 벗겨짐 (패링 · 벼락 · 즉사기)
    void DropVeil()
    {
        if (veiler == null) return;
        veiler.links.Remove(this);
        veiler = null;
        KindSound("Foe/shatter", transform.position, 0.5f);
        StealFx.Clash(transform.position + Vector3.up * 1.2f, 1.4f, 0.35f, StealFx.Blue);
    }

    // true = 옷이 막아 줌: 피해가 줄고 휘청이지 않음
    bool VeilTakes(DamageInfo info)
    {
        if (!IsVeiled) return false;
        if (info.Lightning || info.InstantKill || info.ForceKill || info.Weight == AttackWeight.Execution)
        {
            DropVeil();
            return false;
        }
        info.Damage *= VeilDamage;
        DamageEvents.Raise(transform.position + Vector3.up * 2f, info);
        health -= info.Damage;
        Flash(guardBlockColor);
        StealFx.Spray(info.HitPoint.sqrMagnitude > 0.01f ? info.HitPoint : transform.position + Vector3.up * 1.2f, -info.Direction, 12, 6f, StealFx.Blue);
        veilHitAt = Time.time;
        if (health <= 0f)
        {
            DropVeil();
            Die();
        }
        return true;
    }

    float veilHitAt = -9f;
    public float VeilFlash => Mathf.Clamp01(1f - (Time.time - veilHitAt) * 5f);
    bool VeilStretched => veiler != null && Flat(veiler.transform.position - transform.position).magnitude > VeilHold;

    void UpdateVeil()
    {
        if (veiler != null && (!IsVeiled || VeilStretched)) DropVeil();
    }
}
