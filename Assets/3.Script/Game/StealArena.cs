using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 연습장 강적 사냥 (TrainingMode가 붙임): 다섯 무리를 상대하며 처형한 적의 기술과 이름 있는 강적의 장비를 빼앗음
//  F7: 시작 · 끝난 뒤 한 번 더 / 싸우는 중 F7: 그만두기
//  무리마다 강적이 하나. 떨어뜨릴 장비를 입고 나오고, 쓰러뜨리면 그대로 떨어짐 (이미 가진 것은 다시 나오지 않음)
//  장비(Gear)는 연습장에 있는 동안 늘 적용 → 강적 사냥이 끝난 뒤에도, 보스 1:1(F5)에서도 입고 싸움. 씬을 떠나면 꺼짐
//  빼앗기와 기술은 PlayerSteal, 아이콘은 StealHud, 적의 검기는 EnemySwordsman.Steal, 여기는 무리 진행과 문구만
public class StealArena : MonoBehaviour
{
    // 무리 구성: s 검병 · c 돌격병(돌진 베기) · g 방패병(철벽) · w 검기 정예(검기)
    static readonly string[] Waves = { "sss", "sssc", "ssscg", "ssscgw", "sssscgw" };

    // 무리를 이끄는 강적: 종류 · 체력 배율 · 떨어뜨리는 장비
    class Named
    {
        public string name;
        public char kind;
        public float health;
        public GearId[] gear;
    }
    static readonly Named[] Leaders =
    {
        new Named { name = "질풍의 설풍", kind = 'c', health = 4f, gear = new[] { GearId.FlashBlade, GearId.StormHat } },
        new Named { name = "까마귀 묵오", kind = 'w', health = 2.6f, gear = new[] { GearId.Raven, GearId.SpreadCharm } },
        new Named { name = "철벽 강우", kind = 'g', health = 3.5f, gear = new[] { GearId.StormKeeper, GearId.IronRobe } },
        new Named { name = "사냥꾼 적아", kind = 'c', health = 7f, gear = new[] { GearId.HunterRobe, GearId.CounterCharm } },
        new Named { name = "흑뢰의 그림자", kind = 'w', health = 4f, gear = new[] { GearId.BlackThunder, GearId.HawkHat } },
    };
    const float LeaderExecution = 0.45f; // 강적은 처형 한 번에 최대 체력의 이만큼만 깎임
    const int LootRest = 6; // 장비를 주운 뒤 다음 무리까지 (갈아입을 틈)
    const float SpawnRadius = 8f;
    const float RestTime = 1.6f;
    const float WaveHeal = 0.25f; // 무리를 끝낼 때 최대 체력 비율
    const string BestKey = "Gear.BestTime"; // 싸운 시간만 잼 (장비를 줍고 고르는 동안은 빼고)

    static readonly Color ArtColor = new Color(1f, 0.45f, 0.32f);
    static readonly Color Muted = new Color(0.85f, 0.87f, 0.92f);
    static readonly Color Good = new Color(1f, 0.86f, 0.4f);

    TrainingMode mode;
    GameObject swordsman, charger, guardian, elite;
    Font font;
    PlayerHealth health;
    PlayerThunder thunder;
    PlayerUltimate ultimate;
    PlayerSteal steal;
    PlayerEnchant enchant;
    PlayerSkill skill;
    PlayerChargeAttack walls; // 벽 · 바위에 막히는 곳을 재는 데만 씀

    readonly List<GameObject> hidden = new List<GameObject>();
    readonly List<EnemySwordsman> enemies = new List<EnemySwordsman>();
    Vector3 center;
    float fought;
    int wave, savedAttackers;
    bool running;

    public bool Running => running;
    public int Wave => wave;
    public IReadOnlyList<EnemySwordsman> Enemies => enemies;

    public void Init(TrainingMode owner, GameObject swordsmanPrefab, GameObject chargerPrefab, GameObject guardianPrefab, GameObject elitePrefab, Font bodyFont)
    {
        mode = owner;
        swordsman = swordsmanPrefab;
        charger = chargerPrefab;
        guardian = guardianPrefab;
        elite = elitePrefab;

        font = bodyFont;
    }

