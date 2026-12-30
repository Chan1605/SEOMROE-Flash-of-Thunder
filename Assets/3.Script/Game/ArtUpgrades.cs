using System;
using System.Collections.Generic;
using UnityEngine;

// 빼앗은 기술의 강화: 화톳불에서 비급으로 원하는 것을 찍음 (Arts). 시련에서는 카드로 고름 (ArtPicker). 수치만 오르는 게 아니라 기술의 모양이 바뀜
//  기술마다 세 가지 × 두 단계
//  효과는 PlayerSteal · StealWave가 Level()을 물어봐서 냄
public enum ArtUpgrade { Split, Return, Great, Chain, Trail, Quake, Reflect, Rampart, Drain,
    Volley, Skewer, Blasting, Hops, Echo, Siphon, Branch, Twice, Tempest } // 저장 순서: 뒤에만 추가

public static class ArtUpgrades
{
    public const int MaxLevel = 2;

    // ===== 단계별 수치 (0 = 강화 없음) =====
    // 검기
    public static int SplitWaves => Pick(ArtUpgrade.Split, 1, 3, 5);
    public const float SplitAngle = 22f;
    public static float ReturnDamage => Pick(ArtUpgrade.Return, 0f, 0.7f, 1f);   // 돌아오며 벨 때의 피해 비율
    public static float ReturnRefund => Pick(ArtUpgrade.Return, 0f, 0.25f, 0.5f); // 돌아온 검기를 받으면 줄어드는 재사용 시간 비율
    public static float GreatWidth => Pick(ArtUpgrade.Great, 1f, 1.35f, 1.7f);
    public static float GreatDamage => Pick(ArtUpgrade.Great, 1f, 1.25f, 1.5f);
    // 돌진 베기
    public static int ChainRushes => Pick(ArtUpgrade.Chain, 0, 1, 2);
    public static float TrailDamage => Pick(ArtUpgrade.Trail, 0f, 35f, 60f);
    public static float TrailRadius => Pick(ArtUpgrade.Trail, 0f, 2.2f, 2.8f);
    public static float QuakeRadius => Pick(ArtUpgrade.Quake, 0f, 1.4f, 2.6f);
    public static float QuakeDamage => Pick(ArtUpgrade.Quake, 1f, 1.25f, 1.5f);
    public static float QuakeLaunch => Pick(ArtUpgrade.Quake, 0f, 0.9f, 1.3f);
    // 철벽
    public static float ReflectDamage => Pick(ArtUpgrade.Reflect, 0f, 28f, 45f);
    public static float ReflectWidth => Pick(ArtUpgrade.Reflect, 0f, 2.4f, 3.4f);
    public static int RampartHits => Pick(ArtUpgrade.Rampart, 0, 1, 2);
    public static float RampartRadius => Pick(ArtUpgrade.Rampart, 0f, 1f, 2f);
    public static float DrainRatio => Pick(ArtUpgrade.Drain, 0f, 0.03f, 0.05f);
    // 쫓는 화살
    public static int VolleyDarts => Pick(ArtUpgrade.Volley, 5, 8, 11);
    public static int SkewerTargets => Pick(ArtUpgrade.Skewer, 0, 1, 2);         // 꿰뚫고 더 쫓아가는 수
    public static float BlastRadius => Pick(ArtUpgrade.Blasting, 0f, 1.8f, 2.6f);
    public static float BlastDamage => Pick(ArtUpgrade.Blasting, 0f, 0.25f, 0.4f); // 화살 피해의 비율
    // 그림자 베기
    public static int BlinkHops => Pick(ArtUpgrade.Hops, 4, 6, 8);
    public static float EchoDamage => Pick(ArtUpgrade.Echo, 0f, 0.5f, 0.85f);    // 잔상이 다시 벨 때의 피해 비율
    public static float SiphonGauge => Pick(ArtUpgrade.Siphon, 0f, 0.35f, 0.6f); // 하나 벨 때마다 차는 뇌기
    // 낙뢰 부름
    public static int BranchTargets => Pick(ArtUpgrade.Branch, 0, 1, 2);
    public const float BranchDamage = 0.4f;
    public static int StormRounds => Pick(ArtUpgrade.Twice, 1, 2, 3);
    public const float RoundDamage = 0.5f;                                       // 두 번째부터의 피해 비율
    public static float TempestRadius => Pick(ArtUpgrade.Tempest, 1f, 1.4f, 1.8f);
    public static float TempestDamage => Pick(ArtUpgrade.Tempest, 1f, 1.2f, 1.45f);

