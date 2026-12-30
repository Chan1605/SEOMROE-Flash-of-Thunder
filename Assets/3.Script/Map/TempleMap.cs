using UnityEngine;
using static RegionMap;

// 불 꺼진 절 배치 (RegionMap 자료). 지형을 바꾸는 값을 고쳤으면 Tools/Setup/Temple Region을 다시 실행
//  남쪽의 불탄 마을에서 북쪽 법당 마당까지 올라가는 어두운 산. 석등을 번개로 켤수록 땅이 밝아지고(RegionDark), 등지기를 베면 날이 밝음
public static class TempleMap
{
    public const string SceneName = "DarkTemple";

    public const int Gate = 0, Village = 1, Paddy = 2, Well = 3, Nameless = 4, OneGate = 5, Bell = 6, Stupa = 7, Hut = 8, Quarters = 9, Hall = 10, Yard = 11;

    static readonly Spot[] Spots =
    {
        new Spot { name = "재 덮인 어귀", sub = "불빛이 하나도 없다", at = new Vector2(30f, -106f), radius = 10f, height = 0f },
        new Spot { name = "불탄 마을", sub = "살던 사람들은 불을 피해 절로 올라갔다", at = new Vector2(-6f, -68f), radius = 17f, height = 1f },
        new Spot { name = "말라붙은 논", sub = "허수아비만 남아 있다", at = new Vector2(76f, -70f), radius = 14f, height = -2f },
        new Spot { name = "마른 우물", sub = "두레박 줄이 끊겨 있다", at = new Vector2(-68f, -84f), radius = 13f, height = 0f },
        new Spot { name = "이름 지운 사당", sub = "위패마다 이름이 긁혀 있다", at = new Vector2(-104f, -40f), radius = 12f, height = 4f, hidden = true },
        new Spot { name = "일주문", sub = "여기부터 절이다", at = new Vector2(2f, -22f), radius = 12f, height = 6f },
        new Spot { name = "종 떨어진 누각", sub = "종은 울리지 못하고 땅에 박혔다", at = new Vector2(56f, -14f), radius = 14f, height = 9f },
        new Spot { name = "부도밭", sub = "스님들이 잠든 돌탑", at = new Vector2(-54f, -18f), radius = 14f, height = 8f },
        new Spot { name = "불씨 움막", sub = "누군가 마지막 불씨를 숨겨 두었다", at = new Vector2(104f, -8f), radius = 9f, height = 9f, hidden = true },
        new Spot { name = "빈 요사채", sub = "신발이 가지런히 놓여 있다", at = new Vector2(-52f, 38f), radius = 13f, height = 13f },
        new Spot { name = "불 없는 법당", sub = "부처 앞의 촛대까지 꺼졌다", at = new Vector2(60f, 40f), radius = 15f, height = 13f },
        new Spot { name = "등불 마당", sub = "아직 불이 켜져 있다", at = new Vector2(2f, 86f), radius = 20f, height = 18f },
    };

    static readonly Trail[] Trails =
    {
        new Trail { from = Gate, to = Village, half = 3.2f, bend = 4f },
        new Trail { from = Gate, to = Paddy, half = 2.5f, bend = 5f },
        new Trail { from = Village, to = Paddy, half = 2.8f, bend = -6f },
        new Trail { from = Village, to = Well, half = 2.8f, bend = -5f },
        new Trail { from = Village, to = OneGate, half = 3.2f, bend = 3f },
        new Trail { from = Well, to = Nameless, half = 1.9f, bend = -7f, hidden = true },
        new Trail { from = Well, to = Stupa, half = 2.7f, bend = 6f },
        new Trail { from = OneGate, to = Stupa, half = 2.8f, bend = 5f },
        new Trail { from = OneGate, to = Bell, half = 2.8f, bend = -5f },
        new Trail { from = Stupa, to = Quarters, half = 2.7f, bend = -6f },
        new Trail { from = Bell, to = Hall, half = 2.8f, bend = -5f },
        new Trail { from = Quarters, to = Yard, half = 2.8f, bend = -6f },
        new Trail { from = Hall, to = Yard, half = 2.8f, bend = 6f },
        new Trail { from = Hall, to = Hut, half = 1.9f, bend = 7f, hidden = true },
        new Trail { from = Hut, to = Paddy, half = 2f, bend = 6f, hidden = true }, // 지름길: 움막 쪽에서만 열리는 문 → 어귀 옆 논으로
    };

