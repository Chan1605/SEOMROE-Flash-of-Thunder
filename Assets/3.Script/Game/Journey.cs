// 마을에서 엔딩까지의 길: 산문 숲 → 뇌운 협곡 → 불 꺼진 절 → 흑뢰의 제단 (RegionMap.All 순서). 따로 저장하지 않고 지역 진행(Progress)에서 읽음
//  지역의 보스를 베면 다음 지역이 열리고, 열린 곳은 마을 남쪽 문에서 바로 감 (VillagePortal)
//  예전 본편(InGame · Dungeon)의 길은 닫힘. 흑뢰를 벤 뒤 북쪽 산문이 시련의 터로 열림. 예전 본편에서 이미 흑뢰를 벤 저장본은 산문이 열린 채로 이 길을 처음부터 걸음
public static class Journey
{
    static int Count => RegionMap.All.Length;

    public static bool Open(int region) => region == 0 || Progress.Visited(region) || Progress.BossDown(region - 1);
    public static bool Ended => Progress.BossDown(Count - 1);

    // 다음에 갈 지역. 다 끝났으면 -1
    public static int Next
    {
        get
        {
            for (int i = 0; i < Count; i++) if (!Progress.BossDown(i)) return i;
            return -1;
        }
    }

    public static string Place(int region) => RegionMap.All[region].title;
    public static string Boss(int region) => RegionMap.All[region].groups[RegionMap.All[region].BossGroup].leader;

    // 화면 오른쪽 위에 늘 보이는 다음 길
    public static string Goal => Next < 0 ? "" : $"다음 길   {Place(Next)}  ·  {Boss(Next)}";

    // 남쪽 문에서 고를 때 보이는 그 지역의 형편
    public static string State(int region)
    {
        if (!Progress.BossDown(region)) return $"{Quests.With(Boss(region), "이", "가")} 길을 막고 있다";
        int taken = 0;
        foreach (Quests.Def d in Quests.All)
            if (d.region == region && Quests.State(d.id) == QuestState.Taken) taken++;
        return taken > 0 ? $"맡은 의뢰 {taken}" : "지나온 곳";
    }
}
