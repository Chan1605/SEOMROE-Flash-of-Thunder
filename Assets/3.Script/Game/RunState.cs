using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 씬을 넘어갈 때 이어받는 진행 상태 (한 판 동안만, 저장 파일 없음)
//  - 스킬트리: 남은 포인트 · 해금 목록 → SkillTreeMenu.Awake가 초기화 대신 복원, 수련 패시브는 Start에서 다시 적용
//  - 레벨 · 경험치 · 추가 스탯 → 새 씬이 로드되면 PlayerStats에 바로 넣음 (레벨업 이벤트 없이)
//  - 표시(flag): 한 판 동안 남길 표시 (예: 던전 클리어 → 본편의 던전 입구 끔)
//  - SpawnAt: 도착 씬에서 플레이어를 옮길 오브젝트 경로 (던전 → 본편 보스 구역 입구)
// SceneTransition.Load가 떠나기 직전에 Capture. 에디터에서 씬을 바로 플레이하면 비어 있어 예전과 같음
public static class RunState
{
    static bool hasSkills, hasStats;
    static int points;
    static readonly List<SkillId> unlocked = new List<SkillId>();
    static int level, xp;
    static Vector4 bonus;
    static readonly HashSet<string> flags = new HashSet<string>();
    static readonly List<CharmId> charms = new List<CharmId>(); // 떠나기 직전 끼고 있던 부적 (연습장에서 돌아올 때 되돌림) // [변경] 저장 파일에도 넣음
    static readonly List<int> charmLevels = new List<int>();    // [변경] 위 부적의 단계 (같은 순서)

    public static string SpawnAt { get; set; }
    public static float UltimateGauge { get; private set; } // 궁극기 게이지 (PlayerUltimate가 Start에서 읽음)
    public static float ThunderGauge { get; private set; }  // 뇌기 (PlayerThunder가 Start 다음 프레임에 읽음 — 수련 패시브로 칸이 늘어난 뒤)
    public static StolenArt Stolen { get; private set; }    // [변경] 빼앗아 든 기술 (PlayerSteal이 붙을 때 읽음)
    static int[] artLevels;                                  // [변경] 떠나기 직전 기술 강화 단계 (ArtUpgrades)
    public static bool HasFlag(string flag) => flags.Contains(flag);
    public static void SetFlag(string flag) => flags.Add(flag);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        Clear();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // 타이틀의 "새 게임" 등 처음부터 시작할 때
    public static void Clear()
    {
        hasSkills = hasStats = false;
        unlocked.Clear();
        UltimateGauge = 0f;
        ThunderGauge = 0f;
        Stolen = StolenArt.None;
        artLevels = null;
        ArtUpgrades.Load(null);
        flags.Clear();
        charms.Clear();
        charmLevels.Clear();
        Charms.Clear(); // 새 판이면 부적도 비움
        Progress.Clear();
    }

    public static void Capture()
    {
        hasSkills = SkillTree.Active;
        if (hasSkills)
        {
            points = SkillTree.Points;
            unlocked.Clear();
            unlocked.AddRange(SkillTree.Unlocked);
        }

        PlayerUltimate ultimate = Object.FindAnyObjectByType<PlayerUltimate>();
        UltimateGauge = ultimate != null ? ultimate.Gauge : 0f;
        PlayerThunder thunder = Object.FindAnyObjectByType<PlayerThunder>();
        ThunderGauge = thunder != null ? thunder.Gauge : 0f; // 던전 → 흑뢰 등 씬을 넘어도 뇌기 유지

        if (PlayerSteal.TryGetCarried(out StolenArt art)) Stolen = art; // [변경] 마을처럼 강탈이 없는 곳에선 들고 온 것을 그대로 둠

        Charms.EndTrial(); // [변경] 시련 도중 떠나면 시련에서 얻은 부적 · 강화는 두고 감
        ArtUpgrades.EndTrial();
        artLevels = ArtUpgrades.Save();
        Progress.Capture();
        charms.Clear();
        charmLevels.Clear();
        foreach (CharmId id in Charms.Equipped)
        {
            charms.Add(id);
            charmLevels.Add(Charms.Level(id));
        }

        PlayerStats stats = Object.FindAnyObjectByType<PlayerStats>();
        hasStats = stats != null;
        if (hasStats)
        {
            level = stats.Level;
            xp = stats.Xp;
            bonus = stats.Bonus;
        }
    }

