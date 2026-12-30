using UnityEngine;

// 처형으로 빼앗을 수 있는 기술
public enum StolenArt { None, Charge, Wave, Guard, Arrow, Blink, Storm, Thunder } // 저장 순서: 뒤에만 추가

// 기술 강탈 (PlayerSteal): 이 적에게서 빼앗을 기술 + 검기를 날리는 정예
//  정예 프리팹의 waverFrom에 보스 프리팹을 넣어 두면 보스의 검기 수치를 빌려 씀 (비어 있으면 아무것도 하지 않음)
//  검기 정예: 멀면 보스 검기 한 번 → 패링으로 되돌려 맞히면 크게 휘청이며 처형 기회
public partial class EnemySwordsman
{
    const float WaverMinDistance = 4.5f, WaverMaxDistance = 14f, WaverCooldown = 5f, WaverReflectStun = 2.6f;

    [Header("Waver")]
    [SerializeField] GameObject waverFrom; // 검기를 빌려 올 보스 프리팹 (Swordsman_Elite)

    EnemyData waverSource; // 검기 수치를 빌려 온 보스 데이터
    float waverReadyTime;

    public StolenArt Art => waverSource != null ? StolenArt.Wave : IsCharger ? StolenArt.Charge : IsGuardian ? StolenArt.Guard
        : IsArcher ? StolenArt.Arrow : IsShade ? StolenArt.Blink : IsShaman ? StolenArt.Storm : StolenArt.None;
    EnemyData WaveData => waverSource != null ? waverSource : data;

    public float HealthScale => healthScale; // 구역 · 시련 체력 배율 (빼앗은 기술의 세기를 맞추는 데 씀)

    // Awake에서 호출
    void InitWaver()
    {
        if (waverFrom == null || !waverFrom.TryGetComponent(out EnemySwordsman boss)) return;
        waverSource = boss.data;
        waverReadyTime = Random.Range(1f, 2.5f);
    }

    // 연속 검기의 마지막 한 번만 씀 (다음 타가 없어 한 발로 끝남)
    AttackData WaverAttack
    {
        get
        {
            AttackData a = waverSource.WaveAttack;
            for (int i = 0; a != null && i < 6 && a.GetNext(AttackInput.Light) != null; i++) a = a.GetNext(AttackInput.Light);
            return a;
        }
    }

    bool TryStartWave(float dist)
    {
        if (waverSource == null || localTime < attackReadyTime || localTime < waverReadyTime) return false;
        if (dist < WaverMinDistance || dist > WaverMaxDistance) return false;
        waverReadyTime = localTime + WaverCooldown;
        StartAttack(WaverAttack);
        Log("검기");
        return true;
    }

    // 되돌아온 검기에 맞음 (BossSwordWave)
    public void WaveReflected(Vector3 direction)
    {
        if (waverSource == null || state == State.Dead || state == State.Executed) return;
        EnterStun(true, direction, WaverReflectStun);
        OpenExecution(WaverReflectStun);
    }
}
