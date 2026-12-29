using System.Collections.Generic;
using UnityEngine;

// 궁수 · 자객 · 주술사에게서 빼앗는 기술
//  쫓는 화살: 검붉은 화살 다섯 대가 떠올랐다가 앞쪽 적들을 하나씩 쫓아감 (뒤에 숨은 궁수 · 주술사까지 닿음)
//  그림자 베기: 가까운 적들의 등 뒤로 차례차례 옮겨 가며 벰. 그동안 맞지 않음
//  낙뢰 부름: 둘레의 적마다 흑뢰를 떨어뜨림. 벼락이라 가드 · 번개 옷 · 철벽을 깨고, 곁의 뇌석도 깨움
public partial class PlayerSteal
{
    // 쫓는 화살
    const int Darts = 5;
    const float DartAt = 0.12f, DartGap = 0.055f, DartRecovery = 0.34f, DartDamage = 30f, DartRange = 24f, DartAngle = 75f, VolleyCooldown = 4f;
    // 그림자 베기
    const int MaxHops = 4;
    const float HopTime = 0.13f, HopReach = 9f, HopDamage = 56f, HopPast = 1.5f, BlinkEnd = 0.3f, BlinkCooldown = 5f;
    // 낙뢰 부름
    const int MaxBolts = 6;
    const float StormAt = 0.32f, StormGap = 0.07f, StormRecovery = 0.4f, StormReach = 13f, StormRadius = 1.9f, StormDamage = 58f, StormCooldown = 5.5f;

    int shots;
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
        Hunt(DartRange, DartAngle, Darts);
        animator.CrossFadeInFixedTime(WaveHash, 0.04f, 0, 0f);
    }

    void UpdateVolley()
    {
        while (shots < Darts && timer >= DartAt + shots * DartGap)
        {
            float side = (shots - (Darts - 1) * 0.5f) / ((Darts - 1) * 0.5f); // -1 ~ 1
            Vector3 right = Vector3.Cross(Vector3.up, direction);
            Vector3 from = transform.position + right * side * 1.1f + Vector3.up * (1.9f - 0.45f * side * side) - direction * 0.2f;
            Vector3 dir = (direction + right * side * 0.55f + Vector3.up * 0.28f).normalized;
            StealDart.Fire(gameObject, from, dir, prey.Count > 0 ? prey[shots % prey.Count] : null, DartDamage * power * (stats != null ? stats.AttackPower : 1f), look);
            shots++;
            if (followCamera != null) followCamera.Shake(0.05f, 0.08f);
        }
        if (timer >= DartAt + Darts * DartGap + DartRecovery) End(true);
    }

    // --- 그림자 베기 ---
    void StartBlink()
    {
        phase = Phase.Blink;
        shots = 0;
        Hunt(HopReach, 180f, MaxHops);
        if (prey.Count > 0 && prey.Count < 2) prey.Add(prey[0]); // 혼자 있는 적은 두 번 벰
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
                if (body != null && Hit(body, HopDamage, 15f, direction, 0f)) StealFx.Cut(Chest(body), direction, 3.4f, look);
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
        StealFx.Shock(ground, normal, StormRadius + 0.5f, 0.9f, look);
        bolting = true;
        int count = Physics.OverlapSphereNonAlloc(ground + Vector3.up * 0.8f, StormRadius, buffer, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++) Hit(buffer[i], StormDamage, 30f, Flat(buffer[i].transform.position - transform.position).normalized, 0f); // 한 적은 한 번만
        bolting = false;
        SkyStrike.Announce(ground, StormRadius);
        AudioClip clip = Resources.Load<AudioClip>("Audio/Boss/boss_thunder_0" + Random.Range(1, 4));
        if (clip != null) AudioSource.PlayClipAtPoint(clip, ground, 0.55f * AudioOptions.SfxVolume);
        if (followCamera != null) followCamera.Shake(0.16f, 0.18f);
    }
}
