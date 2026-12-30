using UnityEngine;

// 구역 3 적 종류: 같은 EnemySwordsman 상태 머신에 행동만 추가 (방패병 = 정면 가드, 돌격병 = 원거리 돌진)
// Archer 궁수 · Shade 자객 · Shaman 주술사: 탐색 지역에 섞여 나옴 (EnemySwordsman.Kinds.cs). 저장된 데이터가 번호를 쓰므로 뒤에만 추가
public enum EnemyKind { Swordsman, Guardian, Charger, Boss, Archer, Shade, Shaman } // Boss: 마지막 구역 보스 (EnemySwordsman.Boss.cs)

[CreateAssetMenu(menuName = "Combat/Enemy Data", fileName = "EnemyData")]
public class EnemyData : ScriptableObject
{
    [Header("Stats")]
    [SerializeField] EnemyKind kind = EnemyKind.Swordsman;
    [SerializeField] float maxHealth = 60f;

    [Header("Move")]
    [SerializeField] float detectRange = 15f;
    [SerializeField] float attackRange = 2.2f;
    [SerializeField] float walkSpeed = 1.6f;
    [SerializeField] float runSpeed = 4f;
    [SerializeField] float runDistance = 5f;
    [SerializeField] float turnSpeed = 540f;

    // windupTime = 공격 예고(몸이 밝아짐) 시간, 플레이어가 보고 반응할 수 있는 구간
    [Header("Attack")]
    [SerializeField] AttackData firstAttack;
    [SerializeField] float windupTime = 0.5f;
    [SerializeField] float attackCooldown = 1.5f;
    [SerializeField] float attackPower = 1f; // 공격 피해 배율 (AttackData 피해 × 이 값)
    [SerializeField] bool resistInstantKill; // 섬뢰일도 즉사 대신 최대 체력 × instantKillDamageRatio 피해 (궁극기 · 처형은 그대로 즉사)
    [SerializeField] bool useDelaySlash; // 보스처럼 지연 베기 (delayChance · delayTime 사용)
    [SerializeField] bool parryTell;            // 패링할 수 있는 공격이 닿기 직전 칼날이 파랗게 번쩍 (보스 · 정예)
    [SerializeField] float parryTellLead = 0.6f; // 판정 시작 몇 초(실제 시간) 전에 번쩍일지 — 모션보다 먼저 보이는 예고 (예고가 이보다 짧으면 예고 시작 순간)
    [SerializeField] bool armorDuringSwing = true;
    // true면 칼을 휘두르기 시작한 순간부터 연타가 끝날 때까지 아머 → □로는 못 끊고 △ 간파로 맞받아야 함. 예고(Windup) 중에는 경직됨
    [SerializeField] bool armorWholeSwing = true;

    [Header("Hit Reaction")]
    [SerializeField] float lightStunTime = 0.3f;
    [SerializeField] float heavyStunTime = 0.6f;
    [SerializeField] float heavyDamageThreshold = 18f;
    [SerializeField] float lightKnockback = 0.15f;
    [SerializeField] float heavyKnockback = 0.6f;
    [SerializeField] float parryStunTime = 1.2f; // 간파당했을 때 경직

    [Header("Death")]
    [SerializeField] float respawnTime = 3f;
    [SerializeField] int xpReward = 10; // 구역 적을 처치하면 플레이어가 받는 경험치
    [SerializeField] float deathPush = 1.3f; // 쓰러질 때 맞은 방향으로 미끄러지는 거리

    // 일반 적 행동 (EnemySwordsman.Tactics.cs). 보스 · 수련 상대는 쓰지 않음
    //  회피: 나를 향한 공격이 시작되면 뒤/옆으로 빠짐 → 확률로 곧바로 반격
    //  달려들기: 거리가 벌어지면 달려와 짧은 예고로 베기 / 끼어들기: 플레이어가 다른 적을 칠 때 옆에서 짧은 예고로 베기
    [Header("Tactics")]
    [SerializeField, Range(0f, 1f)] float evadeChance = 0.25f;
    [SerializeField] float evadeRange = 3.2f;
    [SerializeField] float evadeDistance = 2.6f;
    [SerializeField] float evadeTime = 0.32f;
    [SerializeField] float evadeCooldown = 3.5f;
    [SerializeField, Range(0f, 1f)] float counterChance = 0.5f;
    [SerializeField] float counterWindupScale = 0.5f;
    [SerializeField, Range(0f, 1f)] float lungeChance = 0.5f;
    [SerializeField] Vector2 lungeDistance = new Vector2(4.5f, 8.5f);
    [SerializeField] float lungeSpeedScale = 1.8f;
    [SerializeField] float lungeWindupScale = 0.6f;
    [SerializeField] float lungeCooldown = 5f;
    [SerializeField, Range(0f, 1f)] float punishChance = 0.35f;
    [SerializeField] float punishWindupScale = 0.6f;
    [SerializeField] float punishCooldown = 4f;

