using System;
using System.Collections.Generic;
using UnityEngine;

// 장비 (연습장 · 산문 숲 · 마을. 예전 본편 구역에서는 꺼져 있음). 장비마다 효과와 모습이 정해져 있음 → "저 강적을 잡아 저 검을 얻겠다"가 목표가 되게
//  Active가 꺼져 있으면 모든 값이 0 · 효과 없음 → 본편은 예전과 똑같음 (StealArena · RegionDirector · VillageTown이 켬)
//  단계 0 → 1 벼림(가진 효과가 세짐) → 2 각성(새 효과가 붙음). 대장간(ForgeScreen)에서만 오름. 저장은 Progress
//  효과를 내는 곳: PlayerGear(검은 낙뢰 · 치명타 뇌기 · 처형 회복 · 모습), PlayerSkill(환급), PlayerEnchant(연장), PlayerSteal(두 칸)
//  charm이 있는 장비는 예전 부적 효과(CharmEffects)를 빌려 씀 → Charms.Has가 Grants를 같이 물어봄
public enum GearSlot { Sword, Hat, Robe, Charm }

public enum GearId
{
    None,
    FlashBlade, StormKeeper, Raven, BlackThunder,
    StormHat, HawkHat,
    IronRobe, HunterRobe,
    SpreadCharm, CounterCharm,
    StormRobe, WaveCharm,
    LampBlade, ShadeRobe, // 저장 번호 유지: 뒤에만 추가
}

public enum GearEffect { None, DrawRefund, AvatarExtend, TwoArts, BlackBolt, CritThunder, ExecuteHeal, StormWard, SlashWave, Embers, ShadeStep }

public static class Gear
{
    public const int MaxLevel = 2;
    static readonly float[] StatScale = { 1f, 1.35f, 1.7f };      // 단계마다 붙는 수치
    static readonly float[] AvatarSeconds = { 2f, 3f, 3f };       // 천둥지기: 하나 쓰러뜨릴 때 늘어나는 강림 시간 (처음 길이까지)
    static readonly float[] CritGauges = { 0.3f, 0.5f, 0.5f };    // 매 눈 갓: 치명타 한 번에 얻는 뇌기
    static readonly float[] HealRatios = { 0.2f, 0.33f, 0.33f };  // 사냥꾼 도포: 처형할 때 되찾는 최대 체력 비율
    static readonly float[] RefundPerKill = { 1f, 1.5f, 1.5f };   // 섬광: 하나 쓰러뜨릴 때 돌려받는 뇌기
    static readonly float[] ArtCooldowns = { 1f, 0.7f, 0.7f };    // 도둑까마귀: 빼앗은 기술의 재사용 대기시간
    static readonly float[] HurtGauges = { 0.5f, 1f, 1f }, BoltGauges = { 2f, 3f, 3f }; // 벼락맞이 도포: 맞을 때 · 벼락에 맞을 때 얻는 뇌기
    static readonly float[] WaveRanges = { 9f, 13f, 13f }, WaveDamages = { 26f, 38f, 38f }; // 섬전 부적: 검기
    public static float HurtGauge(bool lightning) => (lightning ? BoltGauges : HurtGauges)[LevelOf(GearEffect.StormWard)];
    public static float LightningTaken => Has(GearEffect.StormWard) ? 0.5f : 1f;
    static readonly int[] EmberCounts = { 5, 7, 7 };              // 등불: 한 적에게 붙는 불씨 수
    static readonly float[] EmberDamages = { 13f, 18f, 18f };     // 불씨 하나가 터지는 피해
    static readonly float[] ShadeDamages = { 38f, 60f, 60f }, ShadeDelays = { 0.4f, 0.26f, 0.26f }; // 그림자 도포: 남은 그림자
    public static int MaxEmbers => EmberCounts[LevelOf(GearEffect.Embers)];
    public static float EmberDamage => EmberDamages[LevelOf(GearEffect.Embers)];
    public static float ShadeDamage => ShadeDamages[LevelOf(GearEffect.ShadeStep)];
    public static float ShadeDelay => ShadeDelays[LevelOf(GearEffect.ShadeStep)];
    public static float WaveRange => WaveRanges[LevelOf(GearEffect.SlashWave)];
    public static float WaveDamage => WaveDamages[LevelOf(GearEffect.SlashWave)];
    static readonly int[] CharmLevels = { 2, 3, 3 };              // 빌려 쓰는 부적 효과의 단계
    public static float AvatarPerKill => AvatarSeconds[LevelOf(GearEffect.AvatarExtend)];
    public static float CritGauge => CritGauges[LevelOf(GearEffect.CritThunder)];
    public static float ExecuteHealRatio => HealRatios[LevelOf(GearEffect.ExecuteHeal)];
    public static float DrawRefund => RefundPerKill[LevelOf(GearEffect.DrawRefund)];
    public static float ArtCooldown => Has(GearEffect.TwoArts) ? ArtCooldowns[LevelOf(GearEffect.TwoArts)] : 1f;
    public const int SlotCount = 4;

