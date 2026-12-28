using UnityEngine;

// 철벽 막: 버티는 동안 몸을 감싸는 검은 막 (PlayerSteal이 만듦)
//  받아 낼 때마다 맞은 자리에서 물결이 번지고, 검은 칼날이 하나씩 떠올라 둘레를 돔 (= 모은 횟수가 눈에 보임) → 터질 때 막이 부풀며 찢어짐
public class StealDome : MonoBehaviour
{
    const float Radius = 1.55f, Tall = 1.27f, CloseTime = 0.18f, BurstTime = 0.34f;

    readonly Vector4[] ripples = new Vector4[4];
    float[] born; // 떠오른 칼날마다 나온 때. 길이 = 받아 낼 수 있는 횟수
    StealFx fx;
    StealFx.Palette look;
    Transform body;
    int absorbed, nextRipple;
    float charge, flash, burstAt = -1f, burstRadius, puff;

    public static StealDome Create(Transform body, int blades, StealFx.Palette look)
    {
        StealFx fx = StealFx.Create("StealDome", body.position, Quaternion.identity, 0f, null, look);
        StealFx.Sheet dome = fx.Add(StealFx.domeMesh, StealFx.domeMat, Vector3.one * Radius);
        var d = fx.gameObject.AddComponent<StealDome>();
        d.fx = fx;
        d.body = body;
        d.look = look;
        d.born = new float[blades];
        dome.ripples = d.ripples;
        dome.charge = 0f; // charge = 달아오른 정도, head = 아래에서 위로 닫힌 높이
        for (int i = 0; i < 4; i++) d.ripples[i] = new Vector4(0f, 1f, 0f, -1f);
        for (int i = 0; i < blades; i++)
            fx.Add(StealFx.shellMesh, StealFx.bladeMat, Vector3.one * 0.55f).alpha = 0f;
        for (int i = 0; i < 18; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i * 20f, 0f) * Vector3.forward;
            fx.Ember(body.position + dir * Radius + Vector3.up * 0.1f, Vector3.up * Random.Range(2f, 5f) - dir * 1.5f, 0.06f, 0.5f);
        }
        d.Update();
        return d;
    }

    // 막은 회전하지 않으므로 월드 방향 = 막의 방향
    public void Absorb(Vector3 side)
    {
        Vector3 dir = (side + Vector3.up * 0.55f).normalized;
        ripples[nextRipple++ % 4] = new Vector4(dir.x, dir.y, dir.z, 0f);
        if (absorbed < born.Length) born[absorbed++] = fx.Age;
        flash = 1f;
        Vector3 point = transform.position + dir * Radius;
        for (int i = 0; i < 22; i++)
            fx.Ember(point, (dir + Random.onUnitSphere * 0.9f).normalized * Random.Range(3f, 10f), 0.075f, 0.45f);
        StealFx.Bolt(point + dir * 1.2f, transform.position + Vector3.up * 1.1f, 0.22f, 2, 0.24f, look);
    }

    public void Burst(float radius)
    {
        burstAt = fx.Age;
        burstRadius = radius;
    }

    public void Close() // 끊김: 그 자리에서 사그라듦
    {
        if (burstAt < 0f) Burst(Radius * 1.1f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (burstAt < 0f && body != null) transform.position = body.position;
        for (int i = 0; i < 4; i++) if (ripples[i].w >= 0f) ripples[i].w = ripples[i].w > 0.5f ? -1f : ripples[i].w + dt;
        charge = Mathf.MoveTowards(charge, absorbed / (float)born.Length, dt * 4f);
        flash = Mathf.MoveTowards(flash, 0f, dt * 5f);

        float b = burstAt < 0f ? 0f : Mathf.Clamp01((fx.Age - burstAt) / BurstTime);
        float open = 1f - (1f - b) * (1f - b);
        StealFx.Sheet dome = fx.Sheets[0];
        float swell = Radius * (1f + 0.05f * flash);
        dome.transform.localScale = new Vector3(1f, Mathf.Lerp(Tall, 0.75f, open), 1f) * Mathf.Lerp(swell, burstRadius * 0.8f, open);
        dome.near = burstAt < 0f ? 0.5f : 2.6f; // 터지며 카메라를 지날 때 화면을 덮지 않게
        dome.charge = Mathf.Clamp01(charge + flash * 0.4f);
        dome.head = burstAt < 0f ? fx.Age / CloseTime * 1.2f : 2f;
        dome.dissolve = Mathf.Sqrt(b) * 0.95f;
        dome.alpha = (1f - b) * (1f - b); // 찢어진 조각이 얼룩처럼 남지 않게

        for (int i = 0; i < absorbed; i++)
        {
            StealFx.Sheet blade = fx.Sheets[1 + i];
            float grow = Mathf.Clamp01((fx.Age - born[i]) / 0.15f);
            Quaternion turn = Quaternion.Euler(0f, 360f * i / born.Length + fx.Age * 260f, 0f);
            float far = Mathf.Lerp(Radius * 0.86f, burstRadius * 1.05f, open);
            blade.transform.localPosition = turn * Vector3.forward * far + Vector3.up * (1.05f + 0.12f * Mathf.Sin(fx.Age * 7f + i * 2f));
            blade.transform.localRotation = turn * Quaternion.Euler(0f, burstAt < 0f ? 90f : 0f, 35f); // 도는 방향 → 터질 때는 바깥으로 날아감
            blade.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.5f, open) * grow;
            blade.alpha = grow;
            blade.dissolve = b * b;
        }

        puff -= dt;
        if (puff <= 0f && burstAt < 0f) // 바닥을 따라 먹 연기가 감돎
        {
            puff = 0.07f;
            Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            fx.Smoke(transform.position + dir * Radius + Vector3.up * 0.15f, Vector3.Cross(Vector3.up, dir) * 1.8f + Vector3.up * 0.5f, 0.8f, 0.6f, 0.4f, 0.5f + charge);
        }
        fx.Glow(5f + 4f * charge, (2.5f + 4f * charge + 2.5f * flash) * (1f - b), Vector3.up * 1.2f);
        if (b >= 1f)
        {
            fx.Finish();
            Destroy(this);
        }
    }
}
