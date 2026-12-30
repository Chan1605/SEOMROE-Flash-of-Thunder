using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// 흑뢰의 제단의 진행 (씬에 있음 · Editor/AltarRegionSetup이 만듦). 싸움의 규칙은 EnemySwordsman.Black, 지역 공통은 RegionDirector
//  하늘: 1 · 2막은 비 내리는 밤 → 3막은 모든 불이 꺼진 어둠 → 흑뢰를 베면 새벽. 어둠 밑에 새벽을 미리 깔아 두어 걷히는 대로 드러남
//  힘: 막을 끝낼 때마다 BlackPower. 쓰러져 다시 도전하면 도달한 막부터, 빼앗은 힘도 그대로. 제단을 떠나면 처음부터
//  끝: 첫 토벌이면 BossCleared 표시 + 스킬 포인트 → 떠날 때 엔딩 크레딧 → 새벽의 마을
public class BlackAltar : MonoBehaviour
{
    [SerializeField] Material dawnSky;
    [SerializeField] VolumeProfile dawnGrade;
    [SerializeField] Volume grade;

    const int FirstPoints = 3;
    const string EndingFlag = "JourneyEnded"; // 이 길의 엔딩을 봤다는 표시. 예전 본편에서 엔딩을 본 저장본도 여기서는 다시 봄
    static readonly Color Stolen = new Color(1f, 0.46f, 0.38f);

    struct Look
    {
        public Color sun, fog, sky, side, floor;
        public float intensity, density;
        public Quaternion angle;
        public Material dome;
        public VolumeProfile grade;

        public static Look Now(Volume v)
        {
            Light s = RenderSettings.sun;
            return new Look
            {
                sun = s != null ? s.color : Color.white, intensity = s != null ? s.intensity : 1f, angle = s != null ? s.transform.rotation : Quaternion.identity,
                fog = RenderSettings.fogColor, density = RenderSettings.fogDensity, dome = RenderSettings.skybox,
                grade = v != null ? v.sharedProfile : null,
                sky = RenderSettings.ambientSkyColor, side = RenderSettings.ambientEquatorColor, floor = RenderSettings.ambientGroundColor,
            };
        }

        public void Apply(Volume v)
        {
            Light s = RenderSettings.sun;
            if (v != null && grade != null) v.sharedProfile = grade;
            if (s != null)
            {
                s.color = sun;
                s.intensity = intensity;
                s.transform.rotation = angle;
            }
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = density;
            RenderSettings.skybox = dome;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = side;
            RenderSettings.ambientGroundColor = floor;
        }
    }

    RegionDirector director;
    Font font;
    Look storm, dawn;
    GameObject weather;
    UltimateFx titles;
    int reached = 1;
    bool ending;

    public int Reached => reached;
    public string Epilogue { get; private set; } = "벼락이 멎었다";

    // 떠나기 전에 엔딩을 볼 차례인지
    public bool EndingWaits => Progress.BossDown(director.Land.Index) && !RunState.HasFlag(EndingFlag);

    // RegionDirector가 적을 세우기 전에 부름
    public void Init(RegionDirector owner, Font face, bool bossWaits)
    {
        director = owner;
        font = face;
        titles = FindAnyObjectByType<UltimateFx>();
        storm = Look.Now(grade);
        dawn = new Look
        {
            sun = new Color(1f, 0.83f, 0.68f), intensity = storm.intensity * 1.5f, angle = Quaternion.Euler(50f, 28f, 0f), // 둘러선 절벽을 넘어 마당까지 드는 해
            fog = new Color(0.66f, 0.55f, 0.52f), density = 0.011f, dome = dawnSky != null ? dawnSky : storm.dome, grade = dawnGrade,
            sky = new Color(1.6f, 1.5f, 1.55f), side = new Color(1.25f, 1.13f, 1.08f), floor = new Color(0.6f, 0.52f, 0.46f),
        };
        EnemySwordsman.ActBegan += OnActBegan;
        EnemySwordsman.ActEnded += OnActEnded;
        if (bossWaits) Rain(true);
        else dawn.Apply(grade);
    }

    void OnDestroy()
    {
        EnemySwordsman.ActBegan -= OnActBegan;
        EnemySwordsman.ActEnded -= OnActEnded;
        BlackPower.Set(0);
    }

    // 방금 세운 흑뢰를 도달한 막부터 시작하게 함
    public void Prepare(EnemySwordsman boss)
    {
        boss.BeginAtAct(reached);
        boss.Died += _ => OnFallen();
    }

