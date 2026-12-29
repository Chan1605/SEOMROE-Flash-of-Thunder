using UnityEditor;
using UnityEngine;
using static RegionBuilder;

// Tools/Setup/Forest Region — 산문 숲(탐색형 지역) 씬 생성. 배치 값은 ForestMap, 만드는 일은 RegionBuilder
public static class ForestRegionSetup
{
    [MenuItem("Tools/Setup/Forest Region")]
    public static void Run() => Build(new Plan
    {
        map = ForestMap.Map,
        theme = AssetDatabase.LoadAssetAtPath<ZoneTheme>("Assets/11.Data/Zone/Zone2_Forest.asset"),
        data = "Assets/11.Data/Zone/Forest Region",
        prefix = "Forest",
        root = "Forest_Region",
        places = Places,
        fires = new[] { (ForestMap.Gate, 4f, -2f), (ForestMap.Hearth, 0f, 2f), (ForestMap.Lanterns, 8.5f, 3f) },
        probes = new[] { ForestMap.Glade, ForestMap.Hearth, ForestMap.Raven, ForestMap.Camp, ForestMap.BossYard },
    });

    static void Places()
    {
        RegionMap map = ForestMap.Map;
        // 산문 어귀: 붉은 문과 석등
        Torii("Gate_Entrance", 0, ForestMap.Gate, 9.5f, 3.5f, false);
        Struct("Forest_StoneLantern", ForestMap.Gate, -4.5f, 4f, 0f);
        Struct("Forest_StoneLantern", ForestMap.Gate, 4.5f, 4f, 0f);
        // 솔바람 빈터: 갈림길마다 등롱 기둥
        foreach (int t in new[] { 1, 2, 3 })
        {
            Vector2 p = map.EdgeOf(map.trails[t], ForestMap.Glade, 11.5f, out Vector2 f) + new Vector2(f.y, -f.x) * (map.trails[t].half + 0.4f);
            StructAt("Forest_LanternPost", p, Yaw(-f), 0.6f);
        }
        Struct("Forest_Bench", ForestMap.Glade, -8.5f, -2f, 80f);
        // 이끼 연못
        Struct("Forest_StoneLantern", ForestMap.Pond, 4f, -8.5f, 0f);
        Struct("Forest_Bench", ForestMap.Pond, 5.5f, 9.5f, 20f);
        // 무너진 절터: 부러진 문과 제단, 흩어진 석등
        Struct("Broken_Torii", ForestMap.Ruins, -6f, 7.5f, 20f, 4f);
        Struct("Boss_Altar", ForestMap.Ruins, 7.5f, 3f, 250f, 4.2f);
        Struct("Forest_StoneLantern", ForestMap.Ruins, -9f, -4f, 0f);
        Struct("Forest_StoneLantern", ForestMap.Ruins, 3f, -10f, 0f);
        // 너도밤 쉼터
        Struct("Forest_Bench", ForestMap.Hearth, -4.5f, 1.5f, 90f);
        Struct("Forest_WoodPile", ForestMap.Hearth, -7.5f, 5.5f, 30f);
        Struct("Forest_LanternPost", ForestMap.Hearth, 7.5f, 6.5f, 200f);
        Struct("Forest_Crate", ForestMap.Hearth, -9f, 2.5f, 15f);
        // 까마귀 골짜기: 허수아비와 부러진 문
        Struct("Broken_Torii", ForestMap.Raven, -7f, 8f, 130f, 4f);
        Struct("Forest_Scarecrow", ForestMap.Raven, -9.5f, -3f, 70f);
        Struct("Forest_Scarecrow", ForestMap.Raven, 2f, 10.5f, 190f);
        Struct("Forest_Scarecrow", ForestMap.Raven, -4f, -10.5f, 20f);
        // 나무꾼 야영지
        Struct("Forest_House", ForestMap.Camp, 7.5f, 6.5f, 225f, 5.6f);
        Struct("Forest_WoodPile", ForestMap.Camp, 9.5f, -2f, 0f);
        Struct("Forest_WoodPile", ForestMap.Camp, 9.8f, -4.2f, 8f);
        Struct("Forest_Barrel", ForestMap.Camp, 1.5f, 10.5f, 0f);
        Struct("Forest_Crate", ForestMap.Camp, 0.2f, 11f, 25f);
        Struct("Forest_Table", ForestMap.Camp, -8.5f, -7f, 40f);
        Struct("Forest_Scarecrow", ForestMap.Camp, 4f, -11f, 0f);
        // 돌등 오솔길: 석등 두 줄
        for (int i = 0; i < 4; i++)
        foreach (float s in new[] { -1f, 1f })
            Struct("Forest_StoneLantern", ForestMap.Lanterns, -6f + i * 4.6f, s * 7.5f - 1f, 0f);
        // 벼랑 밑 기도터
        Struct("Forest_Shrine", ForestMap.Prayer, 5.5f, -4f, 300f, 4.8f, 6f);
        // 설풍의 마당
        Struct("Boss_Altar", ForestMap.BossYard, 0f, 14.5f, 180f, 4.2f);
        Struct("Boss_Embers", ForestMap.BossYard, 0f, 0f, 0f, 0f);
        Struct("Forest_StoneLantern", ForestMap.BossYard, -13f, 7f, 0f);
        Struct("Forest_StoneLantern", ForestMap.BossYard, 13f, 7f, 0f);
    }
}
