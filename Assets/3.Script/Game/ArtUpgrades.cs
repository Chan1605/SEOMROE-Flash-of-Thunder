using System;
using System.Collections.Generic;
using UnityEngine;

// 빼앗은 기술의 강화: 구역을 깰 때마다 하나 고름 (ArtPicker). 수치만 오르는 게 아니라 기술의 모양이 바뀜
//  기술마다 세 가지 × 두 단계. 쓰러지면 든 기술은 잃지만 강화는 남음 → 다시 빼앗으면 강해진 채로 씀
//  효과는 PlayerSteal · StealWave가 Level()을 물어봐서 냄
public enum ArtUpgrade { Split, Return, Great, Chain, Trail, Quake, Reflect, Rampart, Drain } // 저장 순서: 뒤에만 추가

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

    // 지금 든 기술의 강화를 먼저 (한 장은 다른 기술) · 든 기술이 없으면 기술마다 하나씩. 다 자란 것은 빠짐
    public static List<Choice> Roll(int count, bool special, StolenArt held)
    {
        var pool = new List<Def>();
        foreach (Def d in All) if (Level(d.id) < MaxLevel) pool.Add(d);
        Shuffle(pool);

        var picks = new List<Def>();
        void Take(int limit, Predicate<Def> match)
        {
            foreach (Def d in pool)
                if (limit > 0 && picks.Count < count && !picks.Contains(d) && match(d)) { picks.Add(d); limit--; }
        }
        Take(count - 1, d => d.art == held);
        Take(count, d => !picks.Exists(p => p.art == d.art));
        Take(count, d => true);
        Shuffle(picks);

        List<Choice> choices = picks.ConvertAll(d => new Choice { def = d, level = Level(d.id) + 1 });
        List<Choice> fresh = choices.FindAll(c => c.level < MaxLevel);
        if (special && fresh.Count > 0)
        {
            Choice best = fresh.Find(c => c.def.art == held) ?? fresh[0];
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
