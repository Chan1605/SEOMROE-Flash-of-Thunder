using System;
using System.Collections.Generic;
using UnityEngine;

// 부적: 판 안에서 고르는 강화. 칸(섬뢰일도 · 방어 · 강림 · 궁극기)마다 하나만 끼움
// 효과는 CharmEffects가 기존 이벤트를 듣고 냄 → 전투 코드는 Has()만 물어봄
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

public static class Charms
{
    public class Def
    {
        public CharmId id;
        public CharmSlot slot;
        public string name;
        public string desc;
        public string icon; // Resources/UI/Icons 이름 (UiIcons)
    }

    public static readonly Def[] All =
    {
        new Def { id = CharmId.ChainSpread, slot = CharmSlot.Draw, name = "뇌전 전이", icon = "EnchantChain",
            desc = "섬뢰일도로 벤 적에서 번개가 튀어\n주변 적 3명을 차례로 꿰뚫는다. (각 55 · 경직)" },
        new Def { id = CharmId.SingleMark, slot = CharmSlot.Draw, name = "일점 필살", icon = "StanceMarks",
            desc = "발도 자세 표식이 1명으로 줄어든다.\n대신 그 한 명에게 피해 ×6 · 체간 ×4 + 필살 낙뢰." },
        new Def { id = CharmId.ParryBolt, slot = CharmSlot.Guard, name = "반격 낙뢰", icon = "KanpaSmash",
            desc = "패링 · 역뢰에 성공하면 받아친 적에게\n큰 낙뢰 (90 · 경직) + 주변 3m 충격." },
        new Def { id = CharmId.DodgeStorm, slot = CharmSlot.Guard, name = "잔영 낙뢰", icon = "DodgeDraw",
            desc = "저스트 회피에 성공하면\n주변 적 5명에게 차례로 낙뢰. (각 45)" },
        new Def { id = CharmId.StoredCharge, slot = CharmSlot.Avatar, name = "뇌정 축적", icon = "EnchantFinisher",
            desc = "강림 중 준 피해의 60%를 모아 두었다가\n끝나는 순간 주변 7m로 터뜨려 넘어뜨린다." },
        new Def { id = CharmId.Recharge, slot = CharmSlot.Avatar, name = "환뢰", icon = "ThunderSlot1",
            desc = "강림 중 적을 쓰러뜨릴 때마다\n뇌기 1칸을 돌려받는다." },
        new Def { id = CharmId.Resonance, slot = CharmSlot.Ultimate, name = "천둥 공명", icon = "UltimateStorm",
            desc = "적을 쓰러뜨릴 때마다\n궁극기 게이지가 1/3칸씩 찬다." },
        new Def { id = CharmId.Overload, slot = CharmSlot.Ultimate, name = "과부하", icon = "UltimateDescent",
            desc = "궁극기가 끝나면 뇌기가 가득 찬다.\n2칸 이상 쓴 궁극기는 게이지 1칸을 돌려받는다." },
    };

    // 두 부적이 만나면 생기는 효과 (CharmEffects가 확인)
    public static bool DuoParrySpread => Has(CharmId.ParryBolt) && Has(CharmId.ChainSpread);
    public const string DuoParrySpreadName = "연환 뇌격"; // 반격 낙뢰가 주변 3명에게 이어짐

    static readonly Dictionary<CharmSlot, CharmId> equipped = new Dictionary<CharmSlot, CharmId>();
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        equipped.Clear();
        Changed = null;
    }

    public static Def Get(CharmId id) => Array.Find(All, d => d.id == id);

    public static CharmId InSlot(CharmSlot slot) => equipped.TryGetValue(slot, out CharmId id) ? id : CharmId.None;

    public static bool Has(CharmId id)
    {
        Def def = Get(id);
        return def != null && InSlot(def.slot) == id;
    }

    public static void Equip(CharmId id)
    {
        Def def = Get(id);
        if (def == null) return;
        equipped[def.slot] = id; // 같은 칸이면 교체
        Changed?.Invoke();
    }

    public static void Clear()
    {
        if (equipped.Count == 0) return;
        equipped.Clear();
        Changed?.Invoke();
    }

    public static IEnumerable<CharmId> Equipped
    {
        get { foreach (CharmSlot s in Enum.GetValues(typeof(CharmSlot))) if (InSlot(s) != CharmId.None) yield return InSlot(s); }
    }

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

    // 선택지: 끼고 있지 않은 부적 중 무작위, 되도록 서로 다른 칸
    public static List<Def> Roll(int count)
    {
        var pool = new List<Def>();
        foreach (Def d in All) if (!Has(d.id)) pool.Add(d);
        for (int i = pool.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); (pool[i], pool[j]) = (pool[j], pool[i]); }

        var picks = new List<Def>();
        foreach (Def d in pool) // 먼저 칸이 겹치지 않게
            if (picks.Count < count && !picks.Exists(p => p.slot == d.slot)) picks.Add(d);
        foreach (Def d in pool)
            if (picks.Count < count && !picks.Contains(d)) picks.Add(d);
        return picks;
    }
}
