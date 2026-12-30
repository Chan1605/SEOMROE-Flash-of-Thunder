using UnityEngine;
using UnityEngine.SceneManagement;

// 탐색형 지역 하나의 배치: 장소 · 길 · 적 무리 · 상자 · 낙뢰 지대. 좌표는 지역 중심 기준 (x 동, y 북)
//  지형 생성(RegionBuilder)과 진행(RegionDirector) · 지도(RegionMapScreen) · 저장(Progress)이 같은 값을 읽음 → 값만 고치고 다시 생성하면 됨
//  지역: ForestMap(산문 숲) · GorgeMap(뇌운 협곡) · TempleMap(불 꺼진 절) · AltarMap(흑뢰의 제단). 새 지역은 All 뒤에만 추가 (순서 = 저장 번호)
public class RegionMap
{
    public class Spot
    {
        public string name, sub;
        public Vector2 at;
        public float radius, height;
        public bool hidden; // 숨은 곳: 이정표에 안내하지 않고, 찾으면 따로 알림
    }

    public class Trail
    {
        public int from, to;
        public float half, bend; // 길 폭의 절반 · 옆으로 휘는 정도(m)
        public bool hidden;
        [System.NonSerialized] public Vector2[] line; // 펼친 점들
        [System.NonSerialized] public float length;
    }

    // 적 무리. kinds: s 검병 · c 돌격병 · g 방패병 · w 검기 정예 · a 궁수 · n 자객 · m 주술사. b는 지역 보스 전용 프리팹
    public class Group
    {
        public int spot = -1;
        public int trail = -1; public float along = 0.5f; // spot 대신 길 위 (0 ~ 1)
        public Vector2 offset;
        public string kinds = "";
        public string leader; public char leaderKind; // 이름 있는 강적
        public float health = 1f, damage = 1f;
        public GearId[] gear = new GearId[0];
        public GearId[] wears; // 입기만 하고 떨어뜨리지는 않는 것
        public bool scroll; // 처음 베면 기술 비급(강화 하나 고르기)을 줌
        public bool boss; // 지역 보스: 마당에 들어서면 결계가 닫히고 시작
    }

    public class Chest
    {
        public int spot;
        public Vector2 offset;
        public GearId gear; // None이면 스킬 포인트 (marks가 있으면 징표)
        public int iron = 3, marks;
        public bool scroll; // 스킬 포인트 대신 기술 비급
    }

    // 어두운 지역의 석등 (DarkLamp). 보스 마당의 것은 처음부터 켜져 있음
    public class Lamp
    {
        public int spot;
        public Vector2 offset;
    }

    // 벼락이 떨어지는 곳. every: 다음 벼락까지 (초)
    public class Storm
    {
        public int spot;
        public float every = 1.6f;
    }

    // 번개 머금은 돌기둥 (ThunderStone)
    public class Stone
    {
        public int spot;
        public Vector2 offset;
    }

    // 다른 지역으로 이어지는 포탈. 이 지역 보스를 벤 뒤(afterBoss) 또는 그 지역을 가 본 뒤에 열림
    public class Link
    {
        public int spot;
        public Vector2 offset;
        public string scene, text;
        public bool afterBoss;
    }

    public string scene, title, cleared, shortcut; // cleared: 보스를 벤 뒤 문구 · shortcut: 지름길 문구
    public float size = 260f;
    public int gate, bossYard;
    public Spot[] spots;
    public Trail[] trails;
    public Group[] groups;
    public Chest[] chests;
    public Storm[] storms = new Storm[0];
    public Stone[] stones = new Stone[0];
    public Link[] links = new Link[0];
    public Lamp[] lamps = new Lamp[0]; // 있으면 어두운 지역 (RegionDark)
    public Vector2 pondCenter;
    public float pondRadius, pondDepth;
    public int shortcutTrail; // 지름길이 없으면 -1
    public float shortcutAt; // 지름길 문 자리 (길의 from 쪽에서만 열림)
    public bool rain;
    public bool nightLater; // 석등은 있지만 밤은 싸움 도중에 옴 (흑뢰의 제단)
    public float health = 1f, damage = 1f; // 이 지역 적의 체력 · 공격력 배율

    static RegionMap[] all;
    public static RegionMap[] All => all ??= new[] { ForestMap.Map, GorgeMap.Map, TempleMap.Map, AltarMap.Map };
    public int Index => System.Array.IndexOf(All, this);
    public int BossGroup => System.Array.FindIndex(groups, g => g.boss);
    public Vector2 LampAt(int i) => spots[lamps[i].spot].at + lamps[i].offset;

    public static RegionMap Of(string sceneName) => System.Array.Find(All, m => m.scene == sceneName); // 탐색 지역이 아니면 null
    public static RegionMap Current => Of(SceneManager.GetActiveScene().name);

    // ===== 모양 =====
    const int Steps = 20;

