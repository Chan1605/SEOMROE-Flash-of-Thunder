using UnityEngine;

// 낙뢰 지대 (RegionMap.storms): 그 안에 서 있는 동안 벼락이 이어서 떨어짐. RegionDirector가 실행 중에 붙임
//  내 발밑 · 가까운 적 · 빈 땅을 돌아가며 노림 → 가만히 서 있으면 맞고, 적 사이를 뛰어다니면 적이 맞음
//  벼락은 싸우지 않을 때 더 뜸하게, 보스 마당에는 떨어지지 않음 (그곳은 강우가 부름)
public class RegionStorm : MonoBehaviour
{
    const float Radius = 2.5f, Delay = 1.15f, QuietScale = 1.7f, Margin = 1.5f;
    const float PlayerShare = 0.14f, FoeDamage = 36f; // 플레이어는 최대 체력 비율

    RegionMap land;
    Transform player;
    PlayerHealth health;
    PlayerStats stats;
    CharacterController body;
    float next;
    int turn;

    public void Init(RegionMap map, Transform who)
    {
        land = map;
        player = who;
        health = who.GetComponent<PlayerHealth>();
        stats = who.GetComponent<PlayerStats>();
        body = who.GetComponent<CharacterController>();
    }

    void Update()
    {
        if (health == null || health.IsDead || SceneTransition.Busy) return;
        var p = new Vector2(player.position.x, player.position.z);
        RegionMap.Storm storm = null;
        foreach (RegionMap.Storm s in land.storms)
            if ((land.spots[s.spot].at - p).magnitude < land.spots[s.spot].radius + Margin) storm = s;
        if (storm == null)
        {
            next = 1.2f; // 들어서자마자 맞지 않게
            return;
        }
        next -= CombatTime.EnemyDeltaTime;
        if (next > 0f) return;
        next = storm.every * Random.Range(0.75f, 1.25f) * (EnemyPack.InCombat ? 1f : QuietScale);

        RegionMap.Spot spot = land.spots[storm.spot];
        Vector3 at = Target(spot);
        float power = stats != null ? stats.BasePower : 1f;
        SkyStrike.Drop(at, Radius, Delay, health.MaxHealth * PlayerShare, FoeDamage * power);
    }

    Vector3 Target(RegionMap.Spot spot)
    {
        turn = (turn + 1) % 3;
        if (turn == 0) // 내 발밑: 뛰는 쪽을 조금 앞지름
        {
            Vector3 v = body != null ? body.velocity : Vector3.zero;
            return player.position + new Vector3(v.x, 0f, v.z) * 0.35f;
        }
        if (turn == 1)
        {
            EnemySwordsman near = null;
            float best = 14f;
            foreach (EnemySwordsman e in EnemySwordsman.Alive)
            {
                if (e == null || !e.CanBeTargeted) continue;
                float d = Vector3.Distance(e.transform.position, player.position);
                if (d >= best) continue;
                best = d;
                near = e;
            }
            if (near != null) return near.transform.position;
        }
        Vector2 r = Random.insideUnitCircle * (spot.radius - 2f);
        return RegionDirector.World(spot.at + r);
    }
}
