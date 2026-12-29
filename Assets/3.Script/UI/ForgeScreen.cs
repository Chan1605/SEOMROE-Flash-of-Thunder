using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 대장간 창 (마을, VillageTown이 엶): 왼쪽에서 장비를 고르고 오른쪽에서 다음 단계에 무엇이 달라지는지 보고 맡김
//  값: 벼림 = 뇌철, 각성 = 뇌철 + 강적의 징표 (제자를 구한 뒤부터). 맡기면 창이 닫히고 모루 연출로 넘어감
public class ForgeScreen : MonoBehaviour
{
    public const int HoneIron = 6, AwakenIron = 14, AwakenMarks = 1;
    const float RowGap = 8f;
    float RowH => Mathf.Min(72f, 800f / Mathf.Max(1, Gear.OwnedCount) - RowGap); // 장비가 늘면 줄을 좁혀 한 화면에
    const float ListX = 130f, ListW = 620f, ListTop = 238f, InfoX = 830f, InfoW = 960f;
    static readonly Color Panel = new Color(0.085f, 0.07f, 0.06f, 0.96f), PanelOn = new Color(0.17f, 0.12f, 0.085f, 0.98f);
    static readonly Color Muted = new Color(0.7f, 0.66f, 0.6f), Hone = new Color(1f, 0.85f, 0.54f), Wake = new Color(0.56f, 0.85f, 1f), Lack = new Color(1f, 0.45f, 0.36f);

    static ForgeScreen current;
    public static bool IsOpen => current != null;

    class Row
    {
        public Gear.Def def;
        public Image back;
        public RectTransform rect;
    }