    // 두 장소를 잇는 굽은 길 (가운데가 bend만큼 옆으로 나간 2차 곡선)
    Vector2[] Line(Trail t)
    {
        if (t.line != null) return t.line;
        Vector2 a = spots[t.from].at, b = spots[t.to].at;
        Vector2 dir = (b - a).normalized;
        Vector2 mid = (a + b) * 0.5f + new Vector2(dir.y, -dir.x) * t.bend * 2f;
        var line = new Vector2[Steps + 1];
        for (int i = 0; i <= Steps; i++)
        {
            float u = i / (float)Steps;
            line[i] = Vector2.Lerp(Vector2.Lerp(a, mid, u), Vector2.Lerp(mid, b, u), u);
            if (i > 0) t.length += (line[i] - line[i - 1]).magnitude;
        }
        return t.line = line;
    }

    public Vector2 PointOn(Trail t, float u, out Vector2 forward)
    {
        Vector2[] line = Line(t);
        float f = Mathf.Clamp01(u) * Steps;
        int i = Mathf.Min((int)f, Steps - 1);
        forward = (line[i + 1] - line[i]).normalized;
        return Vector2.Lerp(line[i], line[i + 1], f - i);
    }

    // 길이 장소 가장자리(반지름 r)를 지나는 자리
    public Vector2 EdgeOf(Trail t, int spot, float r, out Vector2 outward)
    {
        for (int i = 0; i <= 400; i++)
        {
            float u = t.from == spot ? i / 400f : 1f - i / 400f;
            Vector2 p = PointOn(t, u, out Vector2 f);
            if ((p - spots[spot].at).magnitude < r) continue;
            outward = t.from == spot ? f : -f;
            return p;
        }
        outward = Vector2.up;
        return spots[spot].at;
    }

    float ToTrail(Trail t, Vector2 p, out float u)
    {
        Vector2[] line = Line(t);
        float best = float.MaxValue;
        u = 0f;
        for (int i = 0; i < Steps; i++)
        {
            Vector2 ab = line[i + 1] - line[i];
            float k = Mathf.Clamp01(Vector2.Dot(p - line[i], ab) / ab.sqrMagnitude);
            float d = (line[i] + ab * k - p).sqrMagnitude;
            if (d >= best) continue;
            best = d;
            u = (i + k) / Steps;
        }
        return Mathf.Sqrt(best);
    }

    // 걸을 수 있는 곳까지의 거리: 음수 = 빈터 · 길 안, 양수 = 바깥으로 이만큼 (가장자리는 노이즈로 울퉁불퉁)
    public float Edge(float x, float z) => Edge(x, z, out _, out _);

    public float Edge(float x, float z, out float toSpot, out float toTrail)
    {
        var p = new Vector2(x, z);
        float wobble = (Mathf.PerlinNoise(x * 0.09f + 31.7f, z * 0.09f + 12.3f) - 0.5f) * 2f;
        toSpot = toTrail = float.MaxValue;
        foreach (Spot s in spots) toSpot = Mathf.Min(toSpot, (p - s.at).magnitude - s.radius - wobble * 1.8f);
        foreach (Trail t in trails) toTrail = Mathf.Min(toTrail, ToTrail(t, p, out _) - t.half - wobble * 0.8f);
        return Mathf.Min(toSpot, toTrail);
    }

    // 걷는 땅 높이: 빈터는 평평하고(대시 · 돌진이 비탈에 걸리지 않게) 높낮이는 길에서만 바뀜
    public float Ground(float x, float z)
    {
        var p = new Vector2(x, z);
        float sum = 0f, weight = 0f;
        foreach (Spot s in spots)
        {
            float d = Mathf.Max(0f, (p - s.at).magnitude - s.radius - 1f);
            float w = 1f / Mathf.Pow(d + 0.3f, 3f);
            sum += w * s.height;
            weight += w;
        }
        foreach (Trail t in trails)
        {
            float d = Mathf.Max(0f, ToTrail(t, p, out float u) - t.half);
            float a = (spots[t.from].radius + 1f) / t.length, b = 1f - (spots[t.to].radius + 1f) / t.length;
            float h = Mathf.Lerp(spots[t.from].height, spots[t.to].height, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, u)));
            float w = 1f / Mathf.Pow(d + 0.3f, 3f);
            sum += w * h;
            weight += w;
        }
        return sum / weight;
    }

    public int SpotAt(Vector2 p, float margin = 0f)
    {
        for (int i = 0; i < spots.Length; i++)
            if ((p - spots[i].at).sqrMagnitude <= (spots[i].radius + margin) * (spots[i].radius + margin)) return i;
        return -1;
    }

    public Vector2 Place(Group g)
    {
        if (g.trail >= 0) return PointOn(trails[g.trail], g.along, out _);
        return spots[g.spot].at + g.offset;
    }
}
