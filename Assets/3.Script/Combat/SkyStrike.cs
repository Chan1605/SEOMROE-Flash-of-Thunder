using System;
using System.Collections.Generic;
using UnityEngine;

// 하늘에서 떨어지는 벼락 한 발: 바닥 원이 delay 동안 차오르면 떨어짐. 적과 나를 가리지 않음 (RegionStorm · 철벽 강우)
//  플레이어: 회피 · 간파로 흘릴 수 있는 보통 피해. 적: 아머를 뚫고 휘청이며 가드가 깨짐 → 끌어들여 맞히는 재미
//  뇌석 곁에 떨어지면 뇌석이 다시 번개를 머금음
public class SkyStrike : MonoBehaviour
{
    const float FoePosture = 60f;
    BossTelegraph marker;
    float radius, delay, time, damage, foeDamage;
    bool gold, black;

    public static readonly List<SkyStrike> Falling = new List<SkyStrike>();
    public static event Action<Vector3, float> Landed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        Falling.Clear();
        Landed = null;
    }

    // 다른 기술이 떨어뜨린 벼락도 뇌석을 깨움 (낙뢰 부름)
    public static void Announce(Vector3 at, float radius) => Landed?.Invoke(at, radius);

    public static SkyStrike Drop(Vector3 at, float radius, float delay, float damage, float foeDamage, bool gold = false, bool black = false)
    {
        var s = new GameObject("SkyStrike").AddComponent<SkyStrike>();
        s.marker = BossTelegraph.Create(null, radius, at);
        s.marker.transform.SetParent(s.transform, true);
        s.radius = radius;
        s.delay = Mathf.Max(0.1f, delay);
        s.damage = damage;
        s.foeDamage = foeDamage;
        s.gold = gold;
        s.black = black;
        return s;
    }

    void OnEnable() => Falling.Add(this);
    void OnDisable() => Falling.Remove(this);

    void Update()
    {
        time += CombatTime.EnemyDeltaTime;
        marker.SetProgress(time / delay);
        if (time < delay) return;
        Strike();
        Destroy(gameObject);
    }

    void Strike()
    {
        Vector3 at = marker.transform.position;
        Vector2 j = UnityEngine.Random.insideUnitCircle * 4f;
        Vector3 sky = at + new Vector3(j.x, 30f, j.y);
        if (black) ThunderBolt3D.StrikeDark(sky, at, 1.5f, 3); // 흑뢰
        else if (gold) ThunderBolt3D.StrikeGold(sky, at, 1.5f, 3);
        else ThunderBolt3D.Strike(sky, at, 1.35f, 3);
        StealFx.Shock(at + Vector3.up * 0.3f, radius * 1.15f, 0.7f, black ? StealFx.Foe : gold ? StealFx.Gold : StealFx.Blue);
        AudioClip clip = Resources.Load<AudioClip>("Audio/Boss/boss_thunder_01");
        if (clip == null) clip = Resources.Load<AudioClip>("Audio/Boss/boss_thunder");
        if (clip != null) AudioSource.PlayClipAtPoint(clip, at, 0.75f * AudioOptions.SfxVolume);

        var info = new DamageInfo { Attacker = gameObject, Weight = AttackWeight.Heavy, Lightning = true };
        PlayerHealth player = FindAnyObjectByType<PlayerHealth>();
        if (player != null && Reaches(player.transform.position, at, radius, out Vector3 away))
        {
            info.Damage = damage;
            info.Direction = away;
            info.HitPoint = player.transform.position + Vector3.up;
            player.ReceiveDamage(info);
        }
        info.Damage = foeDamage;
        info.PostureDamage = FoePosture;
        info.BreakArmor = info.BreakGuard = true;
        foreach (EnemySwordsman e in new List<EnemySwordsman>(EnemySwordsman.Alive)) // 쓰러지면 목록이 바뀜
        {
            if (e == null || !e.CanBeTargeted || !Reaches(e.transform.position, at, radius + 0.45f * e.transform.lossyScale.x, out away)) continue;
            info.Direction = away;
            info.HitPoint = e.transform.position + Vector3.up;
            e.ReceiveDamage(info);
        }
        Landed?.Invoke(at, radius);
    }

    static bool Reaches(Vector3 p, Vector3 at, float range, out Vector3 away)
    {
        Vector3 to = p - at;
        away = new Vector3(to.x, 0f, to.z);
        bool near = Mathf.Abs(to.y) < 2.5f && away.magnitude <= range;
        away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
        return near;
    }
}
