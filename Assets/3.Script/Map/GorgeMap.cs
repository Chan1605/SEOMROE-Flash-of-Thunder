using UnityEngine;
using static RegionMap;

// 뇌운 협곡 배치 (RegionMap 자료). 지형을 바꾸는 값을 고쳤으면 Tools/Setup/Gorge Region을 다시 실행
//  남서쪽 어귀에서 북쪽 제단까지 줄곧 올라가는 바위 협곡. 벼락 들 · 벼락 능선에는 벼락이 쉬지 않고 떨어지고(적도 맞음), 뇌석을 베면 번개가 터짐
public static class GorgeMap
{
    public const string SceneName = "ThunderGorge";

    public const int Gate = 0, Field = 1, Stream = 2, Grave = 3, Shade = 4, Stones = 5, Watch = 6, Tree = 7, Ridge = 8, Pass = 9, Altar = 10;

    static readonly Spot[] Spots =
    {
        new Spot { name = "협곡 어귀", sub = "바람에 쇠 냄새가 섞여 있다", at = new Vector2(-84f, -100f), radius = 10f, height = 0f },
        new Spot { name = "벼락 들", sub = "벼락은 적과 나를 가리지 않는다", at = new Vector2(-36f, -78f), radius = 15f, height = 1f },
        new Spot { name = "검은 여울", sub = "물이 고여 하늘을 비춘다", at = new Vector2(28f, -92f), radius = 14f, height = -5f },
        new Spot { name = "이름 없는 무덤", sub = "주인 잃은 칼이 빼곡히 꽂혀 있다", at = new Vector2(94f, -98f), radius = 14f, height = -3f, hidden = true },
        new Spot { name = "바위 그늘", sub = "벼락이 닿지 않는 곳", at = new Vector2(-8f, -30f), radius = 12f, height = 4f },
        new Spot { name = "뇌석 고개", sub = "돌이 번개를 머금고 운다", at = new Vector2(-78f, -30f), radius = 14f, height = 8f },
        new Spot { name = "무너진 망루", sub = "협곡을 굽어보던 자리", at = new Vector2(64f, -30f), radius = 14f, height = 7f },
        new Spot { name = "벼락 맞은 신목", sub = "타 죽은 나무가 아직 따뜻하다", at = new Vector2(-106f, 28f), radius = 10f, height = 13f, hidden = true },
        new Spot { name = "벼락 능선", sub = "하늘과 가장 가까운 길", at = new Vector2(-40f, 32f), radius = 15f, height = 11f },
        new Spot { name = "칼바람 목", sub = "두 벼랑 사이로 바람이 운다", at = new Vector2(52f, 32f), radius = 13f, height = 12f },
        new Spot { name = "천둥 제단", sub = "철벽 강우가 지키고 있다", at = new Vector2(4f, 88f), radius = 20f, height = 15f },
    };

    static readonly Trail[] Trails =
    {
        new Trail { from = Gate, to = Field, half = 3.2f, bend = 4f },
        new Trail { from = Field, to = Stream, half = 2.8f, bend = 6f },
        new Trail { from = Field, to = Shade, half = 3f, bend = 5f },
        new Trail { from = Field, to = Stones, half = 2.6f, bend = -5f },
        new Trail { from = Stream, to = Grave, half = 1.9f, bend = -8f, hidden = true },
        new Trail { from = Stream, to = Watch, half = 2.8f, bend = 7f },
        new Trail { from = Shade, to = Watch, half = 2.8f, bend = 6f },
        new Trail { from = Shade, to = Ridge, half = 2.8f, bend = 6f },
        new Trail { from = Stones, to = Ridge, half = 2.6f, bend = 6f },
        new Trail { from = Stones, to = Tree, half = 1.9f, bend = -6f, hidden = true },
        new Trail { from = Watch, to = Pass, half = 2.8f, bend = 7f },
        new Trail { from = Ridge, to = Altar, half = 2.8f, bend = -7f },
        new Trail { from = Pass, to = Altar, half = 2.8f, bend = 7f },
        new Trail { from = Tree, to = Gate, half = 2f, bend = 7f, hidden = true }, // 지름길: 신목 쪽에서만 열리는 문 → 어귀로 곧장
    };

