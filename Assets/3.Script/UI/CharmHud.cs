using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 왼쪽에 지금 끼운 부적 목록. CharmEffects가 플레이어에 붙일 때 같이 붙음
// 부적이 발동하면 그 줄이 커졌다 돌아오며 금빛으로 번쩍 → 어떤 부적이 터졌는지 보임
// 연습장: F8 = 기술 강화 고르기, Shift+F8 = 부적 · 강화 전부 빼기
public class CharmHud : MonoBehaviour
{
    const float X = 40f, TopY = 430f, RowH = 54f, IconSize = 44f, PulseTime = 0.45f;
    static readonly Color NameColor = new Color(0.92f, 0.94f, 0.97f);

    class Row
    {
        public RectTransform rect;
        public Image glow;
        public Text name;
        public float pulse; // 남은 번쩍임 시간
    }

    static CharmHud instance;

    Canvas canvas;
    Font body;
    readonly Dictionary<CharmId, Row> rows = new Dictionary<CharmId, Row>();
    readonly Dictionary<DuoId, Row> duoRows = new Dictionary<DuoId, Row>(); // [변경] 조합 여러 개
    bool training;

    public static void Pulse(CharmId id)
    {
        if (instance != null && instance.rows.TryGetValue(id, out Row row)) row.pulse = PulseTime;
    }

    public static void PulseDuo(DuoId id)
    {
        if (instance != null && instance.duoRows.TryGetValue(id, out Row row)) row.pulse = PulseTime;
    }

    void Start()
    {
        instance = this;
        SettingsMenu settings = FindAnyObjectByType<SettingsMenu>(FindObjectsInactive.Include);
        body = settings != null ? settings.BodyFont : null;
        training = FindAnyObjectByType<TrainingMode>() != null;
        canvas = UIKit.CreateCanvas(transform, "CharmHudCanvas", 20);
        canvas.transform.SetParent(null, false); // 플레이어 크기 · 회전과 무관하게
        Charms.Changed += Rebuild;
        Rebuild();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        Charms.Changed -= Rebuild;
        if (canvas != null) Destroy(canvas.gameObject);
    }

    void Update()
    {
        if (training && Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame && !GamePause.IsPaused)
        {
            if (Keyboard.current.leftShiftKey.isPressed) { Charms.Clear(); ArtUpgrades.Load(null); }
            else ArtPicker.Offer();
        }

        float dt = Time.unscaledDeltaTime; // 히트스톱 · 슬로 중에도 같은 속도
        foreach (Row row in rows.Values) Animate(row, dt);
        foreach (Row row in duoRows.Values) Animate(row, dt);
    }

    static void Animate(Row row, float dt)
    {
        if (row.pulse <= 0f && row.rect.localScale.x == 1f) return;
        row.pulse = Mathf.Max(0f, row.pulse - dt);
        float k = row.pulse / PulseTime; // 1 → 0
        float pop = Mathf.Sin(k * Mathf.PI) * 0.35f + k * 0.1f;
        row.rect.localScale = Vector3.one * (1f + pop);
        row.glow.color = new Color(UIKit.Gold.r, UIKit.Gold.g, UIKit.Gold.b, 0.55f * k);
        row.name.color = Color.Lerp(NameColor, UIKit.Gold, k);
        if (row.pulse <= 0f) row.rect.localScale = Vector3.one;
    }

    void Rebuild()
    {
        foreach (Row row in rows.Values) Destroy(row.rect.gameObject);
        rows.Clear();
        foreach (Row row in duoRows.Values) Destroy(row.rect.gameObject);
        duoRows.Clear();

        int i = 0;
        foreach (CharmId id in Charms.Equipped)
        {
            Charms.Def def = Charms.Get(id);
            rows[id] = MakeRow(TopY + i * RowH, $"{def.name} {Charms.Roman(Charms.Level(id))}", Charms.SlotName(def.slot), UiIcons.Get(def.icon));
            i++;
        }
        foreach (Charms.Duo duo in Charms.Duos)
        {
            if (!Charms.HasDuo(duo.id)) continue;
            duoRows[duo.id] = MakeRow(TopY + i * RowH, "◆ " + duo.name, duo.desc, null);
            i++;
        }
    }

    // 줄 하나: 왼쪽 가운데를 기준으로 커지도록 피벗을 둠
    Row MakeRow(float y, string title, string caption, Sprite icon)
    {
        var go = new GameObject("CharmRow", typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        var rect = (RectTransform)go.transform;
        UIKit.Place(rect, X, y, 340f, RowH - 4f);

        Image glow = UIKit.Image(go.transform, UIKit.SharedBrush, new Color(UIKit.Gold.r, UIKit.Gold.g, UIKit.Gold.b, 0f));
        glow.raycastTarget = false;
        UIKit.Place(glow.rectTransform, -16f, (RowH - 4f) * 0.5f, 340f, RowH + 6f);

        float textX = 0f;
        if (icon != null)
        {
            Image image = UIKit.Image(go.transform, icon, Color.white);
            image.raycastTarget = false;
            UIKit.Place(image.rectTransform, 0f, (RowH - 4f) * 0.5f, IconSize, IconSize);
            textX = IconSize + 10f;
        }
        Text name = UIKit.Text(go.transform, title, body, 22, icon != null ? NameColor : UIKit.Gold, TextAnchor.MiddleLeft);
        UIKit.Place(name.rectTransform, textX, (RowH - 4f) * 0.5f - 9f, 300f, 26f);
        Text cap = UIKit.Text(go.transform, caption, body, 14, new Color(UIKit.Gold.r, UIKit.Gold.g, UIKit.Gold.b, 0.8f), TextAnchor.MiddleLeft);
        UIKit.Place(cap.rectTransform, textX, (RowH - 4f) * 0.5f + 13f, 300f, 20f);

        return new Row { rect = rect, glow = glow, name = name };
    }
}
