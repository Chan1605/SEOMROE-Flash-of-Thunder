using System.Collections;
using UnityEngine;

// 싸우지 않는 사람 (대장장이 · 제자 · 약초꾼). 모습은 Resources/Village/Villager (Tools/Setup/Village Town이 만듦)
//  대기 · 걷기 · 망치질 · 무릎 꿇음(붙잡힘) · 일어서기. 가까이 오면 플레이어 쪽으로 돌아봄
public class Villager : MonoBehaviour
{
    public static readonly System.Collections.Generic.List<Villager> All = new System.Collections.Generic.List<Villager>(); // 플레이어가 고개를 돌려 볼 사람
    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    static readonly int IdleHash = Animator.StringToHash("Idle"), WalkHash = Animator.StringToHash("Walk"),
        KneelHash = Animator.StringToHash("Kneel"), StandHash = Animator.StringToHash("Stand");

    const float RaiseTime = 0.4f, DropTime = 0.11f, RestTime = 0.42f; // 망치질: 들어 올림 → 내리침 → 거둠

    Animator animator;
    VillagerArm arm;
    Transform player;
    Quaternion rest;
    Coroutine moving;
    bool watching;

    public Vector3 Head => transform.position + Vector3.up * (1.95f * transform.localScale.y);
    public bool Busy { get; private set; } // 망치질 · 걷는 중

    public static Villager Create(string name, Vector3 at, float yaw, GearId robe, Color tint, float size, bool hat, bool withHammer, Transform parent = null)
    {
        var prefab = Resources.Load<GameObject>("Village/Villager");
        if (prefab == null) return null;
        GameObject go = Instantiate(prefab, at, Quaternion.Euler(0f, yaw, 0f), parent);
        go.name = name;
        go.transform.localScale = Vector3.one * size;
        var v = go.GetComponent<Villager>();
        if (v == null) v = go.AddComponent<Villager>();
        v.Dress(robe, tint, hat, withHammer);
        return v;
    }

    void Dress(GearId robe, Color tint, bool hat, bool withHammer)
    {
        animator = GetComponentInChildren<Animator>();
        rest = transform.rotation;
        Gear.Def look = Gear.Get(robe);
        if (look != null) new GearLook(this).Dress(look);
        var block = new MaterialPropertyBlock();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r.name == "hat") r.gameObject.SetActive(hat);
            if (r.name != "hakama" && r.name != "trousers1" && r.name != "shirt1" && r.name != "fabric" && r.name != "hat") continue;
            r.GetPropertyBlock(block);
            block.SetColor("_BaseColor", tint);
            r.SetPropertyBlock(block);
        }
        if (!withHammer) return;
        arm = animator.gameObject.AddComponent<VillagerArm>();
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // 화면 밖에서도 두드리는 박자가 이어지게
    }

    public void Watch(Transform who)
    {
        player = who;
        watching = who != null;
    }

    public void Kneel() => animator.Play(KneelHash, 0, 0f);
    public void Idle(float fade = 0.25f) => animator.CrossFadeInFixedTime(IdleHash, fade, 0);

    public IEnumerator StandUp()
    {
        animator.CrossFadeInFixedTime(StandHash, 0.05f, 0, 0f);
        yield return new WaitForSeconds(1.3f);
        Idle();
    }

    // 한 번 내리침. 닿는 순간 onHit
    public IEnumerator Strike(System.Action onHit, float speed = 1f)
    {
        if (arm == null) yield break;
        Busy = true;
        for (float t = 0f; t < 1f; t += Time.deltaTime * speed / RaiseTime)
        {
            arm.Raise = Mathf.SmoothStep(0f, 1f, t);
            yield return null;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime * speed / DropTime)
        {
            arm.Raise = 1f;
            arm.Drop = t * t;
            yield return null;
        }
        arm.Drop = 1f;
        onHit?.Invoke();
        yield return new WaitForSeconds(0.07f);
        for (float t = 0f; t < 1f; t += Time.deltaTime * speed / RestTime)
        {
            arm.Raise = 1f - Mathf.SmoothStep(0f, 1f, t);
            yield return null;
        }
        arm.Raise = arm.Drop = 0f;
        Busy = false;
    }

    // 길을 따라 걸어가서 사라짐
    public void WalkAway(Vector3[] path, float speed, System.Action done)
    {
        if (moving != null) StopCoroutine(moving);
        moving = StartCoroutine(Walk(path, speed, done));
    }

    IEnumerator Walk(Vector3[] path, float speed, System.Action done)
    {
        Busy = true;
        watching = false;
        animator.CrossFadeInFixedTime(WalkHash, 0.25f, 0);
        animator.speed = Mathf.Max(0.8f, speed / 1.5f);
        foreach (Vector3 to in path)
            while (true)
            {
                Vector3 gap = to - transform.position;
                gap.y = 0f;
                if (gap.magnitude < 0.3f) break;
                Vector3 p = transform.position + gap.normalized * speed * Time.deltaTime;
                Terrain t = Terrain.activeTerrain;
                if (t != null) p.y = t.SampleHeight(p) + t.transform.position.y;
                transform.position = p;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(gap), 360f * Time.deltaTime);
                yield return null;
            }
        animator.speed = 1f;
        Busy = false;
        done?.Invoke();
    }

    void Update()
    {
        if (!watching || Busy || player == null) return;
        Vector3 to = player.position - transform.position;
        to.y = 0f;
        Quaternion want = to.sqrMagnitude < 20f && to.sqrMagnitude > 0.1f ? Quaternion.LookRotation(to) : rest;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 160f * Time.deltaTime);
    }

    // 일하던 자리로 돌아섬
    public bool FaceRest() => Quaternion.Angle(transform.rotation, transform.rotation = Quaternion.RotateTowards(transform.rotation, rest, 260f * Time.deltaTime)) < 0.01f;
}

