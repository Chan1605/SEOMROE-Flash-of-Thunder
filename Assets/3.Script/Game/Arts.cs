using System;
using UnityEngine;

// 빼앗아 익힌 기술: 처음 처형한 적의 기술은 영구히 남고, 화톳불(SkillTreeMenu 강탈 탭)에서 골라 끼우고 비급으로 키움
//  값은 Progress.Now에 있음 (저장 · 씬 이동에 같이 따라감). 강화 단계는 ArtUpgrades
//  비급: 이름 있는 강적 · 지역 보스를 처음 벨 때, 숨은 상자, 의뢰. 강화 한 단계에 하나
//  시련에서는 예전처럼 카드(ArtPicker)로 고르고, 끝나면 되돌아감
public static class Arts
{
    public static readonly StolenArt[] All = { StolenArt.Wave, StolenArt.Charge, StolenArt.Guard, StolenArt.Arrow, StolenArt.Blink, StolenArt.Storm };

    static Progress.Data D => Progress.Now;
    public static event Action Changed; // 익힘 · 끼움 · 비급

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => Changed = null;

    // ===== 익힌 기술 · 끼운 기술 =====
    public static int Count => D.arts.Length;
    public static bool Learned(StolenArt art) => art != StolenArt.None && Array.IndexOf(D.arts, (int)art) >= 0;

    public static StolenArt First => Learned((StolenArt)D.artE) ? (StolenArt)D.artE : Other(StolenArt.None);
    // 도둑까마귀를 들었을 때만 쓰는 둘째 칸. 고른 적이 없으면 익힌 것 중 하나가 알아서 들어감
    public static StolenArt Second => Learned((StolenArt)D.artT) && (StolenArt)D.artT != First ? (StolenArt)D.artT : Other(First);

    static StolenArt Other(StolenArt not)
    {
        foreach (int a in D.arts) if ((StolenArt)a != not) return (StolenArt)a;
        return StolenArt.None;
    }

    // 새로 익히고 바로 끼움: 둘째 칸이 비어 있으면 그리로, 아니면 E로 (써 보고 화톳불에서 되돌릴 수 있음)
    public static void Learn(StolenArt art, bool twoSlots)
    {
        if (art == StolenArt.None || Learned(art)) return;
        bool toSecond = twoSlots && First != StolenArt.None && Second == StolenArt.None;
        Array.Resize(ref D.arts, D.arts.Length + 1);
        D.arts[D.arts.Length - 1] = (int)art;
        if (toSecond) D.artT = (int)art;
        else D.artE = (int)art;
        Changed?.Invoke();
    }

    // slot 0 = E, 1 = T. 다른 칸에 있던 것을 고르면 서로 바꿈
    public static void Equip(int slot, StolenArt art)
    {
        if (!Learned(art)) return;
        StolenArt first = First, second = Second;
        if (slot == 0)
        {
            D.artT = (int)(art == second ? first : second);
            D.artE = (int)art;
        }
        else
        {
            if (art == first) D.artE = (int)second; // 하나뿐이면 0 → First가 다시 그것을 고름
            else D.artE = (int)first;
            D.artT = (int)art;
        }
        Changed?.Invoke();
    }

    // ===== 비급 =====
    public static int Scrolls => D.scrolls;

    public static void AddScrolls(int count)
    {
        if (count == 0) return;
        D.scrolls = Mathf.Max(0, D.scrolls + count);
        Changed?.Invoke();
        Progress.Touch(); // 오른쪽 위 숫자
    }

    public static bool CanUpgrade(ArtUpgrades.Def def) =>
        !ArtUpgrades.InTrial && Learned(def.art) && ArtUpgrades.Level(def.id) < ArtUpgrades.MaxLevel && Scrolls > 0;

    public static bool TryUpgrade(ArtUpgrades.Def def)
    {
        if (!CanUpgrade(def)) return false;
        ArtUpgrades.Set(def.id, ArtUpgrades.Level(def.id) + 1);
        AddScrolls(-1);
        return true;
    }

    // 강화에 쓴 비급을 모두 돌려받음
    public static int Refund => ArtUpgrades.InTrial ? 0 : ArtUpgrades.Sum;

    public static void Respec()
    {
        int back = Refund;
        if (back <= 0) return;
        ArtUpgrades.Load(null);
        AddScrolls(back);
    }

    // 이름 있는 강적을 처음 벨 때 나오는 비급. 흑뢰에게서는 기술을 빼앗으므로 없음
    public static int ScrollsFrom(RegionMap land, RegionMap.Group group) =>
        group.leader == null || land.scene == AltarMap.SceneName ? 0 : group.boss ? 2 : 1;

    // ===== 예전 저장본 =====
    // 들고 있던 기술과 키운 기술은 이미 익힌 것으로 치고, 지금까지 벤 강적 · 연 상자의 비급에서 이미 키운 만큼을 뺀 나머지를 줌
    public static void Upgrade(StolenArt held, int[] levels)
    {
        if (D.artsVersion > 0) return;
        D.artsVersion = 1;
        int used = 0;
        foreach (ArtUpgrades.Def d in ArtUpgrades.All)
        {
            int level = levels != null && (int)d.id < levels.Length ? levels[(int)d.id] : 0;
            used += level;
            if (level > 0) Learn(d.art, false);
        }
        if (Array.IndexOf(All, held) >= 0)
        {
            Learn(held, false);
            D.artE = (int)held;
        }
        int earned = 0;
        foreach (RegionMap land in RegionMap.All)
        {
            int[] kills = Progress.Kills(land.Index);
            bool[] opened = Progress.Chests(land.Index);
            for (int i = 0; i < land.groups.Length; i++) if (kills[i] > 0) earned += ScrollsFrom(land, land.groups[i]);
            for (int i = 0; i < land.chests.Length; i++) if (opened[i] && land.chests[i].scroll) earned++;
        }
        D.scrolls = Mathf.Max(0, earned - used);
    }
}
