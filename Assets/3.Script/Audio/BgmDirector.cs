using UnityEngine;
using UnityEngine.SceneManagement;

// 배경음 진행기: 지금 상황에 맞는 곡 이름을 정하고 Resources/Audio/BGM/<이름>을 크로스페이드로 틂 (씬 수정 없이 자동 생성, 씬을 넘어도 유지)
// 곡 파일만 넣으면 바로 적용. 없는 곡은 대체 이름으로, 그것도 없으면 조용히 줄임
// 연출 소리(엔딩 스팅어 등)가 울릴 때도 Duck(초)로 같은 크기까지 줄임
// 플레이어가 쓰러져 있는 동안은 배경음을 DeathDuck까지 빠르게 줄임 (사망 소리가 들리게), 부활하면 원래대로
//   village · village_dawn(흑뢰 토벌 뒤, 없으면 village) · training(수련장 · 연습장) · field(산문 이동 중)
//   temple(불 꺼진 절을 걸을 때, 없으면 dungeon) · 싸움이 끝나도 FightHold초는 battle을 이어 틂 (무리 사이를 지날 때마다 곡이 바뀌지 않게)
//   걸을 때 듣는 곡은 싸움이 끝나면 끊긴 자리부터 이어짐
//   result(결과 화면, 없으면 ending) · battle(구역 전투, 없으면 field) · trial(시련의 터, 없으면 battle) · dungeon · boss · boss_phase2(없으면 boss) · ending(엔딩 크레딧)
// 타이틀은 TitleScreen이 직접 틀어서 여기서는 끔. 볼륨 = AudioOptions.BgmVolume
public class BgmDirector : MonoBehaviour
{
    const string Folder = "Audio/BGM/";
    const float FadeTime = 1.6f;
    const float CheckInterval = 0.5f;
    const float DeathDuck = 0.2f; 
    const float DuckFade = 0.3f;
    const float FightHold = 5f, FightFade = 0.35f; // 전투 · 보스 곡은 첫 북소리부터 들리게 빨리 켬

    static BgmDirector instance;
    static readonly System.Collections.Generic.Dictionary<string, AudioClip> cache = new System.Collections.Generic.Dictionary<string, AudioClip>(); // 없는 곡도 null로 기억

    AudioSource a, b;      // 번갈아 쓰는 두 소스 (하나는 켜지고 하나는 꺼짐)
    AudioSource current;
    string currentKey;
    public static string Playing => instance != null ? instance.currentKey : null; // 확인용
    static float fightUntil;
    readonly System.Collections.Generic.Dictionary<string, float> left = new System.Collections.Generic.Dictionary<string, float>(); // 곡마다 끊긴 자리
    float checkTimer;
    PlayerHealth downed; // 쓰러진 플레이어 (부활하거나 사라지면 해제)
    static float duckUntil; // 실제 시간 기준