    public class Def
    {
        public GearId id;
        public GearSlot slot;
        public string name, text, source; // source: 이 장비를 얻는 곳
        public string honed, awakened;    // 벼림 · 각성에서 달라지는 것
        public Color color;
        public float power, critChance, critDamage, health, damageTaken; // damageTaken: 받는 피해 증감 (-0.25 = 25% 덜 받음)
        public GearEffect effect;
        public CharmId charm;
        public CharmId awakenCharm;       // 각성하면 하나 더 빌려 쓰는 부적 효과
        public string look;     // Resources/Gear 재질 이름. 도포는 _Top · _Low 두 장
        public string[] parts;  // 입으면 켜지는 부위
    }

    public static readonly Def[] All =
    {
        new Def { id = GearId.FlashBlade, slot = GearSlot.Sword, name = "섬광", source = "질풍의 설풍", color = new Color(0.5f, 0.82f, 1f),
            power = 0.15f, effect = GearEffect.DrawRefund, look = "Sword_Flash",
            text = "Q로 하나 쓰러뜨릴 때마다 뇌기 1칸을 돌려받는다. (그 Q에 쓴 만큼까지)",
            honed = "하나 쓰러뜨릴 때마다 뇌기 1.5칸을 돌려받는다.",
            awakened = "Q가 끝나는 순간 칼끝에서 번개 검기 세 갈래가 뻗어 나간다." },
        new Def { id = GearId.Raven, slot = GearSlot.Sword, name = "도둑까마귀", source = "까마귀 묵오", color = new Color(0.5f, 0.95f, 0.55f),
            power = 0.1f, critChance = 0.1f, effect = GearEffect.TwoArts, look = "Sword_Raven",
            text = "빼앗은 기술을 두 칸 지닌다. (E · T)",
            honed = "빼앗은 기술을 30% 더 빨리 다시 쓴다.",
            awakened = "기술을 쓸 때마다 뇌기 1칸이 찬다." },
        new Def { id = GearId.StormKeeper, slot = GearSlot.Sword, name = "천둥지기", source = "철벽 강우  (뇌운 협곡)", color = new Color(1f, 0.84f, 0.38f),
            power = 0.15f, critDamage = 0.2f, effect = GearEffect.AvatarExtend, look = "Sword_Storm",
            text = "강림(R) 중 하나 쓰러뜨릴 때마다 강림이 2초 늘어난다. (처음 길이까지)",
            awakenCharm = CharmId.StoredCharge, honed = "강림이 3초씩 늘어난다.",
            awakened = "강림 중 준 피해가 칼에 쌓였다가, 끝나는 순간 주변에서 터진다." },
        new Def { id = GearId.LampBlade, slot = GearSlot.Sword, name = "등불", source = "등지기 무명  (불 꺼진 절)", color = new Color(1f, 0.68f, 0.34f),
            power = 0.18f, effect = GearEffect.Embers, look = "Sword_Lamp",
            text = "칼로 벨 때마다 적에게 불씨가 붙는다. (다섯까지) Q를 쓰면 붙은 불씨가 모두 터진다.",
            honed = "불씨가 일곱까지 붙고 더 세게 터진다.",
            awakened = "터진 불씨가 주변 적에게 옮겨붙는다." },
        new Def { id = GearId.BlackThunder, slot = GearSlot.Sword, name = "흑뢰", source = "흑뢰  (흑뢰의 제단)", color = new Color(1f, 0.3f, 0.24f),
            power = 0.25f, effect = GearEffect.BlackBolt, look = "Sword_Black",
            text = "번개가 검붉게 물든다. Q로 벤 자리에 검은 낙뢰가 한 번 더 떨어진다.",
            honed = "검은 낙뢰가 더 크고 아프게 떨어진다.",
            awakened = "검은 낙뢰가 주변 적에게도 두 번 더 떨어진다." },

        new Def { id = GearId.StormHat, slot = GearSlot.Hat, name = "뇌운갓", source = "질풍의 설풍", color = new Color(0.5f, 0.62f, 1f),
            critChance = 0.05f, charm = CharmId.DodgeStorm, look = "Hat_Storm", parts = new[] { "hat" },
            text = "아슬아슬하게 피하면(저스트 회피) 주변 적에게 차례로 낙뢰가 떨어진다.",
            honed = "낙뢰가 여덟 명에게까지 떨어진다.",
            awakened = "저스트 회피에 성공하면 뇌기 1칸이 찬다." },
        new Def { id = GearId.HawkHat, slot = GearSlot.Hat, name = "매 눈 갓", source = "숲의 숨은 기도터", color = new Color(0.9f, 0.92f, 0.95f),
            critChance = 0.12f, effect = GearEffect.CritThunder, look = "Hat_Hawk", parts = new[] { "hat" },
            text = "칼로 치명타를 낼 때마다 뇌기가 더 모인다.",
            honed = "치명타로 모이는 뇌기가 크게 는다.",
            awakened = "치명타가 터진 적의 머리 위로 낙뢰가 떨어진다." },

        new Def { id = GearId.IronRobe, slot = GearSlot.Robe, name = "철갑 도포", source = "무너진 절터의 상자", color = new Color(0.78f, 0.82f, 0.88f),
            health = 40f, damageTaken = -0.25f, look = "Robe_Iron", parts = new[] { "belt1", "belt2" },
            text = "받는 피해가 4분의 1 줄어든다.",
            honed = "받는 피해가 3분의 1 줄어든다.",
            awakened = "맞는 순간 몸에서 번개가 터져 주변 적을 밀어낸다. (4초마다)" },
        new Def { id = GearId.HunterRobe, slot = GearSlot.Robe, name = "사냥꾼 도포", source = "사냥꾼 적아", color = new Color(0.55f, 0.85f, 0.42f),
            health = 15f, power = 0.05f, effect = GearEffect.ExecuteHeal, look = "Robe_Hunter", parts = new[] { "bag", "fabric" },
            text = "처형할 때마다 최대 체력의 5분의 1을 되찾는다.",
            honed = "최대 체력의 3분의 1을 되찾는다.",
            awakened = "처형하면 뇌기 2칸이 차고 주변 적이 비틀거린다." },
        new Def { id = GearId.StormRobe, slot = GearSlot.Robe, name = "벼락맞이 도포", source = "봉화꾼 화경  (뇌운 협곡)", color = new Color(0.6f, 0.68f, 1f),
            health = 25f, effect = GearEffect.StormWard, look = "Robe_Storm", parts = new[] { "fabric", "belt2" },
            text = "맞을 때마다 뇌기가 반 칸 찬다. 벼락은 반만 아프고 뇌기가 2칸 찬다.",
            honed = "맞을 때 1칸, 벼락에는 3칸이 찬다.",
            awakened = "맞는 순간 때린 적의 머리 위로 벼락이 되돌아간다. (3초마다)" },
        new Def { id = GearId.ShadeRobe, slot = GearSlot.Robe, name = "그림자 도포", source = "이름 지우는 야월  (불 꺼진 절)", color = new Color(0.72f, 0.58f, 1f),
            health = 15f, critDamage = 0.15f, effect = GearEffect.ShadeStep, look = "Robe_Shade", parts = new[] { "fabric", "belt1" },
            text = "피한 자리에 그림자가 남아, 잠시 뒤 둘레를 벤다. (1.2초마다)",
            honed = "그림자가 더 빨리, 더 아프게 벤다.",
            awakened = "아슬아슬하게 피하면 그림자 셋이 흩어져 벤다." },

        new Def { id = GearId.SpreadCharm, slot = GearSlot.Charm, name = "번짐 부적", source = "까마귀 묵오", color = new Color(1f, 0.85f, 0.4f),
            charm = CharmId.ChainSpread, text = "Q로 벤 적에게서 번개가 튀어 주변 적을 차례로 꿰뚫는다.",
            awakenCharm = CharmId.Resonance, honed = "번개가 다섯 명까지 튄다.",
            awakened = "적을 쓰러뜨릴 때마다 궁극기 게이지가 찬다." },
        new Def { id = GearId.CounterCharm, slot = GearSlot.Charm, name = "되갚음 부적", source = "돌등 오솔길의 상자", color = new Color(1f, 0.6f, 0.35f),
            charm = CharmId.ParryBolt, text = "패링이나 역뢰에 성공하면 받아친 적에게 큰 낙뢰가 떨어진다.",
            honed = "되갚는 낙뢰가 더 넓고 세게 떨어진다.",
            awakened = "되갚은 낙뢰가 주변 세 명에게 이어진다." },
        new Def { id = GearId.WaveCharm, slot = GearSlot.Charm, name = "섬전 부적", source = "무덤지기 백영  (뇌운 협곡)", color = new Color(0.45f, 0.85f, 1f),
            effect = GearEffect.SlashWave, text = "강공격과 연타의 마무리 타를 벨 때마다 번개 검기가 뻗어 나간다. (강림이 아닐 때도)",
            honed = "검기가 더 멀리, 더 아프게 나간다.",
            awakened = "검기가 세 갈래로 갈라진다." },
    };

