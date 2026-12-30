using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 탐색형 지역(산문 숲 · 뇌운 협곡) 진행. 배치는 RegionMap(씬 이름으로 고름), 씬 연결은 Tools/Setup/Forest Region · Gorge Region
//  구역 웨이브가 없음: 적은 처음부터 길에 흩어져 있고, 결계는 지역 보스 마당에만 침
//  장소를 찾으면 이름을 알리고 지도(M)에 남김 · 상자와 이름 있는 강적은 장비를 줌 · 골짜기 문은 안쪽에서만 열림(지름길)
//  화톳불에서 쉬거나 쓰러지면 보통 적은 되살아나고, 이름 있는 강적 · 상자 · 열어 둔 문은 그대로
//  마을에서 이어진 진행 그대로 들어옴: 레벨 · 스킬 · 장비 · 찾은 곳 · 연 상자 · 벤 강적이 남고, 화톳불 · 강적 · 구출 뒤에 저장
//  적은 플레이어 레벨에 맞춰 조금씩 단단해짐. 이름 있는 강적은 마을에서 다시 수배를 맡아야 더 강해져 돌아옴
public class RegionDirector : MonoBehaviour
{
    [SerializeField] Font font;
    [SerializeField] GameObject swordsman, charger, guardian, elite;
    [SerializeField] GameObject archer, shade, shaman; // 궁수 a · 자객 n · 주술사 m (Tools/Setup/New Enemies)
    [SerializeField] GameObject regionBoss; // 전용 보스가 있는 지역만 (무리 종류 b)
    [SerializeField] GameObject[] bossBarriers;
    [SerializeField] GameObject door;
    [SerializeField] Shrine[] shrines;
    [SerializeField] RegionChest[] chests;

    public static RegionDirector Instance { get; private set; }

    const float LeaderExecution = 0.25f, LeaderSkill = 0.15f; // 이름 있는 강적이 처형 한 번 · 비틀거릴 때 Q 한 번에 잃는 최대 체력 비율
    const float DeathDelay = 2.6f, UseRange = 2.4f, DoorRange = 3.4f, ExitRange = 2.6f;
    const int StartPoints = 3;
    public const string TownReturn = "VillagePortals/Portal_Forest/Arrive"; // 마을에서 서는 자리
    const float HealthPerLevel = 0.07f, DamagePerLevel = 0.03f; // 적: 플레이어 레벨마다
    const float HealthPerRank = 0.35f, DamagePerRank = 0.15f;   // 강적: 다시 수배된 횟수마다
    const int MaxRank = 5, HerbsShown = 8;

    static readonly Color Muted = new Color(0.85f, 0.87f, 0.92f);
    static readonly Color Good = new Color(1f, 0.86f, 0.4f);
    static readonly Color Danger = new Color(1f, 0.45f, 0.32f);
    static readonly Color Hidden = new Color(0.62f, 0.95f, 0.75f);

    class Band
    {
        public RegionMap.Group data;
        public EnemyPack pack;
        public EnemySwordsman leader;
        public int index;
        public bool leaderDown, met;
    }

    class Captive
    {
        public Quests.Def quest;
        public Villager person;
        public Band guards;
        public bool freed;
    }

    RegionMap land;
    readonly List<Band> bands = new List<Band>();
    readonly List<(RegionMap.Link data, Transform at)> links = new List<(RegionMap.Link, Transform)>(); // 열린 포탈
    readonly List<Captive> captives = new List<Captive>();
    readonly List<GameObject> herbs = new List<GameObject>();
    RegionMapScreen map;
    RegionDark dark; // 어두운 지역에만 있음
    BlackAltar altar; // 흑뢰의 제단에만 있음
    PlayerStats stats;
    bool[] found => Progress.Found(land.Index); // 저장되는 값을 바로 씀
    PlayerHealth health;
    PlayerSteal steal;
    Transform player, exit;
    Vector3 checkpoint;
    Quaternion checkpointFacing;
    int savedAttackers, here = -1;
    bool dying, doorOpen, bossFight;

    public RegionMap Land => land;
    public RegionDark Dark => dark;
    public bool BossFight => bossFight;
    public Transform Player => player;
    public bool DoorOpen => doorOpen;
    public Shrine[] Shrines => shrines;
    public RegionChest[] Chests => chests;
    public bool Found(int spot) => found[spot];
    public int LastShrine { get; private set; }

