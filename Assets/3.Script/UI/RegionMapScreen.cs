using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 지역 지도 (M). 걸어 본 둘레만 밝혀지고, 찾은 장소와 이어진 아직 안 가 본 곳은 "?"로 남겨 다음 갈 곳을 고르게 함
//  숨은 곳은 찾기 전까지 표시하지 않고 개수만 보여 줌
public class RegionMapScreen : MonoBehaviour
{
    const int Res = 208, FogRes = 104;
    const float View = 880f, SeeRadius = 17f;
    static readonly Color Ink = new Color(0.075f, 0.1f, 0.1f), Wood = new Color(0.12f, 0.17f, 0.155f), Rim = new Color(0.05f, 0.065f, 0.065f);
    static readonly Color Path = new Color(0.72f, 0.66f, 0.52f), Yard = new Color(0.82f, 0.76f, 0.6f), Water = new Color(0.36f, 0.52f, 0.6f);
    static readonly Color Muted = new Color(0.72f, 0.76f, 0.83f), Fire = new Color(1f, 0.6f, 0.25f), Foe = new Color(1f, 0.36f, 0.28f), HiddenColor = new Color(0.62f, 0.95f, 0.75f);

    static readonly Color QuestColor = new Color(0.55f, 0.8f, 1f);
    static readonly Color StoneColor = new Color(0.36f, 0.56f, 1f); // 뇌석: 의뢰 표식과 헷갈리지 않게 더 짙은 파랑

    RegionDirector region;
    Font font;
    RegionMap land;
    Texture2D picture, fog;
    Color32[] fogPixels;
    readonly bool[] seen = new bool[FogRes * FogRes];
    bool fogDirty;
    Vector3 lastSeen = Vector3.one * 9999f;
    Canvas canvas;
    RectTransform sheet;
    readonly List<(Text text, Vector2 at)> names = new List<(Text, Vector2)>(); // 지도 위 이름들. 다 놓은 뒤 겹치지 않게 비킴 (Spread)
    readonly List<Rect> marks = new List<Rect>();
    int openedFrame;
    bool closing;
    static Sprite arrow;

