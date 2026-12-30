using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 기술 강화 고르기 화면: 시련에서만. 연습장은 F8. 탐색 지역은 비급을 얻어 화톳불에서 직접 고름 (Arts)
// 익힌 기술의 강화(ArtUpgrades) 가운데 든 기술의 것이 먼저 나오고, 들지 않은 기술의 카드를 고르면 그 기술로 바꿔 듦
// [변경] 구역 평가(ZoneGrade)를 위에 보여 주고, 잘 싸웠으면 카드가 늘거나 '특상'(처음부터 Ⅱ)이 섞임
// [변경] 시련은 TrialEvery웨이브마다. 고르기 싫으면 0 = 체력 회복
// 게임을 멈추고 HUD를 숨김, 1 · 2 · 3 (· 4) 키 또는 클릭
public class ArtPicker : MonoBehaviour
{
    const float CardW = 420f, CardH = 500f, CardGap = 40f, CardY = 600f;
    const int TrialEvery = 3;
    const float SkipHeal = 0.3f;
    static readonly Color Panel = new Color(0.07f, 0.09f, 0.12f, 0.96f);
    static readonly Color Muted = new Color(0.62f, 0.67f, 0.74f);
    static readonly Color Swap = new Color(1f, 0.62f, 0.3f);
    static readonly Color Up = new Color(0.55f, 0.85f, 1f);

    public static bool IsOpen => current != null && current.shown;
    public static bool Pending => current != null; // [변경] 열리기를 기다리는 중 포함 → 시련이 다음 웨이브를 미룸
    static ArtPicker current;
    static float bossKilledAt = -99f;