    public IEnumerable<(string name, Vector3 at, bool down, bool met)> Leaders()
    {
        foreach (Band b in bands)
            if (b.data.leader != null) yield return (b.data.leader, World(land.Place(b.data)), b.leaderDown, b.met);
    }

    void Awake()
    {
        Instance = this;
        land = RegionMap.Current ?? ForestMap.Map;
        savedAttackers = EnemySwordsman.MaxAttackers;
    }

    void Start()
    {
        health = FindAnyObjectByType<PlayerHealth>();
        player = health.transform;
        exit = transform.Find("RegionExit");
        checkpoint = player.position;
        checkpointFacing = player.rotation;

        if (!RunState.HasProgress) SkillTree.Activate(StartPoints); // 에디터에서 이 씬을 바로 켰을 때
        stats = player.GetComponent<PlayerStats>();
        Gear.SetActive(true);
        steal = player.GetComponent<PlayerSteal>(); // 보통은 씬이 열릴 때 들고 온 기술과 함께 붙어 있음
        if (steal == null) steal = player.gameObject.AddComponent<PlayerSteal>();
        player.gameObject.AddComponent<PlayerGear>();
        gameObject.AddComponent<GearHud>().Init(font, health);
        gameObject.AddComponent<ProgressHud>().Init(font);
        health.HealFull();
        health.Died += OnPlayerDied;
        Shrine.Rested += OnRested;

        foreach (GameObject b in bossBarriers) b.SetActive(false);
        foreach (RegionChest c in chests) if (Progress.Chests(land.Index)[c.Index]) c.OpenAtOnce();
        altar = GetComponent<BlackAltar>();
        if (altar != null) altar.Init(this, font, Quests.LeaderPresent(land.Index, 0));
        doorOpen = Progress.Door(land.Index);
        if (doorOpen && door != null) SetDoor(1f);
        foreach (RegionMap.Group g in land.groups)
        {
            var band = new Band { data = g, index = bands.Count, leaderDown = g.leader != null && !Quests.LeaderPresent(land.Index, bands.Count) };
            bands.Add(band);
            Spawn(band);
        }
        PlaceCaptives();
        PlaceHerbs();
        Progress.Visit(land.Index);
        dark = GetComponent<RegionDark>();
        if (dark != null) dark.Init(this, player, bands.Exists(b => b.data.boss && !b.leaderDown));
        OpenLinks();
        if (land.rain) gameObject.AddComponent<DungeonWeather>();
        if (land.storms.Length > 0) gameObject.AddComponent<RegionStorm>().Init(land, player);
        if (exit != null)
            WarpPortalFx.Create(exit, exit.position + Vector3.up * 1.7f, Quaternion.identity, 1.3f, new Color(0.45f, 0.75f, 1.6f), new Color(0.02f, 0.06f, 0.2f), true).Open(0.8f);
        BuildUi();
        map = gameObject.AddComponent<RegionMapScreen>();
        map.Init(this, font);
        gameObject.AddComponent<RegionCulling>();
    }

    void OnDestroy()
    {
        if (health != null) health.Died -= OnPlayerDied;
        Shrine.Rested -= OnRested;
        Gear.SetActive(false);
        EnemyPack.InCombat = false;
        EnemySwordsman.MaxAttackers = savedAttackers;
        if (Instance == this) Instance = null;
    }

    // 떠나거나 저장하기 직전 (Progress.Capture)
    public void Store()
    {
        Progress.SetMap(land.Index, doorOpen, map != null ? map.Store() : Progress.Fog(land.Index));
        foreach (RegionChest c in chests) if (c.Opened) Progress.Chests(land.Index)[c.Index] = true;
    }

    public static Vector3 World(Vector2 p)
    {
        var at = new Vector3(p.x, 0f, p.y);
        Terrain t = Terrain.activeTerrain;
        if (t != null) at.y = t.SampleHeight(at) + t.transform.position.y;
        return at;
    }