    public static Def Get(GearId id) => Array.Find(All, d => d.id == id); // None이면 null

    public static string SlotName(GearSlot slot) =>
        slot == GearSlot.Sword ? "검" : slot == GearSlot.Hat ? "갓" : slot == GearSlot.Robe ? "옷" : "부적";

    // 수치만 한 줄로 (단계를 안 주면 지금 단계)
    public static string Stats(Def d, int level = -1)
    {
        float k = StatScale[level < 0 ? Level(d.id) : level];
        var parts = new List<string>();
        if (d.power != 0f) parts.Add($"공격력 +{d.power * k * 100f:0}%");
        if (d.critChance != 0f) parts.Add($"치명타 +{d.critChance * k * 100f:0}%");
        if (d.critDamage != 0f) parts.Add($"치명 피해 +{d.critDamage * k * 100f:0}%");
        if (d.health != 0f) parts.Add($"체력 +{d.health * k:0}");
        return string.Join("  ·  ", parts);
    }

    // ===== 가진 것 · 낀 것 =====
    static readonly HashSet<GearId> owned = new HashSet<GearId>();
    static readonly HashSet<GearId> unseen = new HashSet<GearId>(); // 장비창에서 아직 안 본 것 (새 표시)
    static readonly Def[] worn = new Def[SlotCount];
    static readonly int[] levels = new int[Enum.GetValues(typeof(GearId)).Length];