    // 방패병: 정면 guardAngle 안의 □·△를 막고 가드 수치를 깎음. 0이 되면 가드 붕괴(긴 경직)
    // 간파·패링 반격, 뇌락, 차지 강타 2단계 이상은 한 번에 붕괴. 등 뒤와 벽력일섬은 막지 못함
    [Header("Guardian")]
    [SerializeField] int guardPoints = 4;
    [SerializeField] float guardAngle = 75f;
    [SerializeField] int lightGuardCost = 1;
    [SerializeField] int heavyGuardCost = 2;
    [SerializeField] float guardBreakStun = 2f;
    [SerializeField] float guardRegenDelay = 3f; // 마지막으로 막은 뒤 이 시간이 지나면 1칸씩 회복
    [SerializeField] float guardRegenInterval = 0.8f;
    [SerializeField] float guardHitPause = 0.3f;   // 막은 뒤 잠깐 멈칫

    // 돌격병: 거리를 벌린 채 예고(발광) → 일직선 돌진 → 도착하면 내려베기. 끝나면 숨을 고르는 동안 무방비
    [Header("Charger")]
    [SerializeField] AttackData chargeAttack;
    [SerializeField] float chargeMinDistance = 4.5f;
    [SerializeField] float chargeMaxDistance = 13f;
    [SerializeField] float chargeWindup = 0.9f;
    [SerializeField] float chargeSpeed = 13f;
    [SerializeField] float chargeMaxTravel = 12f;
    [SerializeField] float chargeStopDistance = 1.8f;
    [SerializeField] float chargeHomingTime = 0.2f; // 돌진 초반만 플레이어 쪽으로 살짝 꺾음
    [SerializeField] float chargeTurnSpeed = 180f;
    [SerializeField] float chargeCooldown = 2.5f;
    [SerializeField] float exhaustTime = 1.4f;

    // 궁수 · 자객 · 주술사: 알맞은 거리(x보다 가까우면 물러남 · y보다 멀면 다가옴)와 기술 수치
    [Header("Archer · Shade · Shaman")]
    [SerializeField] Vector2 keepRange = new Vector2(7f, 12f);
    [SerializeField] float skillDamage = 14f;   // 화살 한 대 · 벼락 한 발 (자객은 firstAttack)
    [SerializeField] float skillWindup = 1.1f;  // 시위를 당기는 · 주문을 외우는 시간
    [SerializeField] float skillCooldown = 5f;  // 자객이 다시 사라지기까지

