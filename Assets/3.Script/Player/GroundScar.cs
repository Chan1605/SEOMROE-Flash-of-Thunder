using System.Collections.Generic;
using UnityEngine;

// 바닥에 남는 자국: 충격 자리의 그을음 · 갈라진 금(Impact), 돌진이 긁고 간 길(Skid). 달아올랐다가 식고 몇 초 뒤 옅어져 사라짐
//  StealFx.Shock · Path가 부르므로 그 둘을 쓰는 기술에는 저절로 남음. 그림은 Resources/Fx/GroundScar.shader
public class GroundScar : MonoBehaviour
{
    const int Max = 24;           // 넘치면 오래된 것부터 지워짐 (뇌운낙뢰진처럼 연달아 터질 때)
    const float Stay = 3.2f, Fade = 1.6f, Cool = 1.05f;
    const float Height = 0.9f;    // 상자 높이: 울퉁불퉁한 땅은 덮고 서 있는 몸에는 안 묻을 만큼

    static readonly int ModeId = Shader.PropertyToID("_Mode"), SizeId = Shader.PropertyToID("_Size"), ScarId = Shader.PropertyToID("_Scar");
    static readonly List<GroundScar> live = new List<GroundScar>();
    static Material material;
    static Mesh box;

    MeshRenderer body;
    MaterialPropertyBlock block;
    float age, strength, drawTime, seed;
    bool unscaled;

    public static void Impact(Vector3 ground, Vector3 normal, float radius, float strength, StealFx.Palette palette, bool unscaled)
    {
        Quaternion turn = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        Create(ground, turn, new Vector2(radius * 2f, radius * 2f), 0f, 0.32f, strength, palette, unscaled);
    }

    public static void Skid(Vector3 from, Vector3 to, float width, float drawTime, StealFx.Palette palette, bool unscaled)
    {
        Vector3 along = to - from;
        if (along.sqrMagnitude < 1f) return;
        Create((from + to) * 0.5f, Quaternion.LookRotation(along), new Vector2(width, along.magnitude), 1f, drawTime, 0.9f, palette, unscaled);
    }

    static void Create(Vector3 position, Quaternion rotation, Vector2 size, float mode, float drawTime, float strength, StealFx.Palette palette, bool unscaled)
    {
        if (material == null)
        {
            material = new Material(Resources.Load<Shader>("Fx/GroundScar")) { name = "GroundScar" };
            box = Box();
        }
        if (live.Count >= Max) live[live.Count - Max].Expire();

        var go = new GameObject("GroundScar");
        go.transform.SetPositionAndRotation(position, rotation);
        go.transform.localScale = new Vector3(size.x, Height, size.y);
        go.AddComponent<MeshFilter>().sharedMesh = box;
        var scar = go.AddComponent<GroundScar>();
        scar.body = go.AddComponent<MeshRenderer>();
        scar.body.sharedMaterial = material;
        scar.body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        scar.body.receiveShadows = false;
        scar.block = new MaterialPropertyBlock();
        palette.Write(scar.block);
        scar.block.SetFloat(ModeId, mode);
        scar.block.SetVector(SizeId, size);
        scar.drawTime = drawTime;
        scar.strength = Mathf.Clamp01(strength);
        scar.unscaled = unscaled;
        scar.seed = Random.Range(0f, 60f);
        live.Add(scar);
        scar.Look();
    }

    void Expire() => age = Mathf.Max(age, Stay + Fade * 0.6f);

    void Update()
    {
        age += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
        if (age >= Stay + Fade) Destroy(gameObject);
        else Look();
    }

    void OnDestroy() => live.Remove(this);

    void Look()
    {
        float heat = Mathf.Clamp01(1f - age / Cool), shown = Mathf.Clamp01((Stay + Fade - age) / Fade);
        float head = drawTime > 0f ? Mathf.Clamp01(age / drawTime) : 1f;
        block.SetVector(ScarId, new Vector4(heat, shown * strength, (1f - (1f - head) * (1f - head)) * 1.1f, seed)); // 돌진은 StealFx.Path와, 충격은 번지는 고리와 비슷한 빠르기
        body.SetPropertyBlock(block);
    }

    static Mesh Box()
    {
        var mesh = new Mesh { name = "GroundScar" };
        var v = new Vector3[8];
        for (int i = 0; i < 8; i++) v[i] = new Vector3((i & 1) - 0.5f, (i >> 1 & 1) - 0.5f, (i >> 2) - 0.5f);
        mesh.vertices = v;
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };
        mesh.RecalculateBounds();
        return mesh;
    }
}
