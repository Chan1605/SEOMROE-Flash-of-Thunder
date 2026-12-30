using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 기술 강탈 화면: 빼앗은 기술 아이콘 하나(E) + 빼앗을 수 있는 적 머리 위 표시. PlayerSteal이 같이 붙임
//  도둑까마귀(Gear)를 들면 E 왼쪽에 두 번째 칸(T)
//  처형할 수 있게 되면 표시가 금빛으로 커짐
//  본편은 아직 익히지 못한 기술의 적에게만 표시가 뜨고, 이미 익힌 것은 처형할 수 있을 때만
//  본편 안내 문구: 빼앗을 적을 처음 만났을 때 · 기술을 새로 익힐 때마다
public class StealHud : MonoBehaviour
{
    const float PipW = 22f, SlotSize = 92f, SlotX = 1540f, SlotX2 = 1428f, SlotY = 970f, MarkSize = 34f, MarkRange = 26f;
    const string MetKey = "Steal.HintMet";
    static readonly Color ArtColor = new Color(1f, 0.45f, 0.32f);
    static readonly Color Good = new Color(1f, 0.86f, 0.4f);

    PlayerSteal steal;
    Canvas canvas;
    class SlotView
    {
        public CanvasGroup group;
        public RectTransform slot, shade;
        public Image frame, icon;
        public readonly Image[] pips = new Image[3]; // 이 기술의 강화 셋: 빈 칸 · Ⅰ 붉음 · Ⅱ 금빛
        public float punch;
    }
    readonly SlotView[] views = new SlotView[PlayerSteal.MaxSlots];
    Text hint;
    float hintUntil;
    bool hints, met;
    readonly List<Image> marks = new List<Image>();
    Camera cam;

    void Start()
    {
        steal = GetComponent<PlayerSteal>();
        steal.Stolen += OnStolen;
        steal.Learnt += OnLearnt;
        hints = steal.Carried; // 연습장은 도전 문구가 따로 있음
        met = PlayerPrefs.GetInt(MetKey, 0) == 1;
        SettingsMenu settings = FindAnyObjectByType<SettingsMenu>(FindObjectsInactive.Include);
        Build(settings != null ? settings.BodyFont : null);
    }

    void OnDestroy()
    {
        if (steal != null) { steal.Stolen -= OnStolen; steal.Learnt -= OnLearnt; }
        if (canvas != null) Destroy(canvas.gameObject);
    }

    void OnStolen(StolenArt art)
    {
        for (int i = 0; i < views.Length; i++)
            if (views[i] != null && steal.ArtIn(i) == art) views[i].punch = 1f;
    }

    void OnLearnt(StolenArt art)
    {
        string key = steal.ArtIn(0) == art ? "E" : "T";
        Hint($"{Quests.With(PlayerSteal.Name(art), "을", "를")} 익혔다  ·  {key}로 쓰고, 화톳불에서 바꿔 끼운다");
    }

    void Hint(string text)
    {
        hint.text = text;
        hintUntil = Time.unscaledTime + 6f;
    }

    void Build(Font font)
    {
        canvas = UIKit.CreateCanvas(transform, "StealCanvas", 20);
        canvas.transform.SetParent(null, false); // 플레이어 크기 · 회전과 무관하게
        views[0] = BuildSlot(font, SlotX, "E");
        views[1] = BuildSlot(font, SlotX2, "T");
        views[2] = BuildSlot(font, SlotX2, "X"); // 흑뢰에게서 빼앗은 기술

        hint = UIKit.Text(canvas.transform, "", font, 28, Color.white, TextAnchor.MiddleCenter);
        UIKit.Place(hint.rectTransform, 0f, 760f, 1920f, 40f);
        hint.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
    }

