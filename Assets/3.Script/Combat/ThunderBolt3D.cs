using System.Collections.Generic;
using UnityEngine;

// 번개 줄기: 꺾인 띠에 StealFx 결을 입힘 (빛나는 심 + 색이 도는 찢긴 가장자리). 두 번 모양을 바꾸며 깜빡이다 타들어 가며 사라짐
//  굵은 낙뢰는 떨어진 자리에 순간 불빛 + 튀는 불꽃. 카메라 가까이 지나가는 줄기는 셰이더가 흐리게 (화면을 하얗게 덮지 않게)
//  시간은 실제 시간 (히트스톱 · 궁극기 정지 중에도 흐름)
// 사용: ThunderBolt3D.Strike(하늘, 바닥, 굵기 배율, 곁가지 수). 오브젝트는 재사용(풀)
//  Strike 푸른 번개(플레이어. 장비 흑뢰를 들면 검붉게) · StrikeDark 검붉은 번개(보스 흑뢰) · StrikeGold 푸름과 금빛을 섞음(뇌신)
// [변경] 관 메시 → 띠 + 공용 셰이더 (매끈한 네온 막대처럼 보이던 문제)
public class ThunderBolt3D : MonoBehaviour
{
    const float Life = 0.3f, TrunkWidth = 0.34f, MinWidth = 0.11f;
    const int MaxBranches = 7;
    const float ImpactThickness = 0.5f; // 이보다 굵으면 떨어진 자리에 불꽃

    static readonly Stack<ThunderBolt3D> pool = new Stack<ThunderBolt3D>();

    readonly List<StealFx.Sheet> lines = new List<StealFx.Sheet>();
    Light flash;
    Vector3 from, to;
    float thickness, age, nextShape;
    int used;

    public static void Strike(Vector3 sky, Vector3 ground, float thickness = 1f, int branches = 2)
    {
        Get().Begin(sky, ground, thickness, branches, Gear.Thunder);
        Darkness.Flash(ground, Mathf.Min(1.2f, thickness)); // 어두운 곳을 밝힘
    }
    public static void StrikeDark(Vector3 sky, Vector3 ground, float thickness = 1f, int branches = 2) => Get().Begin(sky, ground, thickness * 1.15f, branches, StealFx.Foe);
    public static void StrikeGold(Vector3 sky, Vector3 ground, float thickness = 1f, int branches = 2)
    {
        Get().Begin(sky, ground, thickness, branches, Random.value < 0.6f ? StealFx.Gold : StealFx.Blue);
        Darkness.Flash(ground, Mathf.Min(1.2f, thickness));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetPool() => pool.Clear();

    static ThunderBolt3D Get()
    {
        ThunderBolt3D bolt = pool.Count > 0 ? pool.Pop() : null;
        if (bolt != null) return bolt;
        StealFx.Ensure();
        var go = new GameObject("ThunderBolt3D");
        DontDestroyOnLoad(go);
        bolt = go.AddComponent<ThunderBolt3D>();
        bolt.flash = new GameObject("Flash").AddComponent<Light>();
        bolt.flash.transform.SetParent(go.transform, false);
        bolt.flash.type = LightType.Point;
        bolt.flash.shadows = LightShadows.None;
        go.SetActive(false);
        return bolt;
    }

    void Begin(Vector3 sky, Vector3 ground, float scale, int branches, StealFx.Palette palette)
    {
        from = sky;
        to = ground;
        thickness = Mathf.Max(0.2f, scale);
        age = nextShape = 0f;
        float length = Vector3.Distance(sky, ground);
        used = 1 + Mathf.Min(MaxBranches, branches + Mathf.FloorToInt(length / 12f)); // 길수록 곁가지 추가
        while (lines.Count < used) lines.Add(StealFx.BoltLine(transform, lines.Count == 0));
        float width = Mathf.Max(MinWidth, Mathf.Min(TrunkWidth * thickness, length * 0.12f)); // 짧은 번개가 덩어리지지 않게
        for (int i = 0; i < lines.Count; i++)
        {
            lines[i].renderer.enabled = i < used;
            lines[i].palette = palette;
            lines[i].seed = Random.Range(0, 50);
            ((LineRenderer)lines[i].renderer).widthMultiplier = width * (i == 0 ? 1f : 0.5f);
        }
        flash.color = palette.light;
        flash.transform.position = ground + Vector3.up * 0.8f;
        flash.range = 10f * thickness;
        if (thickness >= ImpactThickness) StealFx.Spray(ground, Vector3.up * 0.8f, Mathf.RoundToInt(10 * thickness), 7f, palette, 0.08f, 0.5f);
        gameObject.SetActive(true);
        Update();
    }

    void Update()
    {
        age += Time.unscaledDeltaTime;
        if (age >= Life)
        {
            gameObject.SetActive(false);
            pool.Push(this);
            return;
        }
        if (age >= nextShape) // 핵심: 짧게 모양을 새로 뽑아 깜빡이는 느낌
        {
            nextShape += Life / 3.5f;
            StealFx.BoltShape(lines, used, from, to);
        }
        float k = age / Life;
        float flicker = Random.value < 0.2f ? 0.55f : 1f;
        for (int i = 0; i < used; i++)
        {
            StealFx.Sheet s = lines[i];
            s.alpha = flicker;
            s.dissolve = Mathf.Clamp01((k - 0.35f) / 0.65f) * 0.75f;
            s.clock = age;
            s.Apply();
        }
        flash.intensity = 7f * (1f - k) * (1f - k) * thickness;
    }
}