    // ===== 적 =====
    void Spawn(Band band)
    {
        RegionMap.Group g = band.data;
        if (band.pack != null)
            foreach (EnemySwordsman e in band.pack.Members)
                if (e != null && e.IsAlive) Destroy(e.gameObject);

        Vector3 center = World(land.Place(g));
        var pack = band.pack = new EnemyPack { Center = center, Asleep = g.boss, Leash = g.boss ? 200f : 36f };
        pack.Changed += p => OnPackChanged(band);
        band.leader = null;
        bool leads = g.leader != null && !band.leaderDown;
        int rank = leads ? Rank(band) : 0;
        string kinds = (leads ? g.leaderKind.ToString() : "") + g.kinds + (rank >= 1 && altar == null ? "s" : "") + (rank >= 3 && altar == null ? "g" : ""); // 다시 수배된 강적은 부하도 늘어남
        int level = stats != null ? stats.Level - 1 : 0;
        float tough = (1f + HealthPerLevel * level) * land.health, sharp = (1f + DamagePerLevel * level) * land.damage;
        for (int i = 0; i < kinds.Length; i++)
        {
            bool isLeader = leads && i == 0;
            float around = (i * 360f / kinds.Length + 40f) * Mathf.Deg2Rad;
            float ring = isLeader || kinds.Length == 1 ? 0f : g.trail >= 0 ? 1.6f : 3.6f; // 길은 좁아서 모여 있음
            Vector3 pos = center + new Vector3(Mathf.Sin(around), 0f, Mathf.Cos(around)) * ring;
            if (UnityEngine.AI.NavMesh.SamplePosition(pos, out UnityEngine.AI.NavMeshHit hit, 6f, UnityEngine.AI.NavMesh.AllAreas)) pos = hit.position;
            GameObject prefab = kinds[i] == 'b' ? regionBoss : kinds[i] == 'c' ? charger : kinds[i] == 'g' ? guardian : kinds[i] == 'w' ? elite
                : kinds[i] == 'a' ? archer : kinds[i] == 'n' ? shade : kinds[i] == 'm' ? shaman : swordsman;
            if (prefab == null) prefab = swordsman; // 셋업 전
            var e = Instantiate(prefab, pos, Quaternion.Euler(0f, isLeader ? 180f : Random.Range(0f, 360f), 0f)).GetComponent<EnemySwordsman>();
            e.DisableRespawn();
            e.MarkTemporary();
            float body = e.IsBoss ? 1f : tough; // 보스는 플레이어 레벨에 맞춰 스스로 단단해짐
            e.ApplyScaling(body * (isLeader ? g.health * (1f + HealthPerRank * rank) : 1f), sharp * (isLeader ? g.damage * (1f + DamagePerRank * rank) : 1f), isLeader && !e.IsBoss ? 5f : 1f);
            char kind = kinds[i];
            if (!isLeader) e.Died += fallen => IronDrop.Burst(fallen.transform.position, kind == 'g' || kind == 'w' || kind == 'm' ? 2 : kind == 'c' || kind == 'a' || kind == 'n' || Random.value < 0.7f ? 1 : 0, 0, player);
            e.JoinPack(pack, isLeader ? 0f : g.trail >= 0 ? 2.5f : 5f);
            if (isLeader) Lead(band, e);
            if (isLeader && altar != null) altar.Prepare(e);
        }
    }

    // 석등이 켜져 들킴: 둘레의 무리가 달려듦 (잠든 보스는 빼고)
    public void Rouse(Vector3 at, float reach)
    {
        foreach (Band b in bands)
            if (!b.pack.Asleep && Vector3.Distance(b.pack.Center, at) <= reach) b.pack.Engage();
    }

    // 멀리 있는 무리는 잠깐 꺼 둠 (숲 너머에서 보이지 않음). 싸우는 중이거나 쫓아오는 무리는 그대로
    const float SleepRange = 72f, WakeRange = 62f;
    float nextRest;

    void RestFarBands()
    {
        if (Time.time < nextRest) return;
        nextRest = Time.time + 0.25f;
        foreach (Band b in bands)
        {
            float d = Vector3.Distance(b.pack.Center, player.position);
            foreach (EnemySwordsman e in b.pack.Members)
            {
                if (e == null || !e.IsAlive) continue;
                bool on = b.pack.Engaged || (e.gameObject.activeSelf ? d < SleepRange : d < WakeRange);
                if (e.gameObject.activeSelf != on) e.gameObject.SetActive(on);
            }
        }
    }