    void Start()
    {
        health = FindAnyObjectByType<PlayerHealth>();
        thunder = FindAnyObjectByType<PlayerThunder>();
        ultimate = FindAnyObjectByType<PlayerUltimate>();
        enchant = FindAnyObjectByType<PlayerEnchant>();
        skill = FindAnyObjectByType<PlayerSkill>();
        if (health != null)
        {
            center = health.transform.position; // 연습장 시작 자리
            walls = health.GetComponent<PlayerChargeAttack>();
            health.Died += OnPlayerDied;
            steal = health.gameObject.AddComponent<PlayerSteal>();

            steal.enabled = false; // 도전 중에만

            Gear.SetActive(true);
            health.gameObject.AddComponent<PlayerGear>();
            gameObject.AddComponent<GearHud>().Init(font, health);
        }
        BuildUi();
    }

    void OnDestroy()
    {
        if (health != null) health.Died -= OnPlayerDied;
        Gear.SetActive(false);
        if (running) EnemySwordsman.MaxAttackers = savedAttackers;
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && !GamePause.IsPaused && kb.f7Key.wasPressedThisFrame)
        {
            if (running) Cancel("그만둠");
            else Begin();
        }
    }

    // ===== 진행 =====
    public void Begin()
    {
        if (running || health == null || health.IsDead || IsInvoking(nameof(Restore))) return;
        if (PlayerUltimate.AnyActive || skill != null && skill.IsActive || enchant != null && enchant.FinisherCharging) return; // 연출이 끝난 뒤에
        if (enchant != null) enchant.EndNow(); // 연습장에서 켜 둔 강림을 들고 들어가지 않게
        BossDuel duel = GetComponent<BossDuel>();
        if (duel != null) duel.Cancel();
        GetComponent<DarkYard>()?.Cancel();

        foreach (EnemySwordsman e in FindObjectsByType<EnemySwordsman>(FindObjectsSortMode.None)) Hide(e);
        foreach (TrainingDummy d in FindObjectsByType<TrainingDummy>(FindObjectsSortMode.None)) Hide(d.gameObject);

        var body = health.GetComponent<CharacterController>(); // 가장자리에서 눌러도 늘 가운데에서 시작
        body.enabled = false;
        health.transform.position = center;
        body.enabled = true;
        running = true;
        mode.DuelRules = true;
        savedAttackers = EnemySwordsman.MaxAttackers;
        health.HealFull();
        if (thunder != null) thunder.Add(thunder.MaxGauge - thunder.Gauge);
        if (ultimate != null) ultimate.SetGauge(0f);
        steal.enabled = true;
        steal.ResetRun();
        fought = 0f;
        StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        for (wave = 0; wave < Waves.Length; wave++)
        {
            Named leader = Leaders[wave];
            Show(leader.name, wave == 0 ? "강적을 쓰러뜨리면 입고 있던 장비를 얻는다  ·  처형(F)하면 기술을 빼앗는다 (E)" : $"{wave + 1} / {Waves.Length}", Good, 2.8f);
            Spawn(Waves[wave], leader);
            while (AliveCount() > 0)
            {
                fought += Time.deltaTime;
                CallBack();
                yield return null;
            }
            bool last = wave == Waves.Length - 1;
            if (!last) health.Heal(health.MaxHealth * WaveHeal);
            bool loot = GearDrop.Count > 0;
            while (GearDrop.Count > 0) yield return null; // 다 주울 때까지 (오래 두면 스스로 날아옴)
            if (last) break;
            for (int left = loot ? LootRest : 0; left > 0; left--)
            {
                Show("", $"다음 강적까지 {left}  ·  I 장비창", Color.white, 1.4f);
                yield return new WaitForSeconds(1f);
            }
            if (!loot) yield return new WaitForSeconds(RestTime);
        }

        float time = fought;
        float best = PlayerPrefs.GetFloat(BestKey, 0f);
        bool record = best <= 0f || time < best;
        if (record)
        {
            PlayerPrefs.SetFloat(BestKey, time);
            PlayerPrefs.Save();
        }
        while (PlayerUltimate.AnyActive || health.GetComponent<PlayerExecution>().IsActive) yield return null; // 마지막 처형이 끝난 뒤 정리
        yield return new WaitForSeconds(1f);
        Restore();
        Show("모두 베었다", $"{Clock(time)}  ·  {(record ? "최고 기록" : "최고 " + Clock(best))}  ·  장비 {Gear.OwnedCount} / {Gear.All.Length}  ·  I 장비창  ·  F7 한 번 더", Good, 8f);
    }

    static string Clock(float t) => $"{(int)t / 60}:{(int)t % 60:00}";

    int AliveCount()
    {
        int n = 0;
        foreach (EnemySwordsman e in enemies)
            if (e != null && e.IsAlive) n++;
        return n;
    }

    // 적은 길을 찾지 못하고 곧장 걸어옴 → 바위 · 울타리에 막힌 채 시간이 지나거나 너무 멀어지면 플레이어 곁으로 다시 부름
    const float BlockedTime = 3f, CheckInterval = 0.25f;
    readonly Dictionary<EnemySwordsman, float> blocked = new Dictionary<EnemySwordsman, float>();
    float nextCheck;

    void CallBack()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + CheckInterval;
        Vector3 me = health.transform.position;
        foreach (EnemySwordsman e in enemies)
        {
            if (e == null || !e.CanBeTargeted) continue;
            Vector3 gap = e.transform.position - me;
            float far = new Vector2(gap.x, gap.z).magnitude;
            bool lost = Mathf.Abs(gap.y) > 6f || far > 26f;
            if (!lost && (far < 2.5f || CanWalk(me, e.transform.position)))
            {
                blocked.Remove(e);
                continue;
            }
            if (!blocked.TryGetValue(e, out float since)) blocked[e] = since = Time.time;
            if (!lost && Time.time - since < BlockedTime) continue;
            blocked.Remove(e);
            Vector3 pos = OpenSpot(me, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward);
            var body = e.GetComponent<CharacterController>();
            body.enabled = false;
            e.transform.position = pos;
            body.enabled = true;
            ThunderBolt3D.StrikeDark(pos + Vector3.up * 14f, pos, 0.8f, 2);
        }
    }

    bool CanWalk(Vector3 from, Vector3 to)
    {
        Vector3 end = walls.ClampByObstacles(from, new Vector3(to.x, from.y, to.z));
        return new Vector2(end.x - to.x, end.z - to.z).magnitude < 1.2f;
    }

    // 그 방향으로 걸어올 수 있는 자리. 막혀 있으면 조금씩 돌려 찾고, 끝내 없으면 막힌 곳 바로 앞
    Vector3 OpenSpot(Vector3 from, Vector3 dir)
    {
        for (int i = 0; i < 12; i++)
        {
            Vector3 pos = from + Quaternion.Euler(0f, (i % 2 == 0 ? 15f : -15f) * i, 0f) * dir * SpawnRadius;
            if (CanWalk(from, pos)) return BossDuel.GroundAt(pos, from.y);
        }
        return BossDuel.GroundAt(walls.ClampByObstacles(from, from + dir * SpawnRadius), from.y);
    }

    // 플레이어를 둘러싸고 낙뢰와 함께 나타남. 강적은 바라보는 쪽 앞에
    void Spawn(string group, Named leader)
    {
        enemies.Clear();
        EnemySwordsman.MaxAttackers = wave >= 3 ? 4 : wave >= 1 ? 3 : 2;
        blocked.Clear();
        Vector3 from = health.transform.position;
        Vector3 forward = Camera.main != null ? Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized : health.transform.forward;
        int count = group.Length + 1;
        for (int i = 0; i < count; i++)
        {
            bool isLeader = i == 0;
            char kind = isLeader ? leader.kind : group[i - 1];
            Vector3 dir = Quaternion.Euler(0f, 360f * i / count, 0f) * forward;
            Vector3 pos = OpenSpot(from, dir);
            GameObject prefab = kind == 'c' ? charger : kind == 'g' ? guardian : kind == 'w' ? elite : swordsman;
            var e = Instantiate(prefab, pos, Quaternion.LookRotation(-dir, Vector3.up)).GetComponent<EnemySwordsman>();
            e.DisableRespawn();
            e.MarkTemporary();
            e.ApplyScaling(isLeader ? leader.health : 1f, 1.3f, 0f); // 경험치는 주지 않음 (본편 성장과 섞이지 않게)
            if (isLeader) Lead(e, leader);
            e.Alert();
            e.HoldFor(0.7f + 0.15f * i);
            enemies.Add(e);
            ThunderBolt3D.StrikeDark(pos + Vector3.up * 14f, pos, isLeader ? 1.6f : 0.8f, isLeader ? 4 : 2);
        }
    }

    void Lead(EnemySwordsman e, Named leader)
    {
        e.name = leader.name;
        e.Wear(System.Array.ConvertAll(leader.gear, Gear.Get));
        e.ShowAsBoss(leader.name, LeaderExecution);
        e.Died += fallen =>
        {
            Vector3 at = fallen.transform.position;
            Vector3 side = Vector3.Cross(Vector3.up, at - health.transform.position).normalized;
            int n = 0;
            foreach (GearId id in leader.gear)
            {
                if (Gear.Owns(id)) continue;
                Vector3 spot = at + side * (n++ == 0 ? 0.9f : -0.9f);
                if (!CanWalk(health.transform.position, spot)) spot = at;
                GearDrop.Spawn(id, at, BossDuel.GroundAt(spot, at.y), health.transform);
            }
        };
    }

    void OnPlayerDied()
    {
        if (!running) return;
        StopAllCoroutines();
        Show("쓰러졌다", $"{Leaders[wave].name}에게  ·  모은 장비는 남는다  ·  F7 다시", ArtColor, 6f);
        Invoke(nameof(Restore), 1.5f); // 연습장이 일으켜 세우기 전에 치움
    }

    public void Cancel(string message = null)
    {
        if (!running) return;
        StopAllCoroutines();
        CancelInvoke();
        Restore();
        if (message != null) Show(message, "F7 다시 시작", Muted, 2.5f);
    }

    void Restore()
    {
        running = false;
        steal.enabled = false; // 빼앗은 기술도 잃음
        GearDrop.CollectAll();
        foreach (EnemySwordsman e in enemies)
            if (e != null && e.IsAlive) Destroy(e.gameObject);
        enemies.Clear();
        foreach (GameObject go in hidden)
            if (go != null) go.SetActive(true);
        hidden.Clear();
        EnemySwordsman.MaxAttackers = savedAttackers;
        mode.DuelRules = false;
    }

    // 가라앉는 중인 시체는 숨기면 지우는 코루틴이 끊겨, 도전이 끝날 때 선 채로 되살아나 남음 → 바로 지움
    void Hide(EnemySwordsman e)
    {
        if (!e.IsCorpse)
        {
            Hide(e.gameObject);
            return;
        }
        e.gameObject.SetActive(false); // 정리(OnDisable)는 새 적이 나오기 전에
        Destroy(e.gameObject);
    }

    void Hide(GameObject go)
    {
        if (!go.activeSelf) return;
        go.SetActive(false);
        hidden.Add(go);
    }

    // ===== 문구 (기술 아이콘과 머리 위 표시는 StealHud) =====
    Text title, subtitle;
    float messageUntil;

    void BuildUi()
    {
        Canvas canvas = UIKit.CreateCanvas(transform, "StealArenaCanvas", 26);
        title = UIKit.Text(canvas.transform, "", font, 58, Color.white, TextAnchor.MiddleCenter);
        UIKit.Place(title.rectTransform, 0f, 250f, 1920f, 80f);
        subtitle = UIKit.Text(canvas.transform, "", font, 26, Muted, TextAnchor.MiddleCenter);
        UIKit.Place(subtitle.rectTransform, 0f, 305f, 1920f, 40f);
        foreach (Text text in new[] { title, subtitle }) text.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
    }

    void Show(string head, string body, Color color, float seconds)
    {
        title.text = head;
        title.color = color;
        subtitle.text = body;
        messageUntil = Time.unscaledTime + seconds;
    }

    void LateUpdate()
    {
        float a = Mathf.Clamp01((messageUntil - Time.unscaledTime) * 2f);
        title.color = new Color(title.color.r, title.color.g, title.color.b, a);
        subtitle.color = new Color(Muted.r, Muted.g, Muted.b, a);
    }
}
