using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 뇌석: 번개를 머금은 돌기둥. 베면 번개가 터져 둘레의 적을 지지고 휘청이게 함 (방패 · 철벽도 깨짐) + 나는 뇌기를 얻음
//  터지고 나면 식었다가 recharge 뒤, 또는 곁에 벼락이 떨어지면 다시 머금음. 락온 대상은 아님 (CanBeTargeted)
//  모습(돌 · 새겨진 결 · 빛)은 RegionBuilder가 만들어 연결
public class ThunderStone : MonoBehaviour, IDamageable
{
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    const float Radius = 5.5f, Damage = 70f, Posture = 60f, Gauge = 1f, Fuse = 0.14f;

    [SerializeField] Renderer[] veins;
    [SerializeField] Light glow;
    [SerializeField] float recharge = 22f;
    [SerializeField] Color charged = new Color(0.9f, 2.6f, 6f);

    MaterialPropertyBlock block;
    float heat = 1f, readyAt, sparkAt;
    bool full = true;

    public bool CanBeTargeted => false;
    public bool Full => full;

    void Awake() => block = new MaterialPropertyBlock();
    void OnEnable() => SkyStrike.Landed += OnLanded;
    void OnDisable() => SkyStrike.Landed -= OnLanded;

    void OnLanded(Vector3 at, float radius)
    {
        at.y = transform.position.y;
        if (!full && Vector3.Distance(at, transform.position) < radius + 1.5f) Fill();
    }

    void Fill()
    {
        full = true;
        StealFx.Bolt(transform.position + Vector3.up * 3.2f, transform.position + Vector3.up * 0.3f, 0.25f, 2, 0.3f, StealFx.Blue);
    }

    void Update()
    {
        if (!full && Time.time >= readyAt) Fill();
        float want = full ? 0.75f + 0.25f * Mathf.Sin(Time.time * 2.6f + transform.position.x) : 0.03f;
        heat = Mathf.MoveTowards(heat, want, Time.deltaTime * (full ? 1.5f : 6f));
        block.SetColor(EmissionId, charged * heat);
        foreach (Renderer r in veins) r.SetPropertyBlock(block);
        if (glow != null) glow.intensity = 5f * heat;
        if (!full || Time.time < sparkAt) return;
        sparkAt = Time.time + Random.Range(0.5f, 1.6f);
        Vector3 a = transform.position + Vector3.up * Random.Range(0.4f, 2.2f) + Random.onUnitSphere * 0.5f;
        StealFx.Bolt(a, a + Vector3.up * Random.Range(0.3f, 0.9f) + Random.insideUnitSphere * 0.5f, 0.06f, 1, 0.16f, StealFx.Blue);
    }

    public HitResult ReceiveDamage(DamageInfo info)
    {
        if (!full || info.Attacker == null || info.Attacker.GetComponent<PlayerHealth>() == null) return HitResult.Ignored; // 식은 돌은 칼이 그냥 지나감
        full = false;
        readyAt = Time.time + recharge;
        StartCoroutine(Burst(info.Attacker));
        return HitResult.Hit;
    }

    IEnumerator Burst(GameObject who)
    {
        Vector3 heart = transform.position + Vector3.up * 1.3f;
        StealFx.Clash(heart, 1.6f, 0.35f, StealFx.Blue);
        yield return new WaitForSeconds(Fuse);
        ThunderBolt3D.Strike(heart + Vector3.up * 22f, transform.position, 1.2f, 2);
        StealFx.Shock(transform.position + Vector3.up * 0.4f, Radius, 1f, StealFx.Blue);
        var camera = FindAnyObjectByType<ThirdPersonCamera>();
        if (camera != null) camera.Shake(0.2f, 0.25f);
        AudioClip clip = Resources.Load<AudioClip>("Audio/Boss/boss_thunder_01");
        if (clip != null) AudioSource.PlayClipAtPoint(clip, heart, 0.8f * AudioOptions.SfxVolume);

        var stats = who.GetComponent<PlayerStats>();
        int foes = 0;
        foreach (EnemySwordsman e in new List<EnemySwordsman>(EnemySwordsman.Alive))
        {
            if (e == null || !e.CanBeTargeted) continue;
            Vector3 to = e.transform.position - transform.position;
            if (Mathf.Abs(to.y) > 3f) continue;
            to.y = 0f;
            if (to.magnitude > Radius + 0.4f) continue;
            foes++;
            StealFx.Bolt(heart, e.transform.position + Vector3.up * 1.1f, 0.3f, 2, 0.28f, StealFx.Blue);
            var info = new DamageInfo
            {
                Attacker = who, Damage = Damage, PostureDamage = Posture, BreakArmor = true, BreakGuard = true, Lightning = true,
                Weight = AttackWeight.Heavy, HitPoint = e.transform.position + Vector3.up, Direction = to.sqrMagnitude > 0.01f ? to.normalized : Vector3.forward,
            };
            e.ReceiveDamage(stats != null ? stats.Modify(info) : info);
        }
        var thunder = who.GetComponent<PlayerThunder>();
        if (thunder != null) thunder.Add(Gauge);
        DamageEvents.RaiseLabel(who.transform.position + Vector3.up * 2.4f, "뇌기 +1", new Color(0.62f, 0.86f, 1f));
        if (foes > 0) Quests.Step(QuestId.Stones);
    }
}
