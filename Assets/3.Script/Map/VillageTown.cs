using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 마을에서 하는 일: 대장간(장비 강화) · 의뢰판 · 구해 온 사람들. 배치는 Tools/Setup/Village Town
//  장비창(I) · 재료 · 맡은 의뢰 표시도 여기서 켬 → 마을에서 갈아입고 바로 숲으로 떠날 수 있게
public class VillageTown : MonoBehaviour
{
    [SerializeField] Font font;
    [SerializeField] Transform anvil, smithSpot, apprenticeSpot, herbalistSpot, board;
    [SerializeField] Light forgeLight;

    const float Range = 2.7f;
    static readonly Color Good = new Color(1f, 0.86f, 0.4f);

    PlayerHealth health;
    Transform player;
    PlayerLocomotion locomotion;
    PlayerCombat combat;
    ThirdPersonCamera cam;
    Villager smith, apprentice, herbalist;
    AudioSource audioSource;
    AudioClip clang, thunder;
    float nextStrike, lightBase, flare;
    bool forging, skip;

    // ===== 사람들 =====
    public static Villager Smith(Vector3 at, float yaw, Transform parent) => Villager.Create("무쇠", at, yaw, GearId.HunterRobe, new Color(2.3f, 1.5f, 1.05f), 1.06f, false, true, parent);
    public static Villager Apprentice(Vector3 at, float yaw, Transform parent) => Villager.Create("제자", at, yaw, GearId.HunterRobe, new Color(2.2f, 1.9f, 1.3f), 0.9f, false, false, parent);
    public static Villager Herbalist(Vector3 at, float yaw, Transform parent) => Villager.Create("초희", at, yaw, GearId.IronRobe, new Color(1.1f, 1.7f, 1.25f), 0.94f, true, false, parent);

    void Start()
    {
        health = FindAnyObjectByType<PlayerHealth>();
        if (health == null) { enabled = false; return; }
        player = health.transform;
        locomotion = player.GetComponent<PlayerLocomotion>();
        combat = player.GetComponent<PlayerCombat>();
        cam = FindAnyObjectByType<ThirdPersonCamera>();
        Gear.SetActive(true);
        if (player.GetComponent<PlayerGear>() == null) player.gameObject.AddComponent<PlayerGear>();
        gameObject.AddComponent<GearHud>().Init(font, health);
        gameObject.AddComponent<ProgressHud>().Init(font);

        smith = Smith(smithSpot.position, smithSpot.eulerAngles.y, transform);
        if (smith != null) smith.Watch(player);
        if (Quests.Rescued(QuestId.RescueSmith)) apprentice = Settle(Apprentice(apprenticeSpot.position, apprenticeSpot.eulerAngles.y, transform));
        if (Quests.Rescued(QuestId.RescueHerbalist)) herbalist = Settle(Herbalist(herbalistSpot.position, herbalistSpot.eulerAngles.y, transform));

        audioSource = new GameObject("ForgeSfx").AddComponent<AudioSource>();
        audioSource.transform.SetParent(anvil, false);
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f;
        audioSource.minDistance = 4f;
        audioSource.maxDistance = 26f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
        clang = Clang();
        thunder = Resources.Load<AudioClip>("Audio/Title/title_thunder_01");
        if (forgeLight != null) lightBase = forgeLight.intensity;
        BuildUi();
        StartCoroutine(TellRoad());
    }

    // 새 길이 열릴 때마다 한 번: 다음에 갈 곳을 알림 (새벽 연출이 있는 날은 쉼)
    IEnumerator TellRoad()
    {
        int next = Journey.Next;
        string flag = "Road" + next;
        if (next < 0 || RunState.HasFlag(flag) || !VillagePortal.TutorialDone) yield break;
        yield return new WaitForSeconds(1.2f);
        while (SceneTransition.Busy || FindAnyObjectByType<VillageDawn>() != null && !RunState.HasFlag(VillageDawn.SeenFlag)) yield return null;
        RunState.SetFlag(flag);
        Show(next == 0 ? "흑뢰를 찾아서" : $"{Quests.With(Journey.Place(next), "이", "가")} 열렸다",
            $"{(next == 0 ? $"남쪽 문 너머 {Journey.Place(0)}부터" : "남쪽 문에서 바로 떠날 수 있다")}  ·  {Quests.With(Journey.Boss(next), "이", "가")} 길을 막고 있다", Good, 6f);
    }

    Villager Settle(Villager v)
    {
        if (v != null) v.Watch(player);
        return v;
    }

    void OnDestroy() => Gear.SetActive(false);

    void Update()
    {
        if (forgeLight != null)
        {
            flare = Mathf.MoveTowards(flare, 0f, Time.deltaTime * 3.5f);
            forgeLight.intensity = lightBase * (0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 5f, 0.3f) + flare * 1.8f);
        }
        if (forging) { SetPrompt(null); return; }
        IdleWork();
        if (health.IsDead || SceneTransition.Busy || GamePause.IsPaused) { SetPrompt(null); return; }