    public static void Duck(float seconds) => duckUntil = Mathf.Max(duckUntil, Time.unscaledTime + seconds);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("BgmDirector");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<BgmDirector>();
    }

    void Awake()
    {
        a = NewSource();
        b = NewSource();
        current = a;
        PlayerHealth.AnyDied += OnPlayerDied;
        AudioOptions.Changed += OnVolumeChanged; // [변경]
    }

    void OnDestroy()
    {
        PlayerHealth.AnyDied -= OnPlayerDied;
        AudioOptions.Changed -= OnVolumeChanged; // [변경]
    }

    // [변경] 설정 슬라이더(Main · Music)를 움직이면 페이드 없이 바로 그 크기로
    void OnVolumeChanged()
    {
        if (current != null && current.clip != null) current.volume = TargetVolume();
    }

    float TargetVolume()
    {
        bool ducked = (downed != null && downed.IsDead) || Time.unscaledTime < duckUntil;
        return ducked ? AudioOptions.BgmVolume * DeathDuck : AudioOptions.BgmVolume;
    }

    void OnPlayerDied(PlayerHealth who) => downed = who;

    AudioSource NewSource()
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.ignoreListenerPause = true; // 일시정지(AudioListener.pause) 중에도 음악은 흐름
        s.volume = 0f;
        return s;
    }

    void Update()
    {
        checkTimer -= Time.unscaledDeltaTime;
        if (checkTimer <= 0f)
        {
            checkTimer = CheckInterval;
            string key = Resolve(PickKey(), out AudioClip clip);
            if (key != currentKey) Switch(key, clip);
        }

        // 크로스페이드: 지금 소스는 목표 볼륨으로, 다른 소스는 0으로
        bool ducked = (downed != null && downed.IsDead) || Time.unscaledTime < duckUntil;
        float full = AudioOptions.BgmVolume;
        float target = ducked ? full * DeathDuck : full;
        float step = Time.unscaledDeltaTime / (ducked ? DuckFade : IsFight(currentKey) ? FightFade : FadeTime);
        AudioSource other = current == a ? b : a;
        // [변경] 속도 기준에 지금 볼륨도 포함 (예전엔 목표가 작으면 줄어드는 속도도 같이 느려져 메인 볼륨을 내려도 거의 안 줄었음)
        current.volume = Mathf.MoveTowards(current.volume, current.clip != null ? target : 0f, step * Mathf.Max(full, current.volume, 0.01f));
        other.volume = Mathf.MoveTowards(other.volume, 0f, Time.unscaledDeltaTime / FadeTime);
        if (other.isPlaying && other.volume <= 0f) other.Stop();
    }

    static bool IsFight(string key) => key == "battle" || key == "boss" || key == "boss_phase2" || key == "trial";

    void Switch(string key, AudioClip clip)
    {
        if (currentKey != null && current.clip != null) left[currentKey] = current.time;
        currentKey = key;
        if (current.clip == clip && current.isPlaying) return;
        current = current == a ? b : a;
        current.clip = clip;
        current.volume = 0f;
        if (clip == null) return;
        current.time = !IsFight(key) && left.TryGetValue(key, out float at) && at < clip.length - 1f ? at : 0f;
        current.Play();
    }

    // 핵심: 상황 → 곡 이름 (위에서부터 우선)
    static string PickKey()
    {
        string scene = SceneManager.GetActiveScene().name;
        if (scene == TitleScreen.SceneName || scene == SceneTransition.LoadingScene) return null;
        if (EndingCredits.IsPlaying) return "ending";
        if (ResultScreen.IsShowing) return "result"; // 결과 화면 (없으면 ending)
        if (scene == VillagePortal.VillageScene) return RunState.HasFlag(BossReward.ClearedFlag) ? "village_dawn" : "village";
        if (scene == "Tutorial" || scene == "Training") return BossFight(out bool p2) ? (p2 ? "boss_phase2" : "boss") : "training";
        if (BossFight(out bool phase2)) return phase2 ? "boss_phase2" : "boss";
        if (scene == "Dungeon") return "dungeon";
        if (scene == AltarMap.SceneName && RegionDirector.Instance != null && !Quests.LeaderPresent(RegionDirector.Instance.Land.Index, 0)) return "village_dawn";
        if (EnemyPack.InCombat) fightUntil = Time.unscaledTime + FightHold;
        bool fighting = Time.unscaledTime < fightUntil && RegionDirector.Instance != null;
        if (!fighting && scene == TempleMap.SceneName) return "temple";
        if (!fighting && (scene == GorgeMap.SceneName || scene == AltarMap.SceneName)) return "dungeon";
        ZoneArena zone = ZoneArena.Fighting;
        if (zone != null) return zone.Endless ? "trial" : "battle";
        if (fighting) return "battle"; // 탐색 지역의 적 무리
        return "field";
    }

    // 보스 체력 막대가 뜨는 조건과 같음 (등장 연출 중엔 아직 아님)
    static bool BossFight(out bool phase2)
    {
        EnemySwordsman boss = EnemySwordsman.ActiveBoss;
        phase2 = boss != null && boss.IsPhase2;
        return boss != null && boss.IsAlive && boss.CanBeTargeted;
    }

    // 없는 곡은 대체 이름으로
    static string Resolve(string key, out AudioClip clip)
    {
        clip = null;
        while (!string.IsNullOrEmpty(key))
        {
            if (!cache.TryGetValue(key, out clip)) cache[key] = clip = Resources.Load<AudioClip>(Folder + key);
            if (clip != null) return key;
            key = Fallback(key);
        }
        return null;
    }

    static string Fallback(string key)
    {
        switch (key)
        {
            case "village_dawn": return "village";
            case "result": return "ending";
            case "boss_phase2": return "boss";
            case "trial": return "battle";
            case "temple": return "dungeon";
            case "battle": return "field";
            default: return null;
        }
    }
}
