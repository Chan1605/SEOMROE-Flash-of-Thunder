using UnityEngine;
using static RegionMap;

// 흑뢰의 제단 배치 (RegionMap 자료). 지형을 바꾸는 값을 고쳤으면 Tools/Setup/Altar Region을 다시 실행
//  탐색 지역이 아니라 짧은 오르막 끝의 결전장. 붉은 문을 지나 마지막 화톳불 → 제단. 적은 흑뢰 하나뿐
//  싸움의 하늘(비 · 어둠 · 새벽)과 엔딩은 BlackAltar, 세 막의 규칙은 EnemySwordsman.Black
public static class AltarMap
{
    public const string SceneName = "BlackAltar";

    public const int Gate = 0, Fire = 1, Yard = 2;
    public const float LampRing = 13f, StoneRing = 17f;

    static readonly Spot[] Spots =
    {
        new Spot { name = "검은 산마루", sub = "칼이 길을 따라 꽂혀 있다", at = new Vector2(8f, -78f), radius = 9f, height = 0f },
        new Spot { name = "마지막 화톳불", sub = "여기서부터는 돌아오지 않은 자들의 길이다", at = new Vector2(-8f, -40f), radius = 9f, height = 5f },
        new Spot { name = "흑뢰의 제단", sub = "벼락이 처음 떨어진 자리", at = new Vector2(0f, 14f), radius = 22f, height = 11f },
    };

    static readonly Trail[] Trails =
    {
        new Trail { from = Gate, to = Fire, half = 3.4f, bend = 4f },
        new Trail { from = Fire, to = Yard, half = 3.6f, bend = -3f },
    };

    static readonly Group[] Groups =
    {
        new Group { spot = Yard, offset = new Vector2(0f, 7f), kinds = "", leader = "흑뢰", leaderKind = 'b', gear = new[] { GearId.BlackThunder }, boss = true },
    };

    static Lamp LampOn(float angle) => new Lamp { spot = Yard, offset = Ring(angle, LampRing) };
    static Stone StoneOn(float angle) => new Stone { spot = Yard, offset = Ring(angle, StoneRing) };
    static Vector2 Ring(float angle, float r) => new Vector2(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad)) * r;

    public static readonly RegionMap Map = new RegionMap
    {
        scene = SceneName, title = "흑뢰의 제단", cleared = "흑뢰가 걷혔다", shortcut = "",
        gate = Gate, bossYard = Yard, spots = Spots, trails = Trails, groups = Groups, chests = new Chest[0],
        shortcutTrail = -1, pondCenter = new Vector2(999f, 999f), rain = false, damage = 1.3f, nightLater = true,
        stones = new[] { StoneOn(60f), StoneOn(-60f), StoneOn(135f), StoneOn(-135f) },
        lamps = new[] { LampOn(36f), LampOn(108f), LampOn(180f), LampOn(-108f), LampOn(-36f) },
        links = new[] { new Link { spot = Yard, offset = new Vector2(8f, -14.5f), scene = "Village", text = "새벽의 마을로", afterBoss = true } },
    };
}