    List<ArtUpgrades.Choice> choices = new List<ArtUpgrades.Choice>();
    ZoneGrade.Result? grade;
    PlayerHealth health;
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
        ZoneArena.AnyWaveCleared -= OnWaveCleared;
        ZoneArena.AnyWaveCleared += OnWaveCleared;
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
        if (arena.Endless) { Offer(1.2f); return; }
        Arts.AddScrolls(1);
        PlayerHealth who = FindAnyObjectByType<PlayerHealth>();
        if (who != null) DamageEvents.RaiseLabel(who.transform.position + Vector3.up * 2.6f, "기술 비급 +1", UIKit.Gold);
    }

    // [변경] 시련: 3 · 6 · 9 … 웨이브를 넘길 때마다
    static void OnWaveCleared(ZoneArena arena, Vector3 position, bool final)
    {
        if (arena.Endless && arena.CurrentWave > 0 && arena.CurrentWave % TrialEvery == 0) Offer(1.2f);
    }

    // 지금 웨이브(1부터)를 포함해 강화까지 남은 웨이브 수 (HUD)
    public static int TrialWavesLeft(int wave) => TrialEvery - (Mathf.Max(1, wave) - 1) % TrialEvery;

    public static void Offer(float delay = 0f)
    {
        if (current != null) return;
        current = new GameObject("ArtPicker").AddComponent<ArtPicker>();
        current.StartCoroutine(current.OpenWhenReady(delay));
    }

    IEnumerator OpenWhenReady(float delay)
    {
        health = FindAnyObjectByType<PlayerHealth>();
        yield return new WaitForSecondsRealtime(delay);
        // 다른 메뉴 · 연출 · 결과 화면 · 씬 이동이 끝날 때까지 기다림
        while (GamePause.IsPaused || ResultScreen.IsShowing || PlayerUltimate.AnyActive || SceneTransition.Busy) yield return null;
        if (health != null && health.IsDead) // [변경] 마지막 적과 같이 쓰러졌으면 보상 없음
        {
            Destroy(gameObject);
            yield break;
        }
        grade = FindAnyObjectByType<TrainingMode>() == null ? ZoneGrade.Take() : null;
        bool any = Arts.Count == 0 || FindAnyObjectByType<TrainingMode>() != null;
        choices = ArtUpgrades.Roll(grade?.Cards ?? 3, grade?.Special ?? false, PlayerSteal.Holds, a => any || Arts.Learned(a));
        if (choices.Count == 0) // 모두 끝까지 자랐으면 고를 것이 없음 → 회복만
        {
            if (health != null) health.Heal(health.MaxHealth * SkipHeal);
            Destroy(gameObject);
            yield break;
        }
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
        Keyboard kb = Keyboard.current;
        if (!shown || picked || kb == null) return;
        if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Pick(0);
        else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Pick(1);
        else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Pick(2);
        else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) Pick(3);
        else if (kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame) Skip();
    }

    void LateUpdate()
    {
        if (!shown || picked) return;
        // 설정 창을 열었다 닫아도 고르기 전엔 다시 멈춤
        if (!GamePause.IsPaused && !SettingsMenuOpen()) GamePause.Set(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // 마우스를 올린 카드 테두리를 밝게 (특상은 평소에도 밝음)
        for (int i = 0; i < borders.Count; i++)
        {
            bool hover = RectTransformUtility.RectangleContainsScreenPoint(borders[i].rectTransform, Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero);
            Color target = hover ? UIKit.Gold : BorderColor(choices[i]);
            borders[i].color = Color.Lerp(borders[i].color, target, Time.unscaledDeltaTime * 14f);
        }
    }

    static Color BorderColor(ArtUpgrades.Choice c) => new Color(UIKit.Gold.r, UIKit.Gold.g, UIKit.Gold.b, c.special ? 0.8f : 0.35f);

    static bool SettingsMenuOpen()
    {
        SettingsMenu settings = FindAnyObjectByType<SettingsMenu>();
        return settings != null && settings.IsOpen;
    }

    bool CanAct => shown && !picked && !SettingsMenuOpen() && !SceneTransition.Busy; // 위에 설정 창이 열려 있거나 씬을 떠나는 중엔 고르지 않음 (설정 창이 뜬 채 게임이 풀리던 문제)

    void Pick(int index)
    {
        if (!CanAct || index < 0 || index >= choices.Count) return;
        picked = true;
        ArtUpgrades.Set(choices[index].def.id, choices[index].level);
        PlayerSteal.Grown(choices[index].def.art);
        Sfx.Ui("upgrade", 0.7f);
        StartCoroutine(Close());
    }

    // [변경] 강화 대신 체력 회복
    void Skip()
    {
        if (!CanAct) return;
        picked = true;
        if (health != null) health.Heal(health.MaxHealth * SkipHeal);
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

        canvas = UIKit.CreateCanvas(transform, "ArtPickerCanvas", 120); // 다른 화면 위
        Transform root = canvas.transform;

        Image dim = UIKit.Image(root, null, new Color(0f, 0f, 0f, 0.84f));
        UIKit.Stretch(dim.rectTransform);

        if (grade.HasValue) BuildGrade(root, grade.Value, body, display);

        Text title = UIKit.Text(root, "STOLEN ARTS", display, 54, UIKit.Gold, TextAnchor.MiddleCenter);
        UIKit.Place(title.rectTransform, 0f, 200f, 1920f, 70f);
        UIKit.Ornament(root, 860f, 248f, 200f, UIKit.Gold);
        Text sub = UIKit.Text(root, "기술 하나를 키운다  ·  시련이 끝날 때까지 이어진다", body, 24, Muted, TextAnchor.MiddleCenter);
        UIKit.Place(sub.rectTransform, 0f, 285f, 1920f, 40f);

        int n = choices.Count;
        float startX = (1920f - (CardW * n + CardGap * (n - 1))) * 0.5f;
        for (int i = 0; i < n; i++) BuildCard(root, i, startX + i * (CardW + CardGap), body);

        Text hint = UIKit.Text(root, n >= 4 ? "1 · 2 · 3 · 4  또는 클릭" : "1 · 2 · 3  또는 클릭", body, 20, Muted, TextAnchor.MiddleCenter);
        UIKit.Place(hint.rectTransform, 0f, 890f, 1920f, 30f);

        Text skip = UIKit.Text(root, $"0   고르지 않고 체력 {SkipHeal * 100f:0}% 회복", body, 22, Color.white, TextAnchor.MiddleCenter);
        UIKit.Place(skip.rectTransform, 760f, 940f, 400f, 40f);
        UIKit.TextButton(skip, Muted, UIKit.Gold, Skip);
    }

    // [변경] 맨 위: 구역 평가. 무엇을 잘하면 좋아지는지도 한 줄로
    static void BuildGrade(Transform root, ZoneGrade.Result g, Font body, Font display)
    {
        Color color = g.rank == "S" ? UIKit.Gold : g.rank == "A" ? Up : Muted;
        Text rank = UIKit.Text(root, g.rank, display, 84, color, TextAnchor.MiddleRight);
        UIKit.Place(rank.rectTransform, 560f, 95f, 200f, 100f);

        string line = $"피격 {g.hits}   ·   받아치기 {g.techs}   ·   {RunRecord.FormatTime(g.time)}" + (g.deaths > 0 ? $"   ·   재도전 {g.deaths}" : "");
        Text stats = UIKit.Text(root, line, body, 24, Color.white, TextAnchor.MiddleLeft);
        UIKit.Place(stats.rectTransform, 800f, 78f, 700f, 34f);

        string reward = g.rank == "S" ? "완벽한 싸움 — 선택지 4장 · 특상 강화 1장"
            : g.rank == "A" ? "훌륭한 싸움 — 특상 강화 1장"
            : "덜 맞고 더 받아치면 특상 강화가 나온다";
        Text note = UIKit.Text(root, reward, body, 20, color, TextAnchor.MiddleLeft);
        UIKit.Place(note.rectTransform, 800f, 114f, 700f, 30f);
    }

    void BuildCard(Transform root, int index, float x, Font body)
    {
        ArtUpgrades.Choice choice = choices[index];
        ArtUpgrades.Def def = choice.def;
        int before = ArtUpgrades.Level(def.id);
        bool mine = PlayerSteal.Holds(def.art);

        Image bg = UIKit.Image(root, UIKit.RoundRect(64, 64, 14f, 0f), Panel);
        UIKit.Place(bg.rectTransform, x, CardY, CardW, CardH);
        Transform card = bg.transform;

        Image border = UIKit.Image(card, UIKit.RoundRect(64, 64, 14f, 3f), BorderColor(choice));
        border.raycastTarget = false;
        UIKit.Stretch(border.rectTransform);
        borders.Add(border);

        Button button = bg.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        int captured = index;
        button.onClick.AddListener(() => Pick(captured));

        Text key = UIKit.Text(card, (index + 1).ToString(), body, 22, Muted, TextAnchor.MiddleLeft);
        UIKit.Place(key.rectTransform, 22f, 30f, 40f, 30f);

        Text slot = UIKit.Text(card, PlayerSteal.Name(def.art), body, 20, mine ? UIKit.Gold : Swap, TextAnchor.MiddleCenter);
        UIKit.Place(slot.rectTransform, 0f, 48f, CardW, 30f);

        if (choice.special)
        {
            Text mark = UIKit.Text(card, "특상", body, 20, UIKit.Gold, TextAnchor.MiddleRight);
            UIKit.Place(mark.rectTransform, CardW - 142f, 30f, 120f, 30f);
        }

        Image icon = UIKit.Image(card, StealIcons.Get(def.id), Color.white);
        icon.raycastTarget = false;
        UIKit.Place(icon.rectTransform, (CardW - 130f) * 0.5f, 145f, 130f, 130f);

        Text name = UIKit.Text(card, $"{def.name} {Charms.Roman(choice.level)}", body, 36, Color.white, TextAnchor.MiddleCenter);
        UIKit.Place(name.rectTransform, 0f, 255f, CardW, 50f);

        Text desc = UIKit.Text(card, def.desc[choice.level - 1], body, 21, Muted, TextAnchor.UpperCenter);
        desc.horizontalOverflow = HorizontalWrapMode.Wrap;
        desc.lineSpacing = 1.15f;
        UIKit.Place(desc.rectTransform, 20f, 345f, CardW - 40f, 110f);

        // 아래: 단계가 오르는 모양 + 지금 든 기술인지
        string foot; Color footColor;
        if (before > 0) { foot = $"강화  {Charms.Roman(before)} → {Charms.Roman(choice.level)}"; footColor = Up; }
        else if (mine) { foot = "지금 든 기술에 더함"; footColor = Up; }
        else { foot = ""; footColor = Muted; }
        if (!mine) { foot = "E의 기술을 이 기술로 바꿔 듦"; footColor = Swap; }
        Text footText = UIKit.Text(card, foot, body, 19, footColor, TextAnchor.MiddleCenter);
        UIKit.Place(footText.rectTransform, 0f, 472f, CardW, 30f);
    }
}