    // 이 강적을 잡고 보고한 횟수 = 다시 돌아온 횟수
    int Rank(Band band)
    {
        Quests.Def d = Quests.Wanted(land.Index, band.index);
        return d == null ? 0 : Mathf.Min(MaxRank, Quests.Done(d.id));
    }

    string LeaderName(Band band)
    {
        int rank = Progress.Kills(land.Index)[band.index] == 0 ? 0 : Rank(band);
        return band.data.leader + (rank > 0 ? "  " + Quests.Rank(rank) : "");
    }

    void Lead(Band band, EnemySwordsman e)
    {
        band.leader = e;
        e.name = band.data.leader;
        e.Wear(System.Array.ConvertAll(band.data.gear, Gear.Get));
        if (band.data.wears != null) e.Wear(System.Array.ConvertAll(band.data.wears, Gear.Get));
        e.Died += fallen =>
        {
            band.leaderDown = true;
            Progress.Kills(land.Index)[band.index]++;
            Progress.Touch();
            Vector3 at = fallen.transform.position;
            IronDrop.Burst(at, 5, 1, player);
            Vector3 side = Vector3.Cross(Vector3.up, at - player.position).normalized;
            int n = 0;
            foreach (GearId id in band.data.gear)
                if (!Gear.Owns(id)) GearDrop.Spawn(id, at, BossDuel.GroundAt(OnPath(at + side * (n++ == 0 ? 0.9f : -0.9f), at), at.y), player);
            int scrolls = Progress.Kills(land.Index)[band.index] == 1 ? Arts.ScrollsFrom(land, band.data) : 0;
            Arts.AddScrolls(scrolls);
            if (scrolls > 0) Sfx.Play("World/scroll", 0.6f, 1f, 1.1f);
            if (band.data.boss) StartCoroutine(Cleared());
            else Show($"{Quests.With(band.data.leader, "을", "를")} 베었다", scrolls > 0 ? $"기술 비급 +{scrolls}  ·  화톳불에서 기술을 키울 수 있다" : n > 0 ? "지니고 있던 장비를 떨어뜨렸다" : "뇌철과 징표를 남겼다", Good, 3.5f);
            StartCoroutine(SaveSoon());
        };
    }

    static Vector3 OnPath(Vector3 want, Vector3 fallback) =>
        UnityEngine.AI.NavMesh.SamplePosition(want, out UnityEngine.AI.NavMeshHit hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas) ? hit.position : fallback;

    void OnPackChanged(Band band)
    {
        EnemySwordsman e = band.leader;
        if (e == null) return;
        if (band.pack.Engaged)
        {
            e.ShowAsBoss(LeaderName(band), LeaderExecution, LeaderSkill);
            if (!band.met || band.data.boss) Show(LeaderName(band), band.data.boss ? "결계가 닫혔다" : "이름 있는 강적", Danger, 3f);
            band.met = true;
        }
        else e.LeaveBossBar();
    }

    void Update()
    {
        if (player == null) return;
        bool fighting = false;
        int foes = 0;
        foreach (Band b in bands)
        {
            b.pack.Tick(player.position, health.IsDead);
            if (!b.pack.Engaged) continue;
            fighting = true;
            foes += b.pack.AliveCount;
        }
        RestFarBands();
        EnemyPack.InCombat = fighting;
        EnemySwordsman.MaxAttackers = foes >= 4 ? 3 : 2;
        if (health.IsDead || SceneTransition.Busy) { SetPrompt(null); return; }

        if (player.position.y < -25f) MovePlayer(checkpoint, checkpointFacing); // 지형 밖으로 떨어졌을 때
        Discover();
        WatchBoss();
        Interact();
    }

    // ===== 장소 =====
    void Discover()
    {
        int spot = land.SpotAt(new Vector2(player.position.x, player.position.z), -1f);
        if (spot == here) return;
        here = spot;
        if (altar != null && spot == AltarMap.Fire) // 결전장까지 다시 뛰지 않게 화톳불에 닿기만 해도 여기서 일어섬
        {
            checkpoint = OnPath(World(land.spots[spot].at), player.position);
            checkpointFacing = Quaternion.LookRotation(Vector3.ProjectOnPlane(World(land.spots[land.bossYard].at) - checkpoint, Vector3.up));
        }
        if (spot < 0 || found[spot]) return;
        found[spot] = true;
        RegionMap.Spot s = land.spots[spot];
        Sfx.Play(s.hidden ? "World/hidden" : "World/place", s.hidden ? 0.6f : 0.45f);
        if (s.hidden) Show(s.name, $"숨은 곳을 찾았다  ·  {s.sub}", Hidden, 4f);
        else Show(s.name, s.sub, Color.white, 3.2f);
    }