    public static bool Active { get; private set; }
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        Active = lent = false;
        Changed = null;
        owned.Clear();
        unseen.Clear();
        Array.Clear(worn, 0, SlotCount);
        Array.Clear(levels, 0, levels.Length);
    }

    // 연습장에 들어올 때 켜고 떠날 때 끔. 끌 때는 플레이어도 같이 사라지는 중이라 알리지 않음
    public static void SetActive(bool on)
    {
        if (Active == on) return;
        Active = on;
        if (on) Changed?.Invoke();
    }

    public static bool Owns(GearId id) => owned.Contains(id);
    public static int OwnedCount => owned.Count;
    public static bool IsNew(GearId id) => unseen.Contains(id);
    public static void MarkSeen(GearId id) => unseen.Remove(id);
    public static Def Worn(GearSlot slot) => Active ? worn[(int)slot] : null;
    public static bool IsWorn(GearId id) => Active && Array.Exists(worn, d => d != null && d.id == id);

    public static bool Acquire(GearId id)
    {
        if (!owned.Add(id)) return false;
        unseen.Add(id);
        return true;
    }

    public static void Wear(GearId id)
    {
        Def def = Get(id);
        if (def == null || !owned.Contains(id) || worn[(int)def.slot] == def) return;
        worn[(int)def.slot] = def;
        unseen.Remove(id);
        Changed?.Invoke();
    }

    public static void TakeOff(GearSlot slot)
    {
        if (worn[(int)slot] == null) return;
        worn[(int)slot] = null;
        Changed?.Invoke();
    }

    // 처음부터 다시 모으기 (시험용)
    public static void Clear()
    {
        owned.Clear();
        unseen.Clear();
        Array.Clear(worn, 0, SlotCount);
        Array.Clear(levels, 0, levels.Length);
        Changed?.Invoke();
    }

    // ===== 단계 =====
    public static int Level(GearId id) => levels[(int)id];
    public static bool Awake(GearId id) => IsWorn(id) && Level(id) >= MaxLevel;
    public static string Title(Def d, int level = -1)
    {
        int l = level < 0 ? Level(d.id) : level;
        return l == 0 ? d.name : l == 1 ? d.name + "  벼림" : d.name + "  각성";
    }

    // 지금 단계까지의 설명 (장비창)
    public static string FullText(Def d)
    {
        int l = Level(d.id);
        return d.text + (l >= 1 ? "\n<color=#ffd98a>벼림</color>  " + d.honed : "") + (l >= 2 ? "\n<color=#8fd8ff>각성</color>  " + d.awakened : "");
    }

    public static void Raise(GearId id)
    {
        if (!Owns(id) || Level(id) >= MaxLevel) return;
        levels[(int)id]++;
        Changed?.Invoke();
    }

    static int LevelOf(GearEffect effect)
    {
        if (Active)
            foreach (Def d in worn) if (d != null && d.effect == effect) return Level(d.id);
        return 0;
    }

    // ===== 저장 (Progress) =====
    public static void Write(Progress.Data data)
    {
        var ids = new List<GearId>(owned);
        data.owned = ids.ConvertAll(id => (int)id).ToArray();
        data.levels = ids.ConvertAll(Level).ToArray();
        var on = new List<int>();
        foreach (Def d in worn) if (d != null) on.Add((int)d.id);
        data.worn = on.ToArray();
    }

    public static void Read(Progress.Data data)
    {
        owned.Clear();
        unseen.Clear();
        Array.Clear(worn, 0, SlotCount);
        Array.Clear(levels, 0, levels.Length);
        for (int i = 0; data.owned != null && i < data.owned.Length; i++)
        {
            var id = (GearId)data.owned[i];
            if (Get(id) == null) continue;
            owned.Add(id);
            if (data.levels != null && i < data.levels.Length) levels[(int)id] = Mathf.Clamp(data.levels[i], 0, MaxLevel);
        }
        if (data.worn != null)
            foreach (int n in data.worn)
            {
                Def d = Get((GearId)n);
                if (d != null && owned.Contains(d.id)) worn[(int)d.slot] = d;
            }
        Changed?.Invoke();
    }

    // ===== 전투 코드가 묻는 것 =====
    static bool lent; // 흑뢰에게서 빼앗은 번개 (BlackPower)
    public static void Lend(bool on)
    {
        if (lent == on) return;
        lent = on;
        Changed?.Invoke();
    }

    public static bool Has(GearEffect effect)
    {
        if (!Active) return false;
        if (lent && effect == GearEffect.BlackBolt) return true;
        foreach (Def d in worn) if (d != null && d.effect == effect) return true;
        return false;
    }

    public static bool Grants(CharmId id) => GrantedLevel(id) > 0;

    // 빌려 쓰는 부적 효과의 단계 (없으면 0)
    public static int GrantedLevel(CharmId id)
    {
        if (!Active || id == CharmId.None) return 0;
        int best = 0;
        foreach (Def d in worn)
        {
            if (d == null) continue;
            if (d.charm == id) best = Mathf.Max(best, CharmLevels[Level(d.id)]);
            if (d.awakenCharm == id && Level(d.id) >= MaxLevel) best = Mathf.Max(best, CharmLevels[0]);
        }
        return best;
    }

    // 되갚음 부적 각성: 조합 '연환 뇌격'을 번짐 부적 없이도 냄
    public static bool GrantsDuo(DuoId id) => id == DuoId.ParrySpread && Awake(GearId.CounterCharm);

    static float Sum(Func<Def, float> value)
    {
        if (!Active) return 0f;
        float sum = 0f;
        foreach (Def d in worn) if (d != null) sum += value(d) * StatScale[Level(d.id)];
        return sum;
    }

    public static float Power => Sum(d => d.power);
    public static float CritChance => Sum(d => d.critChance);
    public static float CritDamage => Sum(d => d.critDamage);
    public static float Health => Sum(d => d.health);
    public static float DamageTaken => 1f + Sum(d => d.damageTaken); // 받는 피해 배율

    // 플레이어의 푸른 번개 색. 흑뢰를 들면 검붉게
    public static StealFx.Palette Thunder => Has(GearEffect.BlackBolt) ? StealFx.Foe : StealFx.Blue;
}