    SlotView BuildSlot(Font font, float x, string keyName)
    {
        var view = new SlotView();
        var root = new GameObject("Slot_" + keyName, typeof(RectTransform), typeof(CanvasGroup));
        root.transform.SetParent(canvas.transform, false);
        RectTransform slot = view.slot = (RectTransform)root.transform;
        UIKit.Place(slot, x, SlotY, SlotSize, SlotSize);
        slot.pivot = new Vector2(0.5f, 0.5f);
        slot.anchoredPosition = new Vector2(x + SlotSize * 0.5f, -SlotY);
        view.group = root.GetComponent<CanvasGroup>();
        view.group.alpha = 0f;
        view.group.blocksRaycasts = false;

        Image back = UIKit.Image(slot, null, new Color(0.05f, 0.02f, 0.03f, 0.8f));
        UIKit.Stretch(back.rectTransform);
        view.icon = UIKit.Image(slot, null, Color.white);
        UIKit.Place(view.icon.rectTransform, 12f, SlotSize * 0.5f, SlotSize - 24f, SlotSize - 24f);
        view.shade = UIKit.Image(slot, null, new Color(0f, 0f, 0f, 0.72f)).rectTransform; // 재사용 대기: 위에서 아래로 걷힘
        view.frame = UIKit.Image(slot, UIKit.RoundRect((int)SlotSize, (int)SlotSize, 6f, 3f), ArtColor);
        UIKit.Stretch(view.frame.rectTransform);
        for (int i = 0; i < view.pips.Length; i++)
        {
            view.pips[i] = UIKit.Image(slot, null, Color.clear);
            UIKit.Place(view.pips[i].rectTransform, 8f + i * (PipW + 5f), -9f, PipW, 6f);
        }
        Text key = UIKit.Text(slot, keyName, font, 24, Good, TextAnchor.MiddleCenter);
        UIKit.Place(key.rectTransform, 0f, SlotSize + 16f, SlotSize, 30f);
        key.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1.5f, -1.5f);
        return view;
    }

    void LateUpdate()
    {
        if (hint == null) return;
        float dt = Time.unscaledDeltaTime;
        hint.color = new Color(1f, 1f, 1f, Mathf.Clamp01((hintUntil - Time.unscaledTime) * 2f));

        for (int i = 0; i < views.Length; i++) UpdateSlot(views[i], i, dt);
        UpdateMarks();
    }

    void UpdateSlot(SlotView view, int index, float dt)
    {
        StolenArt art = steal.ArtIn(index);
        bool empty = art == StolenArt.None;
        bool reserved = index > 0 && index < steal.SlotCount; // 도둑까마귀의 둘째 칸은 비어 있어도 흐리게 보여 줌
        view.group.alpha = Mathf.MoveTowards(view.group.alpha, !empty ? 1f : reserved ? 0.4f : 0f, dt * 5f);
        if (index == PlayerSteal.PowerSlot) // T 칸이 있으면 그 왼쪽
        {
            if (!empty && view.group.alpha < 0.05f) view.punch = 1f;
            view.slot.anchoredPosition = new Vector2((steal.SlotCount > 1 ? SlotX2 * 2f - SlotX : SlotX2) + SlotSize * 0.5f, -SlotY);
        }
        if (!empty) view.icon.sprite = StealIcons.Get(art);
        view.icon.enabled = !empty || !reserved;
        view.punch = Mathf.MoveTowards(view.punch, 0f, dt * 2.2f);
        view.slot.localScale = Vector3.one * (1f + 0.7f * view.punch * view.punch);
        float wait = steal.Cooldown01(index);
        UIKit.Place(view.shade, 0f, SlotSize * wait * 0.5f, SlotSize, SlotSize * wait);
        bool chain = steal.ChainReady(index); // 연속 돌진을 이어 쓸 수 있는 동안은 금빛으로 깜빡임
        if (chain) UIKit.Place(view.shade, 0f, 0f, SlotSize, 0f);
        view.frame.color = chain ? Color.Lerp(Good, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 22f)) : wait > 0f ? new Color(0.5f, 0.45f, 0.45f) : ArtColor;
        int pip = 0;
        foreach (ArtUpgrades.Def d in ArtUpgrades.All)
        {
            if (d.art != art) continue;
            int level = ArtUpgrades.Level(d.id);
            view.pips[pip++].color = level >= 2 ? Good : level == 1 ? ArtColor : new Color(1f, 1f, 1f, 0.16f);
        }
        for (; pip < view.pips.Length; pip++) view.pips[pip].color = Color.clear;
    }

    void UpdateMarks()
    {
        if (cam == null) cam = Camera.main;
        int used = 0;
        if (steal.enabled && cam != null)
        {
            var parent = (RectTransform)canvas.transform;
            foreach (EnemySwordsman e in EnemySwordsman.Alive)
            {
                if (e == null || !e.CanBeTargeted || e.Art == StolenArt.None) continue;
                if (hints && !e.IsExecutable && Arts.Learned(e.Art)) continue;
                if ((e.transform.position - transform.position).sqrMagnitude > MarkRange * MarkRange) continue;
                Vector3 view = cam.WorldToViewportPoint(e.transform.position + Vector3.up * 2.55f);
                if (view.z <= 0f) continue;
                if (used == marks.Count) marks.Add(UIKit.Image(parent, null, Color.white));
                Image mark = marks[used++];
                mark.gameObject.SetActive(true);
                mark.sprite = StealIcons.Get(e.Art);
                mark.color = e.IsExecutable ? Good : new Color(1f, 1f, 1f, 0.9f);
                float size = MarkSize * (e.IsExecutable ? 1.4f : 1f);
                UIKit.Place(mark.rectTransform, view.x * parent.rect.width - size * 0.5f, (1f - view.y) * parent.rect.height, size, size);
            }
        }
        if (used > 0 && hints && !met)
        {
            met = true;
            PlayerPrefs.SetInt(MetKey, 1);
            Hint("표식이 뜬 적을 처형(F)하면 그 기술을 빼앗아 익힌다");
        }
        for (int i = used; i < marks.Count; i++) marks[i].gameObject.SetActive(false);
    }
}

