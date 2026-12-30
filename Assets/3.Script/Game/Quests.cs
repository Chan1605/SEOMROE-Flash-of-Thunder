using System;
using UnityEngine;

// 마을 의뢰판의 의뢰. 맡기 → 지역에서 해내기 → 돌아와 보고하면 보상
//  현상수배: 이미 벤 강적도 다시 맡으면 더 강해져 돌아옴 (되풀이) · 구출: 풀어 준 사람이 마을에 남고 새 일이 열림 · 채집: 약초꾼을 구하면 열림
public enum QuestId { WantedRaven, WantedHunter, WantedGale, RescueSmith, RescueHerbalist, Herbs, WantedGraver, WantedBeacon, WantedRain, Stones, WantedEraser, WantedBell, WantedKeeper, Lamps, WantedBlack } // 저장 번호 유지: 뒤에만 추가
public enum QuestKind { Wanted, Rescue, Gather }
public enum QuestState { Open, Taken, Ready, Closed } // Ready: 해냈고 보고만 남음

public static class Quests
{
    public class Def
    {
        public QuestId id;
        public QuestKind kind;
        public string title, client, text, place;
        public int region;         // RegionMap.All 번호 (의뢰판의 쪽). 숲 밖의 의뢰는 그 지역에 가 본 뒤에 붙음
        public int spot;           // 그 지역의 장소
        public int group = -1;     // 현상수배 대상 · 구출을 막는 무리
        public string tag;         // 채집 의뢰의 이름표
        public int need = 1;
        public int iron, marks, points;
        public int scrolls;        // 기술 비급: 처음 보고할 때만
        public string unlocks;     // 보고했을 때 덧붙이는 말
        public QuestId? after;     // 이 의뢰를 끝내야 붙음
    }

