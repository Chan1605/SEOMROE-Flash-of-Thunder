using System.Collections.Generic;
using UnityEngine;

// 효과음 한 줄 재생. 이름 = Resources/Audio 아래 경로 (예 "Foe/swing"). 뒤에 _01, _02 …가 붙은 파일이 있으면 번갈아 틂
//  Play 화면 중심(내 소리) · At 그 자리에서 나는 소리 · Ui 메뉴(일시정지 중에도 들림)
//  AudioSource.PlayClipAtPoint 대신 ClipAt을 쓰기: 카메라가 플레이어에게서 4m 떨어져 있어, 1m부터 줄어드는 그쪽 소리는 거의 들리지 않음
//  같은 이름이 거의 동시에 여러 번 불리면 한 번만 (무리가 한꺼번에 쓰러질 때 터지지 않게)
public class Sfx : MonoBehaviour
{
    const string Folder = "Audio/";
    const int Voices = 28, UiVoices = 6;
    const float Near = 4.5f, Far = 70f, Blend = 0.85f; // 이 거리까지는 그대로 들림
    const float SameGap = 0.04f;

    class Set
    {
        public AudioClip[] clips;
        public int last = -1;
        public float playedAt = -9f;
    }

    static readonly Dictionary<string, Set> sets = new Dictionary<string, Set>();
    static Sfx root;
    AudioSource[] voices, ui;
    float[] freeAt; // 소스마다 소리가 끝나는 때 (일시정지로 멈춘 것도 계속 쓰는 중으로 침)
    int nextUi;

    public static int Played { get; private set; } // 확인용
    public static string LastPlayed { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        sets.Clear();
        root = null;
        Played = 0;
        LastPlayed = null;
    }

    static Sfx Root
    {
        get
        {
            if (root != null) return root;
            var go = new GameObject("Sfx");
            DontDestroyOnLoad(go);
            return root = go.AddComponent<Sfx>();
        }
    }

    void Awake()
    {
        voices = new AudioSource[Voices];
        ui = new AudioSource[UiVoices];
        freeAt = new float[Voices];
        for (int i = 0; i < Voices; i++) voices[i] = NewSource("Voice" + i);
        for (int i = 0; i < UiVoices; i++)
        {
            ui[i] = NewSource("Ui" + i);
            ui[i].ignoreListenerPause = true;
        }
    }

    AudioSource NewSource(string label)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.dopplerLevel = 0f;
        s.minDistance = Near;
        s.maxDistance = Far;
        s.rolloffMode = AudioRolloffMode.Logarithmic;
        return s;
    }

    // ===== 부르는 쪽 =====
    public static void Play(string name, float volume = 1f, float pitch = 1f, float delay = 0f)
    {
        AudioClip clip = Pick(name);
        if (clip != null) Root.Emit(clip, Vector3.zero, 0f, volume, pitch * Random.Range(0.97f, 1.03f), delay);
    }

    public static void At(string name, Vector3 at, float volume = 1f, float pitch = 1f, float delay = 0f)
    {
        AudioClip clip = Pick(name);
        if (clip != null) Root.Emit(clip, at, Blend, volume, pitch * Random.Range(0.96f, 1.04f), delay);
    }

    public static void ClipAt(AudioClip clip, Vector3 at, float volume = 1f)
    {
        if (clip != null) Root.Emit(clip, at, Blend, volume, Random.Range(0.97f, 1.03f), 0f);
    }

    public static void Ui(string name, float volume = 1f, float pitch = 1f) => Over("Ui/" + name, volume, pitch);

    // 메뉴가 열려 있어도(소리가 멈춘 동안에도) 들려야 하는 소리
    public static void Over(string name, float volume = 1f, float pitch = 1f)
    {
        AudioClip clip = Pick(name);
        if (clip == null) return;
        Sfx r = Root;
        AudioSource s = r.ui[r.nextUi = (r.nextUi + 1) % UiVoices];
        s.Stop();
        s.clip = clip;
        s.pitch = pitch;
        s.volume = volume * AudioOptions.SfxVolume;
        s.Play();
    }

    // 이어지는 소리(화톳불 …)를 물체에 붙임. 볼륨 설정은 부르는 쪽이 계속 맞춤
    public static AudioSource Loop(string name, Transform parent, float reach)
    {
        AudioClip clip = Pick(name);
        if (clip == null) return null;
        AudioSource s = new GameObject("Sfx_Loop").AddComponent<AudioSource>();
        s.transform.SetParent(parent, false);
        s.clip = clip;
        s.loop = true;
        s.spatialBlend = 1f;
        s.dopplerLevel = 0f;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = 3f;
        s.maxDistance = reach;
        s.volume = 0f;
        s.time = Random.Range(0f, clip.length * 0.9f);
        s.Play();
        return s;
    }

    // ===== 안쪽 =====
    static AudioClip Pick(string name)
    {
        if (!sets.TryGetValue(name, out Set set)) sets[name] = set = Load(name);
        if (set.clips.Length == 0 || Time.unscaledTime - set.playedAt < SameGap) return null;
        set.playedAt = Time.unscaledTime;
        int n = set.clips.Length;
        set.last = n == 1 ? 0 : set.last < 0 ? Random.Range(0, n) : (set.last + Random.Range(1, n)) % n; // 직전과 다른 것
        Played++;
        LastPlayed = name;
        return set.clips[set.last];
    }

    static Set Load(string name)
    {
        var list = new List<AudioClip>();
        AudioClip one = Resources.Load<AudioClip>(Folder + name);
        if (one != null) list.Add(one);
        for (int i = 1; i <= 8; i++)
        {
            AudioClip c = Resources.Load<AudioClip>($"{Folder}{name}_{i:00}");
            if (c == null) break;
            list.Add(c);
        }
        if (list.Count == 0) Debug.LogWarning($"[Sfx] 소리가 없습니다: {Folder}{name}");
        return new Set { clips = list.ToArray() };
    }

    void Emit(AudioClip clip, Vector3 at, float blend, float volume, float pitch, float delay)
    {
        int best = 0;
        for (int i = 0; i < Voices; i++)
        {
            if (freeAt[i] <= Time.time) { best = i; break; }
            if (freeAt[i] < freeAt[best]) best = i; // 다 쓰는 중이면 가장 먼저 끝날 것을 뺏음
        }
        AudioSource s = voices[best];
        s.Stop();
        s.transform.position = at;
        s.clip = clip;
        s.spatialBlend = blend;
        s.pitch = pitch;
        s.volume = Mathf.Clamp01(volume) * AudioOptions.SfxVolume;
        freeAt[best] = Time.time + delay + clip.length / Mathf.Max(0.1f, pitch);
        if (delay > 0f) s.PlayDelayed(delay);
        else s.Play();
    }
}