    // 보스: 경직 없이 버티다 체간(자세)이 가득 차면 붕괴 → 처형(즉사 대신 최대 체력 비율 피해)
    // 1페이즈 체력을 다 깎으면 쓰러졌다 일어나며 체력이 phase2Ratio까지 차오름 → 포효 → 2페이즈(빨라짐 + 새 패턴)
    [Header("Boss")]
    [SerializeField] string displayName = "흑뢰";
    [SerializeField] float maxPosture = 100f;
    [SerializeField] float postureRegenDelay = 2.5f;  // 마지막으로 체간이 깎인 뒤 이 시간이 지나면 회복 시작
    [SerializeField] float postureRegenRate = 10f;    // 초당
    [SerializeField] float postureBreakStun = 3.5f;   // 체간 붕괴 = 처형 기회 시간
    [SerializeField] float parryPosture = 30f;        // 간파·패링 한 번에 쌓이는 체간
    [SerializeField] float postureTakenScale = 0.5f;  // 공격으로 받는 체간 배율 (간파·패링은 parryPosture 그대로)
    [SerializeField, Range(0.05f, 1f)] float executionDamageRatio = 0.25f;
    [SerializeField, Range(0f, 1.5f)] float bossLevelScaling = 0.8f; // 플레이어 공격력(레벨 · 보너스) ^ 이 값만큼 보스 체력 · 체간이 늘어남. 0 = 끔, 1 = 레벨 무관하게 같은 전투 길이
    [SerializeField, Range(0.05f, 1f)] float normalDamageScale = 0.35f; // 평소(체간 붕괴 전) 받는 피해 배율 → 체간을 무너뜨려야 크게 깎임
    [SerializeField] float brokenDamageScale = 1.5f;                    // 체간 붕괴 중 받는 피해 배율 (처형 피해는 별도)
    [SerializeField, Range(0.01f, 1f)] float instantKillDamageRatio = 0.12f; // 일섬 즉사(뇌인 가득)는 보스에게 이 비율 피해
    [SerializeField, Range(0.1f, 1f)] float phase2Ratio = 1f; // 2페이즈 부활 때 회복하는 체력 비율 (1 = 가득)
    [SerializeField] float reviveFallTime = 1.6f;   // 쓰러져 있는 시간
    [SerializeField] float reviveFillTime = 1.6f;   // 일어나며 체력이 차오르는 시간
    [SerializeField] bool lampkeeper = false; // 석등을 끄고 헛것 사이에 숨음 (EnemySwordsman.Lampkeeper.cs)
    [SerializeField] bool threeActs = false; // 최종 보스 흑뢰: 칼 · 벼락 · 어둠 세 막 (EnemySwordsman.Black.cs). Thunder Rain 수치는 벼락 부름이 씀
    [SerializeField] bool ironWall = false; // 앞을 막는 철벽 + 천둥 부름 (EnemySwordsman.IronWall.cs). Thunder Rain 수치는 천둥 부름이 씀
    [SerializeField] bool introPortal = true;       // 첫 등장: 레터박스 + 포탈에서 걸어 나옴
    [SerializeField] float phase2Speed = 1.15f;       // 2페이즈 동작 배속
    [SerializeField] float phase2CooldownScale = 0.7f;
    [SerializeField] float roarTime = 1.8f;
    [SerializeField] float roarPushRadius = 4f;
    [SerializeField] float introTime = 1.6f;
    [SerializeField, Range(0f, 1f)] float comboStopChance = 0.3f; // 2·3타에서 연타를 끊을 확률 (반격 틈)
    [SerializeField, Range(0f, 1f)] float delayChance = 0.5f;     // 마지막 타 직전 칼을 든 채 멈칫할 확률 (지연 베기)
    [SerializeField] Vector2 delayTime = new Vector2(0.35f, 0.65f);

    // 보스 개편: 기술 대응 · 위험 공격 · 2페이즈 압박 · 체간 회복 가속 (EnemySwordsman.BossAI.cs)
    [Header("Boss · AI")]
    [SerializeField] float skillDeflectCooldown = 12f;   // 섬뢰일도를 튕겨내고 반격하는 간격 (2페이즈는 쿨타임 배율 적용)
    [SerializeField] int parriesBeforePerilous = 2;      // 이 시간 안에 연달아 이만큼 패링당하면 다음 연타 첫 타가 위험 공격
    [SerializeField] float parryMemory = 6f;
    [SerializeField] float perilousChance = 0.15f;       // 1페이즈에서 연타마다 위험 공격이 나올 확률
    [SerializeField] float phase2PerilousChance = 0.35f;
    [SerializeField] float perilousExtraWindup = 0.35f;  // 위험 공격은 예고가 이만큼 더 길어 읽을 수 있음
    [SerializeField] float perilousDamageScale = 1.5f;
    [SerializeField] float phase2ComboRestartChance = 0.4f; // 2페이즈: 연타가 끝나도 곧바로 다시 몰아칠 확률
    [SerializeField] float phase2ComboStopScale = 0.4f;     // 2페이즈: 연타를 중간에 끊는 확률 배율
    [SerializeField] float postureRegenRamp = 0.6f;         // 회복이 시작된 뒤 1초마다 회복 속도 +60%

