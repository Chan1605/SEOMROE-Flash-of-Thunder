using System;
using System.Collections.Generic;
using UnityEngine;

// 부적: 판 안에서 고르는 강화. 칸(섬뢰일도 · 방어 · 강림 · 궁극기)마다 하나만 끼움
// 효과는 CharmEffects가 기존 이벤트를 듣고 냄 → 전투 코드는 Has() · 수치만 물어봄
// [변경] 단계(Ⅰ~Ⅲ): 단계는 칸에 쌓임. 같은 부적을 다시 고르면 +1, 다른 부적으로 바꾸면 단계를 이어받음 → 바꿔도 손해가 없음
// [변경] 조합: 정해진 두 부적을 같이 끼면 생기는 효과 (Duos)
public enum CharmSlot { Draw, Guard, Avatar, Ultimate }

public enum CharmId // 저장 번호 유지: 뒤에만 추가
{
    None,
    ChainSpread,
    SingleMark,
    ParryBolt,
    DodgeStorm,
    StoredCharge,
    Recharge,
    Resonance,
    Overload,
}

public enum DuoId { ParrySpread, EmpoweredMark, AvatarChain, ChargeCycle, Judgement }

public static class Charms
{
    public const int MaxLevel = 3;

    // ===== 단계별 수치 (Ⅰ · Ⅱ · Ⅲ) =====
    static readonly int[] SpreadTargets = { 3, 4, 5 };
    static readonly int[] SpreadDamages = { 55, 75, 100 };
    static readonly int[] MarkDamages = { 6, 7, 8 };
    static readonly int[] MarkPostures = { 4, 5, 6 };
    static readonly int[] BoltDamages = { 90, 130, 180 };
    static readonly int[] BoltSplashes = { 40, 55, 75 };
    static readonly float[] BoltRadii = { 3f, 3.5f, 4f };
    static readonly int[] StormCounts = { 5, 6, 8 };
    static readonly int[] StormDamages = { 45, 60, 80 };
    static readonly float[] StoredRatios = { 0.6f, 0.8f, 1f };
    static readonly float[] StoredRadii = { 7f, 8f, 9f };
    static readonly float[] StoredCaps = { 600f, 900f, 1200f };
    static readonly float[] RechargeAmounts = { 1f, 1.5f, 2f };
    static readonly float[] ResonanceGains = { 0.34f, 0.5f, 0.67f };
    static readonly string[] ResonanceTexts = { "1/3", "1/2", "2/3" };
    static readonly int[] OverloadBursts = { 0, 120, 220 };

    // 조합 수치
    public const float EmpoweredMarkTime = 6f, EmpoweredMarkScale = 1.3f;
    public const int AvatarChainHops = 2, ParrySpreadHops = 3;
    public const float ChargeCycleGain = 0.1f, ChargeCycleMax = 0.5f;
    public const float JudgementGain = 0.25f;

    public static int SpreadHops => At(SpreadTargets, CharmId.ChainSpread);
    public static float SpreadDamage => At(SpreadDamages, CharmId.ChainSpread);
    public static float MarkDamage => At(MarkDamages, CharmId.SingleMark);
    public static float MarkPosture => At(MarkPostures, CharmId.SingleMark);
    public static float BoltDamage => At(BoltDamages, CharmId.ParryBolt);
    public static float BoltSplash => At(BoltSplashes, CharmId.ParryBolt);
    public static float BoltRadius => At(BoltRadii, CharmId.ParryBolt);
    public static int StormCount => At(StormCounts, CharmId.DodgeStorm);
    public static float StormDamage => At(StormDamages, CharmId.DodgeStorm);
    public static float StoredRatio => At(StoredRatios, CharmId.StoredCharge);
    public static float StoredRadius => At(StoredRadii, CharmId.StoredCharge);
    public static float StoredCap => At(StoredCaps, CharmId.StoredCharge);
    public static float RechargeAmount => At(RechargeAmounts, CharmId.Recharge);
    public static float ResonanceGain => At(ResonanceGains, CharmId.Resonance);
    public static float OverloadBurst => At(OverloadBursts, CharmId.Overload);

    static T At<T>(T[] table, CharmId id) => table[Mathf.Clamp(Level(id), 1, MaxLevel) - 1];

    // ===== 목록 =====
    public class Def
    {
        public CharmId id;
        public CharmSlot slot;
        public string name;
        public Func<int, string> desc; // 단계(1~3) → 설명. 수치를 위 표에서 읽으므로 효과와 늘 같음
        public string icon; // Resources/UI/Icons 이름 (UiIcons)
    }

