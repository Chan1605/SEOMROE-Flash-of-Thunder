using UnityEngine;

// 구역 평가: 구역(시련은 강화와 강화 사이)마다 얼마나 잘 싸웠는지 → 강화 선택지가 좋아짐 (ArtPicker)
//  S: 4장 중 1개 + 한 장은 특상(처음부터 Ⅱ) · A: 3장 + 특상 한 장 · B: 3장
// 세는 일은 RunRecord가 이미 하므로 시작할 때 값을 적어 두고 차이만 봄
public static class ZoneGrade
{
    // 피격 40점 · 받아치기(패링 · 역뢰 · 저스트 회피 · 처형) 40점 · 시간 20점, 재도전 한 번에 -25점 (한 번 쓰러지면 S는 안 됨)
    // 기준은 쓰러뜨린 적의 무게(기본 검병 = 1, 경험치 비례)에 맞춰 늘어남 → 적이 많은 구역도 같은 잣대
    const float HitPoints = 40f, TechPoints = 40f, TimePoints = 20f, DeathPenalty = 25f;
    const float HitsBase = 2f, HitsPerWeight = 0.5f; // 이만큼 맞으면 피격 0점
    const float TechPerWeight = 0.4f;                // 이만큼 받아치면 기술 만점
    const int TechMin = 2, TechMax = 8;
    const float ParBase = 10f, ParPerWeight = 6f;    // 이 시간 안이면 만점, 두 배면 0점
    const float WeightXp = 10f;
    const int CutS = 80, CutA = 55;

    public struct Result
    {
        public string rank;
        public int score, hits, techs, deaths;
        public float time;
        public int Cards => rank == "S" ? 4 : 3;
        public bool Special => rank != "B";
    }

    static ZoneArena zone;
    static float weight, time;
    static int hits, techs, deaths;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        zone = null;
        ZoneArena.AnyFightStarted -= OnFightStarted;
        ZoneArena.AnyFightStarted += OnFightStarted;
        ZoneArena.AnyTrialEnded -= OnTrialEnded;
        ZoneArena.AnyTrialEnded += OnTrialEnded;
        EnemySwordsman.AnyKilled -= OnKilled;
        EnemySwordsman.AnyKilled += OnKilled;
    }

    static void OnFightStarted(ZoneArena arena)
    {
        if (arena.Endless) { Charms.BeginTrial(); ArtUpgrades.BeginTrial(); }
        // 같은 구역에서 다시 시작하면 재도전 횟수는 이어서 셈 (시련은 매번 새 도전)
        if (arena != zone || arena.Endless) deaths = Record != null ? Record.Deaths : 0;
        zone = arena;
        Mark();
    }

    static void OnTrialEnded(int reached, bool best)
    {
        Charms.EndTrial();
        ArtUpgrades.EndTrial();
    }

    static void OnKilled(EnemySwordsman e)
    {
        if (e != null && !e.IsTrainer) weight += e.XpReward / WeightXp;
    }

    static RunRecord Record => RunRecord.Instance;
    static int Techs => Record.Parries + Record.Counters + Record.JustDodges + Record.Executions;

    static void Mark()
    {
        weight = 0f;
        if (Record == null) return;
        time = Record.PlayTime;
        hits = Record.HitsTaken;
        techs = Techs;
    }

    // 지금까지의 평가를 내고 다음 구간을 새로 셈. 기록이 없으면(연습장) null
    public static Result? Take()
    {
        if (Record == null || zone == null) return null;
        float w = Mathf.Max(1f, weight);
        var r = new Result
        {
            time = Record.PlayTime - time,
            hits = Record.HitsTaken - hits,
            techs = Techs - techs,
            deaths = Record.Deaths - deaths,
        };
        float goal = Mathf.Clamp(Mathf.Round(w * TechPerWeight), TechMin, TechMax);
        float par = ParBase + ParPerWeight * w;
        float score = HitPoints * Mathf.Clamp01(1f - r.hits / (HitsBase + HitsPerWeight * w))
            + TechPoints * Mathf.Clamp01(r.techs / goal)
            + TimePoints * Mathf.Clamp01(2f - r.time / par)
            - DeathPenalty * r.deaths;
        r.score = Mathf.Max(0, Mathf.RoundToInt(score));
        r.rank = r.score >= CutS ? "S" : r.score >= CutA ? "A" : "B";
        Debug.Log($"[Grade] {zone.name} {r.rank} {r.score}점 · 피격 {r.hits} · 받아치기 {r.techs}/{goal} · {r.time:0}초/{par:0} · 재도전 {r.deaths}");
        Mark();
        return r;
    }
}