// 기술 아이콘 (실행 중에 그림): 돌진 베기 = 겹친 화살촉, 검기 = 초승달, 철벽 = 방패. 강화는 같은 모양을 겹치거나 돌려서 무엇이 바뀌는지 보이게
public static class StealIcons
{
    const int Size = 96;
    static Sprite charge, wave, guard, dart, blink, storm, thunder;

    public static Sprite Get(StolenArt art) => art == StolenArt.Thunder ? thunder != null ? thunder : thunder = Draw(ThunderShape) : art == StolenArt.Arrow ? dart != null ? dart : dart = Draw(DartShape)
        : art == StolenArt.Blink ? blink != null ? blink : blink = Draw(BlinkShape)
        : art == StolenArt.Storm ? storm != null ? storm : storm = Draw(StormShape)
        : art == StolenArt.Charge
        ? charge != null ? charge : charge = Draw(ChargeShape)
        : art == StolenArt.Guard ? guard != null ? guard : guard = Draw(GuardShape)
        : wave != null ? wave : wave = Draw(WaveShape);

    static readonly Sprite[] upgrades = new Sprite[ArtUpgrades.All.Length];
    public static Sprite Get(ArtUpgrade id)
    {
        Sprite s = upgrades[(int)id];
        return s != null ? s : upgrades[(int)id] = Draw((x, y) => UpgradeShape(id, x, y));
    }

    // 화톳불 화면의 큰 그림
    static readonly System.Collections.Generic.Dictionary<int, Sprite> large = new System.Collections.Generic.Dictionary<int, Sprite>();
    public static Sprite Large(StolenArt art) => Large(-(int)art, art == StolenArt.Charge ? ChargeShape : art == StolenArt.Guard ? GuardShape : art == StolenArt.Arrow ? DartShape
        : art == StolenArt.Blink ? BlinkShape : art == StolenArt.Storm ? StormShape : (System.Func<float, float, float>)WaveShape);
    public static Sprite Large(ArtUpgrade id) => Large((int)id, (x, y) => UpgradeShape(id, x, y));
    static Sprite Large(int key, System.Func<float, float, float> shape) =>
        large.TryGetValue(key, out Sprite s) && s != null ? s : large[key] = Draw(shape, 256);