    public static readonly Def[] All =
    {
        new Def { id = CharmId.ChainSpread, slot = CharmSlot.Draw, name = "뇌전 전이", icon = "EnchantChain",
            desc = l => $"섬뢰일도로 벤 적에서 번개가 튀어\n주변 적 {SpreadTargets[l - 1]}명을 꿰뚫는다. (각 {SpreadDamages[l - 1]} · 경직)" },
        new Def { id = CharmId.SingleMark, slot = CharmSlot.Draw, name = "일점 필살", icon = "StanceMarks",
            desc = l => $"발도 자세 표식이 1명으로 줄어드는 대신\n피해 ×{MarkDamages[l - 1]} · 체간 ×{MarkPostures[l - 1]} + 필살 낙뢰." },
        new Def { id = CharmId.ParryBolt, slot = CharmSlot.Guard, name = "반격 낙뢰", icon = "KanpaSmash",
            desc = l => $"패링 · 역뢰에 성공하면 받아친 적에게\n큰 낙뢰 ({BoltDamages[l - 1]} · 경직) + 주변 {BoltRadii[l - 1]:0.#}m 충격 ({BoltSplashes[l - 1]})." },
        new Def { id = CharmId.DodgeStorm, slot = CharmSlot.Guard, name = "잔영 낙뢰", icon = "DodgeDraw",
            desc = l => $"저스트 회피에 성공하면\n주변 적 {StormCounts[l - 1]}명에게 차례로 낙뢰. (각 {StormDamages[l - 1]})" },
        new Def { id = CharmId.StoredCharge, slot = CharmSlot.Avatar, name = "뇌정 축적", icon = "EnchantFinisher",
            desc = l => $"강림 중 준 피해의 {StoredRatios[l - 1] * 100f:0}%를 모아 두었다가\n끝나는 순간 주변 {StoredRadii[l - 1]:0}m로 터뜨려 넘어뜨린다." },
        new Def { id = CharmId.Recharge, slot = CharmSlot.Avatar, name = "환뢰", icon = "ThunderSlot1",
            desc = l => $"강림 중 적을 쓰러뜨릴 때마다\n뇌기 {RechargeAmounts[l - 1]:0.#}칸을 돌려받는다." },
        new Def { id = CharmId.Resonance, slot = CharmSlot.Ultimate, name = "천둥 공명", icon = "UltimateStorm",
            desc = l => $"적을 쓰러뜨릴 때마다\n궁극기 게이지가 {ResonanceTexts[l - 1]}칸씩 찬다." },
        new Def { id = CharmId.Overload, slot = CharmSlot.Ultimate, name = "과부하", icon = "UltimateDescent",
            desc = l => "궁극기가 끝나면 뇌기가 가득 찬다.\n2칸 이상 쓰면 게이지 1칸도 돌아온다."
                + (OverloadBursts[l - 1] > 0 ? $"\n끝나는 순간 주변 6m에 낙뢰. ({OverloadBursts[l - 1]})" : "") },
    };

    public class Duo
    {
        public DuoId id;
        public CharmId a, b;
        public string name, desc;
    }

    public static readonly Duo[] Duos =
    {
        new Duo { id = DuoId.ParrySpread, a = CharmId.ParryBolt, b = CharmId.ChainSpread, name = "연환 뇌격", desc = $"반격 낙뢰가 주변 {ParrySpreadHops}명에게 이어진다" },
        new Duo { id = DuoId.EmpoweredMark, a = CharmId.DodgeStorm, b = CharmId.SingleMark, name = "잔영 일섬", desc = $"저스트 회피 뒤 {EmpoweredMarkTime:0}초 안의 필살 피해 ×{EmpoweredMarkScale:0.#}" },
        new Duo { id = DuoId.AvatarChain, a = CharmId.Recharge, b = CharmId.ChainSpread, name = "뇌우 번짐", desc = $"강림 중 쓰러뜨린 적에게서 {AvatarChainHops}명에게 번개가 튄다" },
        new Duo { id = DuoId.ChargeCycle, a = CharmId.StoredCharge, b = CharmId.Overload, name = "폭주 순환", desc = "뇌정 방출에 맞은 적만큼 궁극기 게이지가 찬다" },
        new Duo { id = DuoId.Judgement, a = CharmId.ParryBolt, b = CharmId.Resonance, name = "천벌", desc = "반격 낙뢰마다 궁극기 게이지 1/4칸" },
    };

    // ===== 끼운 부적 =====
    struct Entry { public CharmId id; public int level; }