    public (int found, int total) CountSpots(bool hidden)
    {
        int n = 0, all = 0;
        for (int i = 0; i < found.Length; i++)
        {
            if (land.spots[i].hidden != hidden) continue;
            all++;
            if (found[i]) n++;
        }
        return (n, all);
    }

    public int OpenedChests
    {
        get
        {
            int n = 0;
            foreach (RegionChest c in chests) if (c.Opened) n++;
            return n;
        }
    }

    // ===== 지역 보스 =====
    void WatchBoss()
    {
        Band boss = bands.Find(b => b.data.boss);
        if (bossFight || boss == null || boss.leaderDown) return;
        RegionMap.Spot yard = land.spots[land.bossYard];
        if ((new Vector2(player.position.x, player.position.z) - yard.at).magnitude > yard.radius - 3f) return;
        bossFight = true;
        Sfx.Play("World/barrier", 0.75f);
        foreach (GameObject b in bossBarriers) b.SetActive(true);
        boss.pack.Asleep = false;
        boss.pack.Engage();
    }

    // ===== 다른 지역으로 가는 포탈 =====
    public bool LinkOpen(RegionMap.Link l)
    {
        RegionMap to = RegionMap.Of(l.scene);
        return Application.CanStreamedLevelBeLoaded(l.scene) && (l.afterBoss ? Progress.BossDown(land.Index) : to != null && Progress.Visited(to.Index));
    }

    void OpenLinks()
    {
        foreach (RegionMap.Link l in land.links)
        {
            if (!LinkOpen(l) || links.Exists(o => o.data == l)) continue;
            var at = new GameObject("RegionLink").transform;
            at.SetParent(transform, false);
            at.position = OnPath(World(land.spots[l.spot].at + l.offset), World(land.spots[l.spot].at));
            Vector2 inward = -l.offset;
            bool town = RegionMap.Of(l.scene) == null;
            WarpPortalFx.Create(at, at.position + Vector3.up * 1.7f, Quaternion.Euler(0f, Mathf.Atan2(inward.x, inward.y) * Mathf.Rad2Deg, 0f), 1.3f,
                town ? new Color(0.45f, 0.75f, 1.6f) : new Color(0.95f, 0.65f, 1.9f), town ? new Color(0.02f, 0.06f, 0.2f) : new Color(0.08f, 0.03f, 0.2f), true).Open(0.8f);
            links.Add((l, at));
        }
    }

    void Follow(RegionMap.Link l) => Go(l.scene, RegionMap.Of(l.scene) == null ? TownReturn : null);

    void Go(string scene, string arrive)
    {
        if (altar != null && altar.EndingWaits) altar.PlayEnding(() => SceneTransition.Load(scene, true, arrive));
        else SceneTransition.Load(scene, true, arrive);
    }

    IEnumerator Cleared()
    {
        yield return new WaitForSeconds(1.2f);
        if (dark != null) yield return dark.Dawn(player.position);
        bossFight = false;
        OpenLinks();
        foreach (GameObject b in bossBarriers) b.SetActive(false);
        Sfx.Play("World/cleared", 0.8f);
        (int spots, int all) = CountSpots(false);
        (int secret, int secrets) = CountSpots(true);
        RegionMap.Link road = System.Array.Find(land.links, l => l.afterBoss && RegionMap.Of(l.scene) != null);
        bool first = road != null && Progress.Kills(land.Index)[land.BossGroup] == 1;
        int scrolls = Progress.Kills(land.Index)[land.BossGroup] == 1 ? Arts.ScrollsFrom(land, land.groups[land.BossGroup]) : 0;
        Show(land.cleared, altar != null ? altar.Epilogue : (scrolls > 0 ? $"기술 비급 +{scrolls}  ·  " : "") + (first ? $"{road.text} 가는 문이 열렸다  ·  마을 남쪽 문에서도 바로 갈 수 있다" : $"찾은 곳 {spots}/{all}  ·  숨은 곳 {secret}/{secrets}  ·  상자 {OpenedChests}/{chests.Length}"), Good, 7f);
    }