    // 어두워서 한 번에 만나는 수는 협곡보다 적고, 자객이 많음
    static readonly Group[] Groups =
    {
        new Group { spot = Village, offset = new Vector2(4f, 4f), kinds = "ssna" },
        new Group { spot = Paddy, offset = new Vector2(1f, 5f), kinds = "ccn" },
        new Group { spot = Well, offset = new Vector2(-1f, 1f), kinds = "gsm" },
        new Group { trail = 4, along = 0.55f, kinds = "nn" },
        new Group { trail = 6, along = 0.5f, kinds = "sga" },
        new Group { spot = Stupa, offset = new Vector2(1f, 1f), kinds = "nnmw" },
        new Group { trail = 10, along = 0.5f, kinds = "cga" },
        new Group { spot = Quarters, offset = new Vector2(1f, -1f), kinds = "wnsa" },
        new Group { spot = Hall, offset = new Vector2(-1f, -1f), kinds = "wgmn" },
        new Group { trail = 11, along = 0.5f, kinds = "wnn" },
        new Group { trail = 12, along = 0.5f, kinds = "gcm" },
        new Group { spot = Nameless, offset = new Vector2(2f, 1f), kinds = "n", leader = "이름 지우는 야월", leaderKind = 'n', health = 7f, damage = 1.4f,
            gear = new[] { GearId.ShadeRobe } },
        new Group { spot = Bell, offset = new Vector2(1f, 1f), kinds = "ss", leader = "종지기 범골", leaderKind = 'g', health = 6.5f, damage = 1.5f, scroll = true },
        new Group { spot = Yard, offset = new Vector2(0f, 6f), kinds = "", leader = "등지기 무명", leaderKind = 'b',
            gear = new[] { GearId.LampBlade }, boss = true },
    };

    static readonly Chest[] Chests =
    {
        new Chest { spot = Well, offset = new Vector2(-8f, -6f), iron = 6 },
        new Chest { spot = Stupa, offset = new Vector2(-9f, 6f), iron = 6 },
        new Chest { spot = Quarters, offset = new Vector2(-8f, 6f), iron = 6, scroll = true },
        new Chest { spot = Hut, offset = new Vector2(3f, 4.5f), iron = 8, scroll = true },
    };

    public static readonly RegionMap Map = new RegionMap
    {
        scene = SceneName, title = "불 꺼진 절", cleared = "날이 밝았다", shortcut = "불씨 움막  ↔  말라붙은 논",
        gate = Gate, bossYard = Yard, spots = Spots, trails = Trails, groups = Groups, chests = Chests,
        pondCenter = new Vector2(81f, -75f), pondRadius = 4.6f, pondDepth = 0.5f,
        shortcutTrail = 14, shortcutAt = 0.82f, health = 1.5f, damage = 1.3f,
        links = new[]
        {
            new Link { spot = Yard, offset = new Vector2(-11f, 9f), scene = "Village", text = "마을로 돌아가기", afterBoss = true },
            new Link { spot = Yard, offset = new Vector2(11f, 9f), scene = AltarMap.SceneName, text = "흑뢰의 제단으로", afterBoss = true },
        },
        lamps = new[]
        {
            new Lamp { spot = Gate, offset = new Vector2(1f, 6.5f) },
            new Lamp { spot = Village, offset = new Vector2(-1f, -1f) },
            new Lamp { spot = Village, offset = new Vector2(6.5f, 7f) },
            new Lamp { spot = Paddy, offset = new Vector2(-4f, 3f) },
            new Lamp { spot = Well, offset = new Vector2(-1.5f, 5.5f) },
            new Lamp { spot = Nameless, offset = new Vector2(-1f, -2f) },
            new Lamp { spot = OneGate, offset = new Vector2(-6f, 4f) },
            new Lamp { spot = Bell, offset = new Vector2(-3f, 4f) },
            new Lamp { spot = Stupa, offset = new Vector2(0f, -1f) },
            new Lamp { spot = Hut, offset = new Vector2(-3f, 0f) },
            new Lamp { spot = Quarters, offset = new Vector2(3f, 2f) },
            new Lamp { spot = Hall, offset = new Vector2(-5f, 1f) },
            new Lamp { spot = Hall, offset = new Vector2(6f, 0f) },
            // 등불 마당: 처음부터 켜져 있고, 등지기가 끔
            new Lamp { spot = Yard, offset = new Vector2(0f, -10f) },
            new Lamp { spot = Yard, offset = new Vector2(-10.5f, -3f) },
            new Lamp { spot = Yard, offset = new Vector2(10.5f, -3f) },
            new Lamp { spot = Yard, offset = new Vector2(-7f, 9.5f) },
            new Lamp { spot = Yard, offset = new Vector2(7f, 9.5f) },
        },
    };
}