    readonly List<Row> rows = new List<Row>();
    Canvas canvas;
    Font font;
    System.Action<GearId> forge;
    Gear.Def chosen;
    Transform info;
    int openedFrame;
    bool closing;
    static GearId last; // 이어서 올리기 쉽게 마지막에 고른 것을 기억

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        current = null;
        last = GearId.None;
    }

    public static void Open(Font body, System.Action<GearId> onForge)
    {
        if (current != null) return;
        current = new GameObject("ForgeScreen").AddComponent<ForgeScreen>();
        current.font = body;
        current.forge = onForge;
        current.openedFrame = Time.frameCount;
        current.Build();
        GamePause.Set(true);
        MenuOverlay.Show(current, current.canvas);
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }

    public static void Cost(GearId id, out int iron, out int marks)
    {
        bool wake = Gear.Level(id) >= 1;
        iron = wake ? AwakenIron : HoneIron;
        marks = wake ? AwakenMarks : 0;
    }

    // 지금 올릴 수 없으면 까닭, 있으면 null
    public static string Blocked(GearId id)
    {
        if (Gear.Level(id) >= Gear.MaxLevel) return "더 올릴 수 없다";
        if (Gear.Level(id) == 1 && !Quests.Rescued(QuestId.RescueSmith)) return "제자가 돌아와야 깨울 수 있다  (의뢰판)";
        Cost(id, out int iron, out int marks);
        if (Progress.Iron < iron) return $"뇌철이 {iron - Progress.Iron}개 모자란다";
        if (Progress.Marks < marks) return "강적의 징표가 모자란다";
        return null;
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (closing || kb == null || Time.frameCount <= openedFrame) return;
        if (kb.escapeKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame) StartCoroutine(Close(null));
    }

    IEnumerator Close(System.Action after)
    {
        closing = true;
        yield return null; // 같은 클릭이 공격으로, 같은 ESC가 설정 창으로 이어지지 않게 한 프레임 뒤
        MenuOverlay.Hide(this);
        GamePause.Set(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        after?.Invoke();
        Destroy(gameObject);
    }

    void LateUpdate()
    {
        if (closing) return;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Vector2 at = Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(-1f, -1f);
        foreach (Row r in rows)
        {
            bool on = r.def == chosen || RectTransformUtility.RectangleContainsScreenPoint(r.rect, at);
            r.back.color = Color.Lerp(r.back.color, on ? PanelOn : Panel, Time.unscaledDeltaTime * 14f);
        }
    }

    public void Choose(GearId id)
    {
        chosen = Gear.Get(id);
        last = id;
        ShowInfo();
    }

    public void ClickForge()
    {
        if (closing || chosen == null || Blocked(chosen.id) != null) return;
        GearId id = chosen.id;
        StartCoroutine(Close(() => forge?.Invoke(id)));
    }

    // ===== 화면 =====
    void Build()
    {
        UIKit.EnsureEventSystem();
        canvas = UIKit.CreateCanvas(transform, "ForgeCanvas", 120);
        Transform root = canvas.transform;
        UIKit.Stretch(UIKit.Image(root, null, new Color(0.02f, 0.014f, 0.01f, 0.94f)).rectTransform);
        Label(root, "대장간", UIKit.DisplayFont(font), 58, UIKit.Gold, ListX, 108f, 400f, 76f);
        Label(root, "무쇠가 뇌철로 장비를 벼린다", font, 22, Muted, ListX, 166f, 700f, 32f);
        Material(root, IronDrop.IronColor, $"뇌철  {Progress.Iron}", 1340f);
        Material(root, IronDrop.MarkColor, $"강적의 징표  {Progress.Marks}", 1530f);
        Label(root, "클릭  고르기      E · ESC  닫기", font, 20, Muted, ListX, 1012f, 700f, 30f);

        int n = 0;
        foreach (Gear.Def d in Gear.All)
            if (Gear.Owns(d.id)) BuildRow(root, d, ListTop + n++ * (RowH + RowGap));
        if (n == 0)
        {
            Label(root, "아직 벼릴 장비가 없다.\n숲의 이름 있는 강적과 상자에서 얻을 수 있다.", font, 26, Muted, ListX, 330f, 700f, 90f);
            return;
        }
        Row start = rows.Find(r => r.def.id == last) ?? rows.Find(r => Blocked(r.def.id) == null && Gear.IsWorn(r.def.id)) ?? rows.Find(r => Blocked(r.def.id) == null) ?? rows[0];
        Choose(start.def.id);
    }

    void BuildRow(Transform root, Gear.Def d, float y)
    {
        var row = new Row { def = d };
        row.back = UIKit.Image(root, UIKit.RoundRect(64, 64, 10f, 0f), Panel);
        row.rect = row.back.rectTransform;
        UIKit.Place(row.rect, ListX, y, ListW, RowH);
        Image icon = UIKit.Image(row.rect, GearIcons.Get(d.slot), d.color);
        icon.raycastTarget = false;
        UIKit.Place(icon.rectTransform, 16f, RowH * 0.5f, 54f, 54f);
        Label(row.rect, d.name, font, 27, Color.white, 88f, RowH * 0.5f, 220f, 40f);
        int level = Gear.Level(d.id);
        for (int i = 0; i < Gear.MaxLevel; i++)
            UIKit.Diamond(row.rect, 330f + i * 30f, RowH * 0.5f, 17f, i < level ? i == 0 ? Hone : Wake : new Color(1f, 1f, 1f, 0.13f));
        string tag = Blocked(d.id) == null ? "올릴 수 있음" : Gear.IsWorn(d.id) ? "장착 중" : "";
        Text t = Label(row.rect, tag, font, 19, Blocked(d.id) == null ? UIKit.Gold : Muted, 420f, RowH * 0.5f, 180f, 30f);
        t.alignment = TextAnchor.MiddleRight;
        Button b = row.back.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => Choose(d.id));
        rows.Add(row);
    }

    void ShowInfo()
    {
        if (info != null) Destroy(info.gameObject);
        Image panel = UIKit.Image(canvas.transform, UIKit.RoundRect(64, 64, 14f, 0f), Panel);
        UIKit.Place(panel.rectTransform, InfoX, 578f, InfoW, 764f);
        info = panel.transform;
        Gear.Def d = chosen;
        int level = Gear.Level(d.id);
        Image icon = UIKit.Image(info, GearIcons.Get(d.slot), d.color);
        UIKit.Place(icon.rectTransform, 48f, 100f, 120f, 120f);
        Label(info, d.name, UIKit.DisplayFont(font), 52, d.color, 200f, 78f, 700f, 70f);
        Label(info, Gear.Stats(d), font, 25, Color.white, 202f, 134f, 700f, 34f);
        Step(188f, "지금", Color.white, d.text, level >= 0, true);
        Step(318f, "벼림", Hone, d.honed, level >= 1, level == 0);
        Step(448f, "각성", Wake, d.awakened, level >= 2, level == 1);

        string why = Blocked(d.id);
        if (level >= Gear.MaxLevel)
        {
            Label(info, "모든 단계를 깨웠다", font, 28, Wake, 48f, 680f, 600f, 40f);
            return;
        }
        Cost(d.id, out int iron, out int marks);
        Label(info, Gear.Stats(d, level + 1), font, 25, UIKit.Gold, 48f, 608f, 860f, 34f);
        UIKit.Diamond(info, 60f, 680f, 17f, IronDrop.IronColor);
        Label(info, $"뇌철 {iron}", font, 28, Progress.Iron >= iron ? Color.white : Lack, 84f, 680f, 160f, 40f);
        if (marks > 0)
        {
            UIKit.Diamond(info, 262f, 680f, 17f, IronDrop.MarkColor);
            Label(info, $"징표 {marks}", font, 28, Progress.Marks >= marks ? Color.white : Lack, 286f, 680f, 160f, 40f);
        }
        if (why != null)
        {
            Text t = Label(info, why, font, 24, Muted, 440f, 680f, InfoW - 480f, 40f);
            t.alignment = TextAnchor.MiddleRight;
            return;
        }
        Color accent = level == 0 ? Hone : Wake;
        Image button = UIKit.Image(info, UIKit.RoundRect(64, 64, 10f, 0f), new Color(accent.r * 0.5f, accent.g * 0.42f, accent.b * 0.36f, 1f));
        UIKit.Place(button.rectTransform, InfoW - 348f, 680f, 300f, 76f);
        Image rim = UIKit.Image(button.transform, UIKit.RoundRect(64, 64, 10f, 2.5f), accent);
        rim.raycastTarget = false;
        UIKit.Stretch(rim.rectTransform);
        Text label = Label(button.transform, level == 0 ? "벼리기" : "깨우기", font, 32, Color.white, 0f, 38f, 300f, 60f);
        label.alignment = TextAnchor.MiddleCenter;
        Button b = button.gameObject.AddComponent<Button>();
        b.onClick.AddListener(ClickForge);
    }

    // 단계 한 줄: 이미 가진 것은 밝게, 바로 다음은 테두리, 그 뒤는 흐리게
    void Step(float y, string name, Color color, string text, bool have, bool next)
    {
        float a = have ? 1f : next ? 0.95f : 0.42f;
        if (next && !have)
        {
            Image rim = UIKit.Image(info, UIKit.RoundRect(64, 64, 10f, 2f), new Color(color.r, color.g, color.b, 0.7f));
            rim.raycastTarget = false;
            UIKit.Place(rim.rectTransform, 32f, y + 52f, InfoW - 64f, 112f);
        }
        Label(info, name, font, 25, new Color(color.r, color.g, color.b, a), 56f, y + 52f, 110f, 40f);
        Text t = Label(info, text, font, 25, new Color(1f, 1f, 1f, a), 170f, y + 52f, InfoW - 230f, 96f);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
    }

    void Material(Transform root, Color color, string text, float x)
    {
        UIKit.Diamond(root, x, 108f, 17f, color);
        Label(root, text, font, 26, Color.white, x + 24f, 108f, 260f, 36f);
    }

    static Text Label(Transform parent, string text, Font f, int size, Color color, float x, float y, float w, float h)
    {
        Text t = UIKit.Text(parent, text, f, size, color, TextAnchor.MiddleLeft);
        t.raycastTarget = false;
        UIKit.Place(t.rectTransform, x, y, w, h);
        return t;
    }
}
