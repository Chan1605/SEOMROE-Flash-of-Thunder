using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 부적 고르기 화면: 구역을 깨면 3개 중 1개 (수련장 · 연습장 · 보스 처치 제외). 연습장은 F8
// 게임을 멈추고 HUD를 숨김, 1 · 2 · 3 키 또는 클릭
public class CharmPicker : MonoBehaviour
{
    const float CardW = 420f, CardH = 500f, CardGap = 50f, CardY = 600f;
    static readonly Color Panel = new Color(0.07f, 0.09f, 0.12f, 0.96f);
    static readonly Color Muted = new Color(0.62f, 0.67f, 0.74f);
    static readonly Color Swap = new Color(1f, 0.62f, 0.3f);

    public static bool IsOpen => current != null && current.shown;
    static CharmPicker current;
    static float bossKilledAt = -99f;

    List<Charms.Def> choices;
    Canvas canvas;
    readonly List<Image> borders = new List<Image>();
    bool shown, picked;

    // ===== 열리는 조건 =====
    // AfterSceneLoad: ZoneArena · EnemySwordsman이 SubsystemRegistration에서 이벤트를 비운 뒤에 구독
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        current = null;
        bossKilledAt = -99f;
        ZoneArena.AnyCleared -= OnZoneCleared;
        ZoneArena.AnyCleared += OnZoneCleared;
        EnemySwordsman.AnyKilled -= OnKilled;
        EnemySwordsman.AnyKilled += OnKilled;
    }

    static void OnKilled(EnemySwordsman enemy)
    {
        if (enemy != null && enemy.IsBoss) bossKilledAt = Time.unscaledTime;
    }

    static void OnZoneCleared(ZoneArena arena)
    {
        if (FindAnyObjectByType<TrainingMode>() != null || TutorialDirector.Instance != null) return;
        if (Time.unscaledTime - bossKilledAt < 10f) return; // 보스 처치 뒤엔 결과 화면
        Offer(1.2f);
    }

    public static void Offer(float delay = 0f)
    {
        if (current != null) return;
        List<Charms.Def> roll = Charms.Roll(3);
        if (roll.Count == 0) return; // 전부 끼고 있음
        current = new GameObject("CharmPicker").AddComponent<CharmPicker>();
        current.choices = roll;
        current.StartCoroutine(current.OpenWhenReady(delay));
    }

    IEnumerator OpenWhenReady(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        // 다른 메뉴 · 연출 · 결과 화면 · 씬 이동이 끝날 때까지 기다림
        while (GamePause.IsPaused || ResultScreen.IsShowing || PlayerUltimate.AnyActive || SceneTransition.Busy) yield return null;
        Build();
        shown = true;
        GamePause.Set(true);
        MenuOverlay.Show(this, canvas);
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }

    void Update()
    {
        if (!shown || picked || Keyboard.current == null) return;
        if (Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame) Pick(0);
        else if (Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame) Pick(1);
        else if (Keyboard.current.digit3Key.wasPressedThisFrame || Keyboard.current.numpad3Key.wasPressedThisFrame) Pick(2);
    }

    void LateUpdate()
    {
        if (!shown || picked) return;
        // 설정 창을 열었다 닫아도 고르기 전엔 다시 멈춤
        if (!GamePause.IsPaused && !SettingsMenuOpen()) GamePause.Set(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // 마우스를 올린 카드 테두리를 밝게
        for (int i = 0; i < borders.Count; i++)
        {
            bool hover = RectTransformUtility.RectangleContainsScreenPoint(borders[i].rectTransform, Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero);
            Color target = hover ? UIKit.Gold : new Color(UIKit.Gold.r, UIKit.Gold.g, UIKit.Gold.b, 0.35f);
            borders[i].color = Color.Lerp(borders[i].color, target, Time.unscaledDeltaTime * 14f);
        }
    }

    static bool SettingsMenuOpen()
    {
        SettingsMenu settings = FindAnyObjectByType<SettingsMenu>();
        return settings != null && settings.IsOpen;
    }

    void Pick(int index)
    {
        if (picked || index < 0 || index >= choices.Count) return;
        if (SettingsMenuOpen() || SceneTransition.Busy) return; // [변경] 위에 설정 창이 열려 있거나 씬을 떠나는 중엔 고르지 않음 (설정 창이 뜬 채 게임이 풀리던 문제)
        picked = true;
        Charms.Equip(choices[index].id);
        StartCoroutine(Close());
    }

    IEnumerator Close()
    {
        yield return null; // 클릭이 같은 프레임에 공격으로 들어가지 않게 한 프레임 뒤
        MenuOverlay.Hide(this);
        GamePause.Set(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        Destroy(gameObject);
    }

    // ===== 화면 =====
    void Build()
    {
        UIKit.EnsureEventSystem();
        SettingsMenu settings = FindAnyObjectByType<SettingsMenu>(FindObjectsInactive.Include);
        Font body = settings != null ? settings.BodyFont : null;
        Font display = UIKit.DisplayFont(body);

        canvas = UIKit.CreateCanvas(transform, "CharmPickerCanvas", 120);
        Transform root = canvas.transform;

        Image dim = UIKit.Image(root, null, new Color(0f, 0f, 0f, 0.74f));
        UIKit.Stretch(dim.rectTransform);

        Text title = UIKit.Text(root, "TALISMAN", display, 54, UIKit.Gold, TextAnchor.MiddleCenter);
        UIKit.Place(title.rectTransform, 0f, 200f, 1920f, 70f);
        UIKit.Ornament(root, 860f, 248f, 200f, UIKit.Gold);
        Text sub = UIKit.Text(root, "부적 하나를 골라 몸에 새긴다", body, 24, Muted, TextAnchor.MiddleCenter);
        UIKit.Place(sub.rectTransform, 0f, 285f, 1920f, 40f);

        float startX = (1920f - (CardW * 3f + CardGap * 2f)) * 0.5f;
        for (int i = 0; i < choices.Count; i++) BuildCard(root, i, startX + i * (CardW + CardGap), body);

        Text hint = UIKit.Text(root, "1 · 2 · 3  또는 클릭", body, 20, Muted, TextAnchor.MiddleCenter);
        UIKit.Place(hint.rectTransform, 0f, 905f, 1920f, 30f);
    }

    void BuildCard(Transform root, int index, float x, Font body)
    {
        Charms.Def def = choices[index];

        Image bg = UIKit.Image(root, UIKit.RoundRect(64, 64, 14f, 0f), Panel);
        UIKit.Place(bg.rectTransform, x, CardY, CardW, CardH);
        Transform card = bg.transform;

        Image border = UIKit.Image(card, UIKit.RoundRect(64, 64, 14f, 3f), new Color(UIKit.Gold.r, UIKit.Gold.g, UIKit.Gold.b, 0.35f));
        border.raycastTarget = false;
        UIKit.Stretch(border.rectTransform);
        borders.Add(border);

        Button button = bg.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        int captured = index;
        button.onClick.AddListener(() => Pick(captured));

        Text key = UIKit.Text(card, (index + 1).ToString(), body, 22, Muted, TextAnchor.MiddleLeft);
        UIKit.Place(key.rectTransform, 22f, 30f, 40f, 30f);

        Text slot = UIKit.Text(card, Charms.SlotName(def.slot), body, 20, UIKit.Gold, TextAnchor.MiddleCenter);
        UIKit.Place(slot.rectTransform, 0f, 48f, CardW, 30f);

        Sprite iconSprite = UiIcons.Get(def.icon);
        if (iconSprite != null)
        {
            Image icon = UIKit.Image(card, iconSprite, Color.white);
            icon.raycastTarget = false;
            UIKit.Place(icon.rectTransform, (CardW - 140f) * 0.5f, 160f, 140f, 140f);
        }

        Text name = UIKit.Text(card, def.name, body, 36, Color.white, TextAnchor.MiddleCenter);
        UIKit.Place(name.rectTransform, 0f, 278f, CardW, 50f);

        Text desc = UIKit.Text(card, def.desc, body, 21, Muted, TextAnchor.UpperCenter);
        desc.horizontalOverflow = HorizontalWrapMode.Wrap;
        desc.lineSpacing = 1.15f;
        UIKit.Place(desc.rectTransform, 28f, 372f, CardW - 56f, 110f);

        // 아래 줄: 두 부적 조합 > 같은 칸 교체 > 빈 칸
        string foot; Color footColor;
        CharmId other = def.id == CharmId.ParryBolt ? CharmId.ChainSpread : def.id == CharmId.ChainSpread ? CharmId.ParryBolt : CharmId.None;
        CharmId existing = Charms.InSlot(def.slot);
        if (other != CharmId.None && Charms.Has(other)) { foot = "◆ " + Charms.DuoParrySpreadName + " 발동"; footColor = UIKit.Gold; }
        else if (existing != CharmId.None) { foot = "교체 · " + Charms.Get(existing).name; footColor = Swap; }
        else { foot = "빈 칸에 새김"; footColor = Muted; }
        Text footText = UIKit.Text(card, foot, body, 19, footColor, TextAnchor.MiddleCenter);
        UIKit.Place(footText.rectTransform, 0f, 462f, CardW, 30f);
    }
}
