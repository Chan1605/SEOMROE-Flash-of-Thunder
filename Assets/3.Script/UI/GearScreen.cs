using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// 장비창 (연습장 I, GearHud가 엶). 게임을 멈추고 왼쪽에 지금 모습, 가운데에 칸별 장비, 오른쪽에 설명
//  클릭 = 바로 갈아입음 · 낀 것을 다시 누르면 벗음 · 왼쪽을 끌면 돌려 봄 · I / ESC 닫기
//  아직 없는 장비는 그림자와 얻는 곳만 보여 줌 → 무엇을 노릴지 정할 수 있게
public class GearScreen : MonoBehaviour
{
    const float ViewX = 70f, ViewW = 440f, ViewH = 800f, MidY = 570f;
    const float GridX = 560f, CellMax = 176f, CellH = 164f, CellGap = 14f, RowTop = 200f, RowStep = 204f;
    const float InfoX = 1370f, InfoW = 480f, InfoGap = 30f;
    static float CellW = CellMax; // 한 칸 폭: 가장 많은 줄이 설명 창에 닿지 않게 좁힘 (FitCells)
    const int PreviewLayer = 31; // 이름 없는 레이어: 창이 열린 동안 플레이어만 비추려고 잠시 씀
    static readonly Color Panel = new Color(0.07f, 0.09f, 0.12f, 0.96f);
    static readonly Color PanelDim = new Color(0.05f, 0.06f, 0.08f, 0.8f);
    static readonly Color Muted = new Color(0.62f, 0.67f, 0.74f);

    static GearScreen current;
    public static bool IsOpen => current != null;

    class Cell
    {
        public Gear.Def def;
        public RectTransform rect;
        public Image border, icon;
        public Text name, tag, level;
    }

    readonly List<Cell> cells = new List<Cell>();
    readonly List<(GameObject go, int layer)> layers = new List<(GameObject, int)>();
    Canvas canvas;
    Font font;
    Transform player;
    PlayerStats stats;
    PlayerHealth health;
    Camera view;
    RenderTexture target;
    RectTransform viewRect;
    Text infoName, infoSlot, infoStats, infoText, infoFoot, totals, reset;
    float angle = 25f;
    int openedFrame;
    bool closing, dragging;
    float resetUntil;
    Cell hovered;

