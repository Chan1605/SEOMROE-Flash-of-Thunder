using UnityEngine;
using UnityEngine.SceneManagement;

// 환경음 진행기: 씬에 맞는 바람 · 새 · 풀벌레 소리(Resources/Audio/Ambience)를 이어 틂. BgmDirector처럼 저절로 생기고 씬을 넘어 유지
//  싸우는 동안은 낮추고, 메뉴를 열면 더 낮춤. 볼륨은 효과음 슬라이더를 따름
public class AmbienceDirector : MonoBehaviour
{
    const float FadeTime = 2.2f, FightLevel = 0.55f, MenuLevel = 0.4f;

    static AmbienceDirector instance;
    AudioSource a, b, current;
    string key;
    float level, checkAt;
    public static string Playing => instance != null ? instance.key : null; // 확인용

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("AmbienceDirector");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<AmbienceDirector>();
    }

    void Awake()
    {
        a = NewSource();
        b = NewSource();
        current = a;
    }

    AudioSource NewSource()
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.ignoreListenerPause = true;
        s.volume = 0f;
        return s;
    }

    void Update()
    {
        if (Time.unscaledTime >= checkAt)
        {
            checkAt = Time.unscaledTime + 0.5f;
            string want = Pick(out float loud);
            level = loud;
            if (want != key) Switch(want);
        }
        float target = level * AudioOptions.SfxVolume * (GamePause.IsPaused ? MenuLevel : EnemyPack.InCombat || ZoneArena.Fighting != null ? FightLevel : 1f);
        float step = Time.unscaledDeltaTime / FadeTime;
        AudioSource other = current == a ? b : a;
        current.volume = Mathf.MoveTowards(current.volume, current.clip != null ? target : 0f, step);
        other.volume = Mathf.MoveTowards(other.volume, 0f, step);
        if (other.isPlaying && other.volume <= 0f) other.Stop();
    }

    void Switch(string want)
    {
        key = want;
        current = current == a ? b : a;
        current.clip = want != null ? Resources.Load<AudioClip>("Audio/Ambience/" + want) : null;
        current.volume = 0f;
        if (current.clip == null) return;
        current.time = Random.Range(0f, current.clip.length * 0.9f);
        current.Play();
    }

    static string Pick(out float loud)
    {
        string scene = SceneManager.GetActiveScene().name;
        bool dawn = RunState.HasFlag(BossReward.ClearedFlag);
        loud = 0.28f;
        if (scene == TitleScreen.SceneName || scene == SceneTransition.LoadingScene || EndingCredits.IsPlaying) return null;
        if (scene == VillagePortal.VillageScene) { loud = 0.26f; return dawn ? "forest" : "night"; }
        if (scene == GorgeMap.SceneName) { loud = 0.22f; return "gorge"; } // 비와 천둥은 DungeonWeather
        if (scene == TempleMap.SceneName) { loud = 0.28f; return "temple"; }
        if (scene == AltarMap.SceneName) { loud = 0.28f; return "gorge"; }
        if (scene == "Dungeon") return "gorge";
        if (scene == "Training" || scene == "Tutorial") { loud = 0.22f; return "forest"; }
        return "forest";
    }
}