    // 떨어진 것을 줍고 숨 돌릴 틈을 두고 저장
    IEnumerator SaveSoon()
    {
        yield return new WaitForSeconds(4f);
        if (!SceneTransition.Busy && !health.IsDead) SaveGame.Save();
    }

    // ===== 구출 =====
    void PlaceCaptives()
    {
        foreach (Quests.Def d in Quests.All)
        {
            if (d.kind != QuestKind.Rescue || d.region != land.Index || !Quests.Taken(d.id)) continue;
            Band guards = bands[d.group];
            Vector3 at = OnPath(World(land.Place(guards.data) + (d.id == QuestId.RescueSmith ? new Vector2(-3.5f, 5.5f) : new Vector2(5f, 6f))), World(land.Place(guards.data)));
            Villager person = d.id == QuestId.RescueSmith ? VillageTown.Apprentice(at, 180f, transform) : VillageTown.Herbalist(at, 200f, transform);
            if (person == null) continue;
            person.Kneel();
            captives.Add(new Captive { quest = d, person = person, guards = guards });
        }
    }

    IEnumerator Free(Captive c)
    {
        c.freed = true;
        StealFx.Cut(c.person.transform.position + Vector3.up * 0.8f, player.right, 1.6f);
        yield return c.person.StandUp();
        Quests.Step(c.quest.id);
        Sfx.Play("Ui/reward", 0.55f);
        Show(c.quest.id == QuestId.RescueSmith ? "제자를 풀어 주었다" : "약초꾼을 풀어 주었다", "먼저 마을로 돌아간다. 의뢰판에 보고하자", Good, 4f);
        // 온 길을 따라 걸어 나가다 사라짐
        var way = new UnityEngine.AI.NavMeshPath();
        Vector3[] steps = UnityEngine.AI.NavMesh.CalculatePath(c.person.transform.position, exit != null ? exit.position : checkpoint, UnityEngine.AI.NavMesh.AllAreas, way) && way.corners.Length > 1
            ? way.corners : new[] { c.person.transform.position + Vector3.back * 20f };
        c.person.WalkAway(steps, 2.6f, null);
        SaveGame.Save();
        yield return new WaitForSeconds(9f);
        if (c.person != null) Destroy(c.person.gameObject);
    }

    // ===== 약초 =====
    static readonly (int spot, Vector2 offset)[] HerbSpots =
    {
        (ForestMap.Pond, new Vector2(-6f, 9f)), (ForestMap.Pond, new Vector2(9f, -7f)), (ForestMap.Raven, new Vector2(-9f, 6f)), (ForestMap.Raven, new Vector2(8f, -7f)),
        (ForestMap.Ruins, new Vector2(-10f, 2f)), (ForestMap.Prayer, new Vector2(-4f, -5f)), (ForestMap.Camp, new Vector2(-10f, 4f)), (ForestMap.Lanterns, new Vector2(-3f, 11f)), (ForestMap.Glade, new Vector2(8f, 8f)),
    };

    void PlaceHerbs()
    {
        if (land != ForestMap.Map || !Quests.Taken(QuestId.Herbs)) return;
        int start = Quests.Done(QuestId.Herbs) * 2; // 맡을 때마다 자리가 조금씩 바뀜
        for (int i = 0; i < HerbsShown; i++)
        {
            (int spot, Vector2 offset) = HerbSpots[(start + i) % HerbSpots.Length];
            Vector3 fallback = World(land.spots[spot].at);
            herbs.Add(HerbLook.Create(OnPath(World(land.spots[spot].at + offset), fallback), transform));
        }
    }

    public IEnumerable<Vector3> Herbs()
    {
        foreach (GameObject h in herbs) if (h != null) yield return h.transform.position;
    }