    public static void Open(Font body, Transform who)
    {
        if (current != null) return;
        current = new GameObject("GearScreen").AddComponent<GearScreen>();
        current.font = body;
        current.player = who;
        current.openedFrame = Time.frameCount;
        current.Build();
        GamePause.Set(true);
        MenuOverlay.Show(current, current.canvas);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => current = null;

    void OnDestroy()
    {
        foreach ((GameObject go, int layer) in layers)
            if (go != null) go.layer = layer;
        if (view != null) view.targetTexture = null;
        if (target != null) target.Release();
        Destroy(target);
        if (current == this) current = null;
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (closing || kb == null || Time.frameCount <= openedFrame) return;
        if (kb.iKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) StartCoroutine(Close());
    }

    IEnumerator Close()
    {
        closing = true;
        yield return null; // 같은 클릭이 공격으로, 같은 ESC가 설정 창으로 이어지지 않게 한 프레임 뒤
        MenuOverlay.Hide(this);
        GamePause.Set(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Destroy(gameObject);
    }

    void LateUpdate()
    {
        if (closing) return;
        Time.timeScale = 0f; // 멈춘 사이 다른 연출이 되돌려도 다시 멈춤
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Mouse mouse = Mouse.current;
        Vector2 at = mouse != null ? mouse.position.ReadValue() : new Vector2(-1f, -1f);
        if (mouse != null)
        {
            if (mouse.leftButton.wasPressedThisFrame) dragging = RectTransformUtility.RectangleContainsScreenPoint(viewRect, at);
            if (!mouse.leftButton.isPressed) dragging = false;
            if (dragging) angle += mouse.delta.ReadValue().x * 0.4f;
        }
        PlaceCamera();

        Cell over = null;
        foreach (Cell c in cells)
            if (RectTransformUtility.RectangleContainsScreenPoint(c.rect, at)) over = c;
        if (over != null && over != hovered)
        {
            hovered = over;
            Gear.MarkSeen(over.def.id);
            Refresh();
        }
        foreach (Cell c in cells)
        {
            Color to = c.def.color;
            to.a = !Gear.Owns(c.def.id) ? 0.12f : Gear.IsWorn(c.def.id) ? 1f : c == over ? 0.75f : 0.28f;
            c.border.color = Color.Lerp(c.border.color, to, Time.unscaledDeltaTime * 16f);
        }
        if (resetUntil > 0f && Time.unscaledTime > resetUntil)
        {
            resetUntil = 0f;
            reset.text = ResetLabel;
        }
    }

    public void Click(GearId id)
    {
        if (closing || !Gear.Owns(id)) return;
        Gear.Def d = Gear.Get(id);
        bool off = Gear.IsWorn(id);
        if (off) Gear.TakeOff(d.slot);
        else Gear.Wear(id);
        Sfx.Ui("equip", off ? 0.4f : 0.6f, off ? 0.82f : 1f);
        Tag(); // 새로 켜진 부위도 비추게
        Refresh();
    }

    const string ResetLabel = "모은 장비 비우기 (시험용)";

    // 실수로 지우지 않게 두 번 눌러야 비움
    void ClickReset()
    {
        if (closing) return;
        if (resetUntil <= 0f)
        {
            resetUntil = Time.unscaledTime + 3f;
            reset.text = "한 번 더 누르면 모두 비웁니다";
            return;
        }
        resetUntil = 0f;
        reset.text = ResetLabel;
        Gear.Clear();
        Refresh();
    }

    // ===== 지금 모습 =====
    // 레이어만 바꾸고 원래 카메라는 모든 레이어를 그리므로 뒤 화면은 그대로
    void Tag()
    {
        foreach (Renderer r in player.GetComponentsInChildren<Renderer>(false))
        {
            if (r.gameObject.layer == PreviewLayer || !(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
            layers.Add((r.gameObject, r.gameObject.layer));
            r.gameObject.layer = PreviewLayer;
        }
    }

    void BuildView(Transform root)
    {
        target = new RenderTexture((int)ViewW * 2, (int)ViewH * 2, 24) { name = "GearView", antiAliasing = 4 };
        view = new GameObject("GearCamera").AddComponent<Camera>();
        view.transform.SetParent(transform, false);
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = new Color(0.035f, 0.045f, 0.065f, 1f);
        view.cullingMask = 1 << PreviewLayer;
        view.fieldOfView = 26f;
        view.nearClipPlane = 0.1f;
        view.farClipPlane = 20f;
        view.targetTexture = target;
        view.GetUniversalAdditionalCameraData().renderPostProcessing = false;

        // 밤이거나 그늘이어도 옷 색이 보이게 앞쪽 · 뒤쪽 빛 하나씩
        AddLight(new Vector3(0.9f, 0.9f, -0.9f), new Color(1f, 0.95f, 0.88f), 5f);
        AddLight(new Vector3(-1.1f, 1.1f, 6.4f), new Color(0.6f, 0.75f, 1f), 7f);

        var go = new GameObject("View", typeof(RectTransform));
        go.transform.SetParent(root, false);
        RawImage image = go.AddComponent<RawImage>();
        image.texture = target;
        image.raycastTarget = false;
        viewRect = image.rectTransform;
        UIKit.Place(viewRect, ViewX, MidY, ViewW, ViewH);
        Tag();
        PlaceCamera();
    }

    void AddLight(Vector3 local, Color color, float intensity)
    {
        Light light = new GameObject("Light").AddComponent<Light>();
        light.transform.SetParent(view.transform, false);
        light.transform.localPosition = local;
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = 8f;
        light.shadows = LightShadows.None;
    }

    void PlaceCamera()
    {
        Vector3 dir = Quaternion.Euler(0f, angle, 0f) * player.forward;
        Vector3 center = player.position + Vector3.up * 0.88f;
        view.transform.SetPositionAndRotation(center + dir * 5.4f + Vector3.up * 0.3f, Quaternion.LookRotation(-dir * 5.4f - Vector3.up * 0.3f, Vector3.up));
    }

    // 장비가 늘어도 설명 창과 겹치지 않게
    static void FitCells()
    {
        int most = 1;
        for (int s = 0; s < Gear.SlotCount; s++) most = Mathf.Max(most, System.Array.FindAll(Gear.All, d => d.slot == (GearSlot)s).Length);
        CellW = Mathf.Min(CellMax, (InfoX - InfoGap - GridX - (most - 1) * CellGap) / most);
    }

    // ===== 화면 =====
    void Build()
    {
        FitCells();
        UIKit.EnsureEventSystem();
        stats = player.GetComponent<PlayerStats>();
        health = player.GetComponent<PlayerHealth>();
        canvas = UIKit.CreateCanvas(transform, "GearScreenCanvas", 120);
        Transform root = canvas.transform;
        UIKit.Stretch(UIKit.Image(root, null, new Color(0f, 0f, 0f, 0.93f)).rectTransform);

        Label(root, "장비", 46, UIKit.Gold, ViewX, 95f, 300f, 60f, TextAnchor.MiddleLeft);
        Label(root, "클릭  장착 · 해제      왼쪽 끌기  돌려 보기      I · ESC  닫기", 20, Muted, GridX, 98f, 900f, 30f, TextAnchor.MiddleLeft);
        BuildView(root);

        for (int s = 0; s < Gear.SlotCount; s++)
        {
            var slot = (GearSlot)s;
            float y = RowTop + s * RowStep;
            Label(root, Gear.SlotName(slot), 22, UIKit.Gold, GridX, y - 24f, 300f, 28f, TextAnchor.MiddleLeft);
            int column = 0;
            foreach (Gear.Def d in Gear.All)
                if (d.slot == slot) BuildCell(root, d, GridX + column++ * (CellW + CellGap), y + 78f);
        }

        Image info = UIKit.Image(root, UIKit.RoundRect(64, 64, 14f, 0f), Panel);
        UIKit.Place(info.rectTransform, InfoX, 440f, InfoW, 540f);
        Transform box = info.transform;
        infoSlot = Label(box, "", 20, Muted, 30f, 42f, 300f, 28f, TextAnchor.MiddleLeft);
        infoName = Label(box, "", 42, Color.white, 30f, 92f, InfoW - 60f, 54f, TextAnchor.MiddleLeft);
        infoStats = Label(box, "", 22, UIKit.Gold, 30f, 148f, InfoW - 60f, 32f, TextAnchor.MiddleLeft);
        infoText = Label(box, "", 22, Color.white, 30f, 318f, InfoW - 60f, 280f, TextAnchor.UpperLeft);
        infoText.horizontalOverflow = HorizontalWrapMode.Wrap;
        infoText.lineSpacing = 1.1f;
        infoFoot = Label(box, "", 20, Muted, 30f, 490f, InfoW - 60f, 60f, TextAnchor.MiddleLeft);

        Image sum = UIKit.Image(root, UIKit.RoundRect(64, 64, 14f, 0f), PanelDim);
        UIKit.Place(sum.rectTransform, InfoX, 815f, InfoW, 170f);
        totals = Label(sum.transform, "", 23, Color.white, 30f, 85f, InfoW - 60f, 140f, TextAnchor.MiddleLeft);
        totals.lineSpacing = 1.35f;

        reset = Label(root, ResetLabel, 18, Muted, InfoX, 945f, InfoW, 30f, TextAnchor.MiddleRight);
        UIKit.TextButton(reset, new Color(Muted.r, Muted.g, Muted.b, 0.6f), UIKit.Gold, ClickReset);
        reset.gameObject.SetActive(FindAnyObjectByType<TrainingMode>() != null); // 연습장에서만 (본편 진행은 지우지 않게)

        // 처음엔 새로 얻은 것, 없으면 낀 검, 그것도 없으면 첫 칸
        hovered = cells.Find(c => Gear.IsNew(c.def.id)) ?? cells.Find(c => Gear.IsWorn(c.def.id)) ?? cells[0];
        Refresh();
    }

    void BuildCell(Transform root, Gear.Def d, float x, float centerY)
    {
        var cell = new Cell { def = d };
        Image back = UIKit.Image(root, UIKit.RoundRect(64, 64, 12f, 0f), Panel);
        cell.rect = back.rectTransform;
        UIKit.Place(cell.rect, x, centerY, CellW, CellH);
        cell.border = UIKit.Image(back.transform, UIKit.RoundRect(64, 64, 12f, 3f), Color.clear);
        cell.border.raycastTarget = false;
        UIKit.Stretch(cell.border.rectTransform);
        cell.icon = UIKit.Image(back.transform, GearIcons.Get(d.slot), Color.white);
        cell.icon.raycastTarget = false;
        float icon = Mathf.Min(88f, CellW - 24f);
        UIKit.Place(cell.icon.rectTransform, (CellW - icon) * 0.5f, 70f, icon, icon);
        cell.name = Label(back.transform, "", 21, Color.white, 5f, 136f, CellW - 10f, 30f, TextAnchor.MiddleCenter);
        cell.name.horizontalOverflow = HorizontalWrapMode.Wrap; // 긴 이름은 칸에 맞게 작게
        cell.name.verticalOverflow = VerticalWrapMode.Truncate;
        cell.name.resizeTextForBestFit = true;
        cell.name.resizeTextMinSize = 12;
        cell.name.resizeTextMaxSize = 21;
        cell.level = Label(back.transform, "", 17, Color.white, 12f, 18f, 60f, 24f, TextAnchor.MiddleLeft);
        cell.tag = Label(back.transform, "", 17, UIKit.Gold, 0f, 18f, CellW - 12f, 24f, TextAnchor.MiddleRight);

        Button button = back.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => Click(d.id));
        cells.Add(cell);
    }

    void Refresh()
    {
        foreach (Cell c in cells)
        {
            bool owned = Gear.Owns(c.def.id);
            c.icon.color = owned ? c.def.color : new Color(0.2f, 0.23f, 0.28f, 0.9f);
            c.name.text = owned ? c.def.name : "?";
            c.name.color = owned ? Color.white : Muted;
            c.tag.text = Gear.IsWorn(c.def.id) ? "장착" : Gear.IsNew(c.def.id) ? "새 장비" : "";
            int level = owned ? Gear.Level(c.def.id) : 0;
            c.level.text = level == 0 ? "" : level == 1 ? "<color=#ffd98a>◆</color>" : "<color=#8fd8ff>◆◆</color>";
        }

        Gear.Def d = hovered.def;
        bool have = Gear.Owns(d.id);
        infoSlot.text = Gear.SlotName(d.slot);
        infoName.text = have ? d.name : "아직 얻지 못함";
        infoName.color = have ? d.color : Muted;
        infoStats.text = have ? Gear.Stats(d) : "";
        infoText.text = have ? Gear.FullText(d) : $"얻는 곳   {d.source}";
        infoText.color = have ? Color.white : Muted;
        infoFoot.text = !have ? "" : Gear.IsWorn(d.id) ? "장착 중  ·  클릭하면 벗는다" : "클릭하면 장착";

        totals.text = $"공격력 {stats.AttackPower * 100f:0}%      체력 {health.MaxHealth:0}\n치명타 {stats.CritChance * 100f:0}%      치명 피해 {stats.CritDamage * 100f:0}%\n모은 장비 {Gear.OwnedCount} / {Gear.All.Length}";
    }

    Text Label(Transform parent, string text, int size, Color color, float x, float y, float w, float h, TextAnchor anchor)
    {
        Text t = UIKit.Text(parent, text, font, size, color, anchor);
        t.raycastTarget = false;
        UIKit.Place(t.rectTransform, x, y, w, h);
        return t;
    }
}