// 대장장이의 팔: 오른손은 망치를 들었다 내리치고 왼손은 모루 위 쇠를 붙듦. 맞는 클립이 없어 손 위치를 직접 정함 (Animator IK)
//  Raise 0 = 허리께, 1 = 머리 위 · Drop 0 → 1 = 머리 위에서 모루까지
public class VillagerArm : MonoBehaviour
{
    public float Raise, Drop;

    static readonly Vector3 Rest = new Vector3(0.3f, 1.02f, 0.34f), Up = new Vector3(0.33f, 1.78f, 0.08f), Hit = new Vector3(0.16f, 1f, 0.5f);
    static readonly Vector3 RestDir = new Vector3(-0.1f, 0.5f, 1f), UpDir = new Vector3(-0.1f, 1f, -0.55f), HitDir = new Vector3(-0.05f, -0.08f, 1f);

    Animator animator;
    Transform body, hand, hammer;


    void Awake()
    {
        animator = GetComponent<Animator>();
        body = transform;
        hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        hammer = new GameObject("Hammer").transform;
        hammer.SetParent(transform.parent != null ? transform.parent : transform, false);
        Part(PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.16f), new Vector3(0.035f, 0.24f, 0.035f), new Vector3(90f, 0f, 0f), new Color(0.33f, 0.2f, 0.11f), 0f);
        Part(PrimitiveType.Cube, new Vector3(0f, 0f, 0.39f), new Vector3(0.1f, 0.21f, 0.1f), Vector3.zero, new Color(0.1f, 0.1f, 0.11f), 0.5f);
    }

    void Part(PrimitiveType type, Vector3 at, Vector3 scale, Vector3 euler, Color color, float metal)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(hammer, false);
        go.transform.localPosition = at;
        go.transform.localScale = scale;
        go.transform.localRotation = Quaternion.Euler(euler);
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
        m.SetFloat("_Metallic", metal);
        go.GetComponent<Renderer>().sharedMaterial = m;
    }

    // 들어 올림(허리께 → 머리 위) · 내리침(머리 위 → 모루) · 거둠(모루 → 허리께)
    Vector3 Along(Vector3 rest, Vector3 up, Vector3 hit) => Drop <= 0f ? Vector3.Lerp(rest, up, Raise) : Drop < 1f ? Vector3.Lerp(up, hit, Drop) : Vector3.Lerp(rest, hit, Raise);

    void OnAnimatorIK(int layer)
    {
        Vector3 at = Along(Rest, Up, Hit);

        animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1f);
        animator.SetIKPosition(AvatarIKGoal.RightHand, body.TransformPoint(at));
        animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0.9f);
        animator.SetIKPosition(AvatarIKGoal.LeftHand, body.TransformPoint(new Vector3(-0.2f, 1.02f, 0.5f)));
        float bend = 10f + (Drop > 0f ? 16f * Mathf.Min(Drop, Raise) : -14f * Raise);
        Transform spine = animator.GetBoneTransform(HumanBodyBones.Spine);
        if (spine != null) animator.SetBoneLocalRotation(HumanBodyBones.Spine, Quaternion.Inverse(spine.parent.rotation) * Quaternion.AngleAxis(bend, body.right) * spine.rotation);
    }

    void LateUpdate()
    {
        Vector3 dir = Along(RestDir, UpDir, HitDir);

        hammer.SetPositionAndRotation(hand.position + body.TransformDirection(dir.normalized) * 0.06f, Quaternion.LookRotation(body.TransformDirection(dir), body.up));
    }
}
