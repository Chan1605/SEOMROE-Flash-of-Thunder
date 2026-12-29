using System.Collections.Generic;
using UnityEngine;

// 탐색 지역 컬링 (RegionDirector가 붙임): 생성기가 40m 칸으로 묶어 둔 소품을 카메라에서 멀면 통째로 끔
//  Cell_ = 나무 · 바위 (안개에 묻히는 거리까지), Small_ = 풀 · 덤불 · 디딤돌 (훨씬 가까이만). 구역용 ZoneCulling과 같은 생각
//  그리기만 끔: 충돌은 그대로 두어 멀리 있는 적도 나무와 바위에 막힘
public class RegionCulling : MonoBehaviour
{
    const float Far = 105f, Near = 52f, Margin = 8f, HalfCell = 28f, Interval = 0.2f;

    class Group
    {
        public Vector3 center;
        public float distance;
        public Renderer[] renderers;
        public LODGroup[] lods;
        public bool visible = true;
    }

    readonly List<Group> groups = new List<Group>();
    PlanarWaterReflection water; // 연못 거울 반사는 화면을 한 번 더 그려서 가까울 때만
    Transform cam;
    float nextCheck;

    void Start()
    {
        water = GetComponentInChildren<PlanarWaterReflection>();
        foreach (Transform t in transform)
        {
            bool small = t.name.StartsWith("Small_");
            if (!small && !t.name.StartsWith("Cell_")) continue;
            Renderer[] all = t.GetComponentsInChildren<Renderer>();
            if (all.Length == 0) continue;
            Vector3 sum = Vector3.zero;
            foreach (Renderer r in all) sum += r.transform.position;
            groups.Add(new Group { center = sum / all.Length, distance = small ? Near : Far, renderers = all, lods = t.GetComponentsInChildren<LODGroup>() });
        }
    }

    void LateUpdate()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + Interval;
        if (cam == null)
        {
            if (Camera.main == null) return;
            cam = Camera.main.transform;
        }
        Vector3 at = cam.position;
        if (water != null)
        {
            bool close = (water.transform.position - at).magnitude < Near;
            if (water.gameObject.activeSelf != close) water.gameObject.SetActive(close);
        }
        foreach (Group g in groups)
        {
            float d = new Vector2(g.center.x - at.x, g.center.z - at.z).magnitude - HalfCell;
            bool show = d < g.distance + (g.visible ? Margin : 0f);
            if (show == g.visible) continue;
            g.visible = show;
            foreach (LODGroup l in g.lods) if (l != null) l.enabled = show;
            foreach (Renderer r in g.renderers) if (r != null) r.forceRenderingOff = !show;
        }
    }
}