    public static readonly Def[] All =
    {
        new Def { id = QuestId.WantedRaven, kind = QuestKind.Wanted, title = "까마귀 묵오", client = "산문 관아", spot = ForestMap.Raven, group = 8,
            place = "연못 너머 어딘가", text = "빼앗은 검술로 사람을 벤다. 연못 뒤 수풀에서 까마귀 떼를 보았다는 말이 있다.", iron = 8, marks = 1 },
        new Def { id = QuestId.WantedHunter, kind = QuestKind.Wanted, title = "사냥꾼 적아", client = "산문 관아", spot = ForestMap.Camp, group = 9,
            place = "나무꾼 야영지", text = "나무꾼들을 내쫓고 야영지를 차지했다. 창처럼 곧게 달려드니 옆으로 비켜라.", iron = 8, marks = 1 },
        new Def { id = QuestId.WantedGale, kind = QuestKind.Wanted, title = "질풍의 설풍", client = "산문 관아", spot = ForestMap.BossYard, group = 10,
            place = "설풍의 마당", text = "숲의 무리를 거느린 우두머리. 마당에 발을 들이면 결계가 닫힌다.", iron = 14, marks = 2 },
        new Def { id = QuestId.RescueSmith, kind = QuestKind.Rescue, title = "끌려간 제자", client = "대장장이 무쇠", spot = ForestMap.Ruins, group = 2,
            place = "무너진 절터", text = "뇌철을 캐러 간 제자가 돌아오지 않는다. 그 아이의 손 없이는 명검을 깨울 수 없다.", iron = 6, marks = 1,
            unlocks = "대장간에서 각성을 할 수 있다" },
        new Def { id = QuestId.RescueHerbalist, kind = QuestKind.Rescue, title = "돌아오지 않는 약초꾼", client = "마을 사람들", spot = ForestMap.Lanterns, group = 7,
            place = "돌등 오솔길", text = "석등이 꺼진 뒤로 약초꾼의 소식이 끊겼다. 칼 찬 무리가 오솔길에 진을 쳤다.", iron = 6, points = 1, scrolls = 1,
            unlocks = "약초꾼이 새 의뢰를 붙였다" },
        new Def { id = QuestId.Herbs, kind = QuestKind.Gather, tag = "약초 구함", title = "푸른 약초", client = "약초꾼 초희", spot = ForestMap.Pond, need = 5,
            place = "숲 가장자리 곳곳", text = "번개 맞은 땅에서만 푸르게 빛나는 풀이 있다. 다섯 뿌리면 된다. 외진 데일수록 많다.", iron = 12,
            after = QuestId.RescueHerbalist },
        new Def { id = QuestId.WantedGraver, kind = QuestKind.Wanted, title = "무덤지기 백영", client = "협곡 파수꾼", region = 1, spot = GorgeMap.Grave, group = 10,
            place = "검은 여울 너머 어딘가", text = "무덤에 꽂힌 칼을 뽑아 쓴다. 휘두르면 칼바람이 날아오니 거리를 두어도 안심하지 마라.", iron = 14, marks = 2 },
        new Def { id = QuestId.WantedBeacon, kind = QuestKind.Wanted, title = "봉화꾼 화경", client = "협곡 파수꾼", region = 1, spot = GorgeMap.Watch, group = 11,
            place = "무너진 망루", text = "벼락을 맞고도 멀쩡했다는 자. 망루에서 내려다보다가 곧장 달려든다.", iron = 14, marks = 2 },
        new Def { id = QuestId.WantedRain, kind = QuestKind.Wanted, title = "철벽 강우", client = "협곡 파수꾼", region = 1, spot = GorgeMap.Altar, group = 12,
            place = "천둥 제단", text = "앞에서는 어떤 칼도 듣지 않는다. 다만 그 방패도 쇠라, 벼락만은 막지 못한다더라.", iron = 24, marks = 3 },
        new Def { id = QuestId.Stones, kind = QuestKind.Gather, tag = "일손 구함", title = "뇌석 깨우기", client = "대장장이 무쇠", region = 1, spot = GorgeMap.Stones, need = 5,
            place = "협곡 곳곳의 뇌석", text = "번개 머금은 돌을 베면 뇌철이 부스러져 나온다. 적을 곁에 끌어들여 다섯 번만 터뜨려 다오.", iron = 20, points = 1 },
        new Def { id = QuestId.WantedEraser, kind = QuestKind.Wanted, title = "이름 지우는 야월", client = "떠돌이 스님", region = 2, spot = TempleMap.Nameless, group = 11,
            place = "마른 우물 서쪽 어딘가", text = "죽은 이의 이름을 긁어내는 그림자. 불빛 곁에 서면 숨지 못한다더라.", iron = 18, marks = 2 },
        new Def { id = QuestId.WantedBell, kind = QuestKind.Wanted, title = "종지기 범골", client = "떠돌이 스님", region = 2, spot = TempleMap.Bell, group = 12,
            place = "종 떨어진 누각", text = "종을 떨어뜨린 자다. 큰 방패를 들었으니 번개로 깨라. 절의 기술 비급을 품고 있다.", iron = 18, marks = 2 },
        new Def { id = QuestId.WantedKeeper, kind = QuestKind.Wanted, title = "등지기 무명", client = "떠돌이 스님", region = 2, spot = TempleMap.Yard, group = 13,
            place = "등불 마당", text = "평생 등을 켜던 손으로 이제는 불을 끈다. 여럿으로 보이거든 석등부터 켜라. 헛것은 불을 못 견딘다.", iron = 30, marks = 4 },
        new Def { id = QuestId.Lamps, kind = QuestKind.Gather, tag = "등불 공양", title = "석등 밝히기", client = "떠돌이 스님", region = 2, spot = TempleMap.OneGate, need = 5,
            place = "절 곳곳의 석등", text = "꺼진 석등은 번개가 튀면 다시 산다. 다섯만 밝혀 주면 길 잃은 이들이 돌아올 게다.", iron = 26, points = 1 },
        new Def { id = QuestId.WantedBlack, kind = QuestKind.Wanted, title = "흑뢰", client = "이름 없는 편지", region = 3, spot = AltarMap.Yard, group = 0,
            place = "흑뢰의 제단", text = "숲의 칼, 협곡의 벼락, 절의 어둠. 배운 것을 모두 들고 오라. 제단에서 기다린다.", iron = 40, marks = 6 },
    };

    public static Def Get(QuestId id) => All[(int)id];

    // 받침에 맞는 조사를 붙임: With("섬광", "이", "가") → 섬광이
    public static string With(string word, string closed, string open)
    {
        char c = word[word.Length - 1];
        return word + (c >= '가' && c <= '힣' && (c - '가') % 28 != 0 ? closed : open);
    }

