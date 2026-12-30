using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 궁수 · 자객 · 주술사에게서 빼앗는 기술
//  쫓는 화살: 검붉은 화살 다섯 대가 떠올랐다가 앞쪽 적들을 하나씩 쫓아감 (뒤에 숨은 궁수 · 주술사까지 닿음)
//  그림자 베기: 가까운 적들의 등 뒤로 차례차례 옮겨 가며 벰. 그동안 맞지 않음
//  낙뢰 부름: 둘레의 적마다 흑뢰를 떨어뜨림. 벼락이라 가드 · 번개 옷 · 철벽을 깨고, 곁의 뇌석도 깨움
public partial class PlayerSteal
{
    // 쫓는 화살
    //  세 기술 모두 강화(ArtUpgrades)로 수와 모양이 바뀜
    const float DartAt = 0.12f, DartGap = 0.055f, DartRecovery = 0.34f, DartDamage = 30f, DartRange = 24f, DartAngle = 75f, VolleyCooldown = 4f;
    // 그림자 베기
    const float EchoAt = 0.42f;
    const float HopTime = 0.13f, HopReach = 9f, HopDamage = 56f, HopPast = 1.5f, BlinkEnd = 0.3f, BlinkCooldown = 5f;
    // 낙뢰 부름
    const int MaxBolts = 6;
    const float RoundGap = 0.5f, BranchReach = 6.5f;
    const float StormAt = 0.32f, StormGap = 0.07f, StormRecovery = 0.4f, StormReach = 13f, StormRadius = 1.9f, StormDamage = 58f, StormCooldown = 5.5f;

    // 뇌광 연참 (흑뢰의 기술)
    const int LegCount = 3;
    const float LegTime = 0.17f, LegGap = 0.07f, LegPast = 4.2f, LegReach = 15f, LegDamage = 58f, LegWidth = 1.7f, LastAt = 0.16f, LastRadius = 3.4f, LastDamage = 95f, ThunderEnd = 0.45f, ThunderCooldown = 8f;

    int shots, darts;
    readonly List<EnemySwordsman> prey = new List<EnemySwordsman>();

    // 가까운 순서로 겨눌 적들. angle 180이면 사방
    void Hunt(float range, float angle, int max)
    {
        prey.Clear();
        foreach (EnemySwordsman e in EnemySwordsman.Alive)
        {
            if (e == null || !e.CanBeTargeted) continue;
            Vector3 d = Flat(e.transform.position - transform.position);
            if (d.magnitude <= range && (angle >= 180f || Vector3.Angle(direction, d) <= angle)) prey.Add(e);
        }
        prey.Sort((a, b) => (a.transform.position - transform.position).sqrMagnitude.CompareTo((b.transform.position - transform.position).sqrMagnitude));
        if (prey.Count > max) prey.RemoveRange(max, prey.Count - max);
    }

    // --- 쫓는 화살 ---
    void StartVolley()
    {
        phase = Phase.Volley;
        shots = 0;
        darts = ArtUpgrades.VolleyDarts;
        Hunt(DartRange, DartAngle, darts);
        animator.CrossFadeInFixedTime(WaveHash, 0.04f, 0, 0f);
    }

    void UpdateVolley()
    {
        float gap = DartGap * 5f / darts; // 많아져도 쏘는 시간은 그대로
        while (shots < darts && timer >= DartAt + shots * gap)
        {
            float side = (shots - (darts - 1) * 0.5f) / ((darts - 1) * 0.5f); // -1 ~ 1
            Vector3 right = Vector3.Cross(Vector3.up, direction);
            Vector3 from = transform.position + right * side * 1.1f + Vector3.up * (1.9f - 0.45f * side * side) - direction * 0.2f;
            Vector3 dir = (direction + right * side * 0.55f + Vector3.up * 0.28f).normalized;
            StealDart.Fire(gameObject, from, dir, prey.Count > 0 ? prey[shots % prey.Count] : null, DartDamage * power * (stats != null ? stats.AttackPower : 1f), look);
            shots++;
            if (followCamera != null) followCamera.Shake(0.05f, 0.08f);
        }
        if (timer >= DartAt + darts * gap + DartRecovery) End(true);
    }

    // --- 그림자 베기 ---
    void StartBlink()
    {
        phase = Phase.Blink;
        shots = 0;
        Hunt(HopReach, 180f, ArtUpgrades.BlinkHops);
        int alone = ArtUpgrades.BlinkHops / 2; // 혼자 있는 적은 두 번 벰 (강화하면 셋 · 넷)
        while (prey.Count > 0 && prey.Count < alone) prey.Add(prey[prey.Count - (prey.Count > 1 ? 2 : 1)]);
        health.SetInvulnerable(HopTime * Mathf.Max(1, prey.Count) + BlinkEnd + 0.15f);
        controller.enabled = false;
        ShadeFx.Puff(transform.position, 0.6f);
        Hop();
    }