    static readonly Dictionary<CharmSlot, Entry> equipped = new Dictionary<CharmSlot, Entry>();
    static Dictionary<CharmSlot, Entry> beforeTrial; // 시련에 들어갈 때의 부적 (null이면 시련 중이 아님)
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        equipped.Clear();
        beforeTrial = null;
        Changed = null;
    }

    public static Def Get(CharmId id) => Array.Find(All, d => d.id == id);

    public static CharmId InSlot(CharmSlot slot) => equipped.TryGetValue(slot, out Entry e) ? e.id : CharmId.None;
    public static int SlotLevel(CharmSlot slot) => equipped.TryGetValue(slot, out Entry e) ? e.level : 0;

    public static bool Has(CharmId id)
    {
        Def def = Get(id);
        return def != null && InSlot(def.slot) == id || Gear.Grants(id); // [변경] 연습장 장비가 빌려 쓰는 효과
    }

    // 끼고 있으면 1~3, 아니면 0
    public static int Level(CharmId id)
    {
        Def def = Get(id);
        int level = def != null && InSlot(def.slot) == id ? SlotLevel(def.slot) : 0;
        return Mathf.Max(level, Gear.GrantedLevel(id));
    }

    public static bool HasDuo(DuoId id)
    {
        if (Gear.GrantsDuo(id)) return true;
        Duo duo = Array.Find(Duos, d => d.id == id);
        return duo != null && Has(duo.a) && Has(duo.b);
    }

    public static void Equip(CharmId id, int level = 1)
    {
        Def def = Get(id);
        if (def == null) return;
        equipped[def.slot] = new Entry { id = id, level = Mathf.Clamp(level, 1, MaxLevel) }; // 같은 칸이면 교체
        Changed?.Invoke();
    }

    public static void Clear()
    {
        beforeTrial = null;
        if (equipped.Count == 0) return;
        equipped.Clear();
        Changed?.Invoke();
    }

    public static IEnumerable<CharmId> Equipped
    {
        get { foreach (CharmSlot s in Enum.GetValues(typeof(CharmSlot))) if (InSlot(s) != CharmId.None) yield return InSlot(s); }
    }

    // ===== 시련 =====
    // 시련에서 얻은 부적은 그 도전 동안만: 쓰러지거나 떠나면 들어올 때의 부적으로 → 도전을 거듭해도 기록이 공평함
    public static void BeginTrial()
    {
        if (beforeTrial == null) beforeTrial = new Dictionary<CharmSlot, Entry>(equipped);
    }

    public static void EndTrial()
    {
        if (beforeTrial == null) return;
        Dictionary<CharmSlot, Entry> saved = beforeTrial;
        beforeTrial = null;
        equipped.Clear();
        foreach (KeyValuePair<CharmSlot, Entry> pair in saved) equipped[pair.Key] = pair.Value;
        Changed?.Invoke();
    }

    // ===== 표시 =====
    public static string SlotName(CharmSlot slot)
    {
        switch (slot)
        {
            case CharmSlot.Draw: return "섬뢰일도 (Q)";
            case CharmSlot.Guard: return "방어";
            case CharmSlot.Avatar: return "강림 (R)";
            default: return "궁극기 (V)";
        }
    }

    public static string Roman(int level) => level >= 3 ? "Ⅲ" : level == 2 ? "Ⅱ" : "Ⅰ";

    // ===== 선택지 =====
    public class Choice
    {
        public Def def;
        public int level;    // 고르면 이 단계가 됨
        public bool special; // 특상: 한 단계 더
    }

    // 이 부적을 고르면 될 단계: 빈 칸 Ⅰ / 같은 부적 +1 / 다른 부적으로 교체는 단계 유지
    public static int NextLevel(Def def, bool special)
    {
        int level = SlotLevel(def.slot);
        if (level == 0 || Has(def.id)) level++;
        if (special) level++;
        return Mathf.Clamp(level, 1, MaxLevel);
    }

    // 빈 칸이 있으면 빈 칸 하나, 올릴 부적이 있으면 강화 하나는 꼭 나오게 하고 나머지는 되도록 다른 칸에서 무작위
    // special이면 그중 한 장이 특상 (이미 Ⅲ이라 오를 수 없는 카드는 제외)
    public static List<Choice> Roll(int count, bool special = false)
    {
        var pool = new List<Def>();
        foreach (Def d in All) if (Level(d.id) < MaxLevel) pool.Add(d); // Ⅲ까지 올린 부적만 빠짐
        Shuffle(pool);

        var picks = new List<Def>();
        void Take(Predicate<Def> match)
        {
            if (picks.Count >= count) return;
            Def found = pool.Find(d => !picks.Contains(d) && match(d));
            if (found != null) picks.Add(found);
        }
        Take(d => SlotLevel(d.slot) == 0);
        Take(d => Has(d.id));
        for (int i = 0; i < count; i++) Take(d => !picks.Exists(p => p.slot == d.slot)); // 먼저 칸이 겹치지 않게
        for (int i = 0; i < count; i++) Take(d => true);
        Shuffle(picks);

        List<Choice> choices = picks.ConvertAll(d => new Choice { def = d, level = NextLevel(d, false) });
        if (special)
        {
            List<Choice> can = choices.FindAll(c => c.level < MaxLevel);
            if (can.Count > 0)
            {
                Choice best = can[UnityEngine.Random.Range(0, can.Count)];
                best.special = true;
                best.level = NextLevel(best.def, true);
            }
        }
        return choices;
    }

    static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); (list[i], list[j]) = (list[j], list[i]); }
    }
}
