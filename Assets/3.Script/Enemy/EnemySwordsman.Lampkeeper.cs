using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// 등지기 무명 (EnemyData.lampkeeper를 켠 보스): 보스 흐름(체간 · 부활 · 검기) 위에 불 끄기와 헛것을 얹음. 어둠과 석등은 Darkness · DarkLamp
//  불 끄기: 싸움이 시작되면 석등 둘을, 그 뒤로 주기마다 하나씩 거둠. 다 꺼지기 전에 번개나 칼로 치면 되살아나고 등지기가 휘청임
//  어둠 걸음: 등불 밖에서는 연기로 사라졌다가 등 뒤에서 벰 (자객과 같은 예고). 등불 곁에 서 있으면 못 함
//  헛것: 불이 둘 이하로 남으면 모습을 감췄다가 헛것들과 섞여 둘러섬. 헛것은 한 번 맞으면 흩어짐
//   번개가 번쩍이면 헛것은 눈빛만 남아 진짜가 드러남 / 진짜를 베면 휘청임 / 석등을 다시 켜면 헛것이 모두 걷히고 크게 무너짐
//  2페이즈: 석등을 한꺼번에 끄고 헛것이 하나 늘어남
public partial class EnemySwordsman
{
    const int OpeningDouse = 2, VeilLamps = 2;
    const float YardReach = 30f, SmotherFirst = 8f, SmotherEvery = 10f, SmotherEvery2 = 8f, SmotherTime = 3.5f;
    const float StepEvery = 8f, StepEvery2 = 6f, StepReach = 16f, StepGone = 0.95f;
    const float VeilFirst = 6f, VeilEvery = 20f, VeilEvery2 = 15f, VeilTime = 14f, VeilGone = 1.2f, VeilRadius = 5.6f, ExposeTime = 1.5f;
    const float RelightStun = 1.5f, FoundStun = 2.2f, VeilBreakStun = 3f;
    const float RelightPosture = 0.22f, FoundPosture = 0.2f, VeilBreakPosture = 0.45f, EchoDamage = 0.6f;
    static readonly Color LampLabel = new Color(1f, 0.82f, 0.45f), VeilLabel = new Color(0.72f, 0.62f, 0.9f);

    [Header("Lampkeeper")]
    [SerializeField] GameObject echoPrefab; // 헛것 (Swordsman_Echo)

    readonly List<EnemySwordsman> echoes = new List<EnemySwordsman>();
    readonly List<DarkLamp> yard = new List<DarkLamp>(); // 마당의 석등
    EnemySwordsman echoOf;    // 헛것이면 진짜 등지기
    bool keeperBegun, keeperRaged, veiled, veilStep;
    float smotherAt, stepAt, veilAt, veilEnd, exposedUntil, exposeLabelAt;

    bool IsKeeper => IsBoss && data.Lampkeeper;
    public bool IsEcho => echoOf != null;
    public bool HidesAmongEchoes => veiled && echoes.Count > 0;
    public int EchoCount => echoes.Count;

    void ResetKeeper()
    {
        if (!IsKeeper) return;
        foreach (DarkLamp l in yard) if (l != null) l.Lighted -= OnLampSaved;
        yard.Clear();
        ClearEchoes();
        keeperBegun = keeperRaged = veilStep = false;
        KeeperShow();
    }

    void ClearEchoes()
    {
        veiled = false;
        foreach (EnemySwordsman e in echoes) if (e != null) e.Fade();
        echoes.Clear();
    }

    void KeeperShow()
    {
        if (!vanished) return;
        vanished = false;
        controller.enabled = true;
        SetBodyVisible(true);
    }

    int LitLamps
    {
        get
        {
            int n = 0;
            foreach (DarkLamp l in yard) if (l != null && l.Lit) n++;
            return n;
        }
    }

    // 매 프레임 (UpdateBoss)
    void UpdateKeeper()
    {
        if (!IsKeeper || state == State.Dead) return;
        if (wallStunned && state != State.Stun) wallStunned = false;
        if (!introPlayed || state == State.BossIntro) return;
        if (!keeperBegun) BeginKeeper();

        if (veiled)
        {
            echoes.RemoveAll(e => e == null || !e.IsAlive);
            if (reviving || postureBroken || state == State.Executed || localTime >= veilEnd || echoes.Count == 0) EndVeil();
        }
        if (phase2 && !keeperRaged)
        {
            keeperRaged = true;
            foreach (DarkLamp l in yard) if (l != null) l.Douse();
            DamageEvents.RaiseLabel(LabelSpot, "모든 불이 꺼졌다", VeilLabel);
            smotherAt = localTime + SmotherEvery2 + 4f;
            veilAt = localTime + data.RoarTime + 0.8f;
            stepAt = localTime + data.RoarTime + 5f;
        }
        if (localTime >= smotherAt && !veiled && !vanished && !reviving && state != State.Stun && state != State.Executed) SmotherOne(SmotherTime);
    }

