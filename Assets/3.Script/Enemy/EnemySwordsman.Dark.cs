using UnityEngine;

// 어둠(Darkness) 속의 적: 눈빛만 떠다니고, 공격을 준비하면 눈과 몸 둘레가 붉게 달아오름 → 안 보여도 읽을 수 있게
//  번쩍이는 번개에는 눈이 부셔 휘청이고(Dazzle), 켜진 석등 곁에서는 더 아프게 맞음. 자객은 빛 속에서 숨지 못함
public partial class EnemySwordsman
{
    const float DazzleTime = 0.65f, BlindTime = 1.4f, DazzleEvery = 4f, LitDamage = 1.25f, DarkSight = 0.6f, DarkVanish = 0.6f;
    static readonly Color DazzleLabel = new Color(0.8f, 0.9f, 1f);

    DarkEyes eyes;
    float dazzledAt = -99f;

    public bool Roused => state != State.Idle;
    public bool ShowsEyes => state != State.Dead && state != State.Executed && !vanished;
    float WakeRange => data.DetectRange * (Darkness.Active ? DarkSight : 1f);
    bool CanHide => !Darkness.Active || !Darkness.InLamp(transform.position) && !Darkness.InLamp(target.position);
    float VanishCooldown => data.SkillCooldown * (Darkness.Active ? DarkVanish : 1f);

    // 공격이 얼마나 가까운지 (0 없음 ~ 1 지금)
    public float Threat01
    {
        get
        {
            if (state == State.Windup) return Mathf.Clamp01(stateTime / Mathf.Max(WindupTime, 0.01f));
            if (state == State.BossDashWindup) return Mathf.Clamp01(stateTime / Mathf.Max(dashWindupTime, 0.01f));
            if (state == State.ChargeWindup) return Mathf.Clamp01(stateTime / Mathf.Max(data.ChargeWindup, 0.01f));
            if (state == State.ArcherDraw || state == State.ShamanCast) return Mathf.Clamp01(stateTime / Mathf.Max(data.SkillWindup, 0.01f));
            if (state == State.Charge || swingActive) return 1f;
            float chain = state == State.Attack ? TimeUntilChain() : -1f;
            return chain >= 0f ? Mathf.Clamp01(1f - chain / 0.4f) : 0f;
        }
    }

    void UpdateDark()
    {
        if (eyes == null && Darkness.Active && (!IsBoss || IsKeeper || IsBlack)) eyes = DarkEyes.Create(this, animator);
        UpdateEcho();
    }

    DamageInfo Lighten(DamageInfo info)
    {
        if (Darkness.Active && Darkness.InLamp(transform.position)) info.Damage *= LitDamage;
        return info;
    }

    // 어둠 속에서 갑자기 밝아짐. strong: 석등이 켜진 순간. 숨어 있던 자객은 모습이 드러남
    public void Dazzle(Vector3 from, bool strong)
    {
        if (HidesAmongEchoes) Expose();
        if (IsBlack) BlackDazzled(from);
        if (IsEcho || IsBoss || !IsAlive || state == State.Executed || state == State.Airborne || state == State.Downed || state == State.Charge) return;
        if (!strong && (localTime - dazzledAt < DazzleEvery || Darkness.InLamp(transform.position))) return;
        if (executionDamage > 0f && !vanished) return; // 이름 있는 강적은 흔들리지 않음
        dazzledAt = localTime;
        bool found = vanished;
        EnterStun(strong || found, Flat(transform.position - from), strong || found ? BlindTime : DazzleTime);
        StealFx.Spray(transform.position + Vector3.up * 1.6f, Vector3.up, 8, 3f, StealFx.Blue);
        DamageEvents.RaiseLabel(transform.position + Vector3.up * 2.4f, found ? "드러났다" : "눈부심", DazzleLabel);
    }

    // 끄려던 불이 되살아남 → 등지기가 크게 무너짐
    public void Overwhelm(Vector3 from, float seconds)
    {
        if (!IsAlive || state == State.Executed) return;
        Collapse(Flat(transform.position - from), seconds);
    }
}
