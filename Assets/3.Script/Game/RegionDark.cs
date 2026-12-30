using System.Collections;
using UnityEngine;

// 어두운 지역(불 꺼진 절)의 밤: 석등을 켤수록 땅이 밝아지고, 지역 보스를 베면 날이 밝음. 자리는 RegionMap.lamps, 규칙은 Darkness · DarkLamp
//  들판의 석등: 한 번 켜면 저장되어 계속 켜져 있음. 켤 때마다 뇌기 1칸, 다 켜면 보상 한 번
//  보스 마당의 석등: 처음부터 켜져 있고, 끄고 켜는 싸움은 보스(EnemySwordsman.Lampkeeper)가 맡음. 다시 도전하면 모두 켜짐
//  날이 밝은 뒤에도 보스를 다시 수배하거나 석등 의뢰를 맡으면 밤이 돌아옴
public class RegionDark : MonoBehaviour
{
    [SerializeField] DarkLamp[] lamps;

    const float Brightest = 0.45f, YardBrightest = 0.5f; // 석등을 다 켰을 때 남는 어둠
    const float WakeReach = 13f;                         // 석등이 켜지면 이 안의 무리가 달려듦
    const int FullIron = 20, FullMarks = 2;
    static readonly Color Gold = new Color(1f, 0.82f, 0.45f), Pale = new Color(0.62f, 0.86f, 1f);

    RegionDirector director;
    RegionMap land;
    PlayerThunder thunder;
    Darkness dark;
    int field;       // 들판의 석등 수
    bool quiet;      // 한꺼번에 켜는 동안은 알리지 않음

    public DarkLamp[] Lamps => lamps;
    public bool Night => dark != null;
    public int FieldCount => field;
    bool InYard(int i) => land.lamps[i].spot == land.bossYard;
    bool[] Saved => Progress.Lamps(land.Index);

    public int LitCount
    {
        get
        {
            int n = 0;
            for (int i = 0; i < lamps.Length; i++) if (!InYard(i) && lamps[i].Lit) n++;
            return n;
        }
    }

    public void Init(RegionDirector owner, Transform player, bool bossWaits)
    {
        director = owner;
        land = owner.Land;
        thunder = player.GetComponent<PlayerThunder>();
        for (int i = 0; i < lamps.Length; i++) if (!InYard(i)) field++;

        bool wanted = land == TempleMap.Map && Quests.Taken(QuestId.Lamps) && Quests.Count(QuestId.Lamps) < Quests.Get(QuestId.Lamps).need;
        if (wanted) PutOut(Quests.Get(QuestId.Lamps).need - Quests.Count(QuestId.Lamps));
        bool night = bossWaits && !land.nightLater || wanted;
        quiet = true;
        for (int i = 0; i < lamps.Length; i++)
        {
            int index = i;
            lamps[i].Lighted += lamp => OnLighted(index);
            if (!night || InYard(i) || Saved[i]) lamps[i].Ignite(true);
        }
        quiet = false;
        if (!night) return;
        dark = Darkness.Begin(player, true);
        Dim();
    }

    // 의뢰를 다시 맡았는데 켤 석등이 모자라면 몇 개가 다시 꺼져 있음
    void PutOut(int need)
    {
        int unlit = field - Count(Saved);
        int start = Quests.Done(QuestId.Lamps) * 5;
        for (int k = 0; k < lamps.Length && unlit < need; k++)
        {
            int i = (start + k) % lamps.Length;
            if (InYard(i) || !Saved[i]) continue;
            Saved[i] = false;
            unlit++;
        }
    }

    static int Count(bool[] list)
    {
        int n = 0;
        foreach (bool b in list) if (b) n++;
        return n;
    }

    void OnLighted(int i)
    {
        if (quiet) return;
        if (thunder != null) thunder.Add(1f);
        DamageEvents.RaiseLabel(director.Player.position + Vector3.up * 2.4f, "뇌기 +1", Pale);
        if (InYard(i) || Saved[i]) return;
        Saved[i] = true;
        director.Rouse(lamps[i].transform.position, WakeReach);
        int lit = LitCount;
        if (Quests.Taken(QuestId.Lamps))
        {
            Quests.Step(QuestId.Lamps);
            if (Quests.State(QuestId.Lamps) == QuestState.Ready) StartCoroutine(Later(2.4f, "석등을 넉넉히 켰다", "마을 의뢰판에 보고하자"));
        }
        if (lit < field)
        {
            director.Announce("", $"석등  {lit} / {field}   ·   어둠이 한 겹 걷혔다", Gold, 2.6f);
            return;
        }
        if (Progress.LampsRewarded(land.Index)) { director.Announce("절에 다시 불이 들어왔다", "", Gold, 4f); return; }
        Progress.RewardLamps(land.Index);
        IronDrop.Burst(lamps[i].transform.position, FullIron, FullMarks, director.Player);
        director.Announce("절에 다시 불이 들어왔다", $"석등 {field}개를 모두 켰다  ·  뇌철 {FullIron}  ·  징표 {FullMarks}", Gold, 5f);
    }

    IEnumerator Later(float wait, string head, string body)
    {
        yield return new WaitForSeconds(wait);
        director.Announce(head, body, Gold, 3.5f);
    }

    void Update()
    {
        if (dark != null) Dim();
    }

    // 싸우는 동안은 마당의 석등만큼, 평소에는 들판에서 켠 만큼
    void Dim()
    {
        float open = Mathf.Lerp(1f, Brightest, LitCount / (float)Mathf.Max(1, field));
        if (director.BossFight)
        {
            int lit = 0, all = 0;
            for (int i = 0; i < lamps.Length; i++)
            {
                if (!InYard(i)) continue;
                all++;
                if (lamps[i].Lit) lit++;
            }
            open = Mathf.Lerp(1f, YardBrightest, lit / (float)Mathf.Max(1, all));
        }
        dark.SetDepth(open);
    }

    // 싸우는 도중 마당의 불이 모두 꺼지고 밤이 옴 (흑뢰의 3막)
    public void NightFalls()
    {
        if (dark != null) return;
        foreach (DarkLamp lamp in lamps) lamp.Douse();
        dark = Darkness.Begin(director.Player, true);
        Dim();
    }

    // 쓰러지거나 쉬면 마당의 석등은 처음처럼 모두 켜짐
    public void ResetYard()
    {
        if (land.nightLater && dark != null)
        {
            Darkness.Cancel();
            dark = null;
        }
        quiet = true;
        for (int i = 0; i < lamps.Length; i++) if (InYard(i)) lamps[i].Restore();
        quiet = false;
    }

    // 보스를 벰: 가까운 석등부터 차례로 켜지며 날이 밝음
    public IEnumerator Dawn(Vector3 from)
    {
        quiet = true;
        var order = new System.Collections.Generic.List<DarkLamp>(lamps);
        order.Sort((a, b) => Darkness.Gap(a.transform.position, from).CompareTo(Darkness.Gap(b.transform.position, from)));
        foreach (DarkLamp lamp in order)
        {
            bool near = Darkness.Gap(lamp.transform.position, from) < 40f;
            lamp.Restore();
            if (near) yield return new WaitForSeconds(0.22f);
        }
        for (int i = 0; i < lamps.Length; i++) if (!InYard(i)) Saved[i] = true;
        quiet = false;
        if (dark != null) dark.End();
        dark = null;
    }
}
