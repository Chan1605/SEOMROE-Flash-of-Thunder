using UnityEngine;
using UnityEngine.Rendering;

// 새 적들이 손에 든 물건과 그 자세: 궁수 = 활 · 화살 · 화살통, 자객 = 왼손 단검 · 붉은 목도리, 주술사 = 고리 지팡이 · 떠도는 부적
//  맞는 클립이 없어 팔은 애니메이션이 끝난 뒤 뼈를 직접 뻗음(Reach). 맞거나 쓰러질 때는 힘을 빼고 원래 동작을 따름
//  모양은 실행 중에 만들고 재질만 Resources/Enemy 에서 읽음 (Tools/Setup/New Enemies)
public class EnemyKit : MonoBehaviour
{
    const float BowTop = 1.12f, BowLow = 0.72f, Brace = 0.2f, DrawLength = 0.62f, ArrowLength = 0.92f, StaffTop = 1.12f, StaffLow = 0.78f;
    const int Papers = 5, ScarfPoints = 12;

    EnemySwordsman enemy;
    Animator animator;
    Transform body, chest, neck;
    Arm left, right;
    float weight, draw, raise, pull, glow, recoil;
    bool raised, shown = true;
    Vector3 aim;

    Transform bow, arrow, staff;
    LineRenderer cord, scarf;
    readonly Transform[] papers = new Transform[Papers];
    Renderer[] own;      // 여기서 만든 것들 (사라질 때 함께 감춤)
    Renderer[] model;    // 몸
    bool[] modelOn;
    Light tip;
    Quaternion bowHold = Quaternion.identity, staffHold = Quaternion.identity;
    Vector3[] cloth, clothOld;
    float orbit;
    MaterialPropertyBlock block;
    Renderer arrowHead, staffHead;

    public Vector3 ArrowTip => arrow != null ? arrow.position + arrow.forward * ArrowLength : enemy.transform.position + Vector3.up * 1.4f;
    public Vector3 StaffTip => staff != null ? staff.position + staff.up * StaffTop * Size : enemy.transform.position + Vector3.up * 2f;
    float Size => enemy.transform.lossyScale.y;

    class Arm
    {
        public Transform upper, lower, hand;

