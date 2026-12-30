using System;
using System.Collections.Generic;
using UnityEngine;

// 액션RPG 진행: 재료 · 장비 단계 · 의뢰 · 산문 숲에서 바뀐 것. RunState가 씬을 넘기고 SaveGame이 저장할 때 같이 담음
//  재료 · 의뢰 · 숲은 여기 값이 곧 진짜. 장비는 연습장(F7)에서 마음대로 바꿔 볼 수 있어 떠날 때 찍어 둔 것(gear)으로 되돌림
public static class Progress
{
    // JsonUtility로 그대로 저장. 예전 저장본에는 없음 → 빈 진행
    // 숲 다음 지역부터의 진행 (숲은 예전 저장본과 맞추려고 Data에 바로 있음)
    [Serializable]
    public class Area
    {
        public bool visited, door;
        public bool[] found = new bool[0], chests = new bool[0];
        public int[] kills = new int[0];
        public string fog = "";
        public bool[] lamps = new bool[0]; // 어두운 지역: 켠 석등
        public bool lampsDone;             // 모두 켠 보상을 받음
    }

    [Serializable]
    public class Data
    {
        public int iron, marks;                       // 뇌철 · 강적의 징표
        public int[] owned = new int[0], worn = new int[0], levels = new int[0]; // 장비: 번호 · 낀 번호 · owned와 같은 순서의 단계
        public int[] questState = new int[0], questCount = new int[0], questDone = new int[0]; // Quests.All 순서
        public bool[] found = new bool[0], chests = new bool[0]; // 숲: 찾은 곳 · 연 상자
        public int[] kills = new int[0];              // 숲: 이름 있는 강적을 벤 횟수 (ForestMap.Groups 순서)
        public bool door;                             // 숲: 지름길
        public string fog = "";                       // 숲: 지도에서 밝힌 곳
        public Area[] areas = new Area[0];            // RegionMap.All 순서에서 숲을 뺀 것
        public int[] arts = new int[0];               // 익힌 기술 (StolenArt) · 끼운 것 · 남은 비급. Arts가 다룸
        public int artE, artT, scrolls;
        public int artsVersion;                       // 0 = 기술을 잃던 때의 저장본 → Arts.Upgrade
    }

    public static Data Now { get; private set; } = new Data();
    public static event Action Changed; // 재료 · 의뢰가 바뀜 (화면 표시용)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        Now = new Data();
        Changed = null;
    }

    public static void Clear()
    {
        Now = new Data();
        Gear.Clear();
        Changed?.Invoke();
    }

    // ===== RunState가 부름 =====
    public static Data Capture()
    {
        GearDrop.CollectAll(); // 아직 안 주운 장비를 두고 떠나지 않게
        IronDrop.CollectAll();
        if (RegionDirector.Instance != null) RegionDirector.Instance.Store();
        Gear.Write(Now);
        return Now;
    }

    // 저장본을 읽어 옴 (장비는 씬을 옮길 때 RestoreGear가 끼움)
    public static void Load(Data data)
    {
        Now = data ?? new Data();
        Changed?.Invoke();
    }

    public static void RestoreGear() => Gear.Read(Now);

    // ===== 재료 =====
    public static int Iron => Now.iron;
    public static int Marks => Now.marks;

    public static void Add(int iron, int marks = 0)
    {
        if (iron == 0 && marks == 0) return;
        Now.iron = Mathf.Max(0, Now.iron + iron);
        Now.marks = Mathf.Max(0, Now.marks + marks);
        Changed?.Invoke();
    }

    public static void Touch() => Changed?.Invoke();

    // 길이가 모자라면(예전 저장본 · 늘어난 목록) 늘려서 씀
    public static T[] Fit<T>(ref T[] list, int size)
    {
        if (list == null) list = new T[size];
        else if (list.Length < size) Array.Resize(ref list, size);
        return list;
    }

    // ===== 지역마다 (region = RegionMap.All 번호) =====
    static Area AreaOf(int region)
    {
        Area[] list = Fit(ref Now.areas, RegionMap.All.Length - 1);
        return list[region - 1] ??= new Area();
    }

    public static int[] Kills(int region) => Fit(ref (region == 0 ? ref Now.kills : ref AreaOf(region).kills), RegionMap.All[region].groups.Length);
    public static bool[] Found(int region) => Fit(ref (region == 0 ? ref Now.found : ref AreaOf(region).found), RegionMap.All[region].spots.Length);
    public static bool[] Chests(int region) => Fit(ref (region == 0 ? ref Now.chests : ref AreaOf(region).chests), RegionMap.All[region].chests.Length);
    public static bool[] Lamps(int region) => Fit(ref AreaOf(region).lamps, RegionMap.All[region].lamps.Length); // 숲(0)에는 없음
    public static bool LampsRewarded(int region) => AreaOf(region).lampsDone;
    public static void RewardLamps(int region) => AreaOf(region).lampsDone = true;
    public static bool Door(int region) => region == 0 ? Now.door : AreaOf(region).door;
    public static string Fog(int region) => region == 0 ? Now.fog : AreaOf(region).fog;
    public static bool Visited(int region) => region == 0 || AreaOf(region).visited;
    public static void Visit(int region) { if (region > 0) AreaOf(region).visited = true; }
    public static bool BossDown(int region) => Kills(region)[RegionMap.All[region].BossGroup] > 0;

    public static void SetMap(int region, bool door, string fog)
    {
        if (region == 0) { Now.door = door; Now.fog = fog; }
        else { AreaOf(region).door = door; AreaOf(region).fog = fog; }
    }
}
