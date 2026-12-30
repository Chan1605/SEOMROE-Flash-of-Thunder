using System.Collections.Generic;
using UnityEngine;

// 지역에 흩어져 있는 적 무리: 한 명이 알아채면 모두 달려들고, 플레이어가 멀리 달아나면 함께 제자리로 돌아감
// 진행(RegionDirector)이 매 프레임 Tick을 부름. 각 적의 움직임은 EnemySwordsman.Roam
public class EnemyPack
{
    const float GiveUpTime = 1.5f; // 벗어난 채 이만큼 지나면 포기

    public readonly List<EnemySwordsman> Members = new List<EnemySwordsman>();
    public Vector3 Center;
    public float Leash = 36f;
    public bool Asleep; // 켜져 있으면 스스로 알아채지 못함 (마당에 들어서야 깨어나는 지역 보스)
    public bool Engaged { get; private set; }
    public event System.Action<EnemyPack> Changed;

    float away;

    // 지역에서 싸우는 중인지 (화톳불 휴식 · 전투 음악 · 칼 뽑은 자세). 구역 결계 전투는 ZoneArena.Fighting
    public static bool InCombat { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => InCombat = false;

    public int AliveCount
    {
        get
        {
            int n = 0;
            foreach (EnemySwordsman e in Members)
                if (e != null && e.IsAlive) n++;
            return n;
        }
    }

    public void Engage()
    {
        if (Engaged || AliveCount == 0) return;
        Engaged = true;
        away = 0f;
        Sfx.Play("Foe/alert", 0.5f);
        foreach (EnemySwordsman e in Members)
            if (e != null && e.IsAlive) e.OnPackEngaged();
        Changed?.Invoke(this);
    }

    public void Release()
    {
        if (!Engaged) return;
        Engaged = false;
        foreach (EnemySwordsman e in Members)
            if (e != null && e.IsAlive) e.OnPackReleased();
        Changed?.Invoke(this);
    }

    public void Tick(Vector3 player, bool playerDown)
    {
        if (!Engaged) return;
        if (AliveCount == 0)
        {
            Engaged = false;
            Changed?.Invoke(this);
            return;
        }
        Vector3 d = player - Center;
        d.y = 0f;
        away = playerDown || d.sqrMagnitude > Leash * Leash ? away + Time.deltaTime : 0f;
        if (away > GiveUpTime) Release();
    }
}