    Vector3 LabelSpot => transform.position + Vector3.up * 2.9f * transform.lossyScale.y;

    void BeginKeeper()
    {
        keeperBegun = true;
        foreach (DarkLamp l in Darkness.Lamps)
        {
            if (Darkness.Gap(l.transform.position, transform.position) > YardReach) continue;
            yard.Add(l);
            l.Lighted += OnLampSaved;
        }
        for (int i = 0; i < OpeningDouse; i++) SmotherOne(1.3f + 0.5f * i);
        smotherAt = localTime + SmotherFirst;
        stepAt = localTime + 5f;
        veilAt = localTime + VeilFirst;
    }

    // 플레이어에게서 가장 먼 불부터
    void SmotherOne(float seconds)
    {
        smotherAt = localTime + (phase2 ? SmotherEvery2 : SmotherEvery);
        DarkLamp far = null;
        float best = -1f;
        foreach (DarkLamp l in yard)
        {
            if (l == null || !l.Lit || l.Smothering) continue;
            float d = Darkness.Gap(l.transform.position, target.position);
            if (d > best) { best = d; far = l; }
        }
        if (far == null) return;
        far.Smother(transform, seconds);
        DamageEvents.RaiseLabel(LabelSpot, "불을 거둔다", VeilLabel);
    }

    // 석등이 되살아남
    void OnLampSaved(DarkLamp lamp)
    {
        if (!keeperBegun || !IsAlive || reviving || targetHealth != null && targetHealth.IsDead) return;
        smotherAt = Mathf.Max(smotherAt, localTime + 6f);
        bool broken = veiled || vanished;
        if (veiled) EndVeil();
        KeeperShow();
        Vector3 from = lamp.transform.position, dir = Flat(transform.position - from);
        ThunderBolt3D.StrikeGold(transform.position + new Vector3(1.5f, 22f, -1f), transform.position, 1.3f, 3);
        DamageEvents.RaiseLabel(LabelSpot, broken ? "헛것이 걷혔다!" : "불이 살아났다!", LampLabel);
        KeeperStagger(dir.sqrMagnitude > 0.01f ? dir.normalized : -transform.forward, broken ? VeilBreakStun : RelightStun, broken ? VeilBreakPosture : RelightPosture);
    }

    void KeeperStagger(Vector3 dir, float seconds, float postureShare)
    {
        if (postureBroken || !CanBreakNow()) return;
        if (swingActive) EndSwing();
        currentAttack = null;
        ClearPerilous();
        DestroyTelegraph();
        moveSpeed = 0f;
        wallStunned = true; // 휘청이는 동안은 피해를 그대로 받음
        stunDuration = seconds;
        attackReadyTime = Mathf.Max(attackReadyTime, localTime + seconds + 0.3f);
        stepAt = Mathf.Max(stepAt, localTime + seconds + 2.5f);
        animator.CrossFadeInFixedTime(GuardBreakHash, 0.05f, 0, 0f);
        animLockUntil = localTime + 0.8f;
        SetState(State.Stun);
        Push(dir, data.HeavyKnockback);
        Flash(guardBreakColor);
        BossSound(BossSfx.Cue.LeapLand);
        if (bossCamera != null) bossCamera.Shake(0.2f, 0.25f);
        AddPosture(MaxPosture * postureShare, dir);
    }

    // ===== 사라지는 기술 =====
    bool TryKeeperMove(float dist)
    {
        if (!IsKeeper || !keeperBegun || localTime < attackReadyTime) return false;
        if (!veiled && echoPrefab != null && localTime >= veilAt && LitLamps <= VeilLamps)
        {
            KeeperVanish(true);
            return true;
        }
        if (!veiled && localTime >= stepAt && dist <= StepReach && CanHide)
        {
            KeeperVanish(false);
            return true;
        }
        return false;
    }

    void KeeperVanish(bool forVeil)
    {
        veilStep = forVeil;
        moveSpeed = 0f;
        goneTime = forVeil ? VeilGone : StepGone;
        omenShown = false;
        stepAt = localTime + (phase2 ? StepEvery2 : StepEvery);
        SetState(State.ShadeGone);
        vanished = true;
        controller.enabled = false;
        SetBodyVisible(false);
        ShadeFx.Puff(transform.position, 1.3f);
        BossSound(BossSfx.Cue.DashTell);
        if (forVeil) DamageEvents.RaiseLabel(LabelSpot, "어둠 속으로 숨었다", VeilLabel);
    }

