using UnityEngine;

// 뇌철 · 강적의 징표 조각: 쓰러진 적에게서 튀어 올랐다가 플레이어에게 빨려 들어옴 (줍는 동작 없음)
public class IronDrop : MonoBehaviour
{
    public static readonly Color IronColor = new Color(0.55f, 0.82f, 1f), MarkColor = new Color(1f, 0.55f, 0.35f);

    static Material ironMat, markMat;
    static Mesh shard;

    Transform player;
    Vector3 velocity;
    float age, pull, floor;
    bool mark;
    Vector3 spin;

    public static void Burst(Vector3 at, int iron, int marks, Transform player)
    {
        for (int i = 0; i < iron + marks; i++)
        {
            var go = new GameObject(i < iron ? "Iron" : "Mark");
            go.transform.position = at + Vector3.up * 1f;
            var d = go.AddComponent<IronDrop>();
            d.mark = i >= iron;
            d.player = player;
            d.floor = at.y + 0.15f;
            d.Build();
        }
    }

    void Build()
    {
        Ensure();
        gameObject.AddComponent<MeshFilter>().sharedMesh = shard;
        var r = gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial = mark ? markMat : ironMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        transform.localScale = Vector3.one * (mark ? 0.2f : Random.Range(0.11f, 0.16f));
        transform.rotation = Random.rotation;
        spin = Random.onUnitSphere * Random.Range(200f, 460f);
        Vector2 side = Random.insideUnitCircle * 2.6f;
        velocity = new Vector3(side.x, Random.Range(3.6f, 5.2f), side.y);
        pull = Random.Range(0.55f, 0.85f);
    }

    static void Ensure()
    {
        if (shard != null && ironMat != null) return;
        // 위아래로 길쭉한 여덟 면 조각
        Vector3[] v = { Vector3.up * 1.5f, Vector3.right * 0.6f, Vector3.forward * 0.6f, Vector3.left * 0.6f, Vector3.back * 0.6f, Vector3.down };
        int[] t = { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4, 5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1 };
        var flat = new Vector3[t.Length];
        for (int i = 0; i < t.Length; i++) { flat[i] = v[t[i]]; t[i] = i; }
        shard = new Mesh { name = "Shard", vertices = flat, triangles = t };
        shard.RecalculateNormals();
        ironMat = Glow(IronColor);
        markMat = Glow(MarkColor);
    }

    static Material Glow(Color c)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c * 0.6f };
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * 1.6f);
        m.SetFloat("_Smoothness", 0.8f);
        return m;
    }

    void Update()
    {
        if (player == null) { Destroy(gameObject); return; }
        float dt = Time.deltaTime;
        age += dt;
        transform.Rotate(spin * dt, Space.World);
        if (age < pull)
        {
            velocity.y -= 13f * dt;
            Vector3 p = transform.position + velocity * dt;
            if (p.y < floor) { p.y = floor; velocity = new Vector3(velocity.x * 0.4f, -velocity.y * 0.35f, velocity.z * 0.4f); }
            transform.position = p;
            return;
        }
        Vector3 to = player.position + Vector3.up * 1.1f;
        float speed = Mathf.Lerp(4f, 26f, (age - pull) / 0.6f);
        transform.position = Vector3.MoveTowards(transform.position, to, speed * dt);
        if ((transform.position - to).sqrMagnitude > 0.1f) return;
        Progress.Add(mark ? 0 : 1, mark ? 1 : 0);
        Sfx.Play(mark ? "World/mark" : "World/iron", mark ? 0.55f : 0.35f);
        Destroy(gameObject);
    }

    // 떠나거나 저장할 때 날아오던 조각을 바로 챙김
    public static void CollectAll()
    {
        foreach (IronDrop d in FindObjectsByType<IronDrop>(FindObjectsSortMode.None))
        {
            if (d.age < 0f) continue;
            d.age = float.NegativeInfinity; // 두 번 세지 않게
            Progress.Add(d.mark ? 0 : 1, d.mark ? 1 : 0);
            d.player = null;
        }
    }
}
