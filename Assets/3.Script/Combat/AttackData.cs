using UnityEngine;

[CreateAssetMenu(menuName = "Combat/Attack Data", fileName = "AttackData")]
public class AttackData : ScriptableObject
{
    [SerializeField] AnimationClip clip;
    [SerializeField] string stateName;

    [Header("Damage")]
    [SerializeField] float damage = 10f;
    [SerializeField] float postureDamage = 5f;
    [SerializeField] bool parryable = true;
    [SerializeField] AttackWeight weight = AttackWeight.Light; // P3 무게별 피드백
    [SerializeField] bool knockDown; // 맞으면 넘어짐 (적 공격 전용)

    // 모든 타이밍은 클립 길이 기준 정규화 시간(0~1)
    [Header("Timing")]
    [SerializeField, Range(0f, 1f)] float hitStart = 0.25f;
    [SerializeField, Range(0f, 1f)] float hitEnd = 0.45f;
    [SerializeField, Range(0f, 1f)] float inputOpen = 0.2f;
    [SerializeField, Range(0f, 1f)] float comboTransition = 0.5f;
    [SerializeField, Range(0f, 1f)] float recoveryEnd = 0.9f;
    [SerializeField, Range(0f, 1f)] float moveCancelStart = 0.5f;

    // 공격 초반 정면으로 내딛는 거리(m)와 끝나는 시점(정규화), 거리 0이면 제자리 공격
    [Header("Step")]
    [SerializeField] float stepDistance = 0.6f;
    [SerializeField, Range(0f, 1f)] float stepEnd = 0.3f;

    // 이 공격 도중 약/강 입력 시 이어질 다음 공격, 비어 있으면 그 입력으로는 콤보가 끝남
    // [변경] 공중 콤보 삭제 → 띄우기 높이 · 공중 공격 항목 제거
    [Header("Combo")]
    [SerializeField] AttackData nextLight;
    [SerializeField] AttackData nextHeavy;

    // 흐름 (플레이어, Tools/Setup/Attack Flow가 채움). 0이면 예전처럼 comboTransition에서 이어지고 빠르기는 일정
    //  chain: 다음 공격의 첫 자세와 가장 잘 맞는 지점 (정규화) → 멈춰 선 구간 없이 이어짐
    //  blend: 자세가 맞지 않는 연결에서 다음 공격의 첫 자세로 옮겨 가는 시간(초). 이 동안은 판정이 없음
    //  pace: 베기 · 거두기(chain까지) · 버티기(comboTransition까지) · 회복 구간의 재생 배율
    [Header("Flow")]
    [SerializeField] float lightChain;
    [SerializeField] float heavyChain;
    [SerializeField] float lightBlend;
    [SerializeField] float heavyBlend;
    [SerializeField] float strikePace = 1f;
    [SerializeField] float settlePace = 1f;
    [SerializeField] float holdPace = 1f;
    [SerializeField] float recoverPace = 1f;
    [SerializeField] float bite; // 묵직한 타격: 맞는 순간 몸짓이 걸리는 시간(초). 0이면 가벼운 공격 (HitFeedback · PlayerBodyMotion도 이 값으로 구분)
    [SerializeField] AnimationCurve stepCurve = new AnimationCurve(); // 클립에서 몸이 실제로 나아가는 박자 (비면 ease-out)

    int stateHash;

    public AnimationClip Clip => clip;
    public int StateHash => stateHash;
    public float Duration => clip != null ? clip.length : 1f;

    public float Damage => damage;
    public float PostureDamage => postureDamage;
    public bool Parryable => parryable;
    public AttackWeight Weight => weight;
    public bool KnockDown => knockDown;

    public float HitStart => hitStart;
    public float HitEnd => hitEnd;
    public float InputOpen => inputOpen;
    public float ComboTransition => comboTransition;
    public float RecoveryEnd => recoveryEnd;
    public float MoveCancelStart => moveCancelStart;
    public float StepDistance => stepDistance;
    public float StepEnd => stepEnd;

    public float StrikePace => strikePace;
    public float Bite => bite;
    public float ChainAt(AttackInput input) { float at = input == AttackInput.Light ? lightChain : heavyChain; return at > 0f ? at : comboTransition; }
    public float BlendInto(AttackInput input) => input == AttackInput.Light ? lightBlend : heavyBlend;

    // 정규화 시간 t에서의 재생 배율
    public float Pace(float t)
    {
        float settleEnd = lightChain > 0f ? lightChain : heavyChain > 0f ? heavyChain : comboTransition;
        if (t <= hitEnd) return strikePace;
        if (t < settleEnd) return Mathf.Lerp(strikePace, settlePace, Mathf.InverseLerp(hitEnd, Mathf.Lerp(hitEnd, settleEnd, 0.4f), t));
        return t < comboTransition ? holdPace : recoverPace;
    }

    // 내딛은 비율 (0~1)
    public float StepProgress(float t)
    {
        if (stepCurve != null && stepCurve.length > 1) return Mathf.Clamp01(stepCurve.Evaluate(t));
        float p = Mathf.Clamp01(t / stepEnd);
        return 1f - (1f - p) * (1f - p);
    }

    public AttackData GetNext(AttackInput input) => input == AttackInput.Light ? nextLight : nextHeavy;

    void OnEnable() => stateHash = Animator.StringToHash(stateName);
    void OnValidate() => stateHash = Animator.StringToHash(stateName);
}
