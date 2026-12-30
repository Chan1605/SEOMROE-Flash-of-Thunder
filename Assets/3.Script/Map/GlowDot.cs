using UnityEngine;

// 카메라를 보는 둥근 빛 한 점. 안개를 타지 않아 어둠 너머에서도 보임 (꺼진 석등의 도깨비불 · 켜진 석등의 빛무리 · 적의 눈)
public class GlowDot : MonoBehaviour
{
    static Texture2D dot;
    static Mesh quad;

    public Color color;
    public Vector2 size;
    Material material;
    Renderer body;

    public static GlowDot Create(Transform parent, Vector3 localPosition, float size, Color color)
    {
        var go = new GameObject("GlowDot");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.AddComponent<MeshFilter>().sharedMesh = Quad();
        var g = go.AddComponent<GlowDot>();
        g.body = go.AddComponent<MeshRenderer>();
        g.body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        g.body.receiveShadows = false;
        g.body.sharedMaterial = g.material = new Material(Shader.Find("Sprites/Default")) { mainTexture = Dot() };
        g.size = Vector2.one * size;
        g.color = color;
        return g;
    }

    void LateUpdate()
    {
        bool shown = color.a > 0.004f;
        if (body.enabled != shown) body.enabled = shown;
        Camera cam = Camera.main;
        if (!shown || cam == null) return;
        transform.rotation = cam.transform.rotation;
        Vector3 parent = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        transform.localScale = new Vector3(size.x / Mathf.Max(0.01f, parent.x), size.y / Mathf.Max(0.01f, parent.y), 1f);
        material.color = color;
    }

    void OnDestroy()
    {
        if (material != null) Destroy(material);
    }

    static Mesh Quad()
    {
        if (quad != null) return quad;
        quad = new Mesh { name = "GlowQuad" };
        quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
        quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
        quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        quad.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        return quad;
    }

    static Texture2D Dot()
    {
        if (dot != null) return dot;
        const int N = 64;
        dot = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float a = Mathf.Clamp01(1f - new Vector2((x + 0.5f) / N - 0.5f, (y + 0.5f) / N - 0.5f).magnitude * 2f);
                dot.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * a));
            }
        dot.Apply();
        return dot;
    }
}
