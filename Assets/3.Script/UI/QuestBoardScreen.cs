using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 의뢰판 (마을, VillageTown이 엶): 나무판에 붙은 종이 여섯 장. 누르면 맡고, 해낸 것은 눌러서 보고
//  지역마다 한 쪽. 새 지역에 가 보면 위쪽에 그 지역 이름이 생김 (클릭 · Tab으로 넘김)
public class QuestBoardScreen : MonoBehaviour
{
    const float CardW = 480f, CardH = 376f, GapX = 44f, GapY = 34f, Left = 196f, Top = 372f;
    static readonly Color Paper = new Color(0.87f, 0.81f, 0.68f), PaperDim = new Color(0.56f, 0.52f, 0.44f), Ink = new Color(0.14f, 0.1f, 0.08f), InkSoft = new Color(0.32f, 0.26f, 0.2f);
    static readonly Color Seal = new Color(0.72f, 0.13f, 0.09f), Green = new Color(0.16f, 0.4f, 0.25f);

    static QuestBoardScreen current;
    public static bool IsOpen => current != null;

    class Card
    {
        public RectTransform rect;
        public float tilt, lift, stamp;
        public bool live;
        public Text seal;
    }

    readonly List<Card> cards = new List<Card>();
    Canvas canvas;
    Transform sheet;
    Font font;
    System.Action<Quests.Def> reported;
    Text iron, marks;
    int openedFrame;
    bool closing;
    static int page; // RegionMap.All 번호
    QuestId stamped;
    float stampFrom = -9f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        current = null;
        page = 0;
    }

    public static void Open(Font body, System.Action<Quests.Def> onReported)
    {
        if (current != null) return;
        current = new GameObject("QuestBoardScreen").AddComponent<QuestBoardScreen>();
        current.font = body;
        current.reported = onReported;
        current.openedFrame = Time.frameCount;
        current.Build();
        GamePause.Set(true);
        MenuOverlay.Show(current, current.canvas);
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (closing || kb == null || Time.frameCount <= openedFrame) return;
        if (kb.tabKey.wasPressedThisFrame) Turn(NextPage());
        if (kb.escapeKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame) StartCoroutine(Close());
    }

    IEnumerator Close()
    {
        closing = true;
        yield return null;
        MenuOverlay.Hide(this);
        GamePause.Set(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Destroy(gameObject);
    }

    void LateUpdate()
    {
        if (closing) return;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Vector2 at = Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(-1f, -1f);
        foreach (Card c in cards)
        {
            bool over = c.live && RectTransformUtility.RectangleContainsScreenPoint(c.rect, at);
            c.lift = Mathf.MoveTowards(c.lift, over ? 1f : 0f, Time.unscaledDeltaTime * 7f);
            c.rect.localScale = Vector3.one * (1f + 0.035f * c.lift);
            c.rect.localRotation = Quaternion.Euler(0f, 0f, c.tilt * (1f - c.lift));
            if (c.stamp < 0f || c.seal == null) continue; // 도장이 쾅 찍힘
            float k = Mathf.Clamp01((Time.unscaledTime - c.stamp) / 0.16f);
            c.seal.transform.localScale = Vector3.one * Mathf.Lerp(2.4f, 1f, k * k);
            c.seal.color = new Color(Seal.r, Seal.g, Seal.b, k);
        }
    }

    public void Click(QuestId id)
    {
        if (closing) return;
        Quests.Def d = Quests.Get(id);
        QuestState s = Quests.State(id);
        if (s == QuestState.Open) Quests.Take(id);
        else if (s == QuestState.Ready)
        {
            Quests.Report(id);
            reported?.Invoke(d);
            Sfx.Ui("reward", 0.65f);
        }
        else return;
        Sfx.Ui("stamp", 0.65f);
        stamped = id;
        stampFrom = Time.unscaledTime;
        Refresh();
    }

    // ===== 화면 =====
    void Build()
    {
        UIKit.EnsureEventSystem();
        canvas = UIKit.CreateCanvas(transform, "QuestCanvas", 120);
        Transform root = canvas.transform;
        UIKit.Stretch(UIKit.Image(root, null, new Color(0.02f, 0.015f, 0.012f, 0.9f)).rectTransform);
        Image board = UIKit.Image(root, UIKit.RoundRect(64, 64, 6f, 0f), new Color(0.15f, 0.095f, 0.06f, 1f));
        UIKit.Place(board.rectTransform, Left - 60f, 578f, CardW * 3f + GapX * 2f + 120f, CardH * 2f + GapY + 92f);
        for (int i = 1; i < 6; i++) // 널빤지 이음매
        {
            Image seam = UIKit.Image(board.transform, null, new Color(0f, 0f, 0f, 0.35f));
            UIKit.Place(seam.rectTransform, 0f, i * (CardH * 2f + GapY + 92f) / 6f, CardW * 3f + GapX * 2f + 120f, 3f);
        }
        Label(root, "의뢰판", UIKit.DisplayFont(font), 56, UIKit.Gold, Left - 56f, 78f, 400f, 74f, TextAnchor.MiddleLeft);
        Label(root, NextPage() == page ? "클릭  맡기 · 보고      E · ESC  닫기" : "클릭  맡기 · 보고    Tab  다른 지역    E · ESC  닫기", font, 20, new Color(1f, 1f, 1f, 0.55f), Left - 56f, 1048f, 700f, 30f, TextAnchor.MiddleLeft); // 판 아래: 위쪽은 지역 이름 자리
        UIKit.Diamond(root, 1420f, 86f, 17f, IronDrop.IronColor);
        iron = Label(root, "", font, 26, Color.white, 1444f, 86f, 160f, 36f, TextAnchor.MiddleLeft);
        UIKit.Diamond(root, 1600f, 86f, 17f, IronDrop.MarkColor);
        marks = Label(root, "", font, 26, Color.white, 1624f, 86f, 160f, 36f, TextAnchor.MiddleLeft);
        Refresh();
    }

    void Refresh()
    {
        if (sheet != null) Destroy(sheet.gameObject);
        cards.Clear();
        iron.text = $"뇌철  {Progress.Iron}";
        marks.text = $"징표  {Progress.Marks}";
        var holder = new GameObject("Cards", typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(canvas.transform, false);
        UIKit.Stretch(holder);
        sheet = holder;
        if (!Progress.Visited(page)) page = 0; // 다른 저장본을 불러온 뒤
        int n = 0;
        foreach (Quests.Def d in Quests.All) if (d.region == page) BuildCard(d, n++);
        if (NextPage() == page) return;
        int open = 0;
        for (int i = 0; i < RegionMap.All.Length; i++) if (Progress.Visited(i)) open++;
        const float tabsLeft = 470f, tabsRight = 1390f; // 제목과 뇌철 표시 사이
        float step = Mathf.Min(225f, (tabsRight - tabsLeft) / open), x = tabsRight - step * open;
        for (int i = 0; i < RegionMap.All.Length; i++)
        {
            if (!Progress.Visited(i)) continue;
            int to = i;
            bool ready = System.Array.Exists(Quests.All, d => d.region == to && Quests.State(d.id) == QuestState.Ready);
            Text t = Label(sheet, RegionMap.All[i].title, UIKit.DisplayFont(font), Mathf.Min(34, (int)(step * 0.16f)), i == page ? UIKit.Gold : new Color(1f, 1f, 1f, 0.45f), x, 84f, step - 5f, 50f, TextAnchor.MiddleCenter);
            if (ready) UIKit.Diamond(sheet, x + step - 19f, 70f, 12f, Seal);
            if (i != page) UIKit.TextButton(t, new Color(1f, 1f, 1f, 0.45f), Color.white, () => Turn(to));
            x += step;
        }
    }

    static int NextPage()
    {
        for (int i = 1; i <= RegionMap.All.Length; i++)
            if (Progress.Visited((page + i) % RegionMap.All.Length)) return (page + i) % RegionMap.All.Length;
        return page;
    }

    public void Turn(int to)
    {
        if (closing || to == page) return;
        page = to;
        Refresh();
    }

    void BuildCard(Quests.Def d, int index)
    {
        QuestState state = Quests.State(d.id);
        bool listed = Quests.Listed(d);
        float x = Left + index % 3 * (CardW + GapX), y = Top + index / 3 * (CardH + GapY);
        var card = new Card { tilt = new[] { -1.1f, 0.7f, -0.4f, 0.9f, -0.8f, 0.5f }[index % 6], live = listed && (state == QuestState.Open || state == QuestState.Ready), stamp = -1f };
        Image paper = UIKit.Image(sheet, UIKit.RoundRect(64, 64, 3f, 0f), listed && state != QuestState.Closed ? Paper : PaperDim);
        card.rect = paper.rectTransform;
        UIKit.Place(card.rect, x, y, CardW, CardH);
        Vector2 middle = card.rect.anchoredPosition + new Vector2((0.5f - card.rect.pivot.x) * CardW, (0.5f - card.rect.pivot.y) * CardH);
        card.rect.pivot = new Vector2(0.5f, 0.5f); // 가운데를 축으로 기울임
        card.rect.anchoredPosition = middle;
        paper.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(5f, -6f);
        cards.Add(card);
        Transform t = card.rect;
        UIKit.Diamond(t, CardW * 0.5f, 14f, 13f, new Color(0.25f, 0.24f, 0.23f)); // 못
        if (!listed)
        {
            Label(t, "아직 붙지 않은 의뢰", font, 24, InkSoft, 0f, CardH * 0.5f, CardW, 40f, TextAnchor.MiddleCenter);
            return;
        }

        int rank = d.kind == QuestKind.Wanted ? Quests.Done(d.id) : 0;
        string kind = d.kind == QuestKind.Wanted ? rank > 0 ? $"다시 수배  {Quests.Rank(rank)}" : "현상수배" : d.kind == QuestKind.Rescue ? "사람을 찾음" : d.tag;
        Label(t, kind, font, 21, d.kind == QuestKind.Wanted ? Seal : Green, 30f, 46f, 260f, 30f, TextAnchor.MiddleLeft);
        Label(t, d.client, font, 19, InkSoft, CardW - 250f, 46f, 220f, 30f, TextAnchor.MiddleRight);
        Label(t, d.title, UIKit.DisplayFont(font), 38, Ink, 30f, 94f, CardW - 60f, 54f, TextAnchor.MiddleLeft);
        Image rule = UIKit.Image(t, null, new Color(Ink.r, Ink.g, Ink.b, 0.35f));
        rule.raycastTarget = false;
        UIKit.Place(rule.rectTransform, 30f, 126f, CardW - 60f, 2f);
        string body = rank > 0 ? "베었다는 자가 다시 나타났다. 전보다 거칠고, 거느린 무리도 늘었다." : d.text;
        Text text = Label(t, body, font, 22, Ink, 30f, 190f, CardW - 60f, 110f, TextAnchor.UpperLeft);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.lineSpacing = 1.15f;
        Label(t, d.place, font, 20, InkSoft, 30f, 262f, CardW - 60f, 28f, TextAnchor.MiddleLeft);
        string reward = Quests.Reward(d, Quests.Done(d.id));
        Label(t, reward, font, 22, Ink, 30f, 298f, CardW - 60f, 30f, TextAnchor.MiddleLeft);

        string foot = state == QuestState.Open ? "맡는다" : state == QuestState.Taken ? d.kind == QuestKind.Gather ? $"{(d.region == 0 ? "모으는 중" : "해낸 횟수")}   {Quests.Count(d.id)} / {d.need}" : "" : state == QuestState.Ready ? "보고하고 보상을 받는다" : "";
        Label(t, foot, font, 25, state == QuestState.Ready ? Seal : InkSoft, 30f, 344f, CardW - 60f, 36f, TextAnchor.MiddleLeft);
        if (state == QuestState.Taken || state == QuestState.Closed)
        {
            card.seal = Label(t, state == QuestState.Taken ? "맡음" : "끝냄", UIKit.DisplayFont(font), 46, Seal, CardW - 190f, 330f, 170f, 66f, TextAnchor.MiddleCenter);
            card.seal.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 9f);
            if (d.id == stamped && Time.unscaledTime - stampFrom < 1f) card.stamp = stampFrom;
        }
        if (!card.live) return;
        Button b = paper.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => Click(d.id));
    }

    static Text Label(Transform parent, string text, Font f, int size, Color color, float x, float y, float w, float h, TextAnchor anchor)
    {
        Text t = UIKit.Text(parent, text, f, size, color, anchor);
        t.raycastTarget = false;
        UIKit.Place(t.rectTransform, x, y, w, h);
        return t;
    }
}
