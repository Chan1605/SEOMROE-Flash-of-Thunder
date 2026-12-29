using System.Collections.Generic;
using UnityEngine;

// 칼날의 손잡이 쪽·끝 쪽 두 점을 매 프레임 기록해 리본 메시로 잇는 검 궤적.
// 월드 공간에 따로 그려서 칼이 움직여도 지나간 자리가 남는다.
// [변경] 단색 판 → 공용 이펙트 셰이더(StealFx): 칼끝 쪽은 흰 날, 안쪽은 푸른 결이 오래된 쪽부터 타들어 가며 사라짐. 강림(R) 중엔 금빛
public class SwordTrail : MonoBehaviour
{
    struct Sample
    {
        public Vector3 Base;
        public Vector3 Tip;
        public float Time;
    }

    [SerializeField] BoxCollider blade;
    [SerializeField] Transform handReference;
    [SerializeField] float lifetime = 0.1f;
    [SerializeField, Range(0f, 0.9f)] float baseRatio = 0.65f;
    [SerializeField] int subdivisions = 4;
    [SerializeField] int maxSamples = 40;
    // [변경] 공속 2배 이후 같은 0.1초 동안 칼이 두 배로 돌아 궤적이 큰 부채꼴이 됨 → 공속만큼 수명을 줄임
    [SerializeField] bool scaleWithAttackSpeed = true;
    const float FlowPerSecond = 3f; // 무늬 자리는 시간으로 정함 → 새 점이 생겨도 이미 지나간 무늬가 밀리지 않음
    PlayerStats stats;
    PlayerThunder thunder;
    StealFx.Sheet sheet;
    float swingStart;

    readonly List<Sample> samples = new List<Sample>();
    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<Color> colors = new List<Color>();
    readonly List<Vector2> uvs = new List<Vector2>();
    readonly List<int> triangles = new List<int>();

    Mesh mesh;
    GameObject meshObject;
    bool emitting;
    float clock;

    public bool Emitting => emitting;
    public Vector3 Tip { get { GetBladeEnds(out _, out Vector3 tip); return tip; } } // 칼끝 (강림 검기가 나가는 각도를 잼)
    public Vector3 Hilt { get { GetBladeEnds(out Vector3 hilt, out _); return hilt; } } // 칼날이 시작되는 곳

    void Awake()
    {
        if (blade == null) blade = GetComponent<BoxCollider>();
        if (handReference == null && blade != null) handReference = blade.transform.parent;
        stats = GetComponentInParent<PlayerStats>(); // [변경]
        thunder = GetComponentInParent<PlayerThunder>();

        mesh = new Mesh { name = "SwordTrail" };
        mesh.MarkDynamic();

        meshObject = new GameObject($"{name}_SwordTrail");
        meshObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = meshObject.AddComponent<MeshRenderer>();
        StealFx.Ensure();
        mr.sharedMaterial = StealFx.trailMat;
        sheet = new StealFx.Sheet { transform = meshObject.transform, renderer = mr, palette = StealFx.Blue, near = 0.3f };
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    void OnDestroy()
    {
        if (meshObject != null) Destroy(meshObject);
        if (mesh != null) Destroy(mesh);
    }

    public void SetEmitting(bool value)
    {
        if (value && !emitting && samples.Count == 0) swingStart = clock;
        emitting = value;
    }

    // 히트스톱(timeScale)이 걸리면 궤적도 같이 멈춰서 타격 순간이 남아 보이게 게임 시간 기준
    void LateUpdate()
    {
        if (blade == null) return;

        clock += Time.deltaTime;
        if (emitting) AddSample();

        while (samples.Count > 0 && clock - samples[0].Time > Life) samples.RemoveAt(0); // [변경]
        BuildMesh();
        sheet.palette = thunder != null && thunder.Enchanted ? StealFx.Gold : thunder != null ? Gear.Thunder : StealFx.Blue; // 흑뢰를 들면 검붉게 (적의 칼은 그대로)
        sheet.Apply();
    }

    void AddSample()
    {
        GetBladeEnds(out Vector3 hilt, out Vector3 tip);
        var s = new Sample { Base = Vector3.Lerp(hilt, tip, baseRatio), Tip = tip, Time = clock };

        // 같은 프레임에 두 번 들어오지 않게
        if (samples.Count > 0 && Mathf.Approximately(samples[samples.Count - 1].Time, clock)) samples[samples.Count - 1] = s;
        else samples.Add(s);

        if (samples.Count > maxSamples) samples.RemoveAt(0);
    }

    // 박스의 가장 긴 축 양 끝 중 손에서 먼 쪽을 칼끝으로 본다
    void GetBladeEnds(out Vector3 hilt, out Vector3 tip)
    {
        Vector3 size = blade.size;
        int axis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
        Vector3 half = Vector3.zero;
        half[axis] = size[axis] * 0.5f;

        Transform t = blade.transform;
        Vector3 a = t.TransformPoint(blade.center + half);
        Vector3 b = t.TransformPoint(blade.center - half);

        Vector3 hand = handReference != null ? handReference.position : t.position;
        bool aIsTip = (a - hand).sqrMagnitude >= (b - hand).sqrMagnitude;
        tip = aIsTip ? a : b;
        hilt = aIsTip ? b : a;
    }

    // 프레임 사이가 각져 보이지 않게 Catmull-Rom으로 샘플 사이를 보간
    void BuildMesh()
    {
        mesh.Clear();
        if (samples.Count < 2) return;

        vertices.Clear();
        colors.Clear();
        uvs.Clear();
        triangles.Clear();

        int steps = Mathf.Max(1, subdivisions);
        for (int i = 0; i < samples.Count - 1; i++)
        {
            Sample p0 = samples[Mathf.Max(0, i - 1)];
            Sample p1 = samples[i];
            Sample p2 = samples[i + 1];
            Sample p3 = samples[Mathf.Min(samples.Count - 1, i + 2)];

            int last = i == samples.Count - 2 ? steps : steps - 1;
            for (int k = 0; k <= last; k++)
            {
                float u = k / (float)steps;
                Vector3 basePos = CatmullRom(p0.Base, p1.Base, p2.Base, p3.Base, u);
                Vector3 tipPos = CatmullRom(p0.Tip, p1.Tip, p2.Tip, p3.Tip, u);
                float time = Mathf.Lerp(p1.Time, p2.Time, u);

                float life = 1f - Mathf.Clamp01((clock - time) / Life);
                float flow = Mathf.Min((time - swingStart) * FlowPerSecond, 8f);
                vertices.Add(basePos);
                vertices.Add(tipPos);
                uvs.Add(new Vector2(flow, 1f));
                uvs.Add(new Vector2(flow, 0f)); // 칼끝 = 앞날
                colors.Add(new Color(1f, 1f, 1f, life));
                colors.Add(new Color(1f, 1f, 1f, life));
            }
        }

        for (int v = 0; v + 3 < vertices.Count; v += 2)
        {
            triangles.Add(v); triangles.Add(v + 1); triangles.Add(v + 2);
            triangles.Add(v + 2); triangles.Add(v + 1); triangles.Add(v + 3);
        }

        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    }

    float Life => scaleWithAttackSpeed && stats != null ? lifetime / Mathf.Max(1f, stats.AttackSpeed) : lifetime; // [변경]

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
    }
}
