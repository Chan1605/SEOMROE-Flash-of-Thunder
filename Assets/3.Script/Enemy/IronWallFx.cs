using UnityEngine;

// 강우의 철벽: 몸 앞을 덮는 금빛 막. 막을 때마다 맞은 자리에서 물결이 번지고, 금이 갈수록 찢어지다가 깨지면 흩어짐
public class IronWallFx : MonoBehaviour
{
    const float Wide = 1.35f, Deep = 1.05f, Lift = 1.05f, CloseTime = 0.3f;

    readonly Vector4[] ripples = new Vector4[4];
    StealFx fx;
    StealFx.Sheet sheet;
    Transform body;
    int next;
    float shown, flash, worn, wornShown, closedAt = -1f;
    bool standing = true, shatter;

    public static IronWallFx Create(Transform body)
    {
        StealFx fx = StealFx.Create("IronWall", body.position, body.rotation, 0f, null, StealFx.Gold);
        var w = fx.gameObject.AddComponent<IronWallFx>();
        w.fx = fx;
        w.body = body;
        for (int i = 0; i < 4; i++) w.ripples[i] = new Vector4(0f, 1f, 0f, -1f);
        w.sheet = fx.Add(StealFx.domeMesh, StealFx.domeMat, Vector3.zero, Vector3.zero, Quaternion.Euler(90f, 0f, 0f)); // 반구를 눕혀 앞을 덮음
        w.sheet.ripples = w.ripples;
        w.sheet.head = 2f;
        w.LateUpdate();
        return w;
    }

    public void Set(float cracks, bool up)
    {
        worn = cracks;
        standing = up;
    }

    public void Ripple(Vector3 point)
    {
        Vector3 dir = point - (transform.position + Vector3.up * Lift * body.lossyScale.y);
        dir = dir.sqrMagnitude > 0.01f ? dir.normalized : body.forward;
        ripples[next++ % 4] = new Vector4(dir.x, dir.y, dir.z, 0f);
        flash = 1f;
        StealFx.Spray(point, dir, 14, 6f, StealFx.Gold);
    }

    public void Crack()
    {
        flash = 1.4f;
        Vector3 c = transform.position + Vector3.up * Lift * 1.2f + body.forward * Deep;
        StealFx.Clash(c, 1.8f, 0.35f, StealFx.Gold);
    }

    public void Close(bool broken)
    {
        if (closedAt >= 0f) return;
        closedAt = fx.Age;
        shatter = broken;
        if (!broken) return;
        Vector3 c = transform.position + Vector3.up * Lift * 1.2f + body.forward * 0.6f;
        StealFx.Clash(c, 3f, 0.5f, StealFx.Gold);
        StealFx.Shock(transform.position + Vector3.up * 0.3f, 4f, 0.9f, StealFx.Gold);
        for (int i = 0; i < 40; i++) fx.Ember(c + Random.onUnitSphere * 0.8f, (body.forward + Random.onUnitSphere).normalized * Random.Range(3f, 11f), 0.09f, 0.7f);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (body == null) { Destroy(gameObject); return; }
        if (closedAt < 0f) transform.SetPositionAndRotation(body.position, body.rotation);
        for (int i = 0; i < 4; i++) if (ripples[i].w >= 0f) ripples[i].w = ripples[i].w > 0.5f ? -1f : ripples[i].w + dt;
        flash = Mathf.MoveTowards(flash, 0f, dt * 4f);
        shown = Mathf.MoveTowards(shown, standing ? 1f : 0.22f, dt * 5f); // 휘두르는 동안은 옅어짐 = 지금은 벨 수 있음
        wornShown = Mathf.MoveTowards(wornShown, worn, dt * 3f);
        float k = closedAt < 0f ? 0f : Mathf.Clamp01((fx.Age - closedAt) / CloseTime);
        float s = body.lossyScale.y, grow = (1f + 0.05f * flash) * (shatter ? 1f + 0.9f * k : 1f - 0.3f * k);
        sheet.transform.localPosition = new Vector3(0f, Lift * s, 0.1f);
        sheet.transform.localScale = new Vector3(Wide, Deep, Wide * 1.05f) * s * grow;
        sheet.charge = Mathf.Clamp01(0.25f + flash * 0.5f);
        sheet.dissolve = Mathf.Max(wornShown * 0.6f, Mathf.Sqrt(k) * 0.95f);
        sheet.alpha = Mathf.Min(1f, fx.Age * 6f) * shown * (1f - k);
        if (k >= 1f) Destroy(gameObject, 0.8f); // 튄 불꽃이 사그라들 때까지
    }
}