        // 두 마디 팔을 목표까지 뻗음. pole = 팔꿈치가 향할 쪽
        public void Reach(Vector3 target, Vector3 pole, float w)
        {
            if (w <= 0f || upper == null) return;
            Quaternion u0 = upper.rotation, l0 = lower.rotation, h0 = hand.rotation;
            Vector3 a = upper.position;
            float up = Vector3.Distance(a, lower.position), low = Vector3.Distance(lower.position, hand.position);
            Vector3 to = target - a;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(up - low) + 0.02f, up + low - 0.01f);
            Vector3 n = to.normalized;
            float cos = Mathf.Clamp((up * up + d * d - low * low) / (2f * up * d), -1f, 1f);
            Vector3 bend = Vector3.ProjectOnPlane(pole, n).normalized;
            Vector3 elbow = a + n * (up * cos) + bend * (up * Mathf.Sqrt(1f - cos * cos));
            upper.rotation = Quaternion.FromToRotation(lower.position - a, elbow - a) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, a + n * d - lower.position) * lower.rotation;
            Quaternion u1 = upper.rotation, l1 = lower.rotation;
            upper.rotation = Quaternion.Slerp(u0, u1, w);
            lower.rotation = Quaternion.Slerp(l0, l1, w);
            hand.rotation = Quaternion.Slerp(h0, lower.rotation, w * 0.6f); // 손목은 팔을 따라 펴짐
        }
    }

    public static EnemyKit Create(EnemySwordsman enemy, Animator animator)
    {
        var kit = enemy.gameObject.AddComponent<EnemyKit>();
        kit.enabled = false; // 매 프레임 일은 EnemySwordsman.LateUpdate가 Pose로 부름
        kit.enemy = enemy;
        kit.animator = animator;
        kit.Build();
        return kit;
    }

    // ===== 부르는 쪽 =====
    public void Raise(float seconds) { raised = true; draw = 0f; }
    public void Aim(Vector3 at, float progress) { aim = at; draw = progress; }
    public void Loose() { draw = 0f; recoil = 1f; pull = 0f; if (arrow != null) arrow.gameObject.SetActive(false); }
    public void Lower() { raised = false; draw = 0f; }

    public void Show(bool on)
    {
        if (shown == on) return;
        shown = on;
        for (int i = 0; i < model.Length; i++)
        {
            if (model[i] == null) continue;
            if (!on) modelOn[i] = model[i].enabled;
            model[i].enabled = on && modelOn[i];
        }
        foreach (Renderer r in own) if (r != null) r.enabled = on;
        if (on && cloth != null) DropScarf();
    }

    // ===== 만들기 =====
    void Build()
    {
        body = enemy.transform;
        model = animator.GetComponentsInChildren<Renderer>(true);
        modelOn = new bool[model.Length];
        chest = Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest) ?? Bone(HumanBodyBones.Spine);
        neck = Bone(HumanBodyBones.Neck) ?? chest;
        left = new Arm { upper = Bone(HumanBodyBones.LeftUpperArm), lower = Bone(HumanBodyBones.LeftLowerArm), hand = Bone(HumanBodyBones.LeftHand) };
        right = new Arm { upper = Bone(HumanBodyBones.RightUpperArm), lower = Bone(HumanBodyBones.RightLowerArm), hand = Bone(HumanBodyBones.RightHand) };
        block = new MaterialPropertyBlock();
        if (enemy.IsArcher) { HideSword(); BuildBow(); }
        else if (enemy.IsShaman) { HideSword(); BuildStaff(); }
        else BuildShade();
        own = GetComponentsInChildren<Renderer>(true);
        own = System.Array.FindAll(own, r => r != null && System.Array.IndexOf(model, r) < 0);
    }

    Transform Bone(HumanBodyBones b)
    {
        Transform t = animator.GetBoneTransform(b);
        return t != null ? t : null;
    }

    static Material Load(string name) => Resources.Load<Material>("Enemy/" + name);

    void HideSword()
    {
        foreach (Renderer r in model)
            if (r.transform.parent != null && r.transform.parent.name == "SamuraiKatana" || r.name == "katanaCase1") r.enabled = false;
    }

    Transform Part(string name, Transform parent, Mesh mesh, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.On;
        return go.transform;
    }

    // --- 활 ---
    static Mesh bowMesh, shaftMesh, headMesh, quiverMesh, staffMesh, ringMesh, orbMesh, paperMesh;

    // 위가 긴 활. 손잡이가 원점, 앞(z+)이 쏘는 쪽
    static Vector3 BowPoint(float t) // -1 아래 끝 ~ 1 위 끝
    {
        float y = t > 0f ? t * BowTop : t * BowLow, s = Mathf.Abs(t);
        float z = -0.34f * s * s + 0.1f * Mathf.Pow(s, 6f); // 끝은 다시 앞으로 휨
        return new Vector3(0f, y, z);
    }

    void BuildBow()
    {
        bowMesh = bowMesh != null ? bowMesh : Tube(26, 6, k => BowPoint(k * 2f - 1f), k => Mathf.Lerp(0.021f, 0.008f, Mathf.Pow(Mathf.Abs(k * 2f - 1f), 1.5f)));
        shaftMesh = shaftMesh != null ? shaftMesh : Tube(2, 5, k => Vector3.forward * k * ArrowLength, k => 0.0075f);
        headMesh = headMesh != null ? headMesh : Tube(6, 5, k => Vector3.forward * (ArrowLength - 0.03f + k * 0.13f), k => k < 0.3f ? Mathf.Lerp(0.007f, 0.022f, k / 0.3f) : Mathf.Lerp(0.022f, 0.001f, (k - 0.3f) / 0.7f));
        Material wood = Load("Bow"), dark = Load("Arrow");
        bow = Part("Bow", body, bowMesh, wood);
        cord = Line("Cord", bow, 0.006f, dark, 3);
        arrow = Part("Arrow", body, shaftMesh, dark);
        arrowHead = Part("Head", arrow, headMesh, Load("Glow")).GetComponent<Renderer>();
        Feathers(arrow, dark);
        arrow.gameObject.SetActive(false);
        tip = Glow(arrow, Vector3.forward * ArrowLength);

        quiverMesh = quiverMesh != null ? quiverMesh : Tube(8, 8, k => Vector3.up * k * 0.62f, k => k < 0.06f ? 0.05f : Mathf.Lerp(0.055f, 0.075f, k));
        Transform quiver = Part("Quiver", chest, quiverMesh, wood);
        quiver.position = chest.position - body.forward * 0.17f * Size - body.up * 0.34f * Size - body.right * 0.12f * Size;
        quiver.rotation = body.rotation * Quaternion.Euler(-14f, 0f, -24f);
        for (int i = 0; i < 6; i++)
        {
            Transform a = Part("Spare", quiver, shaftMesh, dark);
            a.localPosition = Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 0.04f + Vector3.up * (0.98f + 0.03f * (i % 3));
            a.localRotation = Quaternion.Euler(90f + 2f * (i % 2), 0f, 0f); // 깃이 위로
            Feathers(a, dark);
        }
    }

    void Feathers(Transform shaft, Material material)
    {
        paperMesh = paperMesh != null ? paperMesh : Quad();
        for (int i = 0; i < 2; i++)
        {
            Transform f = Part("Feather", shaft, paperMesh, Load("Feather"));
            f.localPosition = Vector3.forward * 0.12f;
            f.localRotation = Quaternion.Euler(0f, 0f, 90f * i) * Quaternion.Euler(90f, 0f, 0f);
            f.localScale = new Vector3(0.075f, 0.17f, 1f);
        }
    }

    // --- 지팡이 ---
    void BuildStaff()
    {
        staffMesh = staffMesh != null ? staffMesh : Tube(8, 6, k => Vector3.up * Mathf.Lerp(-StaffLow, StaffTop - 0.18f, k), k => 0.017f);
        ringMesh = ringMesh != null ? ringMesh : Tube(28, 6, k => Quaternion.Euler(0f, 0f, k * 360f) * Vector3.up, k => 0.075f);
        orbMesh = orbMesh != null ? orbMesh : Tube(10, 10, k => Vector3.up * (k - 0.5f) * 2f, k => Mathf.Sqrt(Mathf.Max(0f, 1f - (k * 2f - 1f) * (k * 2f - 1f))));
        paperMesh = paperMesh != null ? paperMesh : Quad();
        Material wood = Load("Bow"), brass = Load("Brass");
        staff = Part("Staff", body, staffMesh, wood);
        Transform big = Part("Ring", staff, ringMesh, brass);
        big.localPosition = Vector3.up * StaffTop;
        big.localScale = Vector3.one * 0.17f;
        for (int i = 0; i < 4; i++)
        {
            Transform small = Part("SmallRing", staff, ringMesh, brass);
            small.localPosition = Vector3.up * (StaffTop - 0.02f + (i / 2) * -0.09f) + Vector3.right * (i % 2 == 0 ? 0.19f : -0.19f);
            small.localScale = Vector3.one * 0.055f;
            small.localRotation = Quaternion.Euler(0f, 70f, 0f);
        }
        staffHead = Part("Orb", staff, orbMesh, Load("Glow")).GetComponent<Renderer>();
        staffHead.transform.localPosition = Vector3.up * StaffTop;
        staffHead.transform.localScale = Vector3.one * 0.075f;
        tip = Glow(staff, Vector3.up * StaffTop);
        for (int i = 0; i < Papers; i++)
        {
            papers[i] = Part("Paper", body, paperMesh, Load("Talisman"));
            papers[i].localScale = new Vector3(0.13f, 0.3f, 1f);
        }
    }

    // --- 자객 ---
    void BuildShade()
    {
        foreach (Renderer r in model) // 오른손 칼과 같은 칼을 왼손에 거꾸로 쥠
        {
            if (r.transform.parent == null || r.transform.parent.name != "SamuraiKatana" || left.hand == null) continue;
            Transform twin = Part("Twin", left.hand, r.GetComponent<MeshFilter>().sharedMesh, r.sharedMaterial);
            // 칼자루에서 쥔 자리를 찾아 왼손에도 같은 자리가 오게 (좌우 손뼈는 축이 뒤집혀 있어 같은 회전 = 거꾸로 쥠)
            Vector3 grip = r.transform.InverseTransformPoint(Palm(right));
            twin.localRotation = Quaternion.Inverse(right.hand.rotation) * r.transform.rotation;
            twin.localScale = r.transform.lossyScale / Size * 0.72f;
            twin.position += Palm(left) - twin.TransformPoint(grip);
            break;
        }
        scarf = Line("Scarf", body, 0.12f, Load("Scarf"), ScarfPoints);
        scarf.widthCurve = new AnimationCurve(new Keyframe(0f, 0.75f), new Keyframe(0.4f, 1f), new Keyframe(1f, 0.55f));
        scarf.numCornerVertices = 3;
        scarf.shadowCastingMode = ShadowCastingMode.On;
        cloth = new Vector3[ScarfPoints];
        clothOld = new Vector3[ScarfPoints];
        DropScarf();
    }

    Vector3 Palm(Arm arm) => arm.hand.position + (arm.hand.position - arm.lower.position).normalized * 0.085f * Size;

    LineRenderer Line(string name, Transform parent, float width, Material material, int points)
    {
        var l = new GameObject(name).AddComponent<LineRenderer>();
        l.transform.SetParent(parent, false);
        l.sharedMaterial = material;
        l.useWorldSpace = true;
        l.widthMultiplier = width * Size;
        l.positionCount = points;
        l.shadowCastingMode = ShadowCastingMode.Off;
        return l;
    }

    Light Glow(Transform parent, Vector3 at)
    {
        var l = new GameObject("Tip").AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.localPosition = at;
        l.type = LightType.Point;
        l.range = 5f;
        l.intensity = 0f;
        l.shadows = LightShadows.None;
        l.color = enemy.IsArcher ? StealFx.Foe.light : StealFx.Blue.light;
        return l;
    }

    // ===== 매 프레임 (애니메이션 뒤) =====
    public void Pose(float dt)
    {
        if (!shown || animator == null) return;
        if (!enemy.IsAlive)
        {
            Fall(dt);
            return;
        }
        bool poses = enemy.PosesArms;
        weight = Mathf.MoveTowards(weight, poses ? 1f : 0f, dt * (poses ? 5f : 12f));
        raise = Mathf.MoveTowards(raise, raised && poses ? 1f : 0f, dt * 5f);
        pull = raised ? Mathf.MoveTowards(pull, draw, dt * 4f) : Mathf.MoveTowards(pull, 0f, dt * 8f);
        recoil = Mathf.MoveTowards(recoil, 0f, dt * 3.5f);
        if (bow != null) PoseBow();
        else if (staff != null) PoseStaff(dt);
        else if (cloth != null) MoveScarf(dt);
    }

    // 쓰러지면 손에 든 것이 곁에 떨어져 눕고, 빛은 꺼지고, 부적은 힘없이 내려앉음
    float fallSpeed;

    void Fall(float dt)
    {
        fallSpeed += 9f * dt;
        Transform held = bow != null ? bow : staff;
        if (held != null)
        {
            Vector3 floor = body.position + body.right * 0.5f * Size + Vector3.up * 0.05f;
            Vector3 p = Vector3.MoveTowards(held.position, new Vector3(floor.x, held.position.y, floor.z), dt * 1.2f);
            p.y = Mathf.Max(floor.y, p.y - fallSpeed * dt);
            Quaternion flat = Quaternion.LookRotation(Vector3.up, Quaternion.Euler(0f, 24f, 0f) * body.forward);
            held.SetPositionAndRotation(p, Quaternion.Slerp(held.rotation, flat, 1f - Mathf.Exp(-7f * dt)));
        }
        if (tip != null) tip.intensity = Mathf.MoveTowards(tip.intensity, 0f, dt * 6f);
        if (bow != null)
        {
            if (arrow.gameObject.activeSelf) arrow.gameObject.SetActive(false);
            cord.SetPosition(0, bow.TransformPoint(BowPoint(1f)));
            cord.SetPosition(1, bow.TransformPoint(new Vector3(0f, 0.02f, -Brace - 0.05f)));
            cord.SetPosition(2, bow.TransformPoint(BowPoint(-1f)));
        }
        if (cloth != null) MoveScarf(dt);
        if (staff == null) return;
        glow = Mathf.MoveTowards(glow, -0.17f, dt * 1.5f);
        SetGlow(staffHead, new Vector3(1.2f, 2.4f, 5.5f) * (0.35f + glow * 2f));
        float dim = Mathf.Clamp01(1f - fallSpeed / 9f) * 0.75f + 0.25f;
        block.SetColor("_BaseColor", new Color(1.15f, 1.05f, 0.85f) * dim);
        for (int i = 0; i < Papers; i++)
        {
            Transform t = papers[i];
            Vector3 p = t.position + new Vector3(Mathf.Sin(Time.time * 4f + i * 2f), 0f, Mathf.Cos(Time.time * 3.3f + i)) * 0.3f * dt;
            p.y = Mathf.Max(body.position.y + 0.04f + 0.004f * i, p.y - Mathf.Min(fallSpeed, 1.3f) * dt);
            Quaternion flat = Quaternion.LookRotation(Vector3.up, Quaternion.Euler(0f, 70f * i, 0f) * Vector3.forward);
            t.SetPositionAndRotation(p, Quaternion.Slerp(t.rotation, flat, 1f - Mathf.Exp(-3f * dt)));
            t.GetComponent<Renderer>().SetPropertyBlock(block);
        }
    }

    void PoseBow()
    {
        float s = Size;
        Vector3 to = aim - left.upper.position;
        Vector3 dir = raise > 0f && to.sqrMagnitude > 0.1f ? Vector3.Slerp(body.forward, to.normalized, raise) : body.forward;
        // 활시위를 당기는 몸은 옆으로 섬
        if (raise > 0f && chest != null)
        {
            Transform head = Bone(HumanBodyBones.Head);
            Quaternion look = head != null ? head.rotation : Quaternion.identity;
            chest.rotation = Quaternion.AngleAxis(48f * raise * weight, Vector3.up) * chest.rotation;
            if (head != null) head.rotation = Quaternion.Slerp(head.rotation, look, 0.85f);
        }
        Vector3 up = Vector3.up, side = Vector3.Cross(up, dir).normalized;
        Vector3 rest = left.upper.position + (body.forward * 0.24f - body.right * 0.1f - up * 0.42f) * s; // 평소: 배 앞에 비스듬히
        Vector3 full = left.upper.position + dir * 0.62f * s;
        left.Reach(Vector3.Lerp(rest, full, raise), -up - body.right * 0.4f, weight * Mathf.Lerp(0.9f, 1f, raise));

        Vector3 palm = left.hand.position + (left.hand.position - left.lower.position).normalized * 0.075f * s;
        Quaternion idle = Quaternion.LookRotation(Vector3.Slerp(body.forward, -body.right, 0.45f) - up * 0.25f, up + body.right * 0.55f);
        Quaternion shoot = Quaternion.LookRotation(dir, up + side * 0.12f);
        Quaternion want = Quaternion.Slerp(idle, shoot, raise);
        want = Quaternion.AngleAxis(-22f * recoil, side) * want; // 놓은 뒤 활이 앞으로 넘어감
        if (weight > 0.99f) bowHold = Quaternion.Inverse(left.hand.rotation) * want;
        bow.SetPositionAndRotation(palm, Quaternion.Slerp(left.hand.rotation * bowHold, want, weight));
        bow.localScale = Vector3.one;

        float open = Mathf.Lerp(Brace, DrawLength, Mathf.SmoothStep(0f, 1f, pull * 1.25f));
        Vector3 nock = bow.TransformPoint(new Vector3(0f, 0.02f, -open - 0.02f));
        if (raise > 0f) right.Reach(Vector3.Lerp(right.hand.position, nock - dir * 0.06f * s, raise), up * 0.35f - side * -0.8f - dir * 0.4f, weight * raise);
        cord.SetPosition(0, bow.TransformPoint(BowPoint(1f)));
        cord.SetPosition(1, nock);
        cord.SetPosition(2, bow.TransformPoint(BowPoint(-1f)));

        bool ready = raised && draw > 0f && recoil <= 0f;
        if (arrow.gameObject.activeSelf != ready) arrow.gameObject.SetActive(ready);
        if (ready) arrow.SetPositionAndRotation(nock, Quaternion.LookRotation(bow.TransformPoint(Vector3.up * 0.02f) - nock, up));
        // 다 당길수록 촉이 달아오르고, 놓기 직전에 번쩍임
        float hot = ready ? draw * draw * (draw > 0.82f ? 1.6f + 0.6f * Mathf.Sin(Time.time * 60f) : 1f) : 0f;
        SetGlow(arrowHead, new Vector3(6f, 1f, 0.35f) * (0.2f + hot * 1.6f));
        tip.intensity = hot * 3.5f;
    }

    void PoseStaff(float dt)
    {
        float s = Size;
        Vector3 up = Vector3.up;
        Vector3 rest = right.upper.position + (body.forward * 0.34f + body.right * 0.2f - up * 0.32f) * s;
        Vector3 high = right.upper.position + (body.forward * 0.26f + body.right * 0.06f + up * 0.46f) * s;
        right.Reach(Vector3.Lerp(rest, high, raise), body.right - up * 0.6f, weight);
        // 왼손은 외우는 동안 가슴 앞에 세움
        if (raise > 0f) left.Reach(left.upper.position + (body.forward * 0.34f + body.right * 0.16f + up * 0.02f) * s, -body.right - up, weight * raise);

        Vector3 palm = right.hand.position + (right.hand.position - right.lower.position).normalized * 0.075f * s;
        Quaternion want = Quaternion.LookRotation(body.forward, up + body.forward * Mathf.Lerp(0.08f, 0.22f, raise) + body.right * 0.05f);
        if (weight > 0.99f) staffHold = Quaternion.Inverse(right.hand.rotation) * want;
        staff.SetPositionAndRotation(palm, Quaternion.Slerp(right.hand.rotation * staffHold, want, weight));

        glow = Mathf.MoveTowards(glow, raised ? draw : 0f, dt * 3f);
        SetGlow(staffHead, new Vector3(1.2f, 2.4f, 5.5f) * (0.35f + glow * 2f));
        tip.intensity = 0.5f + glow * 7f;

        orbit += dt * Mathf.Lerp(38f, 420f, glow);
        for (int i = 0; i < Papers; i++)
        {
            float a = orbit + 360f * i / Papers;
            Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            float far = Mathf.Lerp(0.78f, 0.95f, glow), lift = Mathf.Lerp(1.15f, 1.5f, glow) + 0.09f * Mathf.Sin(Time.time * 2.2f + i * 1.7f);
            papers[i].SetPositionAndRotation(body.position + (d * far + up * lift) * s, Quaternion.LookRotation(d, up) * Quaternion.Euler(0f, 0f, 8f * Mathf.Sin(Time.time * 3f + i)));
        }
    }

    void SetGlow(Renderer r, Vector3 color)
    {
        block.SetColor("_BaseColor", new Color(color.x, color.y, color.z));
        r.SetPropertyBlock(block);
    }

    // ===== 목도리: 목에 묶인 점들이 뒤따라 흔들림 =====
    Vector3 Knot => neck.position - body.forward * 0.09f * Size - Vector3.up * 0.02f * Size;

    void DropScarf()
    {
        for (int i = 0; i < ScarfPoints; i++) cloth[i] = clothOld[i] = Knot - body.forward * 0.03f * i - Vector3.up * 0.07f * i * Size;
    }

    void MoveScarf(float dt)
    {
        dt = Mathf.Min(dt, 0.033f);
        float link = 0.1f * Size;
        Vector3 wind = (-body.forward * 2.2f + body.right * Mathf.Sin(Time.time * 3.1f) * 1.8f) * dt * dt;
        for (int i = 1; i < ScarfPoints; i++)
        {
            Vector3 v = (cloth[i] - clothOld[i]) * 0.94f;
            clothOld[i] = cloth[i];
            cloth[i] += Vector3.ClampMagnitude(v, 0.35f) + Vector3.down * 5.5f * dt * dt + wind * (1f + i * 0.35f);
        }
        cloth[0] = Knot;
        if ((cloth[1] - cloth[0]).sqrMagnitude > 4f) DropScarf(); // 순간 이동
        for (int n = 0; n < 5; n++)
            for (int i = 1; i < ScarfPoints; i++)
            {
                Vector3 d = cloth[i] - cloth[i - 1];
                float len = d.magnitude;
                if (len < 0.0001f) continue;
                Vector3 fix = d * ((len - link) / len);
                if (i == 1) cloth[i] -= fix;
                else { cloth[i] -= fix * 0.5f; cloth[i - 1] += fix * 0.5f; }
                float floor = body.position.y + 0.04f;
                if (cloth[i].y < floor) cloth[i].y = floor;
            }
        scarf.SetPositions(cloth);
    }

    void OnDestroy()
    {
        if (tip != null) tip.enabled = false;
    }

    // ===== 모양 =====
    // 길을 따라 두른 관. 양 끝은 반지름이 0에 가까우면 저절로 닫힘
    static Mesh Tube(int steps, int sides, System.Func<float, Vector3> path, System.Func<float, float> radius)
    {
        var verts = new Vector3[(steps + 1) * (sides + 1)];
        var uv = new Vector2[verts.Length];
        var tris = new int[steps * sides * 6];
        int t = 0;
        for (int i = 0; i <= steps; i++)
        {
            float k = i / (float)steps;
            Vector3 p = path(k), along = (path(Mathf.Min(1f, k + 0.01f)) - path(Mathf.Max(0f, k - 0.01f))).normalized;
            Vector3 x = Vector3.Cross(along, Mathf.Abs(along.x) > 0.9f ? Vector3.up : Vector3.right).normalized;
            if (x.sqrMagnitude < 0.5f) x = Vector3.forward;
            Vector3 y = Vector3.Cross(along, x);
            for (int j = 0; j <= sides; j++)
            {
                float a = j * Mathf.PI * 2f / sides;
                verts[i * (sides + 1) + j] = p + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * radius(k);
                uv[i * (sides + 1) + j] = new Vector2(j / (float)sides, k * 6f);
                if (i == steps || j == sides) continue;
                int q = i * (sides + 1) + j, r = q + sides + 1;
                tris[t++] = q; tris[t++] = q + 1; tris[t++] = r;
                tris[t++] = r; tris[t++] = q + 1; tris[t++] = r + 1;
            }
        }
        var mesh = new Mesh { name = "EnemyKit", vertices = verts, uv = uv, triangles = tris };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh Quad()
    {
        var mesh = new Mesh
        {
            name = "EnemyPaper",
            vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
            uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
            triangles = new[] { 0, 2, 1, 2, 3, 1 }
        };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
