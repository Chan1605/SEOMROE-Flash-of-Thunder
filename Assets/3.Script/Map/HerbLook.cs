using UnityEngine;

// 푸른 약초 한 포기: 휘어진 잎 여러 장과 은은한 빛 (실행 중에 만듦)
public static class HerbLook
{
    static Mesh mesh;
    static Material leaf;

    public static GameObject Create(Vector3 at, Transform parent)
    {
        if (mesh == null) mesh = Build();
        if (leaf == null)
        {
            leaf = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.16f, 0.42f, 0.5f) };
            leaf.EnableKeyword("_EMISSION");
            leaf.SetColor("_EmissionColor", new Color(0.12f, 0.75f, 0.95f) * 0.9f);
            leaf.SetFloat("_Cull", 0f);
            leaf.SetFloat("_Smoothness", 0.35f);
        }
        var go = new GameObject("Herb");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, at.x * 37f, 0f));
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = leaf;
        Light glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(go.transform, false);
        glow.transform.localPosition = Vector3.up * 0.6f;
        glow.type = LightType.Point;
        glow.color = new Color(0.4f, 0.85f, 1f);
        glow.range = 3.2f;
        glow.intensity = 1.6f;
        glow.shadows = LightShadows.None;
        return go;
    }

    static Mesh Build()
    {
        const int Leaves = 11, Steps = 5;
        var v = new System.Collections.Generic.List<Vector3>();
        var t = new System.Collections.Generic.List<int>();
        for (int i = 0; i < Leaves; i++)
        {
            Quaternion turn = Quaternion.Euler(0f, i * 137f, 0f);
            float height = 0.42f + 0.26f * Mathf.Repeat(i * 0.37f, 1f), lean = 0.16f + 0.3f * Mathf.Repeat(i * 0.61f, 1f);
            for (int s = 0; s <= Steps; s++)
            {
                float u = s / (float)Steps, w = 0.045f * Mathf.Sin(Mathf.PI * (0.18f + 0.82f * u)) + 0.002f;
                Vector3 p = new Vector3(0f, height * Mathf.Sin(u * 1.9f), 0.04f + lean * u * u * 1.4f);
                v.Add(turn * (p + Vector3.left * w));
                v.Add(turn * (p + Vector3.right * w));
                if (s == Steps) continue;
                int b = v.Count - 2;
                t.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            }
        }
        var m = new Mesh { name = "Herb" };
        m.SetVertices(v);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        return m;
    }
}