    static T Pick<T>(ArtUpgrade up, T none, T one, T two) => Level(up) >= 2 ? two : Level(up) == 1 ? one : none;

    // ===== 목록 =====
    public class Def
    {
        public ArtUpgrade id;
        public StolenArt art;
        public string name;
        public string[] desc; // Ⅰ · Ⅱ
    }

    public static readonly Def[] All =
    {
        new Def { id = ArtUpgrade.Split, art = StolenArt.Wave, name = "갈래 검기", desc = new[] { "검기가 세 갈래로 갈라져\n앞쪽을 부채꼴로 쓸어 낸다.", "검기가 다섯 갈래로 갈라져\n앞쪽 전부를 쓸어 낸다." } },
        new Def { id = ArtUpgrade.Return, art = StolenArt.Wave, name = "회귀 검기", desc = new[] { "검기가 끝에서 되돌아오며 한 번 더 벤다.\n돌아온 검기를 받으면 다음 검기가 빨라진다.", "되돌아오는 검기도 처음과 똑같이 강하다.\n받으면 다음 검기까지 절반만 기다린다." } },
        new Def { id = ArtUpgrade.Great, art = StolenArt.Wave, name = "거대 검기", desc = new[] { "검기가 1.35배 넓어지고\n피해가 1.25배가 된다.", "검기가 1.7배 넓어지고\n피해가 1.5배가 된다." } },
        new Def { id = ArtUpgrade.Chain, art = StolenArt.Charge, name = "연속 돌진", desc = new[] { "돌진 베기 직후 E를 다시 누르면\n곧바로 한 번 더 돌진한다.", "돌진 베기를 이어서\n세 번까지 돌진한다." } },
        new Def { id = ArtUpgrade.Trail, art = StolenArt.Charge, name = "폭연 궤적", desc = new[] { "꿰뚫고 지나온 길이\n잠시 뒤 차례로 폭발한다. (35)", "지나온 길의 폭발이\n더 넓고 강해진다. (60)" } },
        new Def { id = ArtUpgrade.Quake, art = StolenArt.Charge, name = "지진 베기", desc = new[] { "끝의 내려찍기가 훨씬 넓어지고\n적을 밖으로 날려 버린다.", "내려찍기가 무리 전체를 덮고\n더 멀리 날려 버린다." } },
        new Def { id = ArtUpgrade.Reflect, art = StolenArt.Guard, name = "되갚기", desc = new[] { "공격을 받아 낼 때마다\n때린 쪽으로 검기를 되쏜다. (28)", "되쏘는 검기가\n더 넓고 강해진다. (45)" } },
        new Def { id = ArtUpgrade.Rampart, art = StolenArt.Guard, name = "거벽", desc = new[] { "다섯 번까지 받아 내고\n더 넓게 터뜨린다.", "여섯 번까지 받아 내고\n무리 전체를 터뜨린다." } },
        new Def { id = ArtUpgrade.Drain, art = StolenArt.Guard, name = "흡기", desc = new[] { "공격을 받아 낼 때마다\n체력을 3% 회복한다.", "공격을 받아 낼 때마다\n체력을 5% 회복한다." } },
        new Def { id = ArtUpgrade.Volley, art = StolenArt.Arrow, name = "소나기 화살", desc = new[] { "화살이 여덟 대로 늘어난다.", "화살이 열한 대로 늘어난다." } },
        new Def { id = ArtUpgrade.Skewer, art = StolenArt.Arrow, name = "꿰뚫는 화살", desc = new[] { "화살이 적을 꿰뚫고\n다음 적을 하나 더 쫓아간다.", "꿰뚫은 화살이\n두 번 더 쫓아간다." } },
        new Def { id = ArtUpgrade.Blasting, art = StolenArt.Arrow, name = "터지는 화살", desc = new[] { "꽂힌 화살이 터져\n둘레의 적까지 다치게 한다.", "폭발이 더 넓고\n강해진다." } },
        new Def { id = ArtUpgrade.Hops, art = StolenArt.Blink, name = "여섯 걸음", desc = new[] { "여섯 번까지 옮겨 가며 벤다.", "여덟 번까지 옮겨 가며 벤다." } },
        new Def { id = ArtUpgrade.Echo, art = StolenArt.Blink, name = "남은 그림자", desc = new[] { "벤 자리에 그림자가 남아\n잠시 뒤 한 번 더 벤다. (50%)", "남은 그림자가\n훨씬 아프게 벤다. (85%)" } },
        new Def { id = ArtUpgrade.Siphon, art = StolenArt.Blink, name = "뇌기 빨기", desc = new[] { "벨 때마다\n뇌기가 조금씩 찬다. (0.35칸)", "벨 때마다 차는 뇌기가\n더 많아진다. (0.6칸)" } },
        new Def { id = ArtUpgrade.Branch, art = StolenArt.Storm, name = "번지는 벼락", desc = new[] { "벼락마다 가까운 적\n하나에게 번개가 튄다.", "번개가\n둘에게 튄다." } },
        new Def { id = ArtUpgrade.Twice, art = StolenArt.Storm, name = "이어치기", desc = new[] { "잠시 뒤 벼락이\n한 차례 더 떨어진다.", "벼락이\n세 차례 떨어진다." } },
        new Def { id = ArtUpgrade.Tempest, art = StolenArt.Storm, name = "큰 벼락", desc = new[] { "벼락이 1.4배 넓어지고\n피해가 1.2배가 된다.", "벼락이 1.8배 넓어지고\n피해가 1.45배가 된다." } },
    };

