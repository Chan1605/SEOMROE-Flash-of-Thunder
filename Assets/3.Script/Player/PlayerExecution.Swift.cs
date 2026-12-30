using UnityEngine;

// 일반 적의 처형: 파고들며 한 칼에 벰. 카메라를 돌리거나 시간을 멈추지 않아 싸움이 끊기지 않음 (약 0.35초)
//  짝 모션과 시네마틱 카메라는 처형 한 번으로 쓰러지지 않는 보스 · 이름 있는 강적(EnemySwordsman.GrandExecution)에게만
//  뇌기 · 회복 · 기술 강탈 같은 보상은 Executed로 똑같이 나감
public partial class PlayerExecution
{
    // from: 클립을 시작할 지점(초), cut: 칼이 몸을 지나는 지점(초)
    struct SwiftCut { public int state; public float from, cut; }

    static readonly SwiftCut[] SwiftCuts =
    {
        new SwiftCut { state = Animator.StringToHash("Combo_02_4"), from = 0.04f, cut = 0.2f }, // 낮게 파고들며 가로로
        new SwiftCut { state = Animator.StringToHash("Wave_05_4"), from = 0.02f, cut = 0.17f }, // 버티고 서서 크게 휘돌려
    };

    const float SwiftSpeed = 1.25f, SwiftGap = 1.35f, SwiftBite = 0.055f, SwiftSettle = 0.2f, SwiftGuard = 0.3f;

    bool swift;
    int swiftNext;
    float swiftTimer, swiftHitAt, swiftStep;
    SwiftCut swiftCut;

    void BeginSwift(EnemySwordsman enemy)
    {
        swift = true;
        swiftCut = SwiftCuts[swiftNext++ % SwiftCuts.Length];
        swiftTimer = 0f;
        swiftHitAt = (swiftCut.cut - swiftCut.from) / SwiftSpeed;
        swiftStep = Mathf.Max(0f, FlatDistance(enemy.transform) - SwiftGap);
        enemy.BeginSwiftExecuted(transform.position, swiftHitAt + 0.5f);
        animator.speed = SwiftSpeed;
        animator.CrossFadeInFixedTime(swiftCut.state, 0.03f, 0, swiftCut.from);
        if (swordTrail != null) swordTrail.SetEmitting(true);
    }

    void UpdateSwift()
    {
        float before = swiftTimer;
        swiftTimer += Time.deltaTime;
        if (!killed)
        {
            // 칼이 닿는 순간까지 적 앞으로 파고듦
            float step = swiftStep * (Mathf.Clamp01(swiftTimer / swiftHitAt) - Mathf.Clamp01(before / swiftHitAt));
            if (step > 0f && body != null && body.enabled) body.Move(transform.forward * step + Vector3.down * 0.02f);
            if (swiftTimer >= swiftHitAt) SwiftKill();
            return;
        }
        float since = swiftTimer - swiftHitAt;
        animator.speed = since < SwiftBite ? 0.06f : SwiftSpeed; // 칼이 박히는 짧은 멈칫
        if (since >= SwiftBite + 0.1f && swordTrail != null) swordTrail.SetEmitting(false);
        if (since >= SwiftBite + SwiftSettle) End();
    }

    void SwiftKill()
    {
        killed = true;
        if (victim == null || !victim.CanBeTargeted) return;
        Vector3 dir = transform.forward, chest = victim.transform.position + Vector3.up * 1.2f;
        victim.ReceiveDamage(new DamageInfo
        {
            Attacker = gameObject,
            Damage = 999f,
            InstantKill = true,
            Weight = AttackWeight.Execution,
            HitPoint = chest,
            Direction = dir
        });
        StealFx.Clash(chest - dir * 0.3f, 1.5f, 0.3f, Gear.Thunder);
        StealFx.Cut(chest, dir, 4.2f, Gear.Thunder);
        StealFx.Spray(chest, dir + Vector3.up * 0.3f, 22, 9f, Gear.Thunder);
        Darkness.Flash(chest, 0.7f);
        CombatTime.SlowEnemies(0.05f, SwiftBite + 0.03f, 0.1f);
        if (followCamera != null)
        {
            followCamera.Punch(0.09f, 0.04f, 0.05f, 0.24f, Random.value < 0.5f ? -1.6f : 1.6f);
            followCamera.Shake(0.15f, 0.14f);
        }
        if (health != null) health.SetInvulnerable(SwiftBite + SwiftSettle + SwiftGuard); // 끝난 직후 옆에서 맞지 않게
        Executed?.Invoke(victim);
    }
}