    [Header("Boss · Grab (회피만 가능)")]
    [SerializeField] AttackData grabAttack;
    [SerializeField, Range(0f, 1f)] float grabChance = 0.3f; // 가까이서 공격할 때 잡기를 고를 확률
    [SerializeField] float grabWindup = 0.7f;
    [SerializeField] float grabRange = 2.3f;
    [SerializeField] float grabLungeSpeed = 6f;
    [SerializeField] float grabLungeTime = 0.35f;
    [SerializeField] float grabDamage = 35f;
    [SerializeField] float grabCooldown = 8f;
    [SerializeField] float grabMissStun = 1.2f;       // 헛잡으면 이만큼 무방비

    [Header("Boss · Leap Smash")]
    [SerializeField] AttackData leapAttack;
    [SerializeField] float leapMinDistance = 5f;
    [SerializeField] float leapMaxDistance = 15f;
    [SerializeField] float leapWindup = 0.9f;
    [SerializeField] float leapAirTime = 0.8f;
    [SerializeField] float leapHeight = 5f;
    [SerializeField] float leapRadius = 3.2f;
    [SerializeField] float leapDamage = 30f;
    [SerializeField] float leapCooldown = 9f;
    [SerializeField] float leapRecovery = 1.3f;

    [Header("Boss · Sword Wave")]
    [SerializeField] AttackData waveAttack; // 연속이면 nextLight로 이어짐 (한 번 벨 때마다 검기 하나)
    [SerializeField] float waveMinDistance = 4f;
    [SerializeField] float waveSpeed = 16f;
    [SerializeField] float waveRange = 22f;
    [SerializeField] float waveWidth = 2.2f;
    [SerializeField] float waveDamage = 16f;
    [SerializeField] float waveCooldown = 6f;
    [SerializeField] bool waveParryable = true;       // [변경] 닿기 직전 패링으로 막음 (땅 검기 제외)
    [SerializeField] bool waveReflect = true;         // 패링하면 보스에게 되받아침 (끄면 사라지기만)
    [SerializeField] float waveReflectDamage = 30f;
    [SerializeField] float waveReflectPosture = 35f;
    [SerializeField] bool wavePhase1 = true;              // 1페이즈에도 검기 (쿨타임 × wavePhase1CooldownScale)
    [SerializeField] float wavePhase1CooldownScale = 1.5f;
    [SerializeField] float phase2WaveSpread = 20f;        // 2페이즈 검기를 이 각도로 세 갈래 (0이면 한 줄기)

    // 2페이즈 새 패턴 (EnemySwordsman.BossSkills.cs)
    // 뇌광 연참: 바닥에 선 예고 → 번개처럼 일직선으로 꿰뚫고 지나감 × dashCount (회피 · 점프로만), 끝나면 잠깐 숨 고름
    [Header("Boss · Lightning Dash (2페이즈)")]
    [SerializeField] int dashCount = 3;
    [SerializeField] float dashWindup = 0.6f;
    [SerializeField] float dashNextWindup = 0.35f;
    [SerializeField] float dashSpeed = 26f;
    [SerializeField] float dashOvershoot = 3f;      // 플레이어 너머로 더 가는 거리
    [SerializeField] float dashMaxDistance = 16f;
    [SerializeField] float dashWidth = 1.3f;
    [SerializeField] float dashDamage = 24f;
    [SerializeField] float dashMinDistance = 3.5f;
    [SerializeField] float dashCooldown = 13f;
    [SerializeField] float dashRecovery = 1.4f;

    // 뇌운 낙뢰: 칼을 치켜들면 플레이어 발밑에 차례로 낙뢰 원이 생기고 차오르면 낙뢰 (보스는 그 뒤 바로 움직임)
    [Header("Boss · Thunder Rain (2페이즈)")]
    [SerializeField] int rainCount = 6;
    [SerializeField] float rainCastTime = 1.2f;
    [SerializeField] float rainInterval = 0.38f;
    [SerializeField] float rainDelay = 0.9f;        // 원이 생기고 낙뢰가 떨어지기까지
    [SerializeField] float rainRadius = 2.2f;
    [SerializeField] float rainDamage = 18f;
    [SerializeField] float rainScatter = 1.5f;      // 첫 원 뒤로는 플레이어 주변에 흩뿌림
    [SerializeField] float rainMinDistance = 4f;
    [SerializeField] float rainCooldown = 16f;