    void Hop()
    {
        from = transform.position;
        EnemySwordsman e = shots < prey.Count ? prey[shots] : null;
        if (e != null && e.CanBeTargeted)
        {
            Vector3 through = Flat(e.transform.position - from);
            through = through.sqrMagnitude > 0.01f ? through.normalized : direction;
            direction = Quaternion.Euler(0f, shots % 2 == 0 ? 14f : -14f, 0f) * through; // 지나온 길이 겹치지 않게 살짝 비껴감
            to = charge.ClampByObstacles(from, e.transform.position + direction * HopPast);
        }
        else to = charge.ClampByObstacles(from, from + direction * (prey.Count == 0 ? 6f : 2f));
        to.y = StealFx.Ground(to, out _).y;
        transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        animator.CrossFadeInFixedTime(shots % 2 == 0 ? RushHash : SmashHash, 0.02f, 0, 0f);
        if (afterimage != null) afterimage.Spawn(GhostColor);
        StealFx.Path(from + Vector3.up * 1.05f, to + Vector3.up * 1.05f, HopTime * 0.8f, 0.4f, look);
        struck = false;
    }

    void UpdateBlink()
    {
        float t = Mathf.Clamp01((timer - shots * HopTime) / (HopTime * 0.75f));
        if (shots < Mathf.Max(1, prey.Count))
        {
            transform.position = Vector3.Lerp(from, to, 1f - (1f - t) * (1f - t));
            if (!struck && t >= 0.5f)
            {
                struck = true;
                EnemySwordsman e = shots < prey.Count ? prey[shots] : null;
                Collider body = e != null ? e.GetComponent<Collider>() : null;
                hits.Clear(); // 혼자 있는 적은 다시 맞음
                if (body != null && Hit(body, HopDamage, 15f, direction, 0f))
                {
                    StealFx.Cut(Chest(body), direction, 3.4f, look);
                    if (ArtUpgrades.SiphonGauge > 0f && TryGetComponent(out PlayerThunder thunder)) thunder.Add(ArtUpgrades.SiphonGauge);
                    if (ArtUpgrades.EchoDamage > 0f) StartCoroutine(ShadowCut(e, direction, power * ArtUpgrades.EchoDamage, look));
                }
            }
            if (timer < (shots + 1) * HopTime) return;
            transform.position = to;
            shots++;
            if (shots < prey.Count) { Hop(); return; }
            controller.enabled = true;
            EnemySwordsman last = prey.Count > 0 ? prey[prey.Count - 1] : null;
            if (last != null && last.CanBeTargeted) // 마지막에 벤 적을 돌아봄
            {
                Vector3 back = Flat(last.transform.position - transform.position);
                if (back.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(back);
            }
            ShadeFx.Puff(transform.position, 0.4f);
            if (hitCount > 0) CombatTime.SlowEnemies(0.03f, 0.12f, 0.08f);
            return;
        }
        if (timer >= Mathf.Max(1, prey.Count) * HopTime + BlinkEnd) End(true);
    }

    // 벤 자리에 남은 그림자가 뒤늦게 엇갈려 벰
    IEnumerator ShadowCut(EnemySwordsman e, Vector3 dir, float strength, StealFx.Palette color)
    {
        yield return new WaitForSeconds(EchoAt);
        if (e == null || !e.CanBeTargeted) yield break;
        Vector3 chest = e.transform.position + Vector3.up * 1.2f;
        ShadeFx.Puff(e.transform.position - dir * 0.9f, 0.45f);
        StealFx.Cut(chest, Vector3.Cross(Vector3.up, dir) + Vector3.up * 0.5f, 3.6f, color);
        Late(e, HopDamage * strength, 10f, dir, false);
    }

    // 기술이 끝난 뒤에 들어가는 피해 (남은 그림자 · 번지는 벼락 · 이어치기)
    void Late(EnemySwordsman e, float damage, float posture, Vector3 dir, bool lightning) => e.ReceiveDamage(new DamageInfo
    {
        Attacker = gameObject, Damage = damage * (stats != null ? stats.AttackPower : 1f), PostureDamage = posture, Weight = AttackWeight.Heavy, BreakArmor = true,
        Lightning = lightning, HitPoint = e.transform.position + Vector3.up * 1.2f, Direction = dir
    });

    // --- 뇌광 연참: 흑뢰처럼 번개가 되어 세 번 꿰뚫고, 끝에 검은 벼락을 떨어뜨림. 지나간 길이 번쩍여 어둠 속의 석등이 켜짐 ---
    void StartThunder()
    {
        phase = Phase.Thunder;
        shots = 0;
        look = StealFx.Foe;
        health.SetInvulnerable((LegTime + LegGap) * LegCount + LastAt + 0.3f);
        controller.enabled = false;
        Leg();
    }

    void Leg()
    {
        Hunt(LegReach, 180f, 1);
        from = transform.position;
        Vector3 aim = prey.Count > 0 ? Flat(prey[0].transform.position - from) : direction;
        float far = prey.Count > 0 ? aim.magnitude + LegPast : 7f;
        if (aim.sqrMagnitude > 0.04f) direction = aim.normalized;
        else if (shots > 0) direction = -direction;
        if (prey.Count > 0) direction = Quaternion.Euler(0f, shots == 0 ? 0f : shots == 1 ? 11f : -11f, 0f) * direction; // 지나온 길과 엇갈리게
        to = charge.ClampByObstacles(from, from + direction * far);
        to.y = StealFx.Ground(to, out _).y;
        transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        animator.CrossFadeInFixedTime(shots % 2 == 0 ? RushHash : SmashHash, 0.02f, 0, 0f);
        if (afterimage != null) afterimage.Emit(LegTime, GhostColor);
        if (followCamera != null) followCamera.HoldFollow(0.05f);
        StealFx.Path(from + Vector3.up * 1.05f, to + Vector3.up * 1.05f, LegTime, 0.4f, look);
        ThunderBolt3D.StrikeDark(from + Vector3.up * 1.2f, to + Vector3.up * 1.2f, 0.8f, 3);
        Darkness.Flash(from, 0.8f);
        Darkness.Flash(Vector3.Lerp(from, to, 0.5f), 1f);
        Darkness.Flash(to, 1f);
        AudioClip clip = Resources.Load<AudioClip>("Audio/Boss/boss_dash");
        if (clip == null) clip = Resources.Load<AudioClip>("Audio/Boss/boss_thunder_03");
        if (clip != null) AudioSource.PlayClipAtPoint(clip, from, 0.6f * AudioOptions.SfxVolume);
        hits.Clear();
        struck = false;
    }

    void UpdateThunder()
    {
        float step = LegTime + LegGap;
        if (shots < LegCount)
        {
            float t = Mathf.Clamp01((timer - shots * step) / LegTime);
            Vector3 before = transform.position;
            transform.position = Vector3.Lerp(from, to, t);
            bolting = true;
            int count = Physics.OverlapCapsuleNonAlloc(before + Vector3.up, transform.position + Vector3.up, LegWidth, buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (Hit(buffer[i], LegDamage, 16f, direction, 0f)) StealFx.Cut(Chest(buffer[i]), direction, 3.4f, look);
            bolting = false;
            if (timer < (shots + 1) * step) return;
            transform.position = to;
            shots++;
            if (shots < LegCount) { Leg(); return; }
            controller.enabled = true;
            Hunt(LegReach, 180f, 1);
            if (prey.Count > 0)
            {
                Vector3 back = Flat(prey[0].transform.position - transform.position);
                if (back.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(direction = back.normalized);
            }
            animator.CrossFadeInFixedTime(BlastHash, 0.04f, 0, 0f);
            hits.Clear();
            return;
        }
        float rest = timer - LegCount * step;
        if (!struck && rest >= LastAt)
        {
            struck = true;
            EnemySwordsman e = prey.Count > 0 ? prey[0] : null;
            Vector3 ground = StealFx.Ground(e != null && e.CanBeTargeted ? e.transform.position : transform.position + direction * 3f, out Vector3 normal);
            ThunderBolt3D.StrikeDark(ground + new Vector3(2f, 28f, -1f), ground, 1.8f, 4);
            StealFx.Shock(ground, normal, LastRadius + 0.8f, 1.3f, look);
            bolting = true;
            int count = Physics.OverlapSphereNonAlloc(ground + Vector3.up * 0.8f, LastRadius, buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) Hit(buffer[i], LastDamage, 35f, direction, 0f);
            bolting = false;
            BoltAftermath(ground, LastRadius);
            if (hitCount > 0) CombatTime.SlowEnemies(0.03f, 0.12f, 0.08f);
        }
        if (rest >= LastAt + ThunderEnd) End(true);
    }

    // --- 낙뢰 부름 ---
    void StartStorm()
    {
        phase = Phase.Storm;
        shots = 0;
        animator.CrossFadeInFixedTime(BraceHash, 0.05f, 0, 0f);
        StealFx.Bolt(transform.position + Vector3.up * 14f, transform.position + Vector3.up * 2f, 0.4f, 3, 0.35f, look); // 칼로 먼저 끌어내림
        StealFx.Spray(transform.position + Vector3.up * 1.8f, Vector3.up, 20, 5f, look);
    }

    void UpdateStorm()
    {
        if (!struck && timer >= StormAt)
        {
            struck = true;
            Hunt(StormReach, 180f, MaxBolts);
            animator.CrossFadeInFixedTime(BlastHash, 0.04f, 0, 0f);
        }
        int total = Mathf.Max(1, prey.Count);
        if (struck && shots == 0 && ArtUpgrades.StormRounds > 1) StartCoroutine(MoreRounds(new List<EnemySwordsman>(prey), power, look));
        while (struck && shots < total && timer >= StormAt + shots * StormGap)
        {
            EnemySwordsman e = shots < prey.Count ? prey[shots] : null;
            shots++;
            BoltAt(e != null ? e.transform.position : transform.position + direction * 4.5f);
        }
        if (struck && timer >= StormAt + total * StormGap + StormRecovery) End(true);
    }

    void BoltAt(Vector3 at)
    {
        Vector3 ground = StealFx.Ground(at, out Vector3 normal);
        Vector2 j = Random.insideUnitCircle * 3f;
        ThunderBolt3D.StrikeDark(ground + new Vector3(j.x, 28f, j.y), ground, 1.1f, 3);
        float radius = StormRadius * ArtUpgrades.TempestRadius;
        StealFx.Shock(ground, normal, radius + 0.5f, 0.9f, look);
        bolting = true;
        int count = Physics.OverlapSphereNonAlloc(ground + Vector3.up * 0.8f, radius, buffer, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++) Hit(buffer[i], StormDamage * ArtUpgrades.TempestDamage, 30f, Flat(buffer[i].transform.position - transform.position).normalized, 0f); // 한 적은 한 번만
        bolting = false;
        BoltAftermath(ground, radius);
        Spread(ground, power, look);
    }

    void BoltAftermath(Vector3 ground, float radius)
    {
        SkyStrike.Announce(ground, radius);
        Darkness.Flash(ground);
        AudioClip clip = Resources.Load<AudioClip>("Audio/Boss/boss_thunder_0" + Random.Range(1, 4));
        if (clip != null) AudioSource.PlayClipAtPoint(clip, ground, 0.55f * AudioOptions.SfxVolume);
        if (followCamera != null) followCamera.Shake(0.16f, 0.18f);
    }

    // 번지는 벼락: 떨어진 자리에서 가까운 적에게 번개가 튐
    void Spread(Vector3 at, float strength, StealFx.Palette color)
    {
        int left = ArtUpgrades.BranchTargets;
        if (left == 0) return;
        var near = new List<EnemySwordsman>();
        foreach (EnemySwordsman e in EnemySwordsman.Alive)
            if (e != null && e.CanBeTargeted && Flat(e.transform.position - at).magnitude is > 0.8f and <= BranchReach) near.Add(e);
        near.Sort((a, b) => (a.transform.position - at).sqrMagnitude.CompareTo((b.transform.position - at).sqrMagnitude));
        for (int i = 0; i < near.Count && i < left; i++)
        {
            Vector3 chest = near[i].transform.position + Vector3.up * 1.2f;
            StealFx.Bolt(at + Vector3.up * 0.8f, chest, 0.22f, 2, 0.28f, color);
            StealFx.Clash(chest, 0.6f, 0.2f, color);
            Late(near[i], StormDamage * ArtUpgrades.TempestDamage * ArtUpgrades.BranchDamage * strength, 15f, Flat(near[i].transform.position - at).normalized, true);
        }
    }

    // 이어치기: 같은 적들에게 한 차례씩 더
    IEnumerator MoreRounds(List<EnemySwordsman> marks, float strength, StealFx.Palette color)
    {
        float radius = StormRadius * ArtUpgrades.TempestRadius;
        for (int r = 1; r < ArtUpgrades.StormRounds; r++)
        {
            yield return new WaitForSeconds(RoundGap);
            foreach (EnemySwordsman mark in marks)
            {
                if (mark == null || !mark.CanBeTargeted) continue;
                Vector3 ground = StealFx.Ground(mark.transform.position, out Vector3 normal);
                ThunderBolt3D.StrikeDark(ground + new Vector3(Random.Range(-3f, 3f), 28f, Random.Range(-3f, 3f)), ground, 1f, 3);
                StealFx.Shock(ground, normal, radius + 0.5f, 0.8f, color);
                foreach (EnemySwordsman e in new List<EnemySwordsman>(EnemySwordsman.Alive))
                    if (e != null && e.CanBeTargeted && Flat(e.transform.position - ground).magnitude <= radius)
                        Late(e, StormDamage * ArtUpgrades.TempestDamage * ArtUpgrades.RoundDamage * strength, 20f, Flat(e.transform.position - transform.position).normalized, true);
                BoltAftermath(ground, radius);
                yield return new WaitForSeconds(StormGap);
            }
        }
    }
}
