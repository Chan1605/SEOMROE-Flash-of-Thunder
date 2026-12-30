using UnityEngine;
using UnityEngine.UI;

// 자유 연습장 규칙 (Training 씬, Tools/Setup/Training Scene이 배치)
//  스킬 전부 해금은 SkillTreeMenu.unlockAllAtStart(셋업이 켬)로 → 수련 패시브까지 적용
//  뇌기 항상 가득 · 맞으면 잠깐 뒤 체력 회복 · 쓰러지면 그 자리에서 부활 (구역이 없어 부활시켜 줄 곳이 없음) · 왼쪽 위 안내 문구
// [변경] 보스 1:1(BossDuel, F5): 싸우는 동안은 실전 규칙 (뇌기 · 궁극기 무한과 자동 회복을 끔)
public class TrainingMode : MonoBehaviour
{
    [SerializeField] Font font;
    [SerializeField] float healDelay = 1.5f; // 마지막 피격 뒤 이 시간이 지나면 체력 가득
    [SerializeField] float reviveDelay = 2f;
    [SerializeField] GameObject bossPrefab; // [변경] 보스 1:1용 (Swordsman_Boss)
    [SerializeField] GameObject swordsmanPrefab, chargerPrefab, guardianPrefab, elitePrefab; // [변경] 기술 강탈 도전용

    [SerializeField] GameObject archerPrefab, shadePrefab, shamanPrefab, lampPrefab; // 어둠 시제품용 (Tools/Setup/Dark Yard)

    public bool DuelRules { get; set; }

    PlayerThunder thunder;
    PlayerHealth health;
    PlayerSkill skill;
    PlayerUltimate ultimate;
    float lastHealth;
    float sinceHit;

    void Start()
    {
        thunder = FindAnyObjectByType<PlayerThunder>();
        health = FindAnyObjectByType<PlayerHealth>();
        skill = FindAnyObjectByType<PlayerSkill>();
        ultimate = FindAnyObjectByType<PlayerUltimate>();
        if (health != null)
        {
            lastHealth = health.Health;
            health.Died += OnDied;
        }
        BuildHint();
        if (bossPrefab != null) gameObject.AddComponent<BossDuel>().Init(this, bossPrefab, font); // [변경]
        if (HasArena) gameObject.AddComponent<StealArena>().Init(this, swordsmanPrefab, chargerPrefab, guardianPrefab, elitePrefab, font); // [변경] 기술 강탈 도전 (F7)
        if (HasDarkYard) gameObject.AddComponent<DarkYard>().Init(this, PrefabOf, lampPrefab, font); // 어둠 시제품 (F2)
    }

    void OnDestroy()
    {
        if (health != null) health.Died -= OnDied;
    }

    bool HasDarkYard => HasArena && archerPrefab != null && shadePrefab != null && shamanPrefab != null && lampPrefab != null;

    GameObject PrefabOf(char kind) => kind == 'c' ? chargerPrefab : kind == 'g' ? guardianPrefab : kind == 'w' ? elitePrefab
        : kind == 'a' ? archerPrefab : kind == 'n' ? shadePrefab : kind == 'm' ? shamanPrefab : swordsmanPrefab;

    bool HasArena => swordsmanPrefab != null && chargerPrefab != null && guardianPrefab != null && elitePrefab != null;

    void OnDied() => Invoke(nameof(Revive), reviveDelay);

    void Revive()
    {
        if (health == null) return;
        health.Revive();
        lastHealth = health.Health;
    }

    // F4: 산문 숲(탐색 지역)으로. 연습장의 전부 해금은 가져가지 않고 본편 진행으로 들어감 (타이틀에서 바로 왔으면 저장본을 불러옴)
    void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null || !kb.f4Key.wasPressedThisFrame || kb.altKey.isPressed || DuelRules || !HasForest || GamePause.IsPaused || SceneTransition.Busy) return;
        if (!RunState.HasProgress) SaveGame.Load();
        SceneTransition.Load(ForestMap.SceneName, true, null, true);
    }

    static bool HasForest => Application.CanStreamedLevelBeLoaded(ForestMap.SceneName);

    void LateUpdate()
    {
        if (DuelRules) return; // [변경] 보스 1:1 중엔 실전처럼
        // 발도 중엔 채우지 않음 → 표식 · 연쇄 연출이 평소처럼 보임
        if (thunder != null && (skill == null || !skill.IsActive) && thunder.Gauge < thunder.MaxGauge)
            thunder.Add(thunder.MaxGauge - thunder.Gauge);

        if (ultimate != null && !ultimate.Active && ultimate.Gauge < PlayerUltimate.MaxBars) ultimate.SetGauge(PlayerUltimate.MaxBars); // 궁극기도 항상 3칸

        if (health == null || health.IsDead) return;
        if (health.Health < lastHealth) sinceHit = 0f;
        lastHealth = health.Health;
        sinceHit += Time.deltaTime;
        if (sinceHit >= healDelay && health.Health < health.MaxHealth)
        {
            health.HealFull();
            lastHealth = health.Health;
        }
    }

    void BuildHint()
    {
        Canvas canvas = UIKit.CreateCanvas(transform, "TrainingHint", 20);
        string duel = bossPrefab != null ? "  ·  F5 보스 1:1" + (HasArena ? "  ·  F7 강적 사냥  ·  I 장비창" : "") : ""; // [변경]
        if (HasForest) duel += "  ·  F4 산문 숲";
        if (HasDarkYard) duel += "  ·  F2 불 꺼진 마당";
        Text t = UIKit.Text(canvas.transform, "연습장  ·  스킬 전부 해금  ·  뇌기 · 궁극기 무한" + duel + "  ·  ESC → QUIT GAME → Main Menu",
            font, 20, new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleLeft);
        UIKit.Place(t.rectTransform, 40f, 40f, 1400f, 30f);
        t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1.5f, -1.5f);
    }
}
