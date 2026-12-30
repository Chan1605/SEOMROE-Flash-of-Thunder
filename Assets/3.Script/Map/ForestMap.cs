using UnityEngine;
using static RegionMap;

// 산문 숲 배치 (RegionMap 자료). 지형을 바꾸는 값을 고쳤으면 Tools/Setup/Forest Region을 다시 실행
public static class ForestMap
{
    public const string SceneName = "SanmunForest";

    public const int Gate = 0, Glade = 1, Pond = 2, Ruins = 3, Hearth = 4, Raven = 5, Camp = 6, Lanterns = 7, BossYard = 8, Prayer = 9;

    static readonly Spot[] Spots =
    {
        new Spot { name = "산문 어귀", sub = "숲으로 드는 첫 문", at = new Vector2(0f, -102f), radius = 10f, height = 0f },
        new Spot { name = "솔바람 빈터", sub = "길이 세 갈래로 나뉜다", at = new Vector2(-4f, -64f), radius = 13f, height = 0.5f },
        new Spot { name = "이끼 연못", sub = "물가에 발자국이 남아 있다", at = new Vector2(-60f, -54f), radius = 14f, height = -1.5f },
        new Spot { name = "무너진 절터", sub = "방패를 든 자들이 지키고 있다", at = new Vector2(55f, -46f), radius = 14f, height = 2.5f },
        new Spot { name = "너도밤 쉼터", sub = "숲 한가운데, 숨을 고르는 곳", at = new Vector2(0f, -8f), radius = 13f, height = 2f },
        new Spot { name = "까마귀 골짜기", sub = "까마귀 떼가 앉은 골짜기", at = new Vector2(-98f, -4f), radius = 14f, height = -3f, hidden = true },
        new Spot { name = "나무꾼 야영지", sub = "버려진 오두막에 연기가 오른다", at = new Vector2(66f, 22f), radius = 14f, height = 4f },
        new Spot { name = "돌등 오솔길", sub = "꺼진 석등이 줄지어 서 있다", at = new Vector2(-48f, 42f), radius = 13f, height = 3f },
        new Spot { name = "설풍의 마당", sub = "질풍의 설풍이 기다린다", at = new Vector2(6f, 80f), radius = 18f, height = 6f },
        new Spot { name = "벼랑 밑 기도터", sub = "아무도 찾지 않는 작은 사당", at = new Vector2(104f, -14f), radius = 9f, height = 1f, hidden = true },
    };

    static readonly Trail[] Trails =
    {
        new Trail { from = Gate, to = Glade, half = 3.4f, bend = 4f },
        new Trail { from = Glade, to = Pond, half = 2.8f, bend = 7f },
        new Trail { from = Glade, to = Ruins, half = 2.8f, bend = -8f },
        new Trail { from = Glade, to = Hearth, half = 3.2f, bend = -6f },
        new Trail { from = Pond, to = Raven, half = 1.9f, bend = 9f, hidden = true },
        new Trail { from = Ruins, to = Camp, half = 2.6f, bend = 7f },
        new Trail { from = Ruins, to = Prayer, half = 1.9f, bend = -8f, hidden = true },
        new Trail { from = Hearth, to = Lanterns, half = 2.8f, bend = -7f },
        new Trail { from = Hearth, to = Camp, half = 2.8f, bend = 8f },
        new Trail { from = Lanterns, to = BossYard, half = 2.8f, bend = 8f },
        new Trail { from = Camp, to = BossYard, half = 2.8f, bend = -8f },
        new Trail { from = Raven, to = Lanterns, half = 2.2f, bend = 8f, hidden = true }, // 지름길: 골짜기 쪽에서만 열리는 문
    };

    static readonly Group[] Groups =
    {
        new Group { spot = Glade, offset = new Vector2(1f, 3f), kinds = "ss" },
        new Group { spot = Pond, offset = new Vector2(3f, 4f), kinds = "sac" },
        new Group { spot = Ruins, offset = new Vector2(1f, 1f), kinds = "sga" },
        new Group { trail = 3, along = 0.55f, kinds = "sn" },
        new Group { trail = 5, along = 0.5f, kinds = "sa" },
        new Group { trail = 9, along = 0.45f, kinds = "ng" },
        new Group { trail = 10, along = 0.5f, kinds = "san" },
        new Group { spot = Lanterns, offset = new Vector2(0f, 1f), kinds = "ssmc" },
        new Group { spot = Raven, offset = new Vector2(-3f, 2f), kinds = "sn", leader = "까마귀 묵오", leaderKind = 'w', health = 3f, damage = 1.3f,
            gear = new[] { GearId.Raven, GearId.SpreadCharm } },
        new Group { spot = Camp, offset = new Vector2(1f, 2f), kinds = "sa", leader = "사냥꾼 적아", leaderKind = 'c', health = 6f, damage = 1.3f,
            gear = new[] { GearId.HunterRobe } },
        new Group { spot = BossYard, offset = new Vector2(0f, 6f), kinds = "", leader = "질풍의 설풍", leaderKind = 'c', health = 11f, damage = 1.6f,
            gear = new[] { GearId.FlashBlade, GearId.StormHat }, boss = true },
    };

    static readonly Chest[] Chests =
    {
        new Chest { spot = Pond, offset = new Vector2(-9f, -6f), gear = GearId.None },
        new Chest { spot = Ruins, offset = new Vector2(6f, 8f), gear = GearId.IronRobe },
        new Chest { spot = Lanterns, offset = new Vector2(-9f, 4f), gear = GearId.CounterCharm },
        new Chest { spot = Prayer, offset = new Vector2(3.5f, 2f), gear = GearId.HawkHat },
    };

    // 다른 정적 값이 모두 채워진 뒤에 만들어지도록 맨 아래에 둠
    public static readonly RegionMap Map = new RegionMap
    {
        scene = SceneName, title = "산문 숲", cleared = "산문 숲이 잠잠해졌다", shortcut = "까마귀 골짜기  ↔  돌등 오솔길",
        gate = Gate, bossYard = BossYard, spots = Spots, trails = Trails, groups = Groups, chests = Chests,
        pondCenter = new Vector2(-64f, -50f), pondRadius = 4.6f, pondDepth = 0.8f,
        shortcutTrail = 11, shortcutAt = 0.72f,
        links = new[]
        {
            new Link { spot = BossYard, offset = new Vector2(-10f, 9f), scene = GorgeMap.SceneName, text = "뇌운 협곡으로", afterBoss = true },
            new Link { spot = Gate, offset = new Vector2(6f, -5f), scene = GorgeMap.SceneName, text = "뇌운 협곡으로" },
            new Link { spot = Gate, offset = new Vector2(-6f, -5f), scene = TempleMap.SceneName, text = "불 꺼진 절로" },
        },
    };
}