    // 2페이즈 도약: 더 높이 떠서 착지 순간 사방 8갈래 검기 → radialDelay 뒤 22.5° 돌린 8갈래 한 번 더 (갈래 사이 틈으로 피함)
    [Header("Boss · Radial Waves (2페이즈 도약)")]
    [SerializeField] float phase2LeapHeightScale = 1.8f;
    [SerializeField] float phase2LeapAirScale = 1.2f;
    [SerializeField] int radialCount = 8;
    [SerializeField] float radialDelay = 0.5f;
    [SerializeField] float radialSpeedScale = 0.75f;
    [SerializeField] float radialWidth = 1.4f;

    public EnemyKind Kind => kind;
    public float MaxHealth => maxHealth;

    public float DetectRange => detectRange;
    public float AttackRange => attackRange;
    public float WalkSpeed => walkSpeed;
    public float RunSpeed => runSpeed;
    public float RunDistance => runDistance;
    public float TurnSpeed => turnSpeed;

    public AttackData FirstAttack => firstAttack;
    public float WindupTime => windupTime;
    public float AttackCooldown => attackCooldown;
    public float AttackPower => attackPower;
    public bool ResistInstantKill => resistInstantKill;
    public bool UseDelaySlash => useDelaySlash;
    public bool ArmorDuringSwing => armorDuringSwing;
    public bool ArmorWholeSwing => armorWholeSwing;

    public float LightStunTime => lightStunTime;
    public float HeavyStunTime => heavyStunTime;
    public float HeavyDamageThreshold => heavyDamageThreshold;
    public float LightKnockback => lightKnockback;
    public float HeavyKnockback => heavyKnockback;
    public float ParryStunTime => parryStunTime;

    public float RespawnTime => respawnTime;
    public int XpReward => xpReward;
    public float DeathPush => deathPush;

    public float EvadeChance => evadeChance;
    public float EvadeRange => evadeRange;
    public float EvadeDistance => evadeDistance;
    public float EvadeTime => evadeTime;
    public float EvadeCooldown => evadeCooldown;
    public float CounterChance => counterChance;
    public float CounterWindupScale => counterWindupScale;
    public float LungeChance => lungeChance;
    public Vector2 LungeDistance => lungeDistance;
    public float LungeSpeedScale => lungeSpeedScale;
    public float LungeWindupScale => lungeWindupScale;
    public float LungeCooldown => lungeCooldown;
    public float PunishChance => punishChance;
    public float PunishWindupScale => punishWindupScale;
    public float PunishCooldown => punishCooldown;

    public int GuardPoints => guardPoints;
    public float GuardAngle => guardAngle;
    public int LightGuardCost => lightGuardCost;
    public int HeavyGuardCost => heavyGuardCost;
    public float GuardBreakStun => guardBreakStun;
    public float GuardRegenDelay => guardRegenDelay;
    public float GuardRegenInterval => guardRegenInterval;
    public float GuardHitPause => guardHitPause;

    public AttackData ChargeAttack => chargeAttack;
    public float ChargeMinDistance => chargeMinDistance;
    public float ChargeMaxDistance => chargeMaxDistance;
    public float ChargeWindup => chargeWindup;
    public float ChargeSpeed => chargeSpeed;
    public float ChargeMaxTravel => chargeMaxTravel;
    public float ChargeStopDistance => chargeStopDistance;
    public float ChargeHomingTime => chargeHomingTime;
    public float ChargeTurnSpeed => chargeTurnSpeed;
    public float ChargeCooldown => chargeCooldown;
    public float ExhaustTime => exhaustTime;
    public Vector2 KeepRange => keepRange;
    public float SkillDamage => skillDamage;
    public float SkillWindup => skillWindup;
    public float SkillCooldown => skillCooldown;