    public static Def Get(ArtUpgrade id) => All[(int)id];

    // ===== 지금 단계 =====
    static readonly int[] levels = new int[All.Length];
    static int[] beforeTrial; // 시련에 들어갈 때의 단계 (null이면 시련 중이 아님)
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        Array.Clear(levels, 0, levels.Length);
        beforeTrial = null;
        Changed = null;
    }

    public static int Level(ArtUpgrade id) => levels[(int)id];

    public static void Set(ArtUpgrade id, int level)
    {
        levels[(int)id] = Mathf.Clamp(level, 0, MaxLevel);
        Changed?.Invoke();
    }

    public static bool InTrial => beforeTrial != null;
    public static int Sum
    {
        get
        {
            int sum = 0;
            foreach (int level in levels) sum += level;
            return sum;
        }
    }

    public static int Total(StolenArt art)
    {
        int sum = 0;
        foreach (Def d in All) if (d.art == art) sum += Level(d.id);
        return sum;
    }

    // 이 기술이 얼마나 자랐는지 0 ~ 1 (이펙트가 달아오르는 정도)
    public static float Heat(StolenArt art) => Total(art) / 6f;

    // 저장 · 씬 이동 (RunState)
    public static int[] Save() => (int[])(beforeTrial ?? levels).Clone(); // 시련에서 얻은 강화는 저장하지 않음
    public static void Load(int[] saved)
    {
        beforeTrial = null;
        for (int i = 0; i < levels.Length; i++) levels[i] = saved != null && i < saved.Length ? Mathf.Clamp(saved[i], 0, MaxLevel) : 0;
        Changed?.Invoke();
    }

    // 시련에서 얻은 강화는 그 도전 동안만 → 도전을 거듭해도 기록이 공평함
    public static void BeginTrial() => beforeTrial ??= (int[])levels.Clone();
    public static void EndTrial()
    {
        if (beforeTrial != null) Load(beforeTrial);
    }

    // ===== 선택지 =====
    public class Choice
    {
        public Def def;
        public int level;    // 고르면 이 단계가 됨
        public bool special; // 특상: 처음부터 Ⅱ
    }

    // 지금 든 기술의 강화를 먼저 (한 장은 다른 기술) · 든 기술이 없으면 기술마다 하나씩. 다 자란 것과 아직 못 익힌 기술은 빠짐
    public static List<Choice> Roll(int count, bool special, Predicate<StolenArt> held, Predicate<StolenArt> known)
    {
        var pool = new List<Def>();
        foreach (Def d in All) if (Level(d.id) < MaxLevel && known(d.art)) pool.Add(d);
        Shuffle(pool);

        var picks = new List<Def>();
        void Take(int limit, Predicate<Def> match)
        {
            foreach (Def d in pool)
                if (limit > 0 && picks.Count < count && !picks.Contains(d) && match(d)) { picks.Add(d); limit--; }
        }
        Take(count - 1, d => held(d.art));
        Take(count, d => !picks.Exists(p => p.art == d.art));
        Take(count, d => true);
        Shuffle(picks);

        List<Choice> choices = picks.ConvertAll(d => new Choice { def = d, level = Level(d.id) + 1 });
        List<Choice> fresh = choices.FindAll(c => c.level < MaxLevel);
        if (special && fresh.Count > 0)
        {
            Choice best = fresh.Find(c => held(c.def.art)) ?? fresh[0];
            best.special = true;
            best.level = MaxLevel;
        }
        return choices;
    }

    static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); (list[i], list[j]) = (list[j], list[i]); }
    }
}