    static float UpgradeShape(ArtUpgrade id, float x, float y)
    {
        float ring = 0.06f - Mathf.Abs(new Vector2(x, y).magnitude - 0.9f);
        switch (id)
        {
            case ArtUpgrade.Split: return Mathf.Max(Put(WaveShape, x - 0.02f, y - 0.5f, 0.46f), Mathf.Max(Put(WaveShape, x - 0.32f, y, 0.46f), Put(WaveShape, x - 0.02f, y + 0.5f, 0.46f)));
            case ArtUpgrade.Return: return Mathf.Max(Put(WaveShape, x - 0.36f, y - 0.36f, 0.62f), Put(WaveShape, -x - 0.36f, -y - 0.36f, 0.62f));
            case ArtUpgrade.Great: return Mathf.Max(Put(WaveShape, x + 0.1f, y + 0.1f, 0.8f), Crescent(x + 0.1f, y + 0.1f)); // 겉에 한 겹 더
            case ArtUpgrade.Chain: return Mathf.Max(Put(ChargeShape, x, y - 0.46f, 0.52f), Put(ChargeShape, x, y + 0.46f, 0.52f));
            case ArtUpgrade.Trail: return Mathf.Max(Put(ChargeShape, x - 0.38f, y, 0.6f), Mathf.Max(Burst(x + 0.62f, y, 0.34f), Burst(x + 0.1f, y + 0.62f, 0.26f)));
            case ArtUpgrade.Quake: return Mathf.Max(Put(ChargeShape, -y + 0.12f, x, 0.72f), Mathf.Min(0.06f - Mathf.Abs(y + 0.82f), 0.85f - Mathf.Abs(x)));
            case ArtUpgrade.Reflect: return Mathf.Max(Put(GuardShape, x + 0.38f, y, 0.62f), Put(WaveShape, x - 0.45f, y, 0.55f));
            case ArtUpgrade.Volley: return Mathf.Max(Put(DartShape, x, y - 0.42f, 0.55f), Mathf.Max(Put(DartShape, x - 0.4f, y + 0.36f, 0.5f), Put(DartShape, x + 0.4f, y + 0.36f, 0.5f)));
            case ArtUpgrade.Skewer: return Mathf.Max(Put(DartShape, x, y, 0.8f), Mathf.Min(0.05f - Mathf.Abs(y), 0.95f - Mathf.Abs(x)));
            case ArtUpgrade.Blasting: return Mathf.Max(Put(DartShape, x + 0.25f, y, 0.66f), Burst(x - 0.52f, y, 0.42f));
            case ArtUpgrade.Hops: return Mathf.Max(Put(BlinkShape, x - 0.36f, y - 0.36f, 0.6f), Put(BlinkShape, x + 0.36f, y + 0.36f, 0.6f));
            case ArtUpgrade.Echo: return Mathf.Max(Put(BlinkShape, x, y, 0.62f), ring);
            case ArtUpgrade.Siphon: return Mathf.Max(Put(BlinkShape, x + 0.2f, y, 0.72f), Burst(x - 0.55f, y - 0.5f, 0.3f));
            case ArtUpgrade.Branch: return Mathf.Max(Put(StormShape, x + 0.3f, y, 0.72f), Mathf.Max(Burst(x - 0.6f, y - 0.4f, 0.28f), Burst(x - 0.6f, y + 0.45f, 0.28f)));
            case ArtUpgrade.Twice: return Mathf.Max(Put(StormShape, x - 0.36f, y, 0.68f), Put(StormShape, x + 0.36f, y, 0.68f));
            case ArtUpgrade.Tempest: return Mathf.Max(Put(StormShape, x, y, 0.72f), ring);
            case ArtUpgrade.Rampart: return Mathf.Max(ring, Put(GuardShape, x, y, 0.66f));
            default: // 흡기: 방패 테두리 안의 십자
                float half = y > 0f ? 0.66f : 0.66f * Mathf.Sqrt(Mathf.Max(0f, 1f - y * y / 0.72f));
                float body = Mathf.Min(half - Mathf.Abs(x), 0.72f - y);
                float cross = Mathf.Max(Mathf.Min(0.09f - Mathf.Abs(x), 0.3f - Mathf.Abs(y)), Mathf.Min(0.09f - Mathf.Abs(y), 0.3f - Mathf.Abs(x)));
                return Mathf.Max(Mathf.Min(body, 0.15f - body), cross);
        }
    }

    static float Put(System.Func<float, float, float> shape, float x, float y, float size) => shape(x / size, y / size) * size;

    // 초승달 바깥을 두르는 가는 호
    static float Crescent(float x, float y)
    {
        float r = Mathf.Cos(0.6f), s = Mathf.Sin(0.6f);
        float u = x * r + y * s + 0.08f, v = -x * s + y * r;
        return Mathf.Min(0.035f - Mathf.Abs(new Vector2(u, v).magnitude - 0.84f), (u - 0.12f) * 0.3f);
    }

    // 여덟 갈래로 터지는 별
    static float Burst(float x, float y, float size) =>
        size * (0.62f + 0.38f * Mathf.Cos(Mathf.Atan2(y, x) * 8f)) - new Vector2(x, y).magnitude;

    // 좌표는 -1 ~ 1, 값은 안쪽이 양수
    static float ChargeShape(float x, float y)
    {
        float best = -1f;
        for (int i = 0; i < 3; i++)
        {
            float tip = -0.1f + i * 0.45f;
            float along = tip - Mathf.Abs(y) * 0.75f - x; // 화살촉 앞변에서 뒤로 잰 거리
            float thick = 0.1f + 0.035f * i;
            best = Mathf.Max(best, Mathf.Min(thick - Mathf.Abs(along - thick), 0.72f - Mathf.Abs(y)));
        }
        return best;
    }

