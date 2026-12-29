using UnityEngine;

// 자객의 연기: 사라지고 나타날 때 터지는 먹구름(Puff) · 나타날 자리에 모여드는 붉은 기운(Omen)
public static class ShadeFx
{
    public static void Puff(Vector3 at, float strength)
    {
        StealFx fx = StealFx.Create("ShadePuff", at, Quaternion.identity, 0.35f, (f, k) => f.Glow(4f, 3f * strength * (1f - k), Vector3.up), StealFx.Foe);
        int n = Mathf.RoundToInt(22 * strength);
        for (int i = 0; i < n; i++)
        {
            Vector3 d = Random.onUnitSphere;
            d.y = Mathf.Abs(d.y) * 0.6f;
            fx.Smoke(at + Vector3.up * Random.Range(0.2f, 1.7f) + d * 0.25f, d * Random.Range(1f, 3.4f), Random.Range(0.9f, 1.5f), 0.7f, 0.85f, 0.25f);
            if (i % 2 == 0) fx.Ember(at + Vector3.up * Random.Range(0.3f, 1.6f), d * Random.Range(2f, 6f), 0.06f, 0.5f);
        }
    }

    // 둘레에서 안으로 빨려 드는 연기와 불티. 다 모이는 순간이 나타나는 순간
    public static void Omen(Vector3 at, float seconds)
    {
        float next = 0f;
        StealFx.Create("ShadeOmen", at, Quaternion.identity, seconds, (f, k) =>
        {
            f.Glow(3f + 3f * k, 1.5f + 7f * k * k, Vector3.up * 1.2f);
            if (f.Age < next) return;
            next = f.Age + 0.022f;
            for (int i = 0; i < 3; i++)
            {
                Vector3 d = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                Vector3 from = at + d * Random.Range(1f, 1.5f) + Vector3.up * Random.Range(0.1f, 1.9f);
                Vector3 pull = (at + Vector3.up * 1.1f - from) / 0.3f;
                fx(f, from, pull + Vector3.Cross(Vector3.up, d) * 2.5f);
            }
        }, StealFx.Foe);

        static void fx(StealFx f, Vector3 from, Vector3 v)
        {
            f.Ember(from, v, 0.075f, 0.32f);
            f.Smoke(from, v * 0.6f, 0.6f, 0.34f, 0.7f, 0.8f);
        }
    }
}
