using System;
using System.Collections.Generic;
using UnityEngine;

// 몸을 직접 옮기는 돌진이 갈 길 (Q 기술 · 차지 공격 · 돌진 베기 · 그림자 베기 · 뇌광 연참)
//  땅을 짧게 짚어 가며 높이를 따라가고, 비탈 위쪽의 벽 앞에서도 멈춤
//  수평으로 가거나 도착점의 땅만 재면 오르막에서 도착점이 땅속에 남아 그대로 떨어졌음
public class GroundPath
{
    const float Step = 0.5f;
    readonly List<float> heights = new List<float>();

    public Vector3 From { get; private set; }
    public Vector3 To { get; private set; }

    // clamp = 벽 앞에서 멈춘 도착점을 주는 함수. keepAir = 공중에서 시작하면 땅으로 내려오지 않고 높이를 지킴
    public void Set(Vector3 from, Vector3 goal, Func<Vector3, Vector3, Vector3> clamp, bool keepAir)
    {
        From = from;
        Vector3 way = Flat(clamp(from, goal) - from);
        int steps = Mathf.Max(1, Mathf.CeilToInt(way.magnitude / Step));
        Vector3 at = StealFx.Ground(from, out _), lift = Vector3.up * 0.3f; // 살짝 들어 비탈 자체는 벽으로 치지 않음
        heights.Clear();
        heights.Add(from.y);
        for (int i = 0; i < steps; i++)
        {
            Vector3 next = at + way / steps;
            if (at.y > from.y + 0.5f && Flat(clamp(at + lift, next + lift) - next).sqrMagnitude > 0.0001f) break;
            at = StealFx.Ground(next, out _);
            heights.Add(at.y);
        }
        if (keepAir && !Physics.Raycast(from + Vector3.up * 0.5f, Vector3.down, 1.1f, ~0, QueryTriggerInteraction.Ignore)) at.y = Mathf.Max(at.y, from.y);
        To = at;
    }

    // 길의 k(0 ~ 1) 지점. 곧게 가되 솟은 땅은 넘어감 (파인 곳은 그대로 건너뜀)
    public Vector3 At(float k)
    {
        Vector3 p = Vector3.Lerp(From, To, k);
        if (heights.Count < 2) return p;
        float s = k * (heights.Count - 1);
        int i = Mathf.Min((int)s, heights.Count - 2);
        p.y = Mathf.Max(p.y, Mathf.Lerp(heights[i], heights[i + 1], s - i));
        return p;
    }

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