    void Pick(GameObject herb)
    {
        StealFx.Shock(herb.transform.position + Vector3.up * 0.4f, 1.4f, 0.6f, StealFx.Blue);
        herbs.Remove(herb);
        Sfx.Play("World/herb", 0.6f);
        Destroy(herb);
        Quests.Step(QuestId.Herbs);
        int n = Quests.Count(QuestId.Herbs), need = Quests.Get(QuestId.Herbs).need;
        DamageEvents.RaiseLabel(player.position + Vector3.up * 2.3f, $"약초 {n} / {need}", Hidden);
        if (n < need) return;
        foreach (GameObject h in herbs) Destroy(h);
        herbs.Clear();
        Show("약초를 다 모았다", "마을 의뢰판에 보고하자", Good, 3.5f);
    }

    // ===== E로 하는 일 =====
    void Interact()
    {
        string text = null;
        System.Action act = null;
        foreach (RegionChest c in chests)
            if (!c.Opened && Near(c.transform.position, UseRange)) { text = "상자 열기"; act = () => Open(c); }
        foreach (Captive c in captives)
        {
            if (c.freed || c.person == null || !Near(c.person.transform.position, UseRange)) continue;
            if (c.guards.pack.AliveCount > 0) { SetPrompt("지키는 자들을 먼저 베어야 한다", false); return; }
            text = "밧줄 끊기";
            act = () => StartCoroutine(Free(c));
        }
        foreach (GameObject h in herbs)
            if (h != null && Near(h.transform.position, 1.9f)) { text = "약초 캐기"; act = () => Pick(h); break; }
        if (!doorOpen && door != null && Near(door.transform.position, DoorRange))
        {
            if (door.transform.InverseTransformPoint(player.position).z < 0f) { text = "빗장 풀기"; act = OpenDoor; }
            else SetPrompt("반대편에서 빗장이 걸려 있다", false);
            if (act == null) return;
        }
        if (text == null && exit != null && Near(exit.position, ExitRange)) { text = "마을로 돌아가기"; act = Leave; }
        foreach (var l in links)
            if (text == null && !bossFight && Near(l.at.position, ExitRange)) { text = l.data.text; RegionMap.Link to = l.data; act = () => Follow(to); }
        SetPrompt(text);
        if (act == null) return;
        PlayerSteal.HoldKey(); // 이 앞에서는 E가 빼앗은 기술이 아님
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame && !GamePause.IsPaused) act();
    }

    bool Near(Vector3 at, float range)
    {
        Vector3 d = player.position - at;
        return new Vector2(d.x, d.z).magnitude < range && Mathf.Abs(d.y) < 3f;
    }

    void Open(RegionChest chest)
    {
        chest.Open();
        Progress.Chests(land.Index)[chest.Index] = true;
        RegionMap.Chest data = land.chests[chest.Index];
        IronDrop.Burst(chest.transform.position, data.iron, data.marks, player);
        GearId id = data.gear;
        Vector3 front = chest.transform.position + chest.transform.forward * 1.5f;
        if (id != GearId.None && !Gear.Owns(id)) GearDrop.Spawn(id, chest.Mouth - Vector3.up, BossDuel.GroundAt(front, front.y), player);
        else if (data.scroll)
        {
            Arts.AddScrolls(1);
            Sfx.Play("World/scroll", 0.65f, 1f, 0.5f);
            Show("기술 비급 +1", "화톳불에서 원하는 기술을 키울 수 있다" + (data.marks > 0 ? $"  ·  징표 {data.marks}" : ""), Good, 3f);
        }
        else if (data.marks > 0) Show("강적의 징표", $"뇌철 {data.iron}  ·  징표 {data.marks}", Good, 3f);
        else
        {
            SkillTree.AddPoints(1);
            Show("스킬 포인트 +1", "화톳불에서 쉬면서 쓸 수 있다", Good, 3f);
        }
    }

    void OpenDoor()
    {
        doorOpen = true;
        Sfx.At("World/door", door.transform.position, 0.85f);
        Show("지름길이 열렸다", land.shortcut, Hidden, 3.5f);
        StartCoroutine(SwingDoor());
    }

    IEnumerator SwingDoor()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.1f)
        {
            SetDoor(1f - Mathf.Pow(1f - t, 3f));
            yield return null;
        }
        SetDoor(1f);
    }

    void SetDoor(float open)
    {
        door.transform.Find("Bar").gameObject.SetActive(false);
        door.transform.Find("Block").gameObject.SetActive(false);
        door.transform.Find("Leaf_L").localRotation = Quaternion.Euler(0f, -100f * open, 0f);
        door.transform.Find("Leaf_R").localRotation = Quaternion.Euler(0f, 100f * open, 0f);
    }

    void Leave() => Go(VillagePortal.VillageScene, TownReturn);

    // 설정 메뉴의 VILLAGE로 떠날 때도 엔딩을 건너뛰지 않게
    public bool EndingWaits => altar != null && altar.EndingWaits;
    public void GoHome() => Leave();

    // ===== 쉬기 · 쓰러짐 =====
    void OnRested(Shrine shrine)
    {
        int i = System.Array.IndexOf(shrines, shrine);
        if (i < 0) return;
        LastShrine = i;
        checkpoint = OnPath(player.position, player.position);
        checkpointFacing = player.rotation;
        foreach (Band b in bands) Spawn(b);
        if (dark != null) dark.ResetYard();
        if (altar != null) altar.Restart();
    }

    void OnPlayerDied()
    {
        if (!dying) StartCoroutine(Fall());
    }

    IEnumerator Fall()
    {
        dying = true;
        yield return new WaitForSecondsRealtime(DeathDelay);
        GearDrop.CollectAll();
        bossFight = false;
        foreach (GameObject b in bossBarriers) b.SetActive(false);
        foreach (Band b in bands)
        {
            if (b.leader != null) b.leader.LeaveBossBar();
            Spawn(b);
        }
        if (dark != null) dark.ResetYard();
        if (altar != null) altar.Restart();
        MovePlayer(checkpoint, checkpointFacing);
        health.Revive();
        here = -1;
        dying = false;
        Show("다시 일어섰다", altar != null && altar.Reached > 1 ? $"흑뢰는 {altar.Reached}막에서 기다린다  ·  빼앗은 힘은 그대로다" : "적은 되살아났지만 얻은 것은 그대로다", Muted, 3.5f);
    }

    void MovePlayer(Vector3 to, Quaternion facing)
    {
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.SetPositionAndRotation(to + Vector3.up * 0.05f, facing);
        body.enabled = true;
    }

    // ===== 문구 =====
    Text title, subtitle, prompt, key;
    Image line, keyBox;
    float messageFrom, messageUntil;

    void BuildUi()
    {
        Canvas canvas = UIKit.CreateCanvas(transform, "RegionCanvas", 26);
        title = UIKit.Text(canvas.transform, "", UIKit.DisplayFont(font), 60, Color.white, TextAnchor.MiddleCenter);
        UIKit.Place(title.rectTransform, 0f, 250f, 1920f, 84f);
        line = UIKit.Image(canvas.transform, UIKit.SharedBrush, Color.clear);
        UIKit.Place(line.rectTransform, 760f, 298f, 400f, 5f);
        subtitle = UIKit.Text(canvas.transform, "", font, 26, Muted, TextAnchor.MiddleCenter);
        UIKit.Place(subtitle.rectTransform, 0f, 326f, 1920f, 40f);

        keyBox = UIKit.Image(canvas.transform, UIKit.RoundRect(64, 64, 4f, 2f), UIKit.Gold);
        UIKit.Place(keyBox.rectTransform, 880f, 880f, 44f, 44f);
        key = UIKit.Text(keyBox.transform, "E", font, 26, Color.white, TextAnchor.MiddleCenter);
        UIKit.Stretch(key.rectTransform);
        prompt = UIKit.Text(canvas.transform, "", font, 28, Color.white, TextAnchor.MiddleLeft);
        UIKit.Place(prompt.rectTransform, 938f, 880f, 700f, 44f);
        Text help = UIKit.Text(canvas.transform, "M 지도  ·  I 장비창", font, 20, new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleLeft);
        UIKit.Place(help.rectTransform, 56f, 788f, 500f, 30f);
        foreach (Text t in new[] { title, subtitle, prompt, help }) t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
        SetPrompt(null);
    }

    void SetPrompt(string text, bool usable = true)
    {
        prompt.text = text ?? "";
        keyBox.gameObject.SetActive(text != null && usable);
    }

    public void Announce(string head, string body, Color color, float seconds) => Show(head, body, color, seconds);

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
        subtitle.color = new Color(Muted.r, Muted.g, Muted.b, a);
        line.color = new Color(title.color.r, title.color.g, title.color.b, title.text.Length > 0 ? a * 0.6f : 0f);
    }
}