    // 쓰러지거나 쉼 → 다시 비 내리는 밤
    public void Restart()
    {
        if (!Quests.LeaderPresent(director.Land.Index, 0)) return;
        storm.Apply(grade);
        Rain(true);
    }

    void Rain(bool on)
    {
        if (on == (weather != null)) return;
        if (on)
        {
            weather = new GameObject("AltarWeather");
            weather.AddComponent<DungeonWeather>();
            return;
        }
        Destroy(weather);
        weather = null;
    }

    void OnActBegan(EnemySwordsman boss, int act)
    {
        reached = Mathf.Max(reached, act);
        BlackPower.Set(reached - 1);
        if (act == 3)
        {
            Rain(false);
            dawn.Apply(null); // 어둠 밑에 깔아 둠 (색감은 벤 뒤에)
            if (director.Dark != null) director.Dark.NightFalls();
        }
        StartCoroutine(Title(act));
    }

    IEnumerator Title(int act)
    {
        yield return new WaitForSeconds(0.7f);
        if (titles != null) titles.ShowTitle(act == 2 ? "雷" : "闇", act == 2 ? "2막  ·  벼락" : "3막  ·  어둠", 2.2f);
        yield return new WaitForSeconds(2.6f);
        if (act == 2) director.Announce("", "벼락은 흑뢰도 가리지 않는다  ·  곁으로 끌어들여라", Stolen, 5f);
        else director.Announce("", "석등에 번개를 튀겨라  ·  빛이 흑뢰를 끌어낸다", Stolen, 5f);
    }

    void OnActEnded(EnemySwordsman boss, int act)
    {
        if (act >= 3) return;
        reached = Mathf.Max(reached, act + 1);
        StartCoroutine(TakePower(boss, act));
    }

    // 처형한 칼로 검은 번개가 빨려 들어옴
    IEnumerator TakePower(EnemySwordsman boss, int act)
    {
        Transform player = director.Player;
        for (int i = 0; i < 7; i++)
        {
            if (boss == null) yield break;
            Vector3 from = boss.transform.position + Vector3.up * (1.1f + Random.Range(-0.5f, 0.7f)) + Random.insideUnitSphere * 0.5f;
            StealFx.Bolt(from, player.position + Vector3.up * 1.2f + Random.insideUnitSphere * 0.2f, 0.12f, 2, 0.22f, StealFx.Foe);
            yield return new WaitForSeconds(0.09f);
        }
        BlackPower.Set(act);
        PlayerThunder thunder = player.GetComponent<PlayerThunder>();
        if (thunder != null) thunder.Add(10f); // 가득
        ThunderBolt3D.StrikeDark(player.position + Vector3.up * 26f, player.position, 1.6f, 4);
        StealFx.Shock(player.position + Vector3.up, 2.6f, 1f, StealFx.Foe);
        if (act == 1) director.Announce("검은 번개를 빼앗았다", "Q로 벤 자리에 검은 낙뢰가 한 번 더 떨어진다", Stolen, 4.5f);
        else director.Announce("뇌광 연참을 빼앗았다", "X  번개가 되어 세 번 꿰뚫는다  ·  지나간 석등에 불이 붙는다", Stolen, 5.5f);
    }

    void OnFallen()
    {
        reached = 1;
        bool first = Progress.Kills(director.Land.Index)[0] <= 1; // 예전 본편의 흑뢰를 벤 것과는 따로
        RunState.SetFlag(BossReward.ClearedFlag);
        if (first) SkillTree.AddPoints(FirstPoints);
        StartCoroutine(Brighten());
        Epilogue = first ? $"벼락이 멎고 새벽이 왔다  ·  스킬 포인트 +{FirstPoints}" : "벼락이 멎고 새벽이 왔다";
    }

    IEnumerator Brighten()
    {
        yield return new WaitForSeconds(1.3f); // 어둠이 걷히기 시작할 때 (RegionDirector.Cleared)
        if (grade != null && dawnGrade != null) grade.sharedProfile = dawnGrade;
    }

    // 첫 토벌 뒤 떠날 때: 엔딩 크레딧을 보고 나서
    public void PlayEnding(System.Action then)
    {
        if (ending) return;
        ending = true;
        RunState.SetFlag(EndingFlag);
        EndingCredits.Play(font, font, () =>
        {
            ending = false;
            Time.timeScale = 1f;
            then();
        });
    }

    void LateUpdate()
    {
        if (ending) Time.timeScale = 0f;
    }
}