    void UpdateKeeperGone()
    {
        if (veilStep)
        {
            if (stateTime >= goneTime) Surround();
            return;
        }
        if (!omenShown && stateTime >= goneTime - OmenTime)
        {
            omenShown = true;
            appearAt = BehindTarget();
            ShadeFx.Omen(appearAt, OmenTime);
            KindSound("Enemy/parry_tell", appearAt, 0.35f);
        }
        if (stateTime < goneTime) return;
        AppearAt(appearAt);
        StartQuickWindup(1f);
        animator.CrossFadeInFixedTime(ChargeWindupHash, 0.05f, 0, 0f);
    }

    void AppearAt(Vector3 at)
    {
        Vector3 to = Flat(target.position - at);
        transform.SetPositionAndRotation(at, to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to) : transform.rotation);
        verticalVelocity = 0f;
        ShadeFx.Puff(at, 0.9f);
        KeeperShow();
    }

    // 플레이어를 둘러싼 자리에 헛것들과 섞여 나타남
    void Surround()
    {
        int count = phase2 ? 4 : 3, mine = Random.Range(0, count + 1);
        float turn = Random.Range(0f, 360f);
        var spots = new List<Vector3>();
        for (int i = 0; i <= count; i++) spots.Add(RingSpot(turn + 360f * i / (count + 1)));
        for (int i = 0; i <= count; i++)
        {
            if (i == mine) continue;
            Vector3 to = Flat(target.position - spots[i]);
            var go = Instantiate(echoPrefab, spots[i], Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to : Vector3.forward), transform.parent);
            var e = go.GetComponent<EnemySwordsman>();
            e.BecomeEcho(this);
            echoes.Add(e);
            ShadeFx.Puff(spots[i], 0.9f);
        }
        AppearAt(spots[mine]);
        veiled = true;
        exposedUntil = 0f;
        veilEnd = localTime + VeilTime;
        attackReadyTime = localTime + Random.Range(1f, 2f);
        PlayMoveState(0.1f);
        SetState(State.Chase);
    }

    Vector3 RingSpot(float angle)
    {
        for (float r = VeilRadius; r > 2f; r -= 0.9f)
        {
            Vector3 want = target.position + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * r;
            if (NavMesh.SamplePosition(want, out NavMeshHit hit, 0.8f, NavMesh.AllAreas) && !WallBetween(target.position, hit.position)) return StealFx.Ground(hit.position, out _);
        }
        return BehindTarget();
    }

    void EndVeil()
    {
        ClearEchoes();
        veilAt = localTime + (phase2 ? VeilEvery2 : VeilEvery);
        stepAt = Mathf.Max(stepAt, localTime + 4f);
    }

    // 번개가 번쩍임: 헛것은 몸이 비쳐 눈빛만 남음
    void Expose()
    {
        exposedUntil = localTime + ExposeTime;
        foreach (EnemySwordsman e in echoes) if (e != null) e.exposedUntil = e.localTime + ExposeTime;
        if (localTime < exposeLabelAt) return;
        exposeLabelAt = localTime + 3f;
        DamageEvents.RaiseLabel(LabelSpot, "드러났다", DazzleLabel);
    }

    // 진짜를 벰
    void KeeperFound(DamageInfo info)
    {
        if (!veiled || info.Damage <= 0f) return;
        EndVeil();
        DamageEvents.RaiseLabel(LabelSpot, "진짜를 찾았다!", LampLabel);
        KeeperStagger(info.Direction, FoundStun, FoundPosture);
    }

    // ===== 헛것 =====
    void BecomeEcho(EnemySwordsman keeper)
    {
        echoOf = keeper;
        bodyTint = keeper.BaseTint; // 2페이즈에도 같은 빛깔
        DisableRespawn();
        MarkTemporary();
        ApplyScaling(1f, keeper.damageScale * EchoDamage, 0f);
        Renderer[] his = keeper.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            Renderer same = System.Array.Find(his, o => o.name == r.name);
            if (same != null) r.sharedMaterials = same.sharedMaterials; // 진짜가 든 검까지 그대로 베낌
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 그림자가 없음
        }
        attackReadyTime = Random.Range(0.8f, 2.6f);
        Alert();
    }

    bool echoHidden;

    void UpdateEcho()
    {
        if (!IsEcho) return;
        bool hide = localTime < exposedUntil;
        if (hide == echoHidden) return;
        echoHidden = hide;
        SetBodyVisible(!hide);
    }

    void Fade()
    {
        if (state == State.Dead) return;
        if (swingActive) EndSwing();
        SetState(State.Dead);
        controller.enabled = false;
        SetBodyVisible(false);
        ShadeFx.Puff(transform.position, 0.9f);
        Destroy(gameObject);
    }
}