    public static bool IsOpen { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => IsOpen = false;

    public void Init(RegionDirector owner, Font body)
    {
        region = owner;
        land = owner.Land;
        font = body;
        fog = new Texture2D(FogRes, FogRes, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        fogPixels = new Color32[FogRes * FogRes];
        for (int i = 0; i < fogPixels.Length; i++) fogPixels[i] = new Color(Ink.r, Ink.g, Ink.b, 1f);
        Restore(Progress.Fog(land.Index));
        fogDirty = true;
        StartCoroutine(Draw());
    }

    void OnDestroy()
    {
        Destroy(picture);
        Destroy(fog);
        IsOpen = false;
    }

    // 한 번에 그리면 멈칫해서 몇 줄씩 나눠 그림
    IEnumerator Draw()
    {
        var pixels = new Color32[Res * Res];
        for (int y = 0; y < Res; y++)
        {
            for (int x = 0; x < Res; x++)
            {
                float wx = ((x + 0.5f) / Res - 0.5f) * land.size, wz = ((y + 0.5f) / Res - 0.5f) * land.size;
                float e = land.Edge(wx, wz, out float spot, out float trail);
                Color c = e > 1.8f ? Color.Lerp(Ink, Wood, Mathf.PerlinNoise(wx * 0.13f + 40f, wz * 0.13f + 40f)) : e > 0f ? Rim : spot < 0f ? Yard : Path;
                if (e <= 0f) c *= 0.86f + 0.14f * Mathf.PerlinNoise(wx * 0.3f + 9f, wz * 0.3f + 9f);
                if ((new Vector2(wx, wz) - land.pondCenter).magnitude < land.pondRadius) c = Water;
                c.a = 1f;
                pixels[y * Res + x] = c;
            }
            if (y % 4 == 3) yield return null;
        }
        picture = new Texture2D(Res, Res, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        picture.SetPixels32(pixels);
        picture.Apply(false);
    }

    void Update()
    {
        if (region == null || region.Player == null) return;
        Reveal(region.Player.position);
        Keyboard kb = Keyboard.current;
        if (kb == null || closing) return;
        if (IsOpen)
        {
            if (Time.frameCount > openedFrame && (kb.mKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) StartCoroutine(Close());
        }
        else if (kb.mKey.wasPressedThisFrame && !GamePause.IsPaused && picture != null && !SceneTransition.Busy) Open();
    }

    void LateUpdate()
    {
        if (IsOpen && !closing) Time.timeScale = 0f; // 멈춘 사이 다른 연출이 되돌려도 다시 멈춤
    }

    void Reveal(Vector3 at)
    {
        if ((at - lastSeen).sqrMagnitude < 4f) return;
        lastSeen = at;
        float step = land.size / FogRes;
        int reach = Mathf.CeilToInt(SeeRadius / step) + 1;
        int cx = (int)((at.x / land.size + 0.5f) * FogRes), cy = (int)((at.z / land.size + 0.5f) * FogRes);
        for (int y = Mathf.Max(0, cy - reach); y <= Mathf.Min(FogRes - 1, cy + reach); y++)
        for (int x = Mathf.Max(0, cx - reach); x <= Mathf.Min(FogRes - 1, cx + reach); x++)
        {
            float d = new Vector2(((x + 0.5f) / FogRes - 0.5f) * land.size - at.x, ((y + 0.5f) / FogRes - 0.5f) * land.size - at.z).magnitude;
            byte a = (byte)(255f * Mathf.InverseLerp(SeeRadius - 4f, SeeRadius, d));
            int i = y * FogRes + x;
            if (a < 128) seen[i] = true;
            if (a >= fogPixels[i].a) continue;
            fogPixels[i].a = a;
            fogDirty = true;
        }
    }

    // ===== 저장: 밝힌 칸을 비트로 담아 글자로 =====
    public string Store()
    {
        var bits = new byte[(seen.Length + 7) / 8];
        for (int i = 0; i < seen.Length; i++) if (seen[i]) bits[i >> 3] |= (byte)(1 << (i & 7));
        return System.Convert.ToBase64String(bits);
    }

    void Restore(string saved)
    {
        if (string.IsNullOrEmpty(saved)) return;
        byte[] bits;
        try { bits = System.Convert.FromBase64String(saved); }
        catch (System.FormatException) { return; }
        if (bits.Length != (seen.Length + 7) / 8) return;
        for (int i = 0; i < seen.Length; i++) seen[i] = (bits[i >> 3] & 1 << (i & 7)) != 0;
        // 칸마다 켜고 끄면 가장자리가 톱니라서 둘레 아홉 칸을 섞음
        for (int y = 0; y < FogRes; y++)
        for (int x = 0; x < FogRes; x++)
        {
            int n = 0;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (x + dx >= 0 && y + dy >= 0 && x + dx < FogRes && y + dy < FogRes && seen[(y + dy) * FogRes + x + dx]) n++;
            fogPixels[y * FogRes + x].a = (byte)(255 - n * 255 / 9);
        }
    }

    bool Seen(Vector2 p)
    {
        int x = (int)((p.x / land.size + 0.5f) * FogRes), y = (int)((p.y / land.size + 0.5f) * FogRes);
        return x >= 0 && y >= 0 && x < FogRes && y < FogRes && seen[y * FogRes + x];
    }

    public void Open()
    {
        IsOpen = true;
        openedFrame = Time.frameCount;
        Build();
        GamePause.Set(true);
        MenuOverlay.Show(this, canvas);
    }

    IEnumerator Close()
    {
        closing = true;
        yield return null; // 같은 ESC가 설정 창으로 이어지지 않게 한 프레임 뒤
        MenuOverlay.Hide(this);
        GamePause.Set(false);
        Destroy(canvas.gameObject);
        IsOpen = closing = false;
    }

    // ===== 화면 =====
    void Build()
    {
        if (fogDirty)
        {
            fog.SetPixels32(fogPixels);
            fog.Apply(false);
            fogDirty = false;
        }
        canvas = UIKit.CreateCanvas(transform, "RegionMap", 160);
        Image back = UIKit.Image(canvas.transform, null, new Color(0.02f, 0.03f, 0.035f, 0.92f));
        UIKit.Stretch(back.rectTransform);

        Font display = UIKit.DisplayFont(font);
        Line(land.title, display, 62, Color.white, 130f, 150f);
        (int spots, int allSpots) = region.CountSpots(false);
        (int secret, int allSecret) = region.CountSpots(true);
        int down = 0, leaders = 0;
        foreach (var l in region.Leaders()) { leaders++; if (l.down) down++; }
        Line($"찾은 곳   {spots} / {allSpots}", font, 28, Muted, 130f, 260f);
        float y = 304f; // 그 지역에 없는 것은 줄을 비우지 않고 뺌
        void Count(string name, int n, int all, Color color)
        {
            if (all == 0) return;
            Line($"{name}   {n} / {all}", font, 28, color, 130f, y);
            y += 44f;
        }
        Count("숨은 곳", secret, allSecret, HiddenColor);
        Count("보물 상자", region.OpenedChests, region.Chests.Length, UIKit.Gold);
        Count("이름 있는 강적", down, leaders, Foe);
        if (region.Dark != null)
        {
            Count("켠 석등", region.Dark.LitCount, region.Dark.FieldCount, new Color(1f, 0.72f, 0.36f));
            Legend(new Color(0.4f, 0.55f, 0.8f), "꺼진 석등", 868f);
        }
        else if (land.stones.Length > 0) Legend(StoneColor, "뇌석", 868f);
        Legend(Fire, region.Dark != null ? "화톳불 · 켠 석등" : "화톳불", 700f);
        Legend(UIKit.Gold, "상자", 742f);
        Legend(Foe, "강적", 784f);
        Legend(QuestColor, "맡은 의뢰", 826f);
        Line("M · ESC  닫기", font, 22, new Color(1f, 1f, 1f, 0.5f), 130f, 950f);

        names.Clear();
        marks.Clear();
        sheet = NewRect("Sheet", canvas.transform);
        UIKit.Place(sheet, 760f, 540f, View, View);
        Raw(picture);
        Raw(fog);
        Image frame = UIKit.Image(sheet, UIKit.RoundRect(64, 64, 4f, 2f), new Color(0.95f, 0.8f, 0.45f, 0.45f));
        UIKit.Stretch(frame.rectTransform);

        // 찾은 곳과 이어진, 아직 안 가 본 곳
        for (int i = 0; i < land.spots.Length; i++)
        {
            RegionMap.Spot s = land.spots[i];
            if (region.Found(i)) Label(s.name, s.at + Vector2.up * (s.radius + 5f), 23, s.hidden ? HiddenColor : Color.white);
            else if (!s.hidden && Hinted(i)) Label("?", s.at, 44, new Color(1f, 1f, 1f, 0.6f));
        }
        foreach (Shrine s in region.Shrines)
            if (Seen(Flat(s.transform.position))) Mark(Flat(s.transform.position), 20f, Fire);
        foreach (RegionChest c in region.Chests)
            if (Seen(Flat(c.transform.position))) Mark(Flat(c.transform.position), 14f, c.Opened ? new Color(0.35f, 0.33f, 0.28f) : UIKit.Gold);
        foreach (var l in region.Leaders())
        {
            if (!l.met && !l.down) continue;
            Mark(Flat(l.at), 17f, l.down ? new Color(0.4f, 0.22f, 0.2f) : Foe);
            Label(l.down ? $"{l.name} · 쓰러뜨림" : l.name, Flat(l.at) + Vector2.down * 5f, 17, l.down ? Muted : Foe);
        }
        // 맡은 의뢰가 있는 곳. 숨은 곳은 찾아야 뜸 (의뢰 글이 실마리)
        foreach (Quests.Def q in Quests.All)
        {
            if (q.region != land.Index || Quests.State(q.id) != QuestState.Taken || q.kind == QuestKind.Gather) continue;
            RegionMap.Spot s = land.spots[q.spot];
            if (s.hidden && !region.Found(q.spot)) continue;
            Vector2 at = s.at + Vector2.right * (s.radius * 0.6f);
            Mark(at, 19f, QuestColor);
            Label(q.title, at + Vector2.down * 5f, 18, QuestColor);
        }
        foreach (Vector3 herb in region.Herbs())
            if (Seen(Flat(herb))) Mark(Flat(herb), 11f, HiddenColor);
        foreach (RegionMap.Stone s in land.stones)
        {
            Vector2 at = land.spots[s.spot].at + s.offset;
            if (Seen(at)) Mark(at, 9f, StoneColor);
        }
        for (int i = 0; region.Dark != null && i < land.lamps.Length; i++) // 석등: 켜진 것은 불빛, 꺼진 것은 찾았을 때만 푸르게
        {
            bool lit = region.Dark.Lamps[i].Lit;
            if (lit || Seen(land.LampAt(i))) Mark(land.LampAt(i), lit ? 13f : 9f, lit ? new Color(1f, 0.72f, 0.36f) : new Color(0.4f, 0.55f, 0.8f));
        }
        foreach (RegionMap.Link l in land.links)
        {
            if (!region.LinkOpen(l)) continue;
            Vector2 at = land.spots[l.spot].at + l.offset;
            Mark(at, 16f, new Color(0.7f, 0.6f, 1f));
            Label(l.text, at + Vector2.up * 5f, 18, new Color(0.8f, 0.74f, 1f));
        }
        if (land.shortcutTrail >= 0)
        {
            RegionMap.Trail cut = land.trails[land.shortcutTrail];
            Vector2 gate = land.PointOn(cut, land.shortcutAt, out _);
            if (Seen(gate)) Label(region.DoorOpen ? "지름길" : "닫힌 문", gate, 18, region.DoorOpen ? HiddenColor : Muted);
        }

        Spread();
        Image me = UIKit.Image(sheet, Arrow(), new Color(0.55f, 0.88f, 1f));
        At(me.rectTransform, Flat(region.Player.position), 34f, 34f);
        me.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -region.Player.eulerAngles.y);
    }

    bool Hinted(int spot)
    {
        foreach (RegionMap.Trail t in land.trails)
            if (!t.hidden && (t.from == spot && region.Found(t.to) || t.to == spot && region.Found(t.from))) return true;
        return false;
    }

    static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

    RectTransform NewRect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    void Raw(Texture texture)
    {
        RectTransform r = NewRect("Layer", sheet);
        UIKit.Stretch(r);
        var image = r.gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
    }

    void Line(string text, Font f, int size, Color color, float x, float y)
    {
        Text t = UIKit.Text(canvas.transform, text, f, size, color, TextAnchor.MiddleLeft);
        UIKit.Place(t.rectTransform, x, y, 600f, size + 20f);
    }

    void Legend(Color color, string text, float y)
    {
        UIKit.Diamond(canvas.transform, 142f, y, 16f, color);
        Line(text, font, 23, Muted, 168f, y);
    }

    void At(RectTransform r, Vector2 world, float w, float h)
    {
        r.anchorMin = r.anchorMax = new Vector2(world.x / land.size + 0.5f, world.y / land.size + 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta = new Vector2(w, h);
    }

    void Mark(Vector2 at, float size, Color color)
    {
        Image i = UIKit.Image(sheet, null, color);
        At(i.rectTransform, at, size, size);
        i.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        i.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        Vector2 c = Spot(at);
        float half = size * 0.7f; // 마름모라 대각선이 폭
        marks.Add(new Rect(c.x - half, c.y - half, half * 2f, half * 2f));
    }

    Vector2 Spot(Vector2 world) => (world / land.size + Vector2.one * 0.5f) * View; // 지도 위 자리 (왼쪽 아래 기준 픽셀)

    // 이름을 놓을 만한 자리: 제자리부터 위아래 한두 줄, 옆으로 반쯤
    static readonly Vector2[] Shifts =
    {
        Vector2.zero, new Vector2(0f, -1f), new Vector2(0f, 1f), new Vector2(0.3f, 0f), new Vector2(-0.3f, 0f), new Vector2(0.6f, 0f), new Vector2(-0.6f, 0f),
        new Vector2(0f, -2f), new Vector2(0f, 2f), new Vector2(0.5f, -1f), new Vector2(-0.5f, -1f), new Vector2(0.5f, 1f), new Vector2(-0.5f, 1f)
    };

    // 먼저 놓은 이름(찾은 곳이 가장 먼저)과 겹치면 가까운 빈자리로 비킴. 표식은 되도록 가리지 않게
    void Spread()
    {
        var placed = new List<Rect>();
        foreach ((Text text, Vector2 at) in names)
        {
            Vector2 c = Spot(at), move = Vector2.zero;
            float w = text.preferredWidth + 8f, h = text.fontSize + 5f, least = float.MaxValue;
            Rect spot = default;
            foreach (Vector2 s in Shifts)
            {
                Vector2 to = new Vector2(s.x * w, s.y * h);
                var r = new Rect(c.x + to.x - w * 0.5f, c.y + to.y - h * 0.5f, w, h);
                float cost = to.magnitude * 4f;
                foreach (Rect p in placed) cost += Shared(r, p) * 20f;
                foreach (Rect m in marks) cost += Shared(r, m);
                if (r.xMin < 4f || r.yMin < 4f || r.xMax > View - 4f || r.yMax > View - 4f) cost += 5000f;
                if (cost >= least) continue;
                least = cost;
                move = to;
                spot = r;
            }
            text.rectTransform.anchoredPosition = move;
            text.transform.SetAsLastSibling(); // 표식보다 위
            placed.Add(spot);
        }
    }

    static float Shared(Rect a, Rect b)
    {
        float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
        return w > 0f && h > 0f ? w * h : 0f;
    }

    void Label(string text, Vector2 at, int size, Color color)
    {
        Text t = UIKit.Text(sheet, text, font, size, color, TextAnchor.MiddleCenter);
        At(t.rectTransform, at, 340f, size + 16f);
        t.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.85f);
        names.Add((t, at));
    }

    static Sprite Arrow()
    {
        if (arrow != null) return arrow;
        const int n = 48;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float u = Mathf.Abs((x + 0.5f) / n - 0.5f) * 2f, v = (y + 0.5f) / n;
            bool inside = u < (1f - v) * 0.85f && v > 0.28f * (1f - u / 0.85f); // 꼬리가 파인 화살촉
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, inside ? 1f : 0f));
        }
        tex.Apply();
        return arrow = Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }
}