        string text = null;
        System.Action act = null;
        if (Near(anvil.position)) { text = "대장간"; act = () => ForgeScreen.Open(font, id => StartCoroutine(Ceremony(id))); }
        else if (Near(board.position)) { text = "의뢰판"; act = () => QuestBoardScreen.Open(font, OnReported); }
        else if (apprentice != null && Near(apprentice.transform.position)) { text = "제자"; act = () => Say(apprentice, "잠든 칼이 깨어나는 소리, 이제 제 귀에도 들립니다.", "징표와 뇌철만 가져오시면 스승님과 깨워 드리지요."); }
        else if (herbalist != null && Near(herbalist.transform.position)) { text = "초희"; act = () => Say(herbalist, "덕분에 살았어요. 약초는 외진 곳일수록 푸르게 자라요.", "의뢰판에 제 부탁도 붙여 두었어요."); }
        SetPrompt(text);
        if (act == null) return;
        PlayerSteal.HoldKey();
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame) act();
    }

    bool Near(Vector3 at)
    {
        Vector3 d = player.position - at;
        return new Vector2(d.x, d.z).magnitude < Range && Mathf.Abs(d.y) < 3f;
    }

    // ===== 대장간 =====
    // 말을 걸지 않는 동안 혼자 두드리는 소리가 마을에 들림
    void IdleWork()
    {
        if (smith == null || smith.Busy || GamePause.IsPaused || Near(anvil.position)) return;
        if (!smith.FaceRest() || Time.time < nextStrike) return;
        nextStrike = Time.time + Random.Range(1.6f, 3.4f);
        StartCoroutine(smith.Strike(() => Spark(6, 0.5f)));
    }

    void Spark(int count, float volume)
    {
        Vector3 at = anvil.position + Vector3.up * 0.86f;
        StealFx.Spray(at, Vector3.up, count, 3.6f, StealFx.Gold, 0.05f, 0.45f);
        flare = 1f;
        audioSource.pitch = Random.Range(0.94f, 1.06f);
        audioSource.PlayOneShot(clang, volume * AudioOptions.SfxVolume);
    }

    // 값은 먼저 치르고 단계도 바로 오름 → 연출 중에 꺼도 잃지 않음
    IEnumerator Ceremony(GearId id)
    {
        if (ForgeScreen.Blocked(id) != null) yield break;
        ForgeScreen.Cost(id, out int iron, out int marks);
        Progress.Add(-iron, -marks);
        Gear.Raise(id);
        Gear.Def d = Gear.Get(id);
        bool wake = Gear.Level(id) >= Gear.MaxLevel;

        forging = true;
        skip = false;
        while (smith != null && smith.Busy) yield return null;
        if (smith != null) smith.Watch(null); // 모루만 보게
        Hold(true);
        Vector3 focus = anvil.position + Vector3.up * 0.95f;
        if (cam != null) cam.BeginCinematic(focus + Vector3.up * 0.15f, anvil.eulerAngles.y + 148f, 12f, 4.2f);
        StartCoroutine(WatchSkip());
        for (float t = 0f; t < 0.7f && !skip; t += Time.deltaTime)
        {
            if (smith != null) smith.FaceRest();
            yield return null;
        }
        for (int i = 0; i < 3 && !skip && smith != null; i++)
        {
            int n = i;
            yield return smith.Strike(() =>
            {
                Spark(14 + n * 8, 0.8f + 0.1f * n);
                if (cam != null) cam.Shake(0.05f + 0.03f * n, 0.12f);
            }, 1.25f);
        }
        if (wake)
        {
            ThunderBolt3D.Strike(focus + new Vector3(1.5f, 15f, 1f), focus, 1.8f, 4);
            StealFx.Shock(anvil.position + Vector3.up * 0.5f, 4.5f, 1.2f, StealFx.Blue);
            if (thunder != null) audioSource.PlayOneShot(thunder, 0.9f * AudioOptions.SfxVolume);
            if (cam != null) cam.Shake(0.22f, 0.35f);
        }
        else StealFx.Shock(anvil.position + Vector3.up * 0.5f, 2.6f, 0.9f, StealFx.Gold);
        flare = 1.6f;
        Show(wake ? $"{Quests.With(d.name, "이", "가")} 깨어났다" : $"{Quests.With(d.name, "을", "를")} 벼렸다", wake ? d.awakened : d.honed, d.color, 5f);
        for (float t = 0f; t < 1.5f && !(skip && t > 0.3f); t += Time.deltaTime) yield return null;
        if (cam != null) cam.EndCinematic();
        Hold(false);
        forging = false;
        if (smith != null) smith.Watch(player);
        if (Gear.IsWorn(id)) StealFx.Shock(player.position + Vector3.up * 0.5f, 2.4f, 0.8f, Gear.Thunder); // 끼고 있던 장비라 바로 느껴짐
        SaveGame.Save();
    }

    IEnumerator WatchSkip()
    {
        yield return null;
        yield return null;
        while (forging)
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) || mouse != null && mouse.leftButton.wasPressedThisFrame) skip = true;
            yield return null;
        }
    }

    void Hold(bool on)
    {
        if (locomotion != null) locomotion.MovementLocked = on;
        if (combat != null) combat.InputLocked = on;
        health.ActionLocked = on;
    }

    // 모루 소리: 배음이 어긋난 쇳소리가 짧게 울림 (음원 파일 없이 만듦)
    static AudioClip Clang()
    {
        const int Rate = 44100;
        var data = new float[(int)(Rate * 0.9f)];
        float[] tone = { 1180f, 1873f, 2741f, 3990f, 5230f }, gain = { 0.5f, 0.4f, 0.32f, 0.2f, 0.14f }, fade = { 5f, 7f, 10f, 15f, 22f };
        var rng = new System.Random(7);
        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)Rate, v = 0f;
            for (int k = 0; k < tone.Length; k++) v += gain[k] * Mathf.Sin(2f * Mathf.PI * tone[k] * t) * Mathf.Exp(-fade[k] * t);
            v += (float)(rng.NextDouble() * 2.0 - 1.0) * 0.7f * Mathf.Exp(-90f * t);
            v += 0.5f * Mathf.Sin(2f * Mathf.PI * 170f * t) * Mathf.Exp(-28f * t);
            data[i] = Mathf.Clamp(v * 0.42f, -1f, 1f);
        }
        var clip = AudioClip.Create("Anvil", data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // ===== 의뢰 =====
    void OnReported(Quests.Def d)
    {
        if (d.id == QuestId.RescueSmith && apprentice == null) apprentice = Settle(Apprentice(apprenticeSpot.position, apprenticeSpot.eulerAngles.y, transform));
        if (d.id == QuestId.RescueHerbalist && herbalist == null) herbalist = Settle(Herbalist(herbalistSpot.position, herbalistSpot.eulerAngles.y, transform));
        string reward = $"뇌철 +{d.iron}" + (d.marks > 0 ? $"  ·  징표 +{d.marks}" : "") + (d.points > 0 ? $"  ·  스킬 포인트 +{d.points}" : "");
        Show(reward, d.unlocks != null && Quests.Done(d.id) == 1 ? d.unlocks : $"{d.title}  ·  보고를 마쳤다", Good, 4.5f);
        SaveGame.Save();
    }

    // ===== 문구 =====
    Text title, subtitle, prompt, speech;
    Image keyBox;
    float messageFrom, messageUntil, speechUntil;
    Villager speaker;
    int line;

    void Say(Villager who, string first, string second)
    {
        line = speaker == who && Time.time < speechUntil ? line + 1 : 0;
        speaker = who;
        speech.text = line % 2 == 0 ? first : second;
        speechUntil = Time.time + 4.5f;
    }

    void BuildUi()
    {
        Canvas canvas = UIKit.CreateCanvas(transform, "TownCanvas", 26);
        title = Label(canvas.transform, UIKit.DisplayFont(font), 56, 0f, 250f, 1920f, 84f, TextAnchor.MiddleCenter);
        subtitle = Label(canvas.transform, font, 26, 0f, 316f, 1920f, 40f, TextAnchor.MiddleCenter);
        speech = Label(canvas.transform, font, 28, 0f, 800f, 1920f, 44f, TextAnchor.MiddleCenter);
        keyBox = UIKit.Image(canvas.transform, UIKit.RoundRect(64, 64, 4f, 2f), UIKit.Gold);
        UIKit.Place(keyBox.rectTransform, 880f, 880f, 44f, 44f);
        Text key = UIKit.Text(keyBox.transform, "E", font, 26, Color.white, TextAnchor.MiddleCenter);
        UIKit.Stretch(key.rectTransform);
        prompt = Label(canvas.transform, font, 28, 938f, 880f, 700f, 44f, TextAnchor.MiddleLeft);
        Text help = Label(canvas.transform, font, 20, 56f, 788f, 500f, 30f, TextAnchor.MiddleLeft);
        help.text = "I 장비창";
        help.color = new Color(1f, 1f, 1f, 0.55f);
        SetPrompt(null);
    }

    static Text Label(Transform root, Font f, int size, float x, float y, float w, float h, TextAnchor anchor)
    {
        Text t = UIKit.Text(root, "", f, size, Color.white, anchor);
        t.raycastTarget = false;
        UIKit.Place(t.rectTransform, x, y, w, h);
        t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
        return t;
    }

    void SetPrompt(string text)
    {
        prompt.text = text ?? "";
        keyBox.gameObject.SetActive(text != null);
    }

    void Show(string head, string body, Color color, float seconds)
    {
        title.text = head;
        title.color = color;
        subtitle.text = body;
        messageFrom = Time.unscaledTime;
        messageUntil = messageFrom + seconds;
    }

    void LateUpdate()
    {
        if (title == null) return;
        float a = Mathf.Clamp01((messageUntil - Time.unscaledTime) * 1.6f) * Mathf.Clamp01((Time.unscaledTime - messageFrom) * 3f);
        title.color = new Color(title.color.r, title.color.g, title.color.b, a);
        subtitle.color = new Color(0.9f, 0.92f, 0.95f, a);
        speech.color = new Color(1f, 0.96f, 0.86f, Mathf.Clamp01((speechUntil - Time.time) * 2f));
    }
}