    static readonly Group[] Groups =
    {
        new Group { spot = Field, offset = new Vector2(3f, 2f), kinds = "ssac" },
        new Group { spot = Stream, offset = new Vector2(2f, 3f), kinds = "sgm" },
        new Group { spot = Stones, offset = new Vector2(-1f, 1f), kinds = "gsmw" },
        new Group { trail = 5, along = 0.5f, kinds = "na" },
        new Group { trail = 6, along = 0.5f, kinds = "sga" },
        new Group { trail = 8, along = 0.5f, kinds = "nw" },
        new Group { spot = Ridge, offset = new Vector2(1f, 2f), kinds = "sgma" },
        new Group { spot = Pass, offset = new Vector2(0f, 1f), kinds = "wgna" },
        new Group { trail = 11, along = 0.5f, kinds = "cgm" },
        new Group { trail = 12, along = 0.5f, kinds = "wnn" },
        new Group { spot = Grave, offset = new Vector2(3f, 1f), kinds = "", leader = "무덤지기 백영", leaderKind = 'w', health = 5f, damage = 1.4f,
            gear = new[] { GearId.WaveCharm } },
        new Group { spot = Watch, offset = new Vector2(1f, 2f), kinds = "aa", leader = "봉화꾼 화경", leaderKind = 'c', health = 6.5f, damage = 1.4f,
            gear = new[] { GearId.StormRobe } },
        new Group { spot = Altar, offset = new Vector2(0f, 7f), kinds = "", leader = "철벽 강우", leaderKind = 'b',
            gear = new[] { GearId.StormKeeper }, wears = new[] { GearId.IronRobe, GearId.StormHat }, boss = true },
    };

    static readonly Chest[] Chests =
    {
        new Chest { spot = Stream, offset = new Vector2(8f, -7f), iron = 5 },
        new Chest { spot = Stones, offset = new Vector2(-9f, 6f), iron = 5 },
        new Chest { spot = Pass, offset = new Vector2(9f, -2f), iron = 6 },
        new Chest { spot = Tree, offset = new Vector2(-4f, 5f), iron = 10, marks = 2, scroll = true },
    };

    public static readonly RegionMap Map = new RegionMap
    {
        scene = SceneName, title = "뇌운 협곡", cleared = "천둥이 잦아들었다", shortcut = "벼락 맞은 신목  ↔  협곡 어귀",
        gate = Gate, bossYard = Altar, spots = Spots, trails = Trails, groups = Groups, chests = Chests,
        pondCenter = new Vector2(23f, -97f), pondRadius = 5.4f, pondDepth = 0.6f,
        shortcutTrail = 13, shortcutAt = 0.84f, rain = true, health = 1.3f, damage = 1.2f,
        links = new[]
        {
            new Link { spot = Altar, offset = new Vector2(-11f, 9f), scene = "Village", text = "마을로 돌아가기", afterBoss = true },
            new Link { spot = Altar, offset = new Vector2(11f, 9f), scene = TempleMap.SceneName, text = "불 꺼진 절로", afterBoss = true },
        },
        storms = new[]
        {
            new Storm { spot = Field, every = 1.5f },
            new Storm { spot = Ridge, every = 1.1f },
        },
        stones = new[]
        {
            new Stone { spot = Field, offset = new Vector2(-6f, 7f) },
            new Stone { spot = Stones, offset = new Vector2(5f, 4.5f) },
            new Stone { spot = Stones, offset = new Vector2(-5.5f, -3f) },
            new Stone { spot = Stones, offset = new Vector2(3f, -6.5f) },
            new Stone { spot = Ridge, offset = new Vector2(-7f, 3f) },
            new Stone { spot = Ridge, offset = new Vector2(6.5f, -5f) },
            new Stone { spot = Pass, offset = new Vector2(-5f, 4f) },
            new Stone { spot = Altar, offset = new Vector2(-9.5f, 2f) },
            new Stone { spot = Altar, offset = new Vector2(9.5f, 2f) },
        },
    };
}