    // [변경] 저장본의 부적 · 기술 강화로 되돌림: 연습장에서 F8로 바꾼 것을 본편에 가져오지 않게 (SceneTransition keepSnapshot)
    public static void RestoreCharms()
    {
        ArtUpgrades.Load(artLevels);
        Charms.Clear();
        for (int i = 0; i < charms.Count; i++) Charms.Equip(charms[i], charmLevels[i]);
        Progress.RestoreGear(); // 연습장에서 갈아입은 장비도 되돌림
    }

    // 저장 파일(SaveGame)용: 지금 상태를 JSON으로 / JSON에서 되살림
    [System.Serializable]
    class Saved
    {
        public int version = 1;
        public bool skills;
        public int points;
        public int[] unlocked;
        public bool stats;
        public int level, xp;
        public Vector4 bonus;
        public string[] flags;
        public float ultimate;
        public int[] charms, charmLevels; // [변경] 예전 저장본엔 없음 → 빈 부적
        public int stolen; // [변경] 예전 저장본엔 없음 → 없음(0)
        public int[] artLevels; // [변경] 예전 저장본엔 없음 → 강화 없음
        public Progress.Data progress; // 액션RPG 진행. 예전 저장본엔 없음 → 처음부터
    }

    public static string ToJson()
    {
        var s = new Saved
        {
            skills = hasSkills,
            points = points,
            unlocked = unlocked.ConvertAll(id => (int)id).ToArray(),
            stats = hasStats,
            level = level,
            xp = xp,
            bonus = bonus,
            flags = new List<string>(flags).ToArray(),
            ultimate = UltimateGauge,
            charms = charms.ConvertAll(id => (int)id).ToArray(),
            charmLevels = charmLevels.ToArray(),
            stolen = (int)Stolen,
            artLevels = artLevels,
            progress = Progress.Now,
        };
        return JsonUtility.ToJson(s);
    }

    public static bool FromJson(string json)
    {
        Saved s = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<Saved>(json);
        if (s == null) return false;
        Clear();
        hasSkills = s.skills;
        points = s.points;
        if (s.unlocked != null) foreach (int id in s.unlocked) unlocked.Add((SkillId)id);
        hasStats = s.stats;
        level = s.level;
        xp = s.xp;
        bonus = s.bonus;
        if (s.flags != null) foreach (string f in s.flags) flags.Add(f);
        UltimateGauge = s.ultimate;
        Stolen = System.Enum.IsDefined(typeof(StolenArt), s.stolen) ? (StolenArt)s.stolen : StolenArt.None;
        artLevels = s.artLevels; // 부적과 같이 RestoreCharms가 끼움
        Progress.Load(s.progress);
        // [변경] 부적: 여기선 목록만 채움 → 씬을 옮길 때 SceneTransition(keepSnapshot)이 RestoreCharms로 끼움
        if (s.charms != null)
            for (int i = 0; i < s.charms.Length; i++)
            {
                if (Charms.Get((CharmId)s.charms[i]) == null) continue;
                charms.Add((CharmId)s.charms[i]);
                charmLevels.Add(s.charmLevels != null && i < s.charmLevels.Length ? s.charmLevels[i] : 1);
            }
        return true;
    }

    public static int SavedLevel => hasStats ? level : 1;
    public static bool HasProgress => hasSkills || hasStats; // 이어받은 진행이 있음 (에디터에서 씬을 바로 켰으면 없음)

    // SkillTreeMenu.Awake에서 호출. 복원했으면 true (그땐 Activate로 초기화하지 않음)
    public static bool TryRestoreSkills()
    {
        if (!hasSkills) return false;
        SkillTree.Restore(points, unlocked);
        return true;
    }

    // 씬 오브젝트의 Awake·OnEnable 뒤, Start 전에 불림
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == SceneTransition.LoadingScene) return; // 로딩 씬은 건너뜀 (옮길 자리 · 플레이어가 없음)
        MoveToSpawn();
        if (!hasStats) return;
        PlayerStats stats = Object.FindAnyObjectByType<PlayerStats>();
        if (stats != null) stats.Restore(level, xp, bonus);
    }

    // 카메라 Start · 첫 LateUpdate 전이라 카메라도 새 자리에서 바로 시작함
    static void MoveToSpawn()
    {
        string path = SpawnAt;
        SpawnAt = null;
        if (string.IsNullOrEmpty(path)) return;
        GameObject point = GameObject.Find(path);
        PlayerHealth player = Object.FindAnyObjectByType<PlayerHealth>();
        if (point == null || player == null)
        {
            Debug.LogWarning($"[RunState] 도착 위치 {path}를 찾지 못했습니다.");
            return;
        }
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.SetPositionAndRotation(point.transform.position, point.transform.rotation);
        if (cc != null) cc.enabled = true;
    }
}