    public string DisplayName => displayName;
    public float MaxPosture => maxPosture;
    public float PostureRegenDelay => postureRegenDelay;
    public float PostureRegenRate => postureRegenRate;
    public float PostureBreakStun => postureBreakStun;
    public float ParryPosture => parryPosture;
    public float PostureTakenScale => postureTakenScale;
    public float ExecutionDamageRatio => executionDamageRatio;
    public float NormalDamageScale => normalDamageScale;
    public float BossLevelScaling => bossLevelScaling;
    public float BrokenDamageScale => brokenDamageScale;
    public float InstantKillDamageRatio => instantKillDamageRatio;
    public float Phase2Ratio => phase2Ratio;
    public float ReviveFallTime => reviveFallTime;
    public float ReviveFillTime => reviveFillTime;
    public bool IntroPortal => introPortal;
    public bool IronWall => ironWall;
    public bool Lampkeeper => lampkeeper;
    public bool ThreeActs => threeActs;
    public bool ParryTell => parryTell;
    public float ParryTellLead => parryTellLead;
    public float Phase2LeapHeightScale => phase2LeapHeightScale;
    public float Phase2LeapAirScale => phase2LeapAirScale;
    public int RadialCount => radialCount;
    public float RadialDelay => radialDelay;
    public float RadialSpeedScale => radialSpeedScale;
    public float RadialWidth => radialWidth;
    public float Phase2Speed => phase2Speed;
    public float Phase2CooldownScale => phase2CooldownScale;
    public float RoarTime => roarTime;
    public float RoarPushRadius => roarPushRadius;
    public float IntroTime => introTime;
    public float ComboStopChance => comboStopChance;
    public float DelayChance => delayChance;
    public Vector2 DelayTime => delayTime;

    public float SkillDeflectCooldown => skillDeflectCooldown;
    public int ParriesBeforePerilous => parriesBeforePerilous;
    public float ParryMemory => parryMemory;
    public float PerilousChance => perilousChance;
    public float Phase2PerilousChance => phase2PerilousChance;
    public float PerilousExtraWindup => perilousExtraWindup;
    public float PerilousDamageScale => perilousDamageScale;
    public float Phase2ComboRestartChance => phase2ComboRestartChance;
    public float Phase2ComboStopScale => phase2ComboStopScale;
    public float PostureRegenRamp => postureRegenRamp;

    public AttackData GrabAttack => grabAttack;
    public float GrabChance => grabChance;
    public float GrabWindup => grabWindup;
    public float GrabRange => grabRange;
    public float GrabLungeSpeed => grabLungeSpeed;
    public float GrabLungeTime => grabLungeTime;
    public float GrabDamage => grabDamage;
    public float GrabCooldown => grabCooldown;
    public float GrabMissStun => grabMissStun;

    public AttackData LeapAttack => leapAttack;
    public float LeapMinDistance => leapMinDistance;
    public float LeapMaxDistance => leapMaxDistance;
    public float LeapWindup => leapWindup;
    public float LeapAirTime => leapAirTime;
    public float LeapHeight => leapHeight;
    public float LeapRadius => leapRadius;
    public float LeapDamage => leapDamage;
    public float LeapCooldown => leapCooldown;
    public float LeapRecovery => leapRecovery;

    public AttackData WaveAttack => waveAttack;
    public float WaveMinDistance => waveMinDistance;
    public float WaveSpeed => waveSpeed;
    public float WaveRange => waveRange;
    public float WaveWidth => waveWidth;
    public float WaveDamage => waveDamage;
    public float WaveCooldown => waveCooldown;
    public bool WaveParryable => waveParryable; // [변경]
    public bool WaveReflect => waveReflect;
    public float WaveReflectDamage => waveReflectDamage;
    public float WaveReflectPosture => waveReflectPosture;
    public bool WavePhase1 => wavePhase1;
    public float WavePhase1CooldownScale => wavePhase1CooldownScale;
    public float Phase2WaveSpread => phase2WaveSpread;

    public int DashCount => dashCount;
    public float DashWindup => dashWindup;
    public float DashNextWindup => dashNextWindup;
    public float DashSpeed => dashSpeed;
    public float DashOvershoot => dashOvershoot;
    public float DashMaxDistance => dashMaxDistance;
    public float DashWidth => dashWidth;
    public float DashDamage => dashDamage;
    public float DashMinDistance => dashMinDistance;
    public float DashCooldown => dashCooldown;
    public float DashRecovery => dashRecovery;

    public int RainCount => rainCount;
    public float RainCastTime => rainCastTime;
    public float RainInterval => rainInterval;
    public float RainDelay => rainDelay;
    public float RainRadius => rainRadius;
    public float RainDamage => rainDamage;
    public float RainScatter => rainScatter;
    public float RainMinDistance => rainMinDistance;
    public float RainCooldown => rainCooldown;
}
