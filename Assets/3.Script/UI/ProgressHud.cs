using UnityEngine;
using UnityEngine.UI;

// 오른쪽 위: 지닌 비급(있을 때만) · 뇌철 · 징표, 다음에 갈 길(Journey)과 맡은 의뢰 (산문 숲 · 마을). 재료가 늘면 숫자가 잠깐 커짐
public class ProgressHud : MonoBehaviour
{
    const float X = 1430f, W = 450f, Top = 176f;
    static readonly Color Muted = new Color(0.86f, 0.89f, 0.94f), Ready = new Color(1f, 0.85f, 0.42f), Road = new Color(0.95f, 0.8f, 0.45f);

    static readonly Color ScrollColor = new Color(1f, 0.93f, 0.74f); // 징표의 주황과 헷갈리지 않게 종이 빛

    Text iron, marks, scrolls;
    Image scrollMark;
    readonly Text[] lines = new Text[7];
    int shownIron, shownMarks, shownScrolls;
    public static float Bottom { get; private set; } // 의뢰 목록이 끝나는 높이 (GearHud 카드가 그 아래에 뜸). 목록이 없으면 0
    float ironPop, markPop, scrollPop;

    public void Init(Font font)
    {
        Canvas canvas = UIKit.CreateCanvas(transform, "ProgressCanvas", 25);
        iron = Material(canvas.transform, font, IronDrop.IronColor, X + 210f, out _);
        marks = Material(canvas.transform, font, IronDrop.MarkColor, X + 350f, out _);
        scrolls = Material(canvas.transform, font, ScrollColor, X + 40f, out scrollMark);
        shownScrolls = Arts.Scrolls;
        for (int i = 0; i < lines.Length; i++) lines[i] = Label(canvas.transform, font, 21, X, Top + 40f + i * 30f, W, TextAnchor.MiddleRight);
        shownIron = Progress.Iron;
        shownMarks = Progress.Marks;
        Progress.Changed += Refresh;
        Refresh();
    }

    void OnDestroy()
    {
        Progress.Changed -= Refresh;
        Bottom = 0f;
    }

    static Text Material(Transform root, Font font, Color color, float x, out Image mark)
    {
        mark = UIKit.Diamond(root, x + 12f, Top, 15f, color);
        return Label(root, font, 26, x + 32f, Top, 90f, TextAnchor.MiddleLeft);
    }

    static Text Label(Transform root, Font font, int size, float x, float y, float w, TextAnchor anchor)
    {
        Text t = UIKit.Text(root, "", font, size, Color.white, anchor);
        t.raycastTarget = false;
        UIKit.Place(t.rectTransform, x, y, w, size + 10f);
        t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1.5f, -1.5f);
        return t;
    }

    void Refresh()
    {
        if (Progress.Iron > shownIron) ironPop = 1f;
        if (Progress.Marks > shownMarks) markPop = 1f;
        shownIron = Progress.Iron;
        shownMarks = Progress.Marks;
        iron.text = shownIron.ToString();
        marks.text = shownMarks.ToString();
        if (Arts.Scrolls > shownScrolls) scrollPop = 1f;
        shownScrolls = Arts.Scrolls;
        scrolls.text = shownScrolls > 0 ? $"비급 {shownScrolls}" : "";
        scrollMark.enabled = shownScrolls > 0;
        int n = 0;
        if (Journey.Next >= 0)
        {
            lines[n].text = Journey.Goal;
            lines[n++].color = Road;
        }
        // 지금 있는 지역의 의뢰부터 하나씩, 보고할 것이 많으면 한 줄로, 다른 지역 것은 몇 개인지만. 마을에서는 모두
        int here = RegionDirector.Instance != null ? RegionDirector.Instance.Land.Index : -1, other = 0;
        Quests.Def[] done = System.Array.FindAll(Quests.All, d => Quests.State(d.id) == QuestState.Ready);
        int room = lines.Length - 1 - (done.Length == 0 ? 0 : done.Length <= 2 ? done.Length : 1); // 보고 줄과 나머지 줄 자리
        foreach (Quests.Def d in Quests.All)
        {
            if (Quests.State(d.id) != QuestState.Taken) continue;
            if (here >= 0 && d.region != here || n >= room)
            {
                other++;
                continue;
            }
            lines[n].text = Quests.Goal(d);
            lines[n++].color = Muted;
        }
        if (done.Length > 2)
        {
            lines[n].text = $"마을에 보고할 의뢰 {done.Length}";
            lines[n++].color = Ready;
        }
        else
            foreach (Quests.Def d in done)
            {
                lines[n].text = $"{d.title}  ·  마을에 보고";
                lines[n++].color = Ready;
            }
        if (other > 0)
        {
            lines[n].text = here >= 0 ? $"다른 지역 의뢰 {other}" : $"그 밖의 의뢰 {other}";
            lines[n++].color = new Color(Muted.r, Muted.g, Muted.b, 0.55f);
        }
        Bottom = n == 0 ? 0f : Top + 25f + n * 30f;
        for (; n < lines.Length; n++) lines[n].text = "";
    }

    void LateUpdate()
    {
        ironPop = Mathf.MoveTowards(ironPop, 0f, Time.unscaledDeltaTime * 3f);
        markPop = Mathf.MoveTowards(markPop, 0f, Time.unscaledDeltaTime * 1.5f);
        iron.transform.localScale = Vector3.one * (1f + 0.35f * ironPop);
        marks.transform.localScale = Vector3.one * (1f + 0.6f * markPop);
        scrollPop = Mathf.MoveTowards(scrollPop, 0f, Time.unscaledDeltaTime * 1.2f);
        scrolls.transform.localScale = Vector3.one * (1f + 0.6f * scrollPop);
    }
}