    static float WaveShape(float x, float y)
    {
        float r = Mathf.Cos(0.6f), s = Mathf.Sin(0.6f); // 비스듬히 기운 초승달
        float u = x * r + y * s, v = -x * s + y * r;
        float outer = 0.85f - new Vector2(u + 0.1f, v).magnitude;
        float inner = new Vector2(u + 0.42f, v).magnitude - 0.8f;
        return Mathf.Min(outer, inner);
    }

    // 비스듬히 나란한 화살 셋
    static float DartShape(float x, float y)
    {
        const float r = 0.7071f;
        float best = -1f;
        for (int i = -1; i <= 1; i++)
        {
            float u = (x + y) * r - (i == 0 ? 0.12f : -0.14f), v = (y - x) * r - i * 0.42f; // u = 날아가는 쪽
            float shaft = Mathf.Min(0.045f - Mathf.Abs(v), Mathf.Min(u + 0.75f, 0.5f - u));
            float head = Mathf.Min((0.72f - u) * 0.55f - Mathf.Abs(v), u - 0.3f);
            float tail = Mathf.Min(0.05f - Mathf.Abs(Mathf.Abs(v) - (-u - 0.52f)), Mathf.Min(u + 0.8f, -0.5f - u));
            best = Mathf.Max(best, Mathf.Max(shaft, Mathf.Max(head, tail)));
        }
        return best;
    }

    // 몸을 가르는 엇갈린 칼자국 둘
    static float BlinkShape(float x, float y)
    {
        float a = Slit(x, y, 0.7f), b = Slit(x, y, -0.7f);
        float dot = 0.13f - Mathf.Abs(x) - Mathf.Abs(y);
        return Mathf.Max(Mathf.Max(a, b), dot);
    }

    static float Slit(float x, float y, float turn)
    {
        float u = x * Mathf.Cos(turn) + y * Mathf.Sin(turn), v = -x * Mathf.Sin(turn) + y * Mathf.Cos(turn) + 0.16f * (u * u - 0.35f) * Mathf.Sign(turn);
        return 0.115f * (1f - u * u / 0.81f) - Mathf.Abs(v);
    }

    // 번개
    static float StormShape(float x, float y)
    {
        float upper = Mathf.Min(0.19f - Mathf.Abs(x - 0.42f * (y - 0.05f) + 0.02f), Mathf.Min(0.88f - y, y + 0.02f));
        float lower = Mathf.Min((y + 0.9f) * 0.21f - Mathf.Abs(x - 0.42f * (y + 0.32f) - 0.02f), Mathf.Min(0.14f - y, y + 0.9f));
        return Mathf.Max(upper, lower);
    }

    // 번개를 가로지르는 칼자국 셋
    static float ThunderShape(float x, float y)
    {
        float bolt = Put(StormShape, x, y, 0.95f), cut = -1f;
        for (int i = -1; i <= 1; i++) cut = Mathf.Max(cut, Slit(x, y - 0.42f * i, 0.32f) * 0.6f);
        return Mathf.Max(Mathf.Min(bolt, -cut - 0.05f), cut);
    }

    // 위는 평평하고 아래로 뾰족한 방패 테두리 + 가운데 세로 심
    static float GuardShape(float x, float y)
    {
        float half = y > 0f ? 0.66f : 0.66f * Mathf.Sqrt(Mathf.Max(0f, 1f - y * y / 0.72f));
        float body = Mathf.Min(half - Mathf.Abs(x), 0.72f - y);
        float rim = Mathf.Min(body, 0.17f - body);
        float bar = Mathf.Min(0.09f - Mathf.Abs(x), body - 0.27f);
        return Mathf.Max(rim, bar) - Mathf.Max(0f, -0.82f - y) * 4f; // 방패 끝 아래로 번진 선이 남지 않게
    }

    static Sprite Draw(System.Func<float, float, float> shape, int Size = StealIcons.Size)
    {
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float d = shape((x + 0.5f) / Size * 2f - 1f, (y + 0.5f) / Size * 2f - 1f);
                float a = Mathf.Clamp01(d * Size * 0.5f + 0.5f);
                float core = Mathf.Clamp01(d * 9f); // 가운데로 갈수록 밝게
                Color c = Color.Lerp(new Color(0.95f, 0.22f, 0.16f), new Color(1f, 0.88f, 0.72f), core);
                float glow = Mathf.Clamp01(1f + d * 6f) * 0.35f;
                tex.SetPixel(x, y, new Color(c.r, c.g, c.b, Mathf.Max(a, glow * glow)));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
    }
}