    static int[] States => Progress.Fit(ref Progress.Now.questState, All.Length);
    static int[] Counts => Progress.Fit(ref Progress.Now.questCount, All.Length);
    static int[] DoneTimes => Progress.Fit(ref Progress.Now.questDone, All.Length);

    public static int Count(QuestId id) => Counts[(int)id];
    public static int Done(QuestId id) => DoneTimes[(int)id];              // 보고까지 마친 횟수
    public static bool Taken(QuestId id) => State(id) == QuestState.Taken;
    public static bool Rescued(QuestId id) => State(id) == QuestState.Ready || State(id) == QuestState.Closed; // 구출: 풀어 준 뒤부터
    public static bool Listed(Def d) => Progress.Visited(d.region) && (d.after == null || Done(d.after.Value) > 0);

    public static QuestState State(QuestId id)
    {
        var s = (QuestState)States[(int)id];
        Def d = Get(id);
        // 맡기 전에 이미 벤 강적은 맡는 순간 보고할 수 있음
        if (s == QuestState.Taken && d.kind == QuestKind.Wanted && Progress.Kills(d.region)[d.group] > Done(id)) return QuestState.Ready;
        if (s == QuestState.Taken && d.kind == QuestKind.Gather && Count(id) >= d.need) return QuestState.Ready;
        return s;
    }

    public static string Goal(Def d) => d.kind == QuestKind.Gather ? $"{d.title}  {Mathf.Min(Count(d.id), d.need)} / {d.need}" : d.kind == QuestKind.Wanted ? $"{d.title} 베기" : $"{d.place}에서 풀어 주기";

    // 되풀이하는 현상수배의 이름표: 재수배 Ⅰ, Ⅱ …
    public static string Rank(int times) => times <= 0 ? "" : times <= 3 ? new[] { "Ⅰ", "Ⅱ", "Ⅲ" }[times - 1] : times.ToString();

    public static void Take(QuestId id)
    {
        if (State(id) != QuestState.Open) return;
        States[(int)id] = (int)QuestState.Taken;
        Counts[(int)id] = 0;
        Progress.Touch();
    }

    // 구출 · 채집이 한 걸음 나아감
    public static void Step(QuestId id)
    {
        if (!Taken(id)) return;
        Counts[(int)id]++;
        if (Get(id).kind == QuestKind.Rescue) States[(int)id] = (int)QuestState.Ready;
        Progress.Touch();
    }

    // 이번 보고로 받을 비급: 정해 둔 것은 처음만, 되돌아온 강적은 벨 때마다 하나 (처음 벨 때는 그 자리에서 나옴). done = 지금까지 보고한 횟수
    public static int Scrolls(Def d, int done) => done == 0 ? d.scrolls : d.kind == QuestKind.Wanted ? 1 : 0;

    public static string Reward(Def d, int done, string sign = "")
    {
        int scrolls = Scrolls(d, done);
        return $"뇌철 {sign}{d.iron}" + (d.marks > 0 ? $"  ·  징표 {sign}{d.marks}" : "") + (scrolls > 0 ? $"  ·  비급 {sign}{scrolls}" : "")
            + (d.points > 0 ? $"  ·  스킬 포인트 {sign}{d.points}" : "");
    }

    // 보상을 받음. 구출은 한 번뿐이고 나머지는 다시 붙음
    public static void Report(QuestId id)
    {
        if (State(id) != QuestState.Ready) return;
        Def d = Get(id);
        States[(int)id] = (int)(d.kind == QuestKind.Rescue ? QuestState.Closed : QuestState.Open);
        Arts.AddScrolls(Scrolls(d, Done(id)));
        DoneTimes[(int)id]++;
        if (d.points > 0) SkillTree.AddPoints(d.points);
        Progress.Add(d.iron, d.marks);
        Progress.Touch();
    }

    // 다시 맡아서 되돌아온 강적인가. 처음(한 번도 안 벰)에는 의뢰와 상관없이 있음
    public static bool LeaderPresent(int region, int group)
    {
        int kills = Progress.Kills(region)[group];
        if (kills == 0) return true;
        Def d = Wanted(region, group);
        return d != null && Taken(d.id) && kills <= Done(d.id);
    }

    public static Def Wanted(int region, int group) => Array.Find(All, q => q.kind == QuestKind.Wanted && q.region == region && q.group == group);
}
