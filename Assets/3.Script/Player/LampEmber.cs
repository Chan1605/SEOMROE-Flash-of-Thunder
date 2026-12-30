using System.Collections.Generic;
using UnityEngine;

// 검 "등불"이 적에게 붙이는 불씨: 몸 둘레를 돌다가 Q를 쓰면 한꺼번에 터짐 (PlayerGear). 오래 두면 하나씩 꺼짐
public class LampEmber : MonoBehaviour
{
    const float Life = 9f, FadeEvery = 1.2f;
    static readonly Color Glow = new Color(4f, 1.7f, 0.5f);
    public static readonly List<LampEmber> All = new List<LampEmber>();

    readonly List<GlowDot> dots = new List<GlowDot>();
    float dieAt, pop;

    public EnemySwordsman Host { get; private set; }
    public int Count => dots.Count;

    public static void Stick(EnemySwordsman host, int add, int most)
    {
        LampEmber found = All.Find(e => e != null && e.Host == host);
        if (found == null)
        {
            found = new GameObject("LampEmber").AddComponent<LampEmber>();
            found.Host = host;
            found.transform.position = host.transform.position;
        }
        for (int i = 0; i < add && found.dots.Count < most; i++) found.dots.Add(GlowDot.Create(found.transform, Vector3.up, 0.3f, Color.clear));
        found.dieAt = Time.time + Life;
        found.pop = 1f;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void LateUpdate()
    {
        if (Host == null || !Host.IsAlive) { Destroy(gameObject); return; }
        if (Time.time > dieAt)
        {
            dieAt = Time.time + FadeEvery;
            Destroy(dots[dots.Count - 1].gameObject);
            dots.RemoveAt(dots.Count - 1);
            if (dots.Count == 0) { Destroy(gameObject); return; }
        }
        pop = Mathf.MoveTowards(pop, 0f, Time.deltaTime * 4f);
        transform.position = Host.transform.position;
        bool shown = Host.CanBeTargeted;
        for (int i = 0; i < dots.Count; i++)
        {
            float a = Time.time * 2.6f + i * Mathf.PI * 2f / dots.Count;
            dots[i].transform.localPosition = new Vector3(Mathf.Cos(a) * 0.62f, 1.15f + 0.28f * Mathf.Sin(a * 1.7f + i), Mathf.Sin(a) * 0.62f);
            Color c = Glow;
            c.a = shown ? 0.9f : 0f;
            dots[i].color = c;
            dots[i].size = Vector2.one * (0.26f + 0.2f * pop + 0.04f * Mathf.Sin(Time.time * 11f + i * 2f));
        }
    }
}
